using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace RefineryLab.Desktop;

public sealed class SampleDetailView : UserControl
{
    private readonly SampleRecord sample;
    private readonly SampleCustodyRecord? custody;
    private readonly LabOperationsData operations;
    private readonly string currentActor;
    private readonly IReadOnlyList<InstrumentRecord> instruments;
    private readonly IReadOnlyList<ControlledMethodRecord> methods;
    private readonly Action<SampleRecord> saveAction;
    private readonly Func<SampleRecord, bool> saveDraftAction;
    private readonly Action<SampleRecord, string, string> peerReviewAction;
    private readonly Action<SampleCustodyRecord, ChainCustodyEvent> saveCustodyAction;
    private readonly Action<SampleRecord> createTaskAction;
    private readonly Action<SampleRecord> exportPdfAction;
    private readonly bool canDelete;
    private readonly HashSet<TextBox> invalidInputs = [];
    private TextBlock? peerReviewStatus;

    public SampleDetailView(SampleRecord sample, SampleCustodyRecord? custody, LabOperationsData operations, string currentActor, IReadOnlyList<InstrumentRecord> instruments, IReadOnlyList<ControlledMethodRecord> methods, Func<SampleRecord, bool> saveDraftAction, Action<SampleRecord> saveAction, Action<SampleRecord, string, string> peerReviewAction, Action<SampleCustodyRecord, ChainCustodyEvent> saveCustodyAction, Action<SampleRecord> createTaskAction, Action back, Action<SampleRecord> exportCsv, Action<SampleRecord> exportJson, Action<SampleRecord> exportPdfAction, Action<SampleRecord> delete, bool canDelete)
    {
        this.sample = sample;
        this.custody = custody;
        this.operations = operations;
        this.currentActor = currentActor;
        this.instruments = instruments;
        this.methods = methods;
        this.saveDraftAction = saveDraftAction;
        this.saveAction = saveAction;
        this.peerReviewAction = peerReviewAction;
        this.saveCustodyAction = saveCustodyAction;
        this.createTaskAction = createTaskAction;
        this.exportPdfAction = exportPdfAction;
        this.canDelete = canDelete;
        var page = Ui.Page("SAMPLE WORKFLOW", "Sample record", "Record measurements and applicable limits, then use the guidance to review next steps.");
        var toolbar = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 13) };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
        var pdf = Ui.Button("Export PDF report"); pdf.Margin = new Thickness(0, 0, 7, 0); pdf.Click += (_, _) => { if (ValidateInputs()) exportPdfAction(sample); }; actions.Children.Add(pdf);
        var csv = Ui.Button("Export CSV"); csv.Margin = new Thickness(0, 0, 7, 0); csv.Click += (_, _) => { if (ValidateInputs()) exportCsv(sample); }; actions.Children.Add(csv);
        var json = Ui.Button("Export JSON"); json.Margin = new Thickness(0, 0, 7, 0); json.Click += (_, _) => { if (ValidateInputs()) exportJson(sample); }; actions.Children.Add(json);
        var taskButton = Ui.Button("Create follow-up task"); taskButton.Margin = new Thickness(0, 0, 7, 0); taskButton.Click += (_, _) => createTaskAction(sample); actions.Children.Add(taskButton);
        var remove = Ui.Button("Delete"); remove.Foreground = Ui.Brush("#B64F49"); remove.IsEnabled = canDelete; remove.Click += (_, _) => delete(sample); actions.Children.Add(remove);
        DockPanel.SetDock(actions, Dock.Left); toolbar.Children.Add(actions);
        var returnButton = Ui.Button("←  Back to samples"); returnButton.Background = Brushes.Transparent; returnButton.Foreground = Ui.Teal; returnButton.Padding = new Thickness(0, 5, 0, 5); returnButton.Click += (_, _) => { if (ValidateInputs()) back(); }; toolbar.Children.Add(returnButton);
        page.Children.Add(toolbar);

        var infoStack = new StackPanel();
        var titleRow = new Grid(); titleRow.ColumnDefinitions.Add(new ColumnDefinition()); titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var id = new TextBlock { Text = sample.SampleId, FontFamily = new FontFamily("Manrope"), FontSize = 21, FontWeight = FontWeights.Bold, Foreground = Ui.Ink, FlowDirection = FlowDirection.LeftToRight, TextAlignment = TextAlignment.Right };
        var badge = Ui.Badge(DecisionEngine.StateLabel(DecisionEngine.GetSampleState(sample)), DecisionEngine.GetSampleState(sample)); badge.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(badge, 1); titleRow.Children.Add(id); titleRow.Children.Add(badge); infoStack.Children.Add(titleRow);
        infoStack.Children.Add(Ui.Text($"{SampleTypes.NameOf(sample.TypeId)}  ·  {PurposeName(sample.Purpose)}", 9, Ui.Muted));
        var metadata = new UniformGrid { Columns = 4, Margin = new Thickness(0, 12, 0, 0) };
        AddMeta(metadata, "Source / stream", string.IsNullOrWhiteSpace(sample.Source) ? "—" : sample.Source);
        AddMeta(metadata, "Collection date", sample.CollectedAt.ToString("yyyy-MM-dd"));
        AddMeta(metadata, "Analyst", string.IsNullOrWhiteSpace(sample.Analyst) ? "—" : sample.Analyst);
        AddMeta(metadata, "Test count", sample.Tests.Count.ToString());
        AddMeta(metadata, "Received", custody?.ReceivedAt.ToString("yyyy-MM-dd HH:mm") ?? "Not recorded");
        AddMeta(metadata, "Received by", string.IsNullOrWhiteSpace(custody?.ReceivedBy) ? "—" : custody.ReceivedBy);
        infoStack.Children.Add(metadata);
        if (sample.SpecificationProfileKey is not null)
            infoStack.Children.Add(Ui.Text($"Intake specification: {sample.SpecificationProfileName}  ·  {sample.SpecificationReference}  ·  Revision {sample.SpecificationRevision}  ·  {sample.SpecificationSnapshot.Count} snapshot limits", 9, Ui.Teal, FontWeights.SemiBold));
        if (!string.IsNullOrWhiteSpace(sample.Notes)) infoStack.Children.Add(Ui.Text("Intake notes: " + sample.Notes, 9, Ui.Muted));
        page.Children.Add(Ui.Card(infoStack, 15));

        var custodyPanel = new StackPanel();
        custodyPanel.Children.Add(Ui.TitleBlock("Chain of custody", "Record receipt condition, storage, and each documented handoff."));
        custodyPanel.Children.Add(Ui.Divider());
        if (custody is null) custodyPanel.Children.Add(Ui.Notice("No custody record", "This older sample has no custody metadata. Add a handoff event to begin recording movements.", "warning"));
        else
        {
            custodyPanel.Children.Add(Ui.Text($"Container: {custody.ContainerCondition}  ·  Seal: {custody.SealCondition}", 9, Ui.Ink, FontWeights.SemiBold));
            custodyPanel.Children.Add(Ui.Text($"Storage: {custody.StorageCondition}  ·  Location: {custody.StorageLocation}", 8, Ui.Muted));
            foreach (var custodyEvent in custody.Events.OrderByDescending(x => x.At).Take(8))
            {
                var eventText = Ui.Text($"{custodyEvent.At:yyyy-MM-dd HH:mm}  ·  {custodyEvent.Actor}  ·  {custodyEvent.Action}  ·  {custodyEvent.FromLocation} to {custodyEvent.ToLocation}  ·  {custodyEvent.Condition}  ·  {custodyEvent.Notes}", 8, Ui.Muted);
                eventText.TextWrapping = TextWrapping.Wrap; custodyPanel.Children.Add(eventText);
            }
        }
        var transfer = Ui.Button("+ Record custody handoff", true); transfer.Margin = new Thickness(0, 8, 0, 0); transfer.HorizontalAlignment = HorizontalAlignment.Left;
        transfer.Click += (_, _) =>
        {
            var current = custody ?? new SampleCustodyRecord { SampleKey = sample.Key, ReceivedBy = currentActor, ReceivedAt = sample.CreatedAt, ContainerCondition = "Not recorded", SealCondition = "Not recorded", StorageCondition = "Not recorded" };
            var dialog = new CustodyEventWindow(current, currentActor) { Owner = Window.GetWindow(this) };
            if (dialog.ShowDialog() == true && dialog.Result is not null) saveCustodyAction(current, dialog.Result);
        };
        custodyPanel.Children.Add(transfer);
        page.Children.Add(Ui.Card(custodyPanel, 14));

        var columns = new Grid(); columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) }); columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(.8, GridUnitType.Star) });
        var left = new StackPanel();
        var testsHead = new Grid { Margin = new Thickness(0, 1, 0, 10) }; testsHead.ColumnDefinitions.Add(new ColumnDefinition()); testsHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        testsHead.Children.Add(Ui.TitleBlock("Tests and results", "Enter the result and specification in the displayed unit."));
        var addTest = Ui.Button("＋ Add test"); addTest.Padding = new Thickness(9, 6, 9, 6); addTest.Click += (_, _) =>
        {
            var picker = new TestPickerWindow(sample.Tests.Select(x => x.TestId).ToHashSet(StringComparer.OrdinalIgnoreCase)) { Owner = Window.GetWindow(this) };
            if (picker.ShowDialog() == true && picker.SelectedTestId is not null)
            {
                var added = new TestEntry { TestId = picker.SelectedTestId };
                SampleIntakeWindow.ApplyProfileLimits(sample, added);
                sample.Tests.Add(added);
                sample.PeerReviewedAt = null;
                this.saveAction(sample);
            }
        };
        Grid.SetColumn(addTest, 1); testsHead.Children.Add(addTest); left.Children.Add(testsHead);
        var cards = new StackPanel();
        if (sample.Tests.Count == 0) cards.Children.Add(Ui.Notice("No tests added", "Add a test from the library before entering sample results.", "warning"));
        foreach (var entry in sample.Tests) cards.Children.Add(CreateTestCard(entry));
        left.Children.Add(cards);
        var saveButton = Ui.Button("Save and review results", true); saveButton.HorizontalAlignment = HorizontalAlignment.Left; saveButton.Margin = new Thickness(0, 4, 0, 12); saveButton.Click += (_, _) =>
        {
            if (!ValidateInputs()) return;
            this.saveAction(sample);
        }; left.Children.Add(saveButton);
        columns.Children.Add(left);

        var guidance = new StackPanel(); guidance.Children.Add(Ui.TitleBlock("Guidance and next step", "Recommendations based on the recorded results and limits.")); guidance.Children.Add(Ui.Divider());
        foreach (var item in DecisionEngine.GetGuidance(sample)) guidance.Children.Add(Ui.Notice(item.Title, item.Body, item.Tone));
        guidance.Children.Add(Ui.Notice("Method review", "Open a test brief for its principle and high-level workflow, then follow the controlled method revision and laboratory instructions.", "info"));
        if (sample.History.Count > 0)
        {
            var history = new StackPanel(); history.Children.Add(Ui.TitleBlock("Audit history", "Recent events recorded for this sample.")); history.Children.Add(Ui.Divider());
            foreach (var ev in sample.History.OrderByDescending(x => x.At).Take(8))
            {
                history.Children.Add(Ui.Text($"{ev.At:yyyy-MM-dd HH:mm}  ·  {ev.Action}", 8, Ui.Ink, FontWeights.SemiBold));
                var details = string.IsNullOrWhiteSpace(ev.Actor) ? ev.Details : $"{ev.Actor}  ·  {ev.Details}";
                history.Children.Add(Ui.Text(details, 8, Ui.Muted));
            }
            guidance.Children.Add(Ui.Card(history, 12));
        }
        var reviewPanel = new StackPanel();
        reviewPanel.Children.Add(Ui.TitleBlock("Peer review", "Record an internal review of the current results and notes."));
        reviewPanel.Children.Add(Ui.Divider());
        peerReviewStatus = Ui.Text(sample.PeerReviewedAt is null ? "Not peer reviewed. Any result edit clears the review timestamp." : $"Reviewed by {sample.PeerReviewer} on {sample.PeerReviewedAt:yyyy-MM-dd HH:mm}.", 9, sample.PeerReviewedAt is null ? Ui.Brush("#9A6B27") : Ui.Brush("#288467"));
        reviewPanel.Children.Add(peerReviewStatus);
        var reviewerBox = Ui.Input(currentActor, "Active Windows account"); reviewerBox.IsReadOnly = true;
        var reviewNotesBox = Ui.Input(sample.PeerReviewNotes); reviewNotesBox.AcceptsReturn = true; reviewNotesBox.Height = 58; reviewNotesBox.TextWrapping = TextWrapping.Wrap; reviewNotesBox.VerticalContentAlignment = VerticalAlignment.Top;
        reviewPanel.Children.Add(Ui.FormField("Reviewer (active Windows account)", reviewerBox));
        reviewPanel.Children.Add(Ui.FormField("Review notes", reviewNotesBox));
        var reviewButton = Ui.Button("Record peer review", true); reviewButton.Margin = new Thickness(0, 8, 0, 0);
        reviewButton.Click += (_, _) =>
        {
            peerReviewAction(sample, reviewerBox.Text.Trim(), reviewNotesBox.Text.Trim());
        };
        reviewPanel.Children.Add(reviewButton);
        reviewPanel.Children.Add(Ui.Text("This record documents a peer review; it is not an authenticated signature or product-release authorization.", 8, Ui.Muted));
        guidance.Children.Add(Ui.Card(reviewPanel, 12));
        var sideCard = Ui.Card(guidance, 15); sideCard.Margin = new Thickness(12, 0, 0, 12); Grid.SetColumn(sideCard, 1); columns.Children.Add(sideCard);
        page.Children.Add(columns);
        Content = page;
    }

    public bool CanLeave()
    {
        if (!ValidateInputs()) return false;
        return saveDraftAction(sample);
    }

    private bool ValidateInputs()
    {
        if (invalidInputs.Count == 0) return true;
        MessageBox.Show(Window.GetWindow(this), "A numeric field is invalid. Correct it or clear it before leaving this sample record or exporting it.", "Check entry", MessageBoxButton.OK, MessageBoxImage.Warning);
        invalidInputs.First().Focus();
        return false;
    }

    private FrameworkElement CreateTestCard(TestEntry entry)
    {
        var definition = TestCatalog.Get(entry.TestId);
        var controlledMethod = methods.FirstOrDefault(x => x.TestId.Equals(entry.TestId, StringComparison.OrdinalIgnoreCase));
        var methodCurrent = controlledMethod?.Status == "Controlled" && controlledMethod.ReviewDueAt.HasValue && controlledMethod.ReviewDueAt.Value.Date >= DateTime.Today;
        if (string.IsNullOrWhiteSpace(entry.MethodRevision) && methodCurrent) entry.MethodRevision = controlledMethod!.Revision;
        if (string.IsNullOrWhiteSpace(entry.Performer)) entry.Performer = sample.Analyst;
        var stack = new StackPanel();
        var header = new Grid(); header.ColumnDefinitions.Add(new ColumnDefinition()); header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var heading = new StackPanel(); heading.Children.Add(Ui.Text(definition.Name, 11, Ui.Ink, FontWeights.SemiBold));
        var method = new TextBlock { Text = definition.Method, FontFamily = new FontFamily("Manrope"), FontSize = 8, Foreground = Ui.Muted, FlowDirection = FlowDirection.LeftToRight, TextAlignment = TextAlignment.Right };
        heading.Children.Add(method); header.Children.Add(heading);
        var statusBorder = Ui.Badge(DecisionEngine.StateLabel(DecisionEngine.GetTestState(entry)), DecisionEngine.GetTestState(entry)); statusBorder.VerticalAlignment = VerticalAlignment.Top; Grid.SetColumn(statusBorder, 1); header.Children.Add(statusBorder);
        stack.Children.Add(header); stack.Children.Add(Ui.Text(definition.Purpose, 8, Ui.Muted));
        if (!methodCurrent) stack.Children.Add(Ui.Notice("Controlled revision needs review", controlledMethod?.Status == "Controlled" ? "The method review due date has passed or is missing. Confirm the current approved SOP and revision before use." : "No currently controlled lab revision is registered for this method. Confirm the approved SOP and revision before performing the test.", "warning"));
        else stack.Children.Add(Ui.Text($"Lab controlled revision: {controlledMethod!.Revision}  ·  SOP {controlledMethod.ControlledSopReference}  ·  Review due {controlledMethod.ReviewDueAt:yyyy-MM-dd}", 8, Ui.Teal));

        var measurementGrid = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        measurementGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
        measurementGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        measurementGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(.85, GridUnitType.Star) });
        measurementGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(.85, GridUnitType.Star) });
        for (var c = 0; c < 4; c++) measurementGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        AddCell(measurementGrid, "Property", 0, 0, true); AddCell(measurementGrid, "Result", 0, 1, true); AddCell(measurementGrid, "Minimum", 0, 2, true); AddCell(measurementGrid, "Maximum", 0, 3, true);
        for (int i = 0; i < definition.Fields.Count; i++)
        {
            var field = definition.Fields[i]; var row = i + 1; measurementGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            AddCell(measurementGrid, $"{field.Label}\n{field.Unit}", row, 0, false);
            entry.Results.TryGetValue(field.Key, out var oldValue); entry.Specifications.TryGetValue(field.Key, out var spec);
            var resultBox = NumericBox(oldValue); var minBox = NumericBox(spec?.Minimum); var maxBox = NumericBox(spec?.Maximum);
            resultBox.ToolTip = $"{field.Label} result ({field.Unit})"; minBox.ToolTip = "Minimum from controlled specification"; maxBox.ToolTip = "Maximum from controlled specification";
            BindNumber(resultBox, value => entry.Results[field.Key] = value, true);
            BindNumber(minBox, value => GetSpec(entry, field.Key).Minimum = value);
            BindNumber(maxBox, value => GetSpec(entry, field.Key).Maximum = value);
            Grid.SetRow(resultBox, row); Grid.SetColumn(resultBox, 1); measurementGrid.Children.Add(resultBox);
            Grid.SetRow(minBox, row); Grid.SetColumn(minBox, 2); measurementGrid.Children.Add(minBox);
            Grid.SetRow(maxBox, row); Grid.SetColumn(maxBox, 3); measurementGrid.Children.Add(maxBox);
        }
        stack.Children.Add(measurementGrid);
        var trace = new UniformGrid { Columns = 3, Margin = new Thickness(0, 8, 0, 0) };
        var performer = Ui.Input(entry.Performer, "Analyst"); var instrument = Ui.Input(entry.InstrumentId, "Instrument ID"); var methodRevision = Ui.Input(entry.MethodRevision, "Method review / SOP");
        trace.Children.Add(Ui.FormField("Performed by", performer)); trace.Children.Add(Ui.FormField("Instrument ID", instrument)); trace.Children.Add(Ui.FormField("Method review", methodRevision));
        BindText(performer, x => entry.Performer = x); BindText(instrument, x => entry.InstrumentId = x); BindText(methodRevision, x => entry.MethodRevision = x);
        stack.Children.Add(trace);
        var instrumentStatus = Ui.Text("", 8, Ui.Muted); instrumentStatus.Margin = new Thickness(2, 0, 0, 0);
        void RefreshInstrumentStatus()
        {
            if (string.IsNullOrWhiteSpace(instrument.Text)) { instrumentStatus.Text = "Record the instrument ID used for traceability."; instrumentStatus.Foreground = Ui.Muted; return; }
            var registered = instruments.FirstOrDefault(x => x.InstrumentId.Equals(instrument.Text.Trim(), StringComparison.OrdinalIgnoreCase));
            if (registered is null) { instrumentStatus.Text = "Instrument ID is not in the local register."; instrumentStatus.Foreground = Ui.Brush("#A56E27"); return; }
            if (registered.Status != "Active") { instrumentStatus.Text = $"Instrument status: {registered.Status}. Review before relying on this result."; instrumentStatus.Foreground = Ui.Brush("#A94D48"); return; }
            if (!registered.LastCalibratedAt.HasValue || !registered.CalibrationDueAt.HasValue) { instrumentStatus.Text = "Calibration record is incomplete. Verify current calibration status before relying on this result."; instrumentStatus.Foreground = Ui.Brush("#A56E27"); return; }
            if (registered.CalibrationDueAt.HasValue && registered.CalibrationDueAt.Value.Date < DateTime.Today) { instrumentStatus.Text = "Calibration is overdue. Review the instrument record and quality procedure."; instrumentStatus.Foreground = Ui.Brush("#A94D48"); return; }
            instrumentStatus.Text = $"Registered instrument · calibration due {registered.CalibrationDueAt?.ToString("yyyy-MM-dd") ?? "date not recorded"}."; instrumentStatus.Foreground = Ui.Teal;
        }
        instrument.TextChanged += (_, _) => RefreshInstrumentStatus(); RefreshInstrumentStatus(); stack.Children.Add(instrumentStatus);
        if (entry.CompletedAt is not null) stack.Children.Add(Ui.Text($"Result entry completed: {entry.CompletedAt:yyyy-MM-dd HH:mm}", 8, Ui.Muted));
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        var methodButton = Ui.Button("Method brief  →"); methodButton.Background = Brushes.Transparent; methodButton.Foreground = Ui.Teal; methodButton.Padding = new Thickness(0, 3, 0, 3); methodButton.Click += (_, _) => new TestMethodWindow(definition) { Owner = Window.GetWindow(this) }.ShowDialog(); actions.Children.Add(methodButton);
        var remove = Ui.Button("Remove"); remove.Background = Brushes.Transparent; remove.Foreground = Ui.Brush("#A66561"); remove.Padding = new Thickness(8, 3, 8, 3); remove.Click += (_, _) =>
        {
            if (MessageBox.Show(Window.GetWindow(this), $"Remove {definition.Name} from this sample?", "Confirm", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            { sample.Tests.Remove(entry); sample.PeerReviewedAt = null; saveAction(sample); }
        }; actions.Children.Add(remove);
        stack.Children.Add(actions);
        var specNote = Ui.Text("Enter limits from the applicable specification using the same units. Conformance cannot be determined when limits are blank.", 8, Ui.Muted); specNote.Margin = new Thickness(0, 2, 0, 0); stack.Children.Add(specNote);
        return Ui.Card(stack, 13);

        void UpdateStatus()
        {
            var fresh = Ui.Badge(DecisionEngine.StateLabel(DecisionEngine.GetTestState(entry)), DecisionEngine.GetTestState(entry));
            header.Children.RemoveAt(1); Grid.SetColumn(fresh, 1); fresh.VerticalAlignment = VerticalAlignment.Top; header.Children.Add(fresh);
        }

        void BindNumber(TextBox box, Action<double?> update, bool isResult = false)
        {
            box.TextChanged += (_, _) =>
            {
                if (TryParseOptional(box.Text, out var parsed))
                {
                    invalidInputs.Remove(box); box.BorderBrush = Ui.Brush("#DDE5E8"); box.ToolTip = null; update(parsed); InvalidatePeerReview();
                }
                else
                {
                    invalidInputs.Add(box); box.BorderBrush = Ui.Brush("#BB554D"); box.ToolTip = "Enter a finite number or leave the field blank.";
                }
                UpdateStatus();
            };
            box.LostFocus += (_, _) =>
            {
                if (TryParseOptional(box.Text, out _))
                {
                    if (isResult)
                    {
                        var definition = TestCatalog.Get(entry.TestId);
                        entry.CompletedAt = definition.Fields.All(field => entry.Results.TryGetValue(field.Key, out var result) && result is not null) ? DateTime.Now : null;
                    }
                    saveDraftAction(sample);
                }
            };
        }

        void BindText(TextBox box, Action<string> update)
        {
            box.TextChanged += (_, _) => { update(box.Text.Trim()); InvalidatePeerReview(); };
            box.LostFocus += (_, _) => saveDraftAction(sample);
        }
    }

    private void InvalidatePeerReview()
    {
        if (sample.PeerReviewedAt is null) return;
        sample.PeerReviewedAt = null;
        if (peerReviewStatus is not null)
        {
            peerReviewStatus.Text = "Not peer reviewed. A result edit cleared the review timestamp.";
            peerReviewStatus.Foreground = Ui.Brush("#9A6B27");
        }
    }

    private static void AddMeta(Panel panel, string label, string value)
    {
        var block = new StackPanel { Margin = new Thickness(0, 0, 9, 7) }; block.Children.Add(Ui.Text(label, 8, Ui.Muted)); block.Children.Add(Ui.Text(value, 9, Ui.Ink, FontWeights.SemiBold)); panel.Children.Add(block);
    }

    private static void AddCell(Grid grid, string value, int row, int col, bool header)
    {
        var text = Ui.Text(value, header ? 8 : 9, header ? Ui.Muted : Ui.Ink, header ? FontWeights.SemiBold : FontWeights.Normal); text.Margin = new Thickness(3, header ? 0 : 5, 4, 4); text.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetRow(text, row); Grid.SetColumn(text, col); grid.Children.Add(text);
    }

    private static TextBox NumericBox(double? value)
    {
        var text = value?.ToString("0.######", CultureInfo.InvariantCulture) ?? "";
        var box = Ui.Input(text); box.FlowDirection = FlowDirection.LeftToRight; box.HorizontalContentAlignment = HorizontalAlignment.Left; box.Margin = new Thickness(3, 3, 3, 3); box.MinWidth = 54; box.MaxWidth = 120; box.FontFamily = new FontFamily("Manrope"); return box;
    }

    private static SpecRange GetSpec(TestEntry entry, string key)
    {
        if (!entry.Specifications.TryGetValue(key, out var range)) entry.Specifications[key] = range = new SpecRange();
        return range;
    }

    private static bool TryParseOptional(string value, out double? result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) && double.IsFinite(parsed)) { result = parsed; return true; }
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out parsed) && double.IsFinite(parsed)) { result = parsed; return true; }
        return false;
    }

    private static string PurposeName(string purpose) => purpose switch { "in-process" => "In-process monitoring", "final" => "Final product review", "investigation" => "Result investigation", _ => "Incoming crude" };
}

