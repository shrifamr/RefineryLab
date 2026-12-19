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
    public int SchemaVersion { get; set; } = 3;
    public DateTime ExportedAt { get; set; } = DateTime.Now;
    public List<SampleRecord> Samples { get; set; } = [];
    public List<SpecificationProfile> SpecificationProfiles { get; set; } = [];
    public LabOperationsData Operations { get; set; } = new();
    public string ChecksumSha256 { get; set; } = "";
}

public sealed class LabOperationsData
{
    public List<SampleCustodyRecord> CustodyRecords { get; set; } = [];
    public List<AuditTrailEntry> AuditTrail { get; set; } = [];
    public List<InstrumentRecord> Instruments { get; set; } = [];
    public List<ControlledMethodRecord> Methods { get; set; } = [];
    public List<QualityControlRecord> QualityControlRecords { get; set; } = [];
    public List<LabTaskRecord> Tasks { get; set; } = [];
    public List<WindowsUserRole> UserRoles { get; set; } = [];
}

public sealed class SampleCustodyRecord
{
    public Guid SampleKey { get; set; }
    public DateTime ReceivedAt { get; set; } = DateTime.Now;
    public string ReceivedBy { get; set; } = "";
    public string ContainerCondition { get; set; } = "Acceptable";
    public string SealCondition { get; set; } = "Intact";
    public string StorageCondition { get; set; } = "";
    public string StorageLocation { get; set; } = "";
    public List<ChainCustodyEvent> Events { get; set; } = [];
}

public sealed class ChainCustodyEvent
{
    public DateTime At { get; set; } = DateTime.Now;
    public string Actor { get; set; } = "";
    public string Action { get; set; } = "";
    public string FromLocation { get; set; } = "";
    public string ToLocation { get; set; } = "";
    public string Condition { get; set; } = "";
    public string Notes { get; set; } = "";
}

public sealed class AuditTrailEntry
{
    public Guid Key { get; set; } = Guid.NewGuid();
    public DateTime AtUtc { get; set; } = DateTime.UtcNow;
    public string Actor { get; set; } = "";
    public Guid? SampleKey { get; set; }
    public string SampleId { get; set; } = "";
    public string Action { get; set; } = "";
    public string Field { get; set; } = "";
    public string PreviousValue { get; set; } = "";
    public string NewValue { get; set; } = "";
    public string PreviousHash { get; set; } = "";
    public string Hash { get; set; } = "";
}

public sealed class InstrumentRecord
{
    public Guid Key { get; set; } = Guid.NewGuid();
    public string InstrumentId { get; set; } = "";
    public string Name { get; set; } = "";
    public string MakeModel { get; set; } = "";
    public string SerialNumber { get; set; } = "";
    public DateTime? LastCalibratedAt { get; set; }
    public DateTime? CalibrationDueAt { get; set; }
    public string CalibrationReference { get; set; } = "";
    public string Status { get; set; } = "Active";
    public string Notes { get; set; } = "";
}

public sealed class ControlledMethodRecord
{
    public Guid Key { get; set; } = Guid.NewGuid();
    public string TestId { get; set; } = "";
    public string Revision { get; set; } = "";
    public string ControlledSopReference { get; set; } = "";
    public DateTime? EffectiveAt { get; set; }
    public DateTime? ReviewDueAt { get; set; }
    public string Status { get; set; } = "Needs review";
    public string ReviewedBy { get; set; } = "";
    public string Notes { get; set; } = "";
}

public sealed class QualityControlRecord
{
    public Guid Key { get; set; } = Guid.NewGuid();
    public DateTime At { get; set; } = DateTime.Now;
    public string TestId { get; set; } = "";
    public string FieldKey { get; set; } = "";
    public double Result { get; set; }
    public double Target { get; set; }
    public double LowerControlLimit { get; set; }
    public double UpperControlLimit { get; set; }
    public string MaterialName { get; set; } = "";
    public string Lot { get; set; } = "";
    public string InstrumentId { get; set; } = "";
    public string Analyst { get; set; } = "";
    public string Notes { get; set; } = "";
}

public sealed class LabTaskRecord
{
    public Guid Key { get; set; } = Guid.NewGuid();
    public Guid? SampleKey { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime? DueAt { get; set; }
    public string AssignedTo { get; set; } = "";
    public string Priority { get; set; } = "Normal";
    public string Status { get; set; } = "Open";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? CompletedAt { get; set; }
}

public sealed class WindowsUserRole
{
    public string WindowsAccount { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Role { get; set; } = "Analyst";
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

