using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace RefineryLab.Desktop;

public sealed class SpecificationProfilesView : UserControl
{
    private readonly IReadOnlyList<SpecificationProfile> profiles;
    private readonly Action<SpecificationProfile> save;
    private readonly Action<SpecificationProfile> delete;

    public SpecificationProfilesView(IReadOnlyList<SpecificationProfile> profiles, Action<SpecificationProfile> save, Action<SpecificationProfile> delete)
    {
        this.profiles = profiles;
        this.save = save;
        this.delete = delete;
        var page = Ui.Page("QUALITY SPECIFICATIONS", "Specification Profiles", "Create reviewable specification profiles. A fixed snapshot of the limits is stored with each sample at intake.");
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
        var add = Ui.Button("＋ New specification profile", true); add.Click += (_, _) => Edit(null); actions.Children.Add(add);
        page.Children.Add(actions);
        page.Children.Add(Ui.Notice("Safe use", "Enter limits and units from the controlled revision applicable to the product and method. No default limits are supplied. Editing a profile does not change snapshots stored with existing samples.", "warning"));
        if (profiles.Count == 0)
            page.Children.Add(Ui.Notice("No specification profiles yet", "Create a documented profile with a reference and revision to apply its limits to new samples.", "info"));
        foreach (var profile in profiles.OrderBy(x => x.TypeId).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var body = new StackPanel();
            var top = new Grid(); top.ColumnDefinitions.Add(new ColumnDefinition()); top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var title = new StackPanel();
            title.Children.Add(Ui.Text(profile.Name, 13, Ui.Ink, FontWeights.SemiBold));
            var refText = new TextBlock { Text = $"{SampleTypes.NameOf(profile.TypeId)}  ·  {profile.Reference}  ·  Revision {profile.Revision}", FontSize = 9, Foreground = Ui.Muted, FlowDirection = FlowDirection.LeftToRight, TextAlignment = TextAlignment.Right, Margin = new Thickness(0, 3, 0, 0) };
            title.Children.Add(refText);
            title.Children.Add(Ui.Text($"Effective: {profile.EffectiveDate:yyyy-MM-dd}   ·   {profile.Limits.Count} entered limits", 8, Ui.Muted));
            top.Children.Add(title);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            var edit = Ui.Button("Edit"); edit.Margin = new Thickness(0, 0, 6, 0); edit.Click += (_, _) => Edit(profile); buttons.Children.Add(edit);
            var remove = Ui.Button("Delete"); remove.Foreground = Ui.Brush("#B64F49"); remove.Click += (_, _) => delete(profile); buttons.Children.Add(remove);
            Grid.SetColumn(buttons, 1); top.Children.Add(buttons); body.Children.Add(top);
            if (!string.IsNullOrWhiteSpace(profile.Notes)) body.Children.Add(Ui.Text(profile.Notes, 9, Ui.Muted));
            var preview = string.Join("   ·   ", profile.Limits.Take(5).Select(x => $"{TestCatalog.Get(x.TestId).Name}: {TestCatalog.Get(x.TestId).Fields.FirstOrDefault(f => f.Key == x.FieldKey)?.Label ?? x.FieldKey} ({x.Minimum?.ToString("G", CultureInfo.InvariantCulture) ?? "—"} to {x.Maximum?.ToString("G", CultureInfo.InvariantCulture) ?? "—"})"));
            if (!string.IsNullOrWhiteSpace(preview)) body.Children.Add(Ui.Text(preview, 8, Ui.Muted));
            page.Children.Add(Ui.Card(body, 14));
        }
        Content = page;
    }

    private void Edit(SpecificationProfile? original)
    {
        var dialog = new SpecificationProfileWindow(original) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true && dialog.Result is not null) save(dialog.Result);
    }
}

public sealed class SpecificationProfileWindow : Window
{
    private readonly TextBox name = Ui.Input();
    private readonly TextBox reference = Ui.Input();
    private readonly TextBox revision = Ui.Input();
    private readonly TextBox notes = Ui.Input();
    private readonly ComboBox type = new();
    private readonly DatePicker effectiveDate = new() { SelectedDate = DateTime.Today, Padding = new Thickness(6), BorderBrush = Ui.Brush("#DDE5E8") };
    private readonly StackPanel limitsPanel = new();
    private readonly Dictionary<(string Test, string Field), (TextBox Min, TextBox Max)> limitBoxes = [];
    private readonly Dictionary<(string Test, string Field), (string Min, string Max)> draftLimits = [];
    private readonly SpecificationProfile? original;
    public SpecificationProfile? Result { get; private set; }