public sealed class TestPickerWindow : Window
{
    private readonly ComboBox picker = new();
    public string? SelectedTestId { get; private set; }
    public TestPickerWindow(HashSet<string> existing)
    {
        Title = "Add test"; Width = 500; Height = 280; WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Ui.Canvas; FlowDirection = FlowDirection.LeftToRight; FontFamily = new FontFamily("Segoe UI");
        var root = new StackPanel { Margin = new Thickness(21) };
        root.Children.Add(Ui.Text("Add a test to this record", 18, Ui.Ink, FontWeights.Bold)); root.Children.Add(Ui.Text("Select an additional method appropriate for this sample type.", 9, Ui.Muted));
        picker.Margin = new Thickness(0, 13, 0, 0); picker.MinHeight = 35;
        foreach (var test in TestCatalog.All.Where(x => !existing.Contains(x.Id))) picker.Items.Add(new ComboBoxItem { Content = $"{test.Name}  ·  {test.Method}", Tag = test.Id });
        if (picker.Items.Count > 0) picker.SelectedIndex = 0;
        root.Children.Add(picker);
        root.Children.Add(Ui.Notice("Reminder", "Selecting a test does not define a product specification or acceptance limits.", "warning"));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        var cancel = Ui.Button("Cancel"); cancel.Margin = new Thickness(0, 0, 8, 0); cancel.Click += (_, _) => Close();
        var add = Ui.Button("Add", true); add.Click += (_, _) => { SelectedTestId = (picker.SelectedItem as ComboBoxItem)?.Tag?.ToString(); if (SelectedTestId is not null) DialogResult = true; };
        buttons.Children.Add(add); buttons.Children.Add(cancel); root.Children.Add(buttons); Content = root;
    }
}

