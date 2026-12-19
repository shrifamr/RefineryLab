namespace RefineryLab.Desktop;

public static class DecisionEngine
{
    public static ReviewState GetTestState(TestEntry entry)
    {
        var definition = TestCatalog.Get(entry.TestId);
        int entered = 0;
        int withSpec = 0;
        bool failed = false;
        bool invalidSpecification = false;
        foreach (var field in definition.Fields)
        {
            entry.Specifications.TryGetValue(field.Key, out var spec);
            if (spec is not null && spec.Minimum is not null && spec.Maximum is not null && spec.Minimum > spec.Maximum)
                invalidSpecification = true;
            if (!entry.Results.TryGetValue(field.Key, out var result) || result is null || !double.IsFinite(result.Value)) continue;
            entered++;
            if (spec is null || (spec.Minimum is null && spec.Maximum is null)) continue;
            withSpec++;
            if (spec.Minimum is not null && result.Value < spec.Minimum.Value) failed = true;
            if (spec.Maximum is not null && result.Value > spec.Maximum.Value) failed = true;
        }
        if (invalidSpecification) return ReviewState.InvalidSpecification;
        if (failed) return ReviewState.Fail;
        if (entered == 0) return ReviewState.Pending;
        if (entered < definition.Fields.Count) return ReviewState.InProgress;
        if (withSpec < definition.Fields.Count) return ReviewState.NeedsSpecification;
        return ReviewState.Pass;
    }

    public static ReviewState GetSampleState(SampleRecord sample)
    {
        if (sample.Tests.Count == 0) return ReviewState.Pending;
        var states = sample.Tests.Select(GetTestState).ToList();
        if (states.Contains(ReviewState.InvalidSpecification)) return ReviewState.InvalidSpecification;
        if (states.Contains(ReviewState.Fail)) return ReviewState.Fail;
        if (states.All(x => x == ReviewState.Pass)) return ReviewState.Pass;
        if (states.Any(x => x == ReviewState.NeedsSpecification)) return ReviewState.NeedsSpecification;
        if (states.Any(x => x == ReviewState.InProgress) || states.Any(x => x == ReviewState.Pass)) return ReviewState.InProgress;
        return ReviewState.Pending;
    }

    public static IReadOnlyList<GuidanceItem> GetGuidance(SampleRecord sample)
    {
        var state = GetSampleState(sample);
        var items = new List<GuidanceItem>();
        if (sample.Tests.Count == 0)
        {
            items.Add(new("Start with an approved test plan", "Select the sample type and purpose, then choose tests under the laboratory quality plan and applicable stream specification.", "info"));
            items.Add(new("Verify sample traceability", "Check the sample ID, source, container condition, collection time, and receipt condition before analysis.", "info"));
            return items;
        }

        var failed = sample.Tests.Where(x => GetTestState(x) == ReviewState.Fail).ToList();
        foreach (var entry in failed)
        {
            var test = TestCatalog.Get(entry.TestId);
            var methodFollowUp = test.FollowUp ?? "Review the result with the quality lead and process engineer before making a disposition.";
            var actionPlan = string.Join(Environment.NewLine, new[]
            {
                "1. Verify the sample identity, representativeness, units, controlled method revision, instrument status, and quality-control checks.",
                "2. Repeat or confirm the measurement when the method and quality system require it. Preserve the original result and record the confirmation.",
                $"3. Investigate test-specific contributors: {methodFollowUp}",
                "4. Discuss improvement options with authorized quality and process personnel. Evaluate only approved process changes or blend trials; this assistant does not issue setpoints or additive doses.",
                "5. Retest the affected properties against the same approved specification and route the result for peer review before product disposition."
            });
            items.Add(new($"Nonconformance response — {test.Name}", actionPlan, "danger"));
        }

        if (sample.Tests.Any(x => GetTestState(x) == ReviewState.InvalidSpecification))
            items.Add(new("Invalid specification range", "One or more entered minimum limits exceed the maximum. Correct the approved limits and units before reassessing the sample.", "danger"));

        var noSpec = sample.Tests.Where(x => GetTestState(x) == ReviewState.NeedsSpecification).ToList();
        if (noSpec.Count > 0)
        {
            items.Add(new("Conformance cannot be determined yet", $"Enter approved specification limits and units for: {string.Join(", ", noSpec.Select(x => TestCatalog.Get(x.TestId).Name))}.", "warning"));
        }

        var pending = sample.Tests.Where(x => GetTestState(x) is ReviewState.Pending or ReviewState.InProgress).ToList();
        if (pending.Count > 0)
        {
            items.Add(new("Next laboratory step", $"Complete and record the approved measurements for: {string.Join(", ", pending.Select(x => TestCatalog.Get(x.TestId).Name))}.", "info"));
        }

        if (state == ReviewState.Pass)
        {
            items.Add(new("Within the entered limits only", "All completed results fall within the limits recorded here. Verify the specification revision, units, and QC checks, then complete peer review under the laboratory quality system. This status is not product release approval.", "success"));
        }
        items.Add(new("Decision-support boundary", "Guidance is advisory. Confirmatory testing, process changes, blend recipes, and chemical treatment require controlled site procedures and authorized review.", "info"));
        return items;
    }

    public static string StateLabel(ReviewState state) => state switch
    {
        ReviewState.Pass => "Within recorded limits",
        ReviewState.Fail => "Outside recorded limit",
        ReviewState.InvalidSpecification => "Invalid specification range",
        ReviewState.NeedsSpecification => "Specification required",
        ReviewState.InProgress => "In progress",
        _ => "Not started"
    };

    public static string StateColor(ReviewState state) => state switch
    {
        ReviewState.Pass => "#288467",
        ReviewState.Fail => "#BB554D",
        ReviewState.InvalidSpecification => "#BB554D",
        ReviewState.NeedsSpecification => "#B27820",
        ReviewState.InProgress => "#4D82B7",
        _ => "#778892"
    };
}