    public SpecificationProfileWindow(SpecificationProfile? profile)
    {
        original = profile;
        if (profile is not null)
            foreach (var limit in profile.Limits) draftLimits[(limit.TestId, limit.FieldKey)] = (Format(limit.Minimum), Format(limit.Maximum));
        Title = profile is null ? "Create specification profile" : "Edit specification profile"; Width = 850; Height = 790; MinWidth = 690; MinHeight = 650;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Ui.Canvas; FlowDirection = FlowDirection.LeftToRight; FontFamily = new FontFamily("Segoe UI");
        foreach (var item in SampleTypes.All) type.Items.Add(new ComboBoxItem { Content = item.Name, Tag = item.Id });
        type.SelectionChanged += (_, _) => BuildLimits();
        notes.AcceptsReturn = true; notes.Height = 58; notes.TextWrapping = TextWrapping.Wrap; notes.VerticalContentAlignment = VerticalAlignment.Top;
        var root = new DockPanel { Margin = new Thickness(22) };
        var header = new StackPanel(); header.Children.Add(Ui.Text("SPECIFICATION PROFILE", 9, Ui.Teal, FontWeights.SemiBold)); header.Children.Add(Ui.Text(Title, 20, Ui.Ink, FontWeights.Bold)); header.Children.Add(Ui.Text("Record the source and revision, then enter limits using the displayed test units.", 9, Ui.Muted)); header.Margin = new Thickness(0, 0, 0, 12); DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);
        var footer = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        var cancel = Ui.Button("Cancel"); cancel.Margin = new Thickness(0, 0, 8, 0); cancel.Click += (_, _) => { DialogResult = false; Close(); };
        var save = Ui.Button("Save profile", true); save.Click += Save_Click; footer.Children.Add(save); footer.Children.Add(cancel); DockPanel.SetDock(footer, Dock.Bottom); root.Children.Add(footer);
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var body = new StackPanel();
        var form = new Grid(); form.ColumnDefinitions.Add(new ColumnDefinition()); form.ColumnDefinitions.Add(new ColumnDefinition());
        for (int i = 0; i < 3; i++) form.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        AddField(form, "Profile name *", name, 0, 0); AddField(form, "Product type *", type, 0, 1);
        AddField(form, "Specification reference *", reference, 1, 0, "For example, a standards body, published specification, or internal SOP."); AddField(form, "Revision *", revision, 1, 1);
        AddField(form, "Effective date", effectiveDate, 2, 0); AddField(form, "Notes", notes, 2, 1);
        body.Children.Add(form);
        body.Children.Add(Ui.Text("Test limits", 12, Ui.Ink, FontWeights.SemiBold));
        body.Children.Add(Ui.Text("Leave unused limits blank. The minimum must be less than or equal to the maximum.", 8, Ui.Muted));
        body.Children.Add(Ui.Divider()); body.Children.Add(limitsPanel);
        body.Children.Add(Ui.Notice("Units reminder", "The unit is shown beside each property in the measurement table. Enter limits on the same basis and verify the controlled revision before use.", "warning"));
        scroll.Content = body; root.Children.Add(scroll); Content = root;
        if (profile is null) type.SelectedIndex = 0;
        else
        {
            name.Text = profile.Name; reference.Text = profile.Reference; revision.Text = profile.Revision; notes.Text = profile.Notes;
            effectiveDate.SelectedDate = profile.EffectiveDate;
            type.SelectedItem = type.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string?)x.Tag == profile.TypeId);
        }
        BuildLimits();
    }

    private static void AddField(Grid grid, string label, Control control, int row, int col, string? hint = null)
    {
        var wrapper = Ui.FormField(label, control, hint); wrapper.Margin = new Thickness(col == 0 ? 0 : 9, 0, col == 0 ? 9 : 0, 8);
        Grid.SetRow(wrapper, row); Grid.SetColumn(wrapper, col); grid.Children.Add(wrapper);
    }

    private void BuildLimits()
    {
        if (limitsPanel is null) return;
        foreach (var pair in limitBoxes) draftLimits[pair.Key] = (pair.Value.Min.Text, pair.Value.Max.Text);
        limitsPanel.Children.Clear(); limitBoxes.Clear();
        var typeId = (type.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        if (string.IsNullOrWhiteSpace(typeId)) return;
        var tests = SampleTypes.ById(typeId).TestIds.Select(TestCatalog.Get).ToList();
        foreach (var test in tests)
        {
            limitsPanel.Children.Add(Ui.Text($"{test.Name}  ·  {test.Method}", 10, Ui.Teal, FontWeights.SemiBold));
            var grid = new Grid { Margin = new Thickness(0, 3, 0, 8) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition());
            AddCell(grid, "Property / unit", 0); AddCell(grid, "Minimum", 1); AddCell(grid, "Maximum", 2);
            for (int i = 0; i < test.Fields.Count; i++)
            {
                var field = test.Fields[i]; grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var label = Ui.Text($"{field.Label}  ({field.Unit})", 8, Ui.Muted); Grid.SetRow(label, i + 1); Grid.SetColumn(label, 0); grid.Children.Add(label);
                var key = (test.Id, field.Key);
                var min = Ui.Input(); var max = Ui.Input(); min.FlowDirection = max.FlowDirection = FlowDirection.LeftToRight; min.Margin = max.Margin = new Thickness(3); min.MinWidth = max.MinWidth = 75;
                if (draftLimits.TryGetValue(key, out var old)) { min.Text = old.Min; max.Text = old.Max; }
                Grid.SetRow(min, i + 1); Grid.SetColumn(min, 1); grid.Children.Add(min);
                Grid.SetRow(max, i + 1); Grid.SetColumn(max, 2); grid.Children.Add(max);
                limitBoxes[key] = (min, max);
            }
            limitsPanel.Children.Add(Ui.Card(grid, 10));
        }
    }

    private static void AddCell(Grid grid, string value, int column)
    {
        var text = Ui.Text(value, 8, Ui.Muted, FontWeights.SemiBold); Grid.SetColumn(text, column); grid.Children.Add(text);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var nameValue = name.Text.Trim(); var refValue = reference.Text.Trim(); var revisionValue = revision.Text.Trim();
        if (nameValue.Length == 0 || refValue.Length == 0 || revisionValue.Length == 0 || type.SelectedItem is not ComboBoxItem selected)
        { MessageBox.Show(this, "Enter the profile name, reference, revision, and product type.", "Missing information", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        var limits = new List<SpecificationLimit>();
        foreach (var pair in limitBoxes)
        {
            var minText = pair.Value.Min.Text.Trim(); var maxText = pair.Value.Max.Text.Trim();
            if (minText.Length == 0 && maxText.Length == 0) continue;
            if ((!TryParse(minText, out var min) && minText.Length > 0) || (!TryParse(maxText, out var max) && maxText.Length > 0))
            { MessageBox.Show(this, "A limit is not a valid finite number. Correct it or leave the field blank.", "Invalid limit", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            double? minValue = minText.Length == 0 ? null : min; double? maxValue = maxText.Length == 0 ? null : max;
            if (minValue is not null && maxValue is not null && minValue > maxValue)
            { MessageBox.Show(this, "The minimum cannot exceed the maximum.", "Invalid range", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            limits.Add(new SpecificationLimit { TestId = pair.Key.Test, FieldKey = pair.Key.Field, Minimum = minValue, Maximum = maxValue });
        }
        if (limits.Count == 0) { MessageBox.Show(this, "Enter at least one limit to make this profile usable.", "No limits entered", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        Result = new SpecificationProfile
        {
            Key = original?.Key ?? Guid.NewGuid(), Name = nameValue, TypeId = selected.Tag?.ToString() ?? "other", Reference = refValue, Revision = revisionValue,
            EffectiveDate = effectiveDate.SelectedDate?.Date ?? DateTime.Today, Notes = notes.Text.Trim(), Limits = limits,
            CreatedAt = original?.CreatedAt ?? DateTime.Now, UpdatedAt = DateTime.Now
        };
        DialogResult = true; Close();
    }

    private static string Format(double? value) => value?.ToString("G", CultureInfo.InvariantCulture) ?? "";
    private static bool TryParse(string value, out double number) => (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) || double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out number)) && double.IsFinite(number);
}