public sealed class CalculatorsView : UserControl
{
    public CalculatorsView()
    {
        var page = Ui.Page("ENGINEERING CALCULATORS", "Calculators", "Transparent calculations with visible inputs and reviewable units.");
        page.Children.Add(Ui.Notice("Before use", "Verify units, reference temperature, and test method. These are screening calculations, not process-control data or operating recipes.", "warning"));
        var grid = new UniformGrid { Columns = 2 };
        grid.Children.Add(ApiCard()); grid.Children.Add(TanCard()); grid.Children.Add(ViscosityCard()); grid.Children.Add(MaterialBalanceCard()); grid.Children.Add(BlendCard());
        grid.Children.Add(RepeatabilityCard()); grid.Children.Add(UncertaintyCard());
        page.Children.Add(grid); Content = page;
    }

    private static FrameworkElement RepeatabilityCard()
    {
        var body = CalculatorHeader("06", "Replicate statistics", "Summarize replicate measurements before applying the laboratory QC procedure.");
        var readings = Ui.Input(); readings.AcceptsReturn = true; readings.Height = 88; readings.TextWrapping = TextWrapping.Wrap; readings.VerticalContentAlignment = VerticalAlignment.Top;
        body.Children.Add(Ui.FormField("Replicate results", readings, "Enter at least two values separated by semicolons or new lines. Use a decimal point."));
        var output = Ui.Text("Enter replicate results to calculate mean, sample standard deviation, and relative standard deviation.", 9, Ui.Muted); output.Margin = new Thickness(0, 9, 0, 0); body.Children.Add(output);
        var calculate = Ui.Button("Calculate statistics"); calculate.Margin = new Thickness(0, 8, 0, 0); calculate.Click += (_, _) =>
        {
            var tokens = readings.Text.Split([';', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var values = new List<double>();
            foreach (var token in tokens)
            {
                if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value))
                { output.Text = "One or more entries are not finite numeric values. Use a decimal point and separate readings with semicolons or new lines."; return; }
                values.Add(value);
            }
            if (values.Count < 2) { output.Text = "Enter at least two replicate measurements."; return; }
            var mean = values.Average();
            var sumSquares = values.Sum(value => (value - mean) * (value - mean));
            var standardDeviation = Math.Sqrt(sumSquares / (values.Count - 1));
            if (!double.IsFinite(mean) || !double.IsFinite(standardDeviation)) { output.Text = "Statistics are outside the valid calculation range. Check the entered values."; return; }
            var rsdText = mean == 0 ? "RSD undefined when mean is zero" : $"RSD = {standardDeviation / Math.Abs(mean) * 100:0.####}%";
            output.Text = $"n = {values.Count}   |   Mean = {mean:0.######}   |   Sample SD = {standardDeviation:0.######}   |   {rsdText}";
        };
        body.Children.Add(calculate);
        body.Children.Add(Ui.Notice("QC interpretation", "These descriptive statistics do not define repeatability limits or acceptance criteria. Compare with the method precision statement and your laboratory QC plan.", "warning"));
        return Ui.Card(body, 15);
    }

