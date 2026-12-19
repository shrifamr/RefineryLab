using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace RefineryLab.Desktop;

public sealed class SampleIntakeWindow : Window
{
    private readonly TextBox idBox = Ui.Input();
    private readonly TextBox sourceBox = Ui.Input();
    private readonly TextBox analystBox = Ui.Input();
    private readonly TextBox notesBox = Ui.Input();
    private readonly TextBox receivedByBox = Ui.Input();
    private readonly TextBox storageLocationBox = Ui.Input();
    private readonly ComboBox containerConditionBox = new();
    private readonly ComboBox sealConditionBox = new();
    private readonly ComboBox storageConditionBox = new();
    private readonly ComboBox typeBox = new();
    private readonly ComboBox purposeBox = new();
    private readonly ComboBox profileBox = new();
    private readonly DatePicker datePicker = new() { SelectedDate = DateTime.Today, Padding = new Thickness(6), BorderBrush = Ui.Brush("#DDE5E8") };
    private readonly DatePicker receivedDatePicker = new() { SelectedDate = DateTime.Today, Padding = new Thickness(6), BorderBrush = Ui.Brush("#DDE5E8") };
    private readonly StackPanel checkList = new();
    private readonly Dictionary<string, CheckBox> checkboxes = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<SpecificationProfile> profiles;
    private readonly HashSet<string> existingIds;
    private readonly TextBlock profileHint = Ui.Text("No specification profile", 8, Ui.Muted);
    private string previousType = "";
    public SampleRecord? Result { get; private set; }
    public SampleCustodyRecord? CustodyRecord { get; private set; }

