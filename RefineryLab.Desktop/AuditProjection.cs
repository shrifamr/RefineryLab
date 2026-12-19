using System.Globalization;

namespace RefineryLab.Desktop;

public static class AuditProjection
{
    public static SortedDictionary<string, string> Capture(SampleRecord sample)
    {
        var values = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Sample ID"] = sample.SampleId,
            ["Sample type"] = sample.TypeId,
            ["Source / stream"] = sample.Source,
            ["Purpose"] = sample.Purpose,
            ["Collected at"] = sample.CollectedAt.ToString("O", CultureInfo.InvariantCulture),
            ["Analyst"] = sample.Analyst,
            ["Intake notes"] = sample.Notes,
            ["Specification profile"] = $"{sample.SpecificationProfileName}|{sample.SpecificationReference}|{sample.SpecificationRevision}",
            ["Peer reviewer"] = sample.PeerReviewer,
            ["Peer review notes"] = sample.PeerReviewNotes,
            ["Peer reviewed at"] = sample.PeerReviewedAt?.ToString("O", CultureInfo.InvariantCulture) ?? ""
        };
        foreach (var entry in sample.Tests.OrderBy(x => x.TestId, StringComparer.OrdinalIgnoreCase))
        {
            var test = TestCatalog.Get(entry.TestId);
            var prefix = $"{test.Name} [{entry.TestId}]";
            values[$"{prefix} / Performer"] = entry.Performer;
            values[$"{prefix} / Instrument ID"] = entry.InstrumentId;
            values[$"{prefix} / Method revision"] = entry.MethodRevision;
            values[$"{prefix} / Notes"] = entry.Notes;
            foreach (var field in test.Fields)
            {
                entry.Results.TryGetValue(field.Key, out var result);
                entry.Specifications.TryGetValue(field.Key, out var spec);
                values[$"{prefix} / {field.Label} result"] = Format(result);
                values[$"{prefix} / {field.Label} minimum"] = Format(spec?.Minimum);
                values[$"{prefix} / {field.Label} maximum"] = Format(spec?.Maximum);
            }
        }
        return values;
    }

    private static string Format(double? value) => value?.ToString("G17", CultureInfo.InvariantCulture) ?? "";
}