    private static FrameworkElement UncertaintyCard()
    {
        var body = CalculatorHeader("07", "Measurement uncertainty estimate", "Combine repeatability, calibration, and instrument resolution inputs in a transparent screening estimate.");
        var repeatability = Ui.Input(); var count = Ui.Input("3"); var calibration = Ui.Input("0"); var resolution = Ui.Input("0"); var factor = Ui.Input("2");
        var fields = new UniformGrid { Columns = 2, Margin = new Thickness(0, 10, 0, 0) };
        fields.Children.Add(Ui.FormField("Repeatability SD, same unit", repeatability, "Standard deviation from replicate readings."));
        fields.Children.Add(Ui.FormField("Replicate count n", count));
        fields.Children.Add(Ui.FormField("Calibration standard uncertainty", calibration, "Enter standard uncertainty, not expanded uncertainty."));
        fields.Children.Add(Ui.FormField("Instrument resolution step", resolution, "Uniform resolution uncertainty is estimated as step / sqrt(12)."));
        fields.Children.Add(Ui.FormField("Coverage factor k", factor, "Use the factor defined by the lab uncertainty procedure."));
        body.Children.Add(fields);
        var output = Ui.Text("Enter values in one consistent unit to estimate combined and expanded uncertainty.", 9, Ui.Muted); output.Margin = new Thickness(0, 9, 0, 0); body.Children.Add(output);
        var calculate = Ui.Button("Calculate uncertainty estimate"); calculate.Margin = new Thickness(0, 8, 0, 0); calculate.Click += (_, _) =>
        {
            if (!TryNumber(repeatability.Text, out var s) || s < 0 || !int.TryParse(count.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) || n < 1 || !TryNumber(calibration.Text, out var ucal) || ucal < 0 || !TryNumber(resolution.Text, out var step) || step < 0 || !TryNumber(factor.Text, out var k) || k <= 0)
            { output.Text = "Enter finite, non-negative uncertainty inputs, n ≥ 1, and k > 0."; return; }
            var typeA = s / Math.Sqrt(n); var resolutionUncertainty = step / Math.Sqrt(12);
            var combined = Math.Sqrt(typeA * typeA + ucal * ucal + resolutionUncertainty * resolutionUncertainty);
            var expanded = k * combined;
            if (!double.IsFinite(expanded)) { output.Text = "The result is outside the valid numeric range. Check the inputs."; return; }
            output.Text = $"Type A standard uncertainty = {typeA:0.######}  |  Combined standard uncertainty = {combined:0.######}  |  Expanded uncertainty U = k × uc = {expanded:0.######} (k = {k:G})";
        };
        body.Children.Add(calculate);
        body.Children.Add(Ui.Notice("Interpretation", "This simplified combination assumes independent, correctly characterized inputs in the same unit. It does not select an uncertainty model, distribution, coverage probability, or reporting rule. Follow the validated method and laboratory uncertainty budget.", "warning"));
        return Ui.Card(body, 15);
    }

