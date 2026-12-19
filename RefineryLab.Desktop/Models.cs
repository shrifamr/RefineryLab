using System.Text.Json.Serialization;

namespace RefineryLab.Desktop;

public sealed class SampleRecord
{
    public Guid Key { get; set; } = Guid.NewGuid();
    public string SampleId { get; set; } = "";
    public string TypeId { get; set; } = "crude";
    public string Source { get; set; } = "";
    public string Purpose { get; set; } = "incoming";
    public DateTime CollectedAt { get; set; } = DateTime.Now;
    public string Analyst { get; set; } = "";
    public string Notes { get; set; } = "";
    public Guid? SpecificationProfileKey { get; set; }
    public string SpecificationProfileName { get; set; } = "";
    public string SpecificationReference { get; set; } = "";
    public string SpecificationRevision { get; set; } = "";
    public List<SpecificationLimit> SpecificationSnapshot { get; set; } = [];
    public List<SampleAuditEvent> History { get; set; } = [];
    public string PeerReviewer { get; set; } = "";
    public string PeerReviewNotes { get; set; } = "";
    public DateTime? PeerReviewedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
    public List<TestEntry> Tests { get; set; } = [];
}

public sealed class TestEntry
{
    public string TestId { get; set; } = "";
    public Dictionary<string, double?> Results { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, SpecRange> Specifications { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string Notes { get; set; } = "";
    public string Performer { get; set; } = "";
    public string InstrumentId { get; set; } = "";
    public string MethodRevision { get; set; } = "";
    public DateTime? CompletedAt { get; set; }
}

public sealed class SpecRange
{
    public double? Minimum { get; set; }
    public double? Maximum { get; set; }
}

public sealed class SpecificationProfile
{
    public Guid Key { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string TypeId { get; set; } = "crude";
    public string Reference { get; set; } = "";
    public string Revision { get; set; } = "";
    public DateTime EffectiveDate { get; set; } = DateTime.Today;
    public string Notes { get; set; } = "";
    public List<SpecificationLimit> Limits { get; set; } = [];
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public sealed class SpecificationLimit
{
    public string TestId { get; set; } = "";
    public string FieldKey { get; set; } = "";
    public double? Minimum { get; set; }
    public double? Maximum { get; set; }
}

public sealed class SampleAuditEvent
{
    public DateTime At { get; set; } = DateTime.Now;
    public string Actor { get; set; } = "";
    public string Action { get; set; } = "";
    public string Details { get; set; } = "";
}

public sealed class WorkspaceBackup
{
    public int SchemaVersion { get; set; } = 2;
    public DateTime ExportedAt { get; set; } = DateTime.Now;
    public List<SampleRecord> Samples { get; set; } = [];
    public List<SpecificationProfile> SpecificationProfiles { get; set; } = [];
    public string ChecksumSha256 { get; set; } = "";
}

public sealed record TestField(string Key, string Label, string Unit);

public sealed record TestDefinition(
    string Id,
    string Name,
    string Method,
    string Group,
    string Purpose,
    string Principle,
    IReadOnlyList<TestField> Fields,
    IReadOnlyList<string> Steps,
    string Caution,
    string? FollowUp = null);

public sealed record SampleType(string Id, string Name, string Description, IReadOnlyList<string> TestIds);

public enum ReviewState
{
    Pending,
    InProgress,
    NeedsSpecification,
    InvalidSpecification,
    Pass,
    Fail
}

public sealed record GuidanceItem(string Title, string Body, string Tone = "info");

public static class SampleTypes
{
    public static readonly IReadOnlyList<SampleType> All =
    [
        new("crude", "Crude oil", "Crude receipt, desalting review, and atmospheric distillation screening.", ["api", "water", "salt", "sulfur", "viscosity", "distillation", "tan"]),
        new("gasoline", "Gasoline", "Volatility, distillation, sulfur, and blend-quality screening.", ["api", "rvp", "distillation", "sulfur"]),
        new("diesel", "Diesel", "Ignition quality, cold-flow properties, viscosity, and contamination screening.", ["api", "cetane", "viscosity", "flash", "cloud", "pour", "sulfur", "water"]),
        new("jet", "Jet fuel / kerosene", "Density, distillation, flash point, freezing point, and contamination screening.", ["api", "distillation", "flash", "freezing", "sulfur", "water"]),
        new("lubricant", "Lubricant", "Viscosity, acidity, water separation, and flash-point screening.", ["viscosity", "flash", "tan", "emulsion", "water"]),
        new("residual", "Heavy / residual fuel", "Heavy-fraction viscosity, water, sulfur, and cold-flow screening.", ["api", "viscosity", "flash", "sulfur", "pour", "water", "tan"]),
        new("other", "Other", "Select the test panel based on the sample purpose and approved product specification.", ["api", "sulfur", "viscosity"])
    ];

    public static string NameOf(string id) => All.FirstOrDefault(x => x.Id == id)?.Name ?? "Other";
    public static SampleType ById(string id) => All.FirstOrDefault(x => x.Id == id) ?? All[^1];
}