    public SampleIntakeWindow(IEnumerable<SpecificationProfile> profiles, IEnumerable<string> existingIds, string? currentWindowsAccount = null)
    {
        this.profiles = profiles.ToList();
        this.existingIds = existingIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        analystBox.Text = Environment.UserName;
        receivedByBox.Text = currentWindowsAccount ?? Environment.UserName;
        Title = "Sample Intake | RefineryLab"; Width = 720; Height = 790; MinHeight = 680; MinWidth = 640;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Ui.Canvas; FlowDirection = FlowDirection.LeftToRight;
        FontFamily = new FontFamily("Segoe UI");
        foreach (var type in SampleTypes.All) typeBox.Items.Add(new ComboBoxItem { Content = type.Name, Tag = type.Id });
        typeBox.SelectedIndex = 0; typeBox.SelectionChanged += TypeBox_SelectionChanged;
        purposeBox.Items.Add(new ComboBoxItem { Content = "Incoming crude", Tag = "incoming" });
        purposeBox.Items.Add(new ComboBoxItem { Content = "In-process monitoring", Tag = "in-process" });
        purposeBox.Items.Add(new ComboBoxItem { Content = "Final product review", Tag = "final" });
        purposeBox.Items.Add(new ComboBoxItem { Content = "Result investigation", Tag = "investigation" });
        purposeBox.SelectedIndex = 0;
        AddOptions(containerConditionBox, "Acceptable", "Damaged", "Leaking", "Contaminated", "Other", "Unknown");
        AddOptions(sealConditionBox, "Intact", "Broken", "Not applicable", "Unknown");
        AddOptions(storageConditionBox, "Ambient", "Refrigerated", "Frozen", "Protected from light", "Per method", "Other / specify", "Unknown");
        profileBox.SelectionChanged += (_, _) => UpdateProfileHint();
        notesBox.AcceptsReturn = true; notesBox.Height = 52; notesBox.TextWrapping = TextWrapping.Wrap; notesBox.VerticalContentAlignment = VerticalAlignment.Top;

        var root = new DockPanel { Margin = new Thickness(24) };
        var heading = new StackPanel();
        heading.Children.Add(Ui.Text("SAMPLE INTAKE", 9, Ui.Teal, FontWeights.SemiBold));
        heading.Children.Add(Ui.Text("Receive a new sample", 21, Ui.Ink, FontWeights.Bold));
        heading.Children.Add(Ui.Text("Create a traceable record before performing or entering tests.", 10, Ui.Muted));
        heading.Margin = new Thickness(0, 0, 0, 14); DockPanel.SetDock(heading, Dock.Top); root.Children.Add(heading);

        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 14, 0, 0) };
        var cancel = Ui.Button("Cancel"); cancel.Margin = new Thickness(0, 0, 8, 0); cancel.Click += (_, _) => { DialogResult = false; Close(); };
        var create = Ui.Button("Create sample record", true); create.Click += Create_Click;
        footer.Children.Add(create); footer.Children.Add(cancel); DockPanel.SetDock(footer, Dock.Bottom); root.Children.Add(footer);

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var body = new StackPanel();
        var form = new Grid();
        form.ColumnDefinitions.Add(new ColumnDefinition()); form.ColumnDefinitions.Add(new ColumnDefinition());
        for (int i = 0; i < 7; i++) form.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        AddField(form, "Sample ID *", idBox, 0, 0, "Unique ID, for example RL-26-001");
        AddField(form, "Sample type *", typeBox, 0, 1);
        AddField(form, "Source / stream", sourceBox, 1, 0, "For example, Crude Tank T-101");
        AddField(form, "Purpose", purposeBox, 1, 1);
        AddField(form, "Collection date", datePicker, 2, 0);
        AddField(form, "Analyst / receiver", analystBox, 2, 1);
        AddField(form, "Specification profile (optional)", profileBox, 3, 0, "Limits are copied into the sample record as a fixed snapshot.");
        Grid.SetColumnSpan(form.Children[^1], 2);
        AddField(form, "Received date", receivedDatePicker, 4, 0);
        AddField(form, "Received by (Windows user)", receivedByBox, 4, 1);
        AddField(form, "Container condition", containerConditionBox, 5, 0);
        AddField(form, "Seal condition", sealConditionBox, 5, 1);
        AddField(form, "Storage condition", storageConditionBox, 6, 0);
        AddField(form, "Storage location", storageLocationBox, 6, 1);
        body.Children.Add(form);
        body.Children.Add(profileHint);
        var notesField = Ui.FormField("Intake notes", notesBox, "Container condition, temperature, or other sample observations."); notesField.Margin = new Thickness(0, 10, 0, 8); body.Children.Add(notesField);

        var testsCard = new StackPanel();
        testsCard.Children.Add(Ui.Text("Suggested tests", 12, Ui.Ink, FontWeights.SemiBold));
        testsCard.Children.Add(Ui.Text("This list is a starting point; adjust it to the quality plan and stream specification.", 9, Ui.Muted));
        var restore = Ui.Button("Restore suggestions"); restore.Padding = new Thickness(7, 4, 7, 4); restore.HorizontalAlignment = HorizontalAlignment.Left;
        restore.Click += (_, _) => SetTestSuggestions(SampleTypes.ById(SelectedId(typeBox)).TestIds, false); testsCard.Children.Add(restore);
        testsCard.Children.Add(Ui.Divider());
        testsCard.Children.Add(checkList);
        var testsBorder = Ui.Card(testsCard, 14); testsBorder.Margin = new Thickness(0, 6, 0, 0); body.Children.Add(testsBorder);
        body.Children.Add(Ui.Notice("Important", "Creating a record does not approve a sample or validate any limit. Enter limits only from a current, applicable specification.", "warning"));
        scroll.Content = body; root.Children.Add(scroll);
        Content = root;
        SetTestSuggestions(SampleTypes.ById("crude").TestIds, false);
        RefreshProfiles("crude");
    }

    private static void AddField(Grid grid, string label, Control control, int row, int col, string? hint = null)
    {
        var wrapper = Ui.FormField(label, control, hint); wrapper.Margin = new Thickness(col == 0 ? 0 : 10, 0, col == 0 ? 10 : 0, 9);
        Grid.SetRow(wrapper, row); Grid.SetColumn(wrapper, col); grid.Children.Add(wrapper);
    }

    private string SelectedId(ComboBox combo) => (combo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";

    private void TypeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var id = SelectedId(typeBox);
        if (string.IsNullOrEmpty(id) || id == previousType) return;
        previousType = id;
        SetTestSuggestions(SampleTypes.ById(id).TestIds, false);
        RefreshProfiles(id);
    }

    private void SetTestSuggestions(IEnumerable<string> suggested, bool preserveSelection)
    {
        var previous = checkboxes.Where(x => x.Value.IsChecked == true).Select(x => x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var suggestions = suggested.ToHashSet(StringComparer.OrdinalIgnoreCase);
        checkList.Children.Clear(); checkboxes.Clear();
        foreach (var test in TestCatalog.All)
        {
            var check = new CheckBox
            {
                Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { Ui.Text(test.Name, 10), Ui.Text("  " + test.Method, 8, Ui.Muted) } },
                IsChecked = preserveSelection ? previous.Contains(test.Id) : suggestions.Contains(test.Id),
                Margin = new Thickness(0, 0, 0, 7), FontSize = 10, Foreground = Ui.Ink
            };
            checkboxes[test.Id] = check; checkList.Children.Add(check);
        }
    }

    private void RefreshProfiles(string typeId)
    {
        var selected = (profileBox.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        profileBox.Items.Clear();
        profileBox.Items.Add(new ComboBoxItem { Content = "No specification profile", Tag = "" });
        foreach (var profile in profiles.Where(x => x.TypeId == typeId).OrderBy(x => x.Name))
            profileBox.Items.Add(new ComboBoxItem { Content = $"{profile.Name} · {profile.Reference} {profile.Revision}".Trim(), Tag = profile.Key.ToString() });
        var restored = profileBox.Items.Cast<ComboBoxItem>().FirstOrDefault(x => x.Tag?.ToString() == selected);
        profileBox.SelectedItem = restored ?? profileBox.Items[0];
        UpdateProfileHint();
    }

    private void UpdateProfileHint()
    {
        var keyText = (profileBox.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        var profile = profiles.FirstOrDefault(x => x.Key.ToString() == keyText);
        profileHint.Text = profile is null ? "No default specification limits will be applied to this sample." : $"A snapshot of {profile.Name} — {profile.Reference}, revision {profile.Revision}, effective {profile.EffectiveDate:yyyy-MM-dd}, will be applied.";
    }

    private void Create_Click(object sender, RoutedEventArgs e)
    {
        var id = idBox.Text.Trim();
        if (id.Length == 0) { MessageBox.Show(this, "Enter a sample ID.", "Missing information", MessageBoxButton.OK, MessageBoxImage.Information); idBox.Focus(); return; }
        if (existingIds.Contains(id)) { MessageBox.Show(this, "This sample ID is already in use. Enter a unique ID.", "Duplicate ID", MessageBoxButton.OK, MessageBoxImage.Warning); idBox.Focus(); return; }
        var picked = checkboxes.Where(x => x.Value.IsChecked == true).Select(x => x.Key).ToList();
        if (picked.Count == 0) { MessageBox.Show(this, "Select at least one test or revise the sample plan.", "Test plan", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        var typeId = SelectedId(typeBox);
        var profileKey = (profileBox.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        var profile = profiles.FirstOrDefault(x => x.Key.ToString() == profileKey);
        var sample = new SampleRecord
        {
            SampleId = id,
            TypeId = string.IsNullOrWhiteSpace(typeId) ? "other" : typeId,
            Source = sourceBox.Text.Trim(),
            Purpose = SelectedId(purposeBox),
            CollectedAt = (datePicker.SelectedDate ?? DateTime.Today).Date,
            Analyst = analystBox.Text.Trim(),
            Notes = notesBox.Text.Trim(),
            Tests = picked.Select(x => new TestEntry { TestId = x }).ToList(),
            SpecificationProfileKey = profile?.Key,
            SpecificationProfileName = profile?.Name ?? "",
            SpecificationReference = profile?.Reference ?? "",
            SpecificationRevision = profile?.Revision ?? "",
            SpecificationSnapshot = profile?.Limits.Select(CopyLimit).ToList() ?? []
        };
        foreach (var entry in sample.Tests) ApplyProfileLimits(sample, entry);
        var receivedAt = (receivedDatePicker.SelectedDate ?? DateTime.Today).Date.Add(DateTime.Now.TimeOfDay);
        CustodyRecord = new SampleCustodyRecord
        {
            SampleKey = sample.Key,
            ReceivedAt = receivedAt,
            ReceivedBy = receivedByBox.Text.Trim(),
            ContainerCondition = SelectedValue(containerConditionBox),
            SealCondition = SelectedValue(sealConditionBox),
            StorageCondition = SelectedValue(storageConditionBox),
            StorageLocation = storageLocationBox.Text.Trim(),
            Events = [new ChainCustodyEvent
            {
                At = receivedAt,
                Actor = receivedByBox.Text.Trim(),
                Action = "Sample received",
                ToLocation = storageLocationBox.Text.Trim(),
                Condition = $"Container: {SelectedValue(containerConditionBox)}; seal: {SelectedValue(sealConditionBox)}; storage: {SelectedValue(storageConditionBox)}",
                Notes = notesBox.Text.Trim()
            }]
        };
        sample.History.Add(new SampleAuditEvent { Actor = analystBox.Text.Trim(), Action = "Sample received", Details = $"Created sample record {sample.SampleId} with {sample.Tests.Count} planned tests." });
        Result = sample;
        DialogResult = true;
        Close();
    }

    public static void ApplyProfileLimits(SampleRecord sample, TestEntry entry)
    {
        foreach (var limit in sample.SpecificationSnapshot.Where(x => x.TestId.Equals(entry.TestId, StringComparison.OrdinalIgnoreCase)))
            entry.Specifications[limit.FieldKey] = new SpecRange { Minimum = limit.Minimum, Maximum = limit.Maximum };
    }

    public static SpecificationLimit CopyLimit(SpecificationLimit limit) => new() { TestId = limit.TestId, FieldKey = limit.FieldKey, Minimum = limit.Minimum, Maximum = limit.Maximum };

    private static void AddOptions(ComboBox combo, params string[] options)
    {
        foreach (var option in options) combo.Items.Add(option);
        combo.SelectedIndex = 0;
    }

    private static string SelectedValue(ComboBox combo) => combo.SelectedItem?.ToString() ?? "Unknown";
}