    private static FrameworkElement ApiCard()
    {
        var body = CalculatorHeader("01", "API Gravity ↔ Specific Gravity", "Mathematical conversion at reference conditions of 60°F/60°F.");
        var sg = Ui.Input(); var api = Ui.Input(); sg.Width = 150; api.Width = 150;
        var fields = new UniformGrid { Columns = 2, Margin = new Thickness(0, 10, 0, 0) };
        fields.Children.Add(Ui.FormField("Specific gravity (SG)", sg, "Reference condition: 60°F / 60°F")); fields.Children.Add(Ui.FormField("API gravity", api)); body.Children.Add(fields);
        var result = Ui.Text("Enter SG or API", 10, Ui.Muted); result.Margin = new Thickness(0, 10, 0, 0); body.Children.Add(result);
        var calc = Ui.Button("Calculate conversion"); calc.Margin = new Thickness(0, 9, 0, 0); calc.Click += (_, _) =>
        {
            var hasSg = TryNumber(sg.Text, out var specific);
            var hasApi = TryNumber(api.Text, out var degrees);
            if ((!string.IsNullOrWhiteSpace(sg.Text) && !hasSg) || (!string.IsNullOrWhiteSpace(api.Text) && !hasApi)) { result.Text = "A value is not numeric. Correct it or clear the unused field."; return; }
            if (hasSg && hasApi)
            {
                if (specific <= 0 || degrees <= -131.5) { result.Text = "Require SG > 0 and API > −131.5."; return; }
                var apiFromSg = 141.5 / specific - 131.5; var sgFromApi = 141.5 / (degrees + 131.5);
                if (!double.IsFinite(apiFromSg) || !double.IsFinite(sgFromApi)) { result.Text = "Values are outside the valid calculation range. Check SG and API."; return; }
                result.Text = Math.Abs(apiFromSg - degrees) > 0.05 ? $"The values are mathematically inconsistent: SG gives API {apiFromSg:0.000}°; API gives SG {sgFromApi:0.00000}. Verify the reference and entries." : $"Values are approximately consistent: API = {apiFromSg:0.000}°   |   SG = {specific:0.00000}";
            }
            else if (hasSg && specific > 0) { var value = 141.5 / specific - 131.5; result.Text = double.IsFinite(value) ? $"API gravity = {value:0.000}°   |   SG = {specific:0.00000}" : "Value is outside the valid calculation range. Check SG."; }
            else if (hasApi && degrees > -131.5) { var value = 141.5 / (degrees + 131.5); result.Text = double.IsFinite(value) ? $"SG = {value:0.00000}   |   API = {degrees:0.000}°" : "Value is outside the valid calculation range. Check API."; }
            else result.Text = "Enter one valid numeric value: positive SG or API greater than −131.5.";
        };
        body.Children.Add(calc); body.Children.Add(Ui.Text("API = 141.5 / SG − 131.5. Do not use uncorrected density; convert to the reference temperature using the approved method.", 8, Ui.Muted));
        return Ui.Card(body, 15);
    }

