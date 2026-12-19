using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.IO;
using System.Security.Cryptography;

namespace RefineryLab.Desktop;

public sealed class LocalRepository
{
    private readonly string folder;
    private readonly string filePath;
    private readonly string profilePath;
    private bool samplesRecoveredFromBackup;
    private bool profilesRecoveredFromBackup;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, PropertyNameCaseInsensitive = true, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };

    public LocalRepository()
    {
        var configuredFolder = Environment.GetEnvironmentVariable("REFINERYLAB_DATA_DIR");
        folder = string.IsNullOrWhiteSpace(configuredFolder)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RefineryLab")
            : Path.GetFullPath(configuredFolder);
        filePath = Path.Combine(folder, "samples.json");
        profilePath = Path.Combine(folder, "specification-profiles.json");
        Directory.CreateDirectory(folder);
    }

    public string DataFolder => folder;
    public string? LoadWarning { get; private set; }

    public List<SampleRecord> Load()
    {
        var samples = ReadWithBackup<List<SampleRecord>>(filePath, ref samplesRecoveredFromBackup, "sample records");
        samples ??= [];
        foreach (var sample in samples)
        {
            if (sample is null) throw new InvalidDataException("The sample file contains an empty record.");
            sample.Tests ??= [];
            sample.History ??= [];
            sample.SpecificationSnapshot ??= [];
            foreach (var entry in sample.Tests)
            {
                if (entry is null) throw new InvalidDataException($"Sample {sample.SampleId} contains an empty test record.");
                entry.Results ??= new(StringComparer.OrdinalIgnoreCase);
                entry.Specifications ??= new(StringComparer.OrdinalIgnoreCase);
            }
        }
        EnsureUnique(samples.Select(x => x.SampleId), "sample IDs");
        ValidateSamples(samples);
        return samples;
    }

    public List<SpecificationProfile> LoadProfiles()
    {
        var profiles = ReadWithBackup<List<SpecificationProfile>>(profilePath, ref profilesRecoveredFromBackup, "specification profiles") ?? [];
        if (profiles.Any(x => x is null)) throw new InvalidDataException("The specification file contains an empty record.");
        foreach (var profile in profiles) profile.Limits ??= [];
        EnsureUnique(profiles.Select(x => x.Name), "specification profile names");
        ValidateProfiles(profiles);
        return profiles;
    }

    private T? ReadWithBackup<T>(string path, ref bool recovered, string label)
    {
        if (!File.Exists(path)) return default;
        try { return DeserializeRequired<T>(File.ReadAllText(path, Encoding.UTF8)); }
        catch (Exception primaryError) when (primaryError is IOException or JsonException or UnauthorizedAccessException)
        {
            var backupPath = path + ".bak";
            if (File.Exists(backupPath))
            {
                try
                {
                    var data = DeserializeRequired<T>(File.ReadAllText(backupPath, Encoding.UTF8));
                    recovered = true;
                    LoadWarning = $"Could not read the primary {label} file; the most recent backup was recovered. The primary file will be preserved until a successful save.";
                    return data;
                }
                catch (Exception backupError) when (backupError is IOException or JsonException or UnauthorizedAccessException)
                {
                    throw new InvalidDataException($"Could not read {label} or its backup. No copy was deleted. Files: {path} and {backupPath}", new AggregateException(primaryError, backupError));
                }
            }
            throw new InvalidDataException($"Could not read {label}. Data was not replaced. File: {path}", primaryError);
        }
    }

    private static T DeserializeRequired<T>(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) throw new JsonException("The file is empty.");
        return JsonSerializer.Deserialize<T>(json, JsonOptions) ?? throw new JsonException("The file contains no data record.");
    }

    private static void EnsureUnique(IEnumerable<string> values, string label)
    {
        var list = values.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToList();
        if (list.Count != list.Distinct(StringComparer.OrdinalIgnoreCase).Count())
            throw new InvalidDataException($"Duplicate values were found in {label}. Correct the data or import a valid backup.");
    }

    public void Save(IReadOnlyCollection<SampleRecord> samples)
    {
        EnsureUnique(samples.Select(x => x.SampleId), "sample IDs");
        ValidateSamples(samples);
        WriteAtomic(filePath, samples, samplesRecoveredFromBackup);
        samplesRecoveredFromBackup = false;
    }

    public void SaveProfiles(IReadOnlyCollection<SpecificationProfile> profiles)
    {
        EnsureUnique(profiles.Select(x => x.Name), "specification profile names");
        ValidateProfiles(profiles);
        WriteAtomic(profilePath, profiles, profilesRecoveredFromBackup);
        profilesRecoveredFromBackup = false;
    }

    private void WriteAtomic<T>(string path, T data, bool recoveredFromBackup)
    {
        Directory.CreateDirectory(folder);
        var tempPath = path + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(data, JsonOptions), new UTF8Encoding(false));
        if (File.Exists(path))
        {
            if (!recoveredFromBackup) File.Copy(path, path + ".bak", true);
            File.Move(tempPath, path, true);
        }
        else File.Move(tempPath, path);
    }

    public static string WorkspaceBackupJson(IReadOnlyCollection<SampleRecord> samples, IReadOnlyCollection<SpecificationProfile> profiles)
    {
        var backup = new WorkspaceBackup { Samples = samples.ToList(), SpecificationProfiles = profiles.ToList(), ExportedAt = DateTime.Now };
        backup.ChecksumSha256 = ComputeBackupChecksum(backup);
        return JsonSerializer.Serialize(backup, JsonOptions);
    }

    public static WorkspaceBackup ParseWorkspaceBackup(string json)
    {
        var backup = JsonSerializer.Deserialize<WorkspaceBackup>(json, JsonOptions) ?? throw new InvalidDataException("The workspace backup is empty or invalid.");
        if (backup.SchemaVersion is not (1 or 2)) throw new InvalidDataException($"Unsupported workspace backup schema version: {backup.SchemaVersion}.");
        if (backup.SchemaVersion >= 2 && (string.IsNullOrWhiteSpace(backup.ChecksumSha256) || !CryptographicOperations.FixedTimeEquals(
            Convert.FromHexString(backup.ChecksumSha256), Convert.FromHexString(ComputeBackupChecksum(backup)))))
            throw new InvalidDataException("Workspace backup checksum verification failed. The file may be damaged or modified.");
        backup.Samples ??= [];
        backup.SpecificationProfiles ??= [];
        if (backup.Samples.Any(x => x is null) || backup.SpecificationProfiles.Any(x => x is null)) throw new InvalidDataException("The backup contains an empty record.");
        foreach (var sample in backup.Samples) { sample.Tests ??= []; sample.History ??= []; sample.SpecificationSnapshot ??= []; foreach (var entry in sample.Tests) { if (entry is null) throw new InvalidDataException("The backup contains an empty test record."); entry.Results ??= new(StringComparer.OrdinalIgnoreCase); entry.Specifications ??= new(StringComparer.OrdinalIgnoreCase); } }
        foreach (var profile in backup.SpecificationProfiles) profile.Limits ??= [];
        EnsureUnique(backup.Samples.Select(x => x.SampleId), "sample IDs in backup");
        EnsureUnique(backup.SpecificationProfiles.Select(x => x.Name), "specification profile names in backup");
        ValidateSamples(backup.Samples); ValidateProfiles(backup.SpecificationProfiles);
        return backup;
    }

    private static string ComputeBackupChecksum(WorkspaceBackup backup)
    {
        var unsigned = new WorkspaceBackup
        {
            SchemaVersion = backup.SchemaVersion,
            ExportedAt = backup.ExportedAt,
            Samples = backup.Samples ?? [],
            SpecificationProfiles = backup.SpecificationProfiles ?? [],
            ChecksumSha256 = ""
        };
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(unsigned, JsonOptions))));
    }

    private static void ValidateSamples(IEnumerable<SampleRecord> samples)
    {
        var ids = new HashSet<Guid>();
        foreach (var sample in samples)
        {
            if (sample.Key == Guid.Empty || !ids.Add(sample.Key)) throw new InvalidDataException("Sample record has an empty or duplicate internal ID.");
            if (string.IsNullOrWhiteSpace(sample.SampleId)) throw new InvalidDataException("A sample is missing its ID.");
            if (!SampleTypes.All.Any(x => x.Id == sample.TypeId)) throw new InvalidDataException($"Unknown sample type: {sample.TypeId}.");
            var snapshotFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var limit in sample.SpecificationSnapshot)
            {
                var definition = TestCatalog.All.FirstOrDefault(x => x.Id.Equals(limit.TestId, StringComparison.OrdinalIgnoreCase));
                if (definition is null || !definition.Fields.Any(x => x.Key.Equals(limit.FieldKey, StringComparison.OrdinalIgnoreCase))) throw new InvalidDataException($"Unknown specification snapshot field in sample {sample.SampleId}.");
                if (!snapshotFields.Add($"{limit.TestId}|{limit.FieldKey}")) throw new InvalidDataException($"Duplicate specification snapshot field in sample {sample.SampleId}.");
                if ((limit.Minimum is not null && !double.IsFinite(limit.Minimum.Value)) || (limit.Maximum is not null && !double.IsFinite(limit.Maximum.Value)) || (limit.Minimum is not null && limit.Maximum is not null && limit.Minimum > limit.Maximum)) throw new InvalidDataException($"Invalid limit range in the specification snapshot for sample {sample.SampleId}.");
            }
            var testIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in sample.Tests)
            {
                var definition = TestCatalog.All.FirstOrDefault(x => x.Id.Equals(entry.TestId, StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidDataException($"Unknown test in sample {sample.SampleId}: {entry.TestId}.");
                if (!testIds.Add(entry.TestId)) throw new InvalidDataException($"Duplicate test in sample {sample.SampleId}: {entry.TestId}.");
                var fields = definition.Fields.Select(x => x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var item in entry.Results)
                    if (!fields.Contains(item.Key) || (item.Value is not null && !double.IsFinite(item.Value.Value))) throw new InvalidDataException($"Invalid result in sample {sample.SampleId}.");
                foreach (var item in entry.Specifications)
                {
                    if (!fields.Contains(item.Key)) throw new InvalidDataException($"Unknown specification property in sample {sample.SampleId}.");
                    if (item.Value is null || (item.Value.Minimum is not null && !double.IsFinite(item.Value.Minimum.Value)) || (item.Value.Maximum is not null && !double.IsFinite(item.Value.Maximum.Value))) throw new InvalidDataException($"A sample limit is not a finite value in sample {sample.SampleId}.");
                }
            }
        }
    }

    private static void ValidateProfiles(IEnumerable<SpecificationProfile> profiles)
    {
        var keys = new HashSet<Guid>();
        foreach (var profile in profiles)
        {
            if (profile.Key == Guid.Empty || !keys.Add(profile.Key)) throw new InvalidDataException("Specification profile has an empty or duplicate internal ID.");
            if (string.IsNullOrWhiteSpace(profile.Name) || string.IsNullOrWhiteSpace(profile.Reference) || string.IsNullOrWhiteSpace(profile.Revision)) throw new InvalidDataException("Each specification profile requires a name, reference, and revision.");
            if (!SampleTypes.All.Any(x => x.Id == profile.TypeId)) throw new InvalidDataException($"Unknown product type in specification profile {profile.Name}.");
            var fields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var limit in profile.Limits)
            {
                var definition = TestCatalog.All.FirstOrDefault(x => x.Id.Equals(limit.TestId, StringComparison.OrdinalIgnoreCase));
                if (definition is null || !definition.Fields.Any(x => x.Key.Equals(limit.FieldKey, StringComparison.OrdinalIgnoreCase))) throw new InvalidDataException($"Unknown test property in specification profile {profile.Name}.");
                if (!fields.Add($"{limit.TestId}|{limit.FieldKey}")) throw new InvalidDataException($"Duplicate limit in specification profile {profile.Name}.");
                if ((limit.Minimum is not null && !double.IsFinite(limit.Minimum.Value)) || (limit.Maximum is not null && !double.IsFinite(limit.Maximum.Value))) throw new InvalidDataException($"A limit is not a finite value in specification profile {profile.Name}.");
                if (limit.Minimum is not null && limit.Maximum is not null && limit.Minimum > limit.Maximum) throw new InvalidDataException($"The minimum exceeds the maximum in specification profile {profile.Name}.");
            }
        }
    }

    public static string SampleCsv(SampleRecord sample)
    {
        var rows = new List<string> { "Sample ID,Sample type,Source,Test,Field,Result,Unit,Minimum,Maximum,Status,Method,Performer,Instrument ID,Method revision,Completed at,Peer reviewer,Peer reviewed at,Peer review notes" };
        foreach (var entry in sample.Tests)
        {
            var test = TestCatalog.Get(entry.TestId);
            foreach (var field in test.Fields)
            {
                entry.Results.TryGetValue(field.Key, out var result);
                entry.Specifications.TryGetValue(field.Key, out var spec);
                rows.Add(string.Join(",", new[]
                {
                    CsvText(sample.SampleId), CsvText(SampleTypes.NameOf(sample.TypeId)), CsvText(sample.Source), CsvText(test.Name), CsvText(field.Label),
                    Csv(result?.ToString("G", System.Globalization.CultureInfo.InvariantCulture) ?? ""), Csv(field.Unit),
                    Csv(spec?.Minimum?.ToString("G", System.Globalization.CultureInfo.InvariantCulture) ?? ""),
                    Csv(spec?.Maximum?.ToString("G", System.Globalization.CultureInfo.InvariantCulture) ?? ""),
                    CsvText(DecisionEngine.StateLabel(DecisionEngine.GetTestState(entry))), CsvText(test.Method), CsvText(entry.Performer), CsvText(entry.InstrumentId), CsvText(entry.MethodRevision),
                    Csv(entry.CompletedAt?.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture) ?? ""),
                    CsvText(sample.PeerReviewer), Csv(sample.PeerReviewedAt?.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture) ?? ""), CsvText(sample.PeerReviewNotes)
                }));
            }
        }
        return "\uFEFF" + string.Join(Environment.NewLine, rows);
    }

    public static string SamplesCsv(IReadOnlyCollection<SampleRecord> samples)
    {
        const string header = "Sample ID,Sample type,Source,Test,Field,Result,Unit,Minimum,Maximum,Status,Method,Performer,Instrument ID,Method revision,Completed at,Peer reviewer,Peer reviewed at,Peer review notes";
        var rows = new List<string> { header };
        foreach (var sample in samples.OrderBy(x => x.SampleId, StringComparer.OrdinalIgnoreCase))
        {
            var csv = SampleCsv(sample).TrimStart('\uFEFF');
            rows.AddRange(csv.Split([Environment.NewLine], StringSplitOptions.RemoveEmptyEntries).Skip(1));
        }
        return "\uFEFF" + string.Join(Environment.NewLine, rows);
    }

    private static string Csv(string value) => "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
    private static string CsvText(string value)
    {
        var text = value ?? "";
        var trimmed = text.TrimStart();
        if (trimmed.StartsWith('=') || trimmed.StartsWith('+') || trimmed.StartsWith('@') ||
            (trimmed.StartsWith('-') && trimmed.Length > 1 && !char.IsDigit(trimmed[1]) && trimmed[1] != '.'))
            text = "'" + text;
        return Csv(text);
    }
}