    private static FrameworkElement TanCard()
    {
        var body = CalculatorHeader("02", "Total acid number (TAN)", "From titration reading, blank, and sample mass.");
        var mass = Ui.Input(); var sampleVol = Ui.Input(); var blank = Ui.Input(); var normality = Ui.Input();
        var fields = new UniformGrid { Columns = 2, Margin = new Thickness(0, 10, 0, 0) };
        fields.Children.Add(Ui.FormField("Sample mass W (g)", mass)); fields.Children.Add(Ui.FormField("Sample titration volume A (mL)", sampleVol)); fields.Children.Add(Ui.FormField("Blank volume B (mL)", blank)); fields.Children.Add(Ui.FormField("KOH normality N (eq/L)", normality)); body.Children.Add(fields);
        var output = Ui.Text("TAN = ((A − B) × N × 56.1) / W", 10, Ui.Muted); output.Margin = new Thickness(0, 10, 0, 0); body.Children.Add(output);
        var calc = Ui.Button("Calculate TAN"); calc.Margin = new Thickness(0, 9, 0, 0); calc.Click += (_, _) =>
        {
            if (TryNumber(mass.Text, out var w) && w > 0 && TryNumber(sampleVol.Text, out var a) && a >= 0 && TryNumber(blank.Text, out var b) && b >= 0 && TryNumber(normality.Text, out var n) && a >= b && n > 0)
            {
                var value = (a - b) * n * 56.1 / w;
                output.Text = double.IsFinite(value) ? $"TAN = {value:0.0000} mg KOH/g" : "Result is outside the valid calculation range. Check units and inputs.";
            }
            else output.Text = "Require W > 0, N > 0, A ≥ B ≥ 0, with volumes in mL and mass in g.";
        };
        body.Children.Add(calc); body.Children.Add(Ui.Text("Use the actual normality and volumes recorded for the same test. Do not enter a concentration in different units.", 8, Ui.Muted));
        return Ui.Card(body, 15);
    }

    private static FrameworkElement ViscosityCard()
    {
        var body = CalculatorHeader("03", "Kinematic and dynamic viscosity", "Calculate ν from the instrument constant and flow time, then μ = ρ × ν.");
        var constant = Ui.Input(); var seconds = Ui.Input(); var density = Ui.Input();
        var fields = new UniformGrid { Columns = 2, Margin = new Thickness(0, 10, 0, 0) };
        fields.Children.Add(Ui.FormField("Instrument constant C (mm²/s²)", constant)); fields.Children.Add(Ui.FormField("Flow time t (s)", seconds)); fields.Children.Add(Ui.FormField("Density ρ (g/mL)", density, "Optional; used to estimate dynamic viscosity.")); body.Children.Add(fields);
        var output = Ui.Text("ν = C × t", 10, Ui.Muted); output.Margin = new Thickness(0, 10, 0, 0); body.Children.Add(output);
        var calc = Ui.Button("Calculate viscosity"); calc.Margin = new Thickness(0, 9, 0, 0); calc.Click += (_, _) =>
        {
            if (TryNumber(constant.Text, out var c) && c > 0 && TryNumber(seconds.Text, out var t) && t > 0)
            {
                if (!string.IsNullOrWhiteSpace(density.Text) && (!TryNumber(density.Text, out var suppliedDensity) || suppliedDensity <= 0)) { output.Text = "Enter a positive density or leave the density field blank."; return; }
                var nu = c * t;
                if (!double.IsFinite(nu)) { output.Text = "Result is outside the valid calculation range. Check the constant and time."; return; }
                if (TryNumber(density.Text, out var rho) && rho > 0)
                {
                    var mu = nu * rho;
                    output.Text = double.IsFinite(mu) ? $"ν = {nu:0.####} mm²/s   |   μ ≈ {mu:0.####} mPa·s" : "Dynamic viscosity is outside the valid calculation range. Check density.";
                }
                else output.Text = $"ν = {nu:0.####} mm²/s";
            }
            else output.Text = "Enter positive instrument-constant and time values. Verify the constant's unit.";
        };
        body.Children.Add(calc); body.Children.Add(Ui.Text("The flow method must suit the sample. Verify instrument-constant calibration and test temperature in the controlled procedure.", 8, Ui.Muted));
        return Ui.Card(body, 15);
    }

    private static FrameworkElement MaterialBalanceCard()
    {
        var body = CalculatorHeader("04", "Material balance and mass recovery", "Compare feed mass with the sum of recorded product streams.");
        var feed = Ui.Input(); var outputs = Enumerable.Range(0, 4).Select(_ => Ui.Input()).ToArray();
        var fields = new UniformGrid { Columns = 2, Margin = new Thickness(0, 10, 0, 0) };
        fields.Children.Add(Ui.FormField("Feed mass (kg)", feed));
        for (int i = 0; i < outputs.Length; i++) fields.Children.Add(Ui.FormField($"Product stream {i + 1} mass (kg)", outputs[i], "Enter 0 for an unmeasured stream only when appropriate for your balance."));
        body.Children.Add(fields);
        var output = Ui.Text("Enter feed and product masses to calculate recovery and the unaccounted balance.", 9, Ui.Muted); output.Margin = new Thickness(0, 10, 0, 0); body.Children.Add(output);
        var calc = Ui.Button("Calculate balance"); calc.Margin = new Thickness(0, 9, 0, 0); calc.Click += (_, _) =>
        {
            if (!TryNumber(feed.Text, out var f) || f <= 0 || outputs.Any(x => !TryNumber(x.Text, out var value) || value < 0)) { output.Text = "Enter a positive feed mass and non-negative product masses in kg."; return; }
            var total = outputs.Sum(x => { TryNumber(x.Text, out var v); return v; });
            if (!double.IsFinite(total)) { output.Text = "Total mass is outside the valid calculation range. Check values and units."; return; }
            var recovery = total / f * 100; var delta = f - total;
            if (!double.IsFinite(recovery) || !double.IsFinite(delta)) { output.Text = "Result is outside the valid calculation range. Check values and units."; return; }
            output.Text = $"Total products = {total:0.###} kg   |   Mass recovery = {recovery:0.###}%   |   Difference (feed − products) = {delta:0.###} kg";
        };
        body.Children.Add(calc); body.Children.Add(Ui.Text("Include gas, water, residues, and inventory changes in a complete balance. The calculated difference alone does not establish a real loss.", 8, Ui.Muted));
        return Ui.Card(body, 15);
    }

    private static FrameworkElement BlendCard()
    {
        var body = CalculatorHeader("05", "Sulfur mass-blend screening estimate", "Estimates the mass of a characterized component needed to reach a target sulfur concentration.");
        var current = Ui.Input(); var component = Ui.Input(); var target = Ui.Input(); var mass = Ui.Input();
        var fields = new UniformGrid { Columns = 2, Margin = new Thickness(0, 10, 0, 0) };
        fields.Children.Add(Ui.FormField("Current sample sulfur A (mass %)", current)); fields.Children.Add(Ui.FormField("Candidate component sulfur B (mass %)", component));
        fields.Children.Add(Ui.FormField("Target sulfur T (mass %)", target)); fields.Children.Add(Ui.FormField("Current sample mass M (kg)", mass)); body.Children.Add(fields);
        var result = Ui.Text("Require B < T < A", 10, Ui.Muted); result.Margin = new Thickness(0, 10, 0, 0); body.Children.Add(result);
        var calc = Ui.Button("Calculate screening estimate"); calc.Margin = new Thickness(0, 9, 0, 0); calc.Click += (_, _) =>
        {
            if (TryNumber(current.Text, out var a) && a >= 0 && a <= 100 && TryNumber(component.Text, out var b) && b >= 0 && b <= 100 && TryNumber(target.Text, out var t) && t >= 0 && t <= 100 && TryNumber(mass.Text, out var m) && m > 0 && b < t && t < a)
            {
                var added = m * (a - t) / (t - b);
                var finalFraction = (a - t) / (a - b);
                result.Text = double.IsFinite(added) ? $"Idealized estimate: add {added:0.###} kg per {m:0.###} kg of sample; candidate fraction in final blend ≈ {finalFraction * 100:0.###} mass %." : "Result is outside the valid calculation range. Check inputs.";
            }
            else result.Text = "This equation applies only when 0 ≤ B < T < A ≤ 100 mass % and M > 0 kg.";
        };
        body.Children.Add(calc);
        body.Children.Add(Ui.Notice("Not an operating recipe", "This is an idealized mass-balance estimate. It does not model volume contraction, blend interactions, or operating constraints. Do not use it for product release or chemical addition; re-test and review with an engineer under an approved blend plan.", "warning"));
        return Ui.Card(body, 15);
    }

    private static StackPanel CalculatorHeader(string number, string title, string description)
    {
        var body = new StackPanel();
        var header = new Grid(); header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); header.ColumnDefinitions.Add(new ColumnDefinition());
        var icon = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(10), Background = Ui.Brush("#EAF5F2"), Child = new TextBlock { Text = number, FontFamily = new FontFamily("Manrope"), FontSize = 9, FontWeight = FontWeights.Bold, Foreground = Ui.Teal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        header.Children.Add(icon); var copy = Ui.TitleBlock(title, description); copy.Margin = new Thickness(10, 0, 0, 0); Grid.SetColumn(copy, 1); header.Children.Add(copy); body.Children.Add(header);
        return body;
    }

    private static bool TryNumber(string value, out double number)
    {
        return (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) || double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out number)) && double.IsFinite(number);
    }
}

