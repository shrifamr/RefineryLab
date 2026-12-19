using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace RefineryLab.Desktop;

public sealed class DashboardView : UserControl
{
    public DashboardView(IReadOnlyList<SampleRecord> samples, Action createSample, Action seeAll, Action<SampleRecord> openSample)
    {
        var page = Ui.Page("LAB & PROCESS COMPANION", "Workspace", "A clear workflow from sample receipt through result review and documented follow-up.");

        var heroGrid = new Grid { MinHeight = 188 };
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition()); heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) });
        var heroText = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(24, 22, 20, 22) };
        heroText.Children.Add(new Border { Background = Ui.Brush("#254956"), CornerRadius = new CornerRadius(12), Padding = new Thickness(9, 4, 9, 4), HorizontalAlignment = HorizontalAlignment.Right, Child = new TextBlock { Text = "●  Offline laboratory workspace", FontSize = 9, Foreground = Ui.Brush("#A4E7D2") } });
        heroText.Children.Add(Ui.Text("Start with reliable sample data", 22, Brushes.White, FontWeights.Bold));
        heroText.Children.Add(Ui.Text("Record the source and purpose, choose relevant tests, then enter results and specification limits for explainable follow-up.", 10, Ui.Brush("#BED0D7")));
        var add = Ui.Button("＋  Receive a sample", true, (_, _) => createSample()); add.Background = Ui.Brush("#84DFC0"); add.Foreground = Ui.Brush("#103748"); add.HorizontalAlignment = HorizontalAlignment.Right; add.Margin = new Thickness(0, 11, 0, 0); heroText.Children.Add(add);
        heroGrid.Children.Add(heroText);

        var process = new Grid { Width = 180, Height = 130, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var rings = new Border { Width = 112, Height = 112, CornerRadius = new CornerRadius(56), BorderBrush = Ui.Brush("#365B67"), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var inner = new Border { Width = 76, Height = 76, CornerRadius = new CornerRadius(38), BorderBrush = Ui.Brush("#416E75"), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var tower = new Grid { Width = 44, Height = 96, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        tower.Children.Add(new Border { BorderBrush = Ui.Brush("#80D9BC"), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(11), Background = Ui.Brush("#1D4656"), Margin = new Thickness(6, 14, 6, 4) });
        tower.Children.Add(new Border { Height = 6, BorderBrush = Ui.Brush("#80D9BC"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Margin = new Thickness(1, 36, 1, 0), VerticalAlignment = VerticalAlignment.Top });
        tower.Children.Add(new Border { Height = 6, BorderBrush = Ui.Brush("#80D9BC"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Margin = new Thickness(1, 62, 1, 0), VerticalAlignment = VerticalAlignment.Top });
        process.Children.Add(rings); process.Children.Add(inner); process.Children.Add(tower);
        var labelTop = new TextBlock { Text = "FRACTIONATION", FontFamily = new FontFamily("Manrope"), FontSize = 7, Foreground = Ui.Brush("#9CB7BE"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 0, 0) };
        process.Children.Add(labelTop);
        Grid.SetColumn(process, 1); heroGrid.Children.Add(process);
        var hero = new Border { Background = new LinearGradientBrush(Ui.Brush("#10283B").Color, Ui.Brush("#1C5A54").Color, 0), CornerRadius = new CornerRadius(15), Child = heroGrid, Margin = new Thickness(0, 0, 0, 15) };
        page.Children.Add(hero);

        var states = samples.Select(DecisionEngine.GetSampleState).ToList();
        var statGrid = new UniformGrid { Columns = 5, Margin = new Thickness(0, 0, 0, 3) };
        AddStat(statGrid, "Total samples", samples.Count.ToString(), "Records stored locally", "▤", "#E9F5F1");
        AddStat(statGrid, "Needs follow-up", states.Count(x => x is ReviewState.Pending or ReviewState.InProgress).ToString(), "Tests not completed", "◷", "#EEF4FB");
        AddStat(statGrid, "Specification required", states.Count(x => x == ReviewState.NeedsSpecification).ToString(), "Limits not entered", "≋", "#FFF4E6");
        AddStat(statGrid, "Out-of-limit results", states.Count(x => x == ReviewState.Fail).ToString(), "Require confirmation and review", "!", "#FCECEA");
        AddStat(statGrid, "Invalid limits", states.Count(x => x == ReviewState.InvalidSpecification).ToString(), "Require correction", "×", "#FCECEA");
        page.Children.Add(statGrid);

        var duo = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        duo.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) }); duo.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.85, GridUnitType.Star) });
        var recentPanel = new StackPanel();
        var recentHead = new Grid(); recentHead.ColumnDefinitions.Add(new ColumnDefinition()); recentHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        recentHead.Children.Add(Ui.TitleBlock("Recent samples", "Open a record to complete results or review guidance."));
        var allButton = Ui.Button("All samples  →"); allButton.Background = Brushes.Transparent; allButton.Foreground = Ui.Teal; allButton.Padding = new Thickness(4); allButton.Click += (_, _) => seeAll(); Grid.SetColumn(allButton, 1); recentHead.Children.Add(allButton);
        recentPanel.Children.Add(recentHead); recentPanel.Children.Add(Ui.Divider());
        if (samples.Count == 0)
        {
            recentPanel.Children.Add(new Border { BorderBrush = Ui.Brush("#DCE6E8"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Padding = new Thickness(15), Child = new StackPanel { Children = { Ui.Text("No samples recorded yet", 10, Ui.Ink, FontWeights.SemiBold), Ui.Text("Create the first intake record to start a traceable workflow.", 9, Ui.Muted) } } });
        }
        else
        {
            foreach (var sample in samples.OrderByDescending(x => x.UpdatedAt).Take(5))
            {
                var row = MakeSampleRow(sample, () => openSample(sample));
                recentPanel.Children.Add(row);
            }
        }
        var recentCard = Ui.Card(recentPanel, 16); recentCard.Margin = new Thickness(0, 0, 12, 0); Grid.SetColumn(recentCard, 0); duo.Children.Add(recentCard);

        var guidePanel = new StackPanel();
        guidePanel.Children.Add(Ui.TitleBlock("Workflow", "From sample receipt through review.")); guidePanel.Children.Add(Ui.Divider());
        string[,] steps = { { "01", "Intake", "Identity and source" }, { "02", "Test", "Method and result" }, { "03", "Compare", "Stream specification" }, { "04", "Review", "Next step" } };
        for (var i = 0; i < 4; i++)
        {
            var row = new Grid { Margin = new Thickness(0, 3, 0, 7) }; row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); row.ColumnDefinitions.Add(new ColumnDefinition());
            var num = new Border { Width = 27, Height = 27, CornerRadius = new CornerRadius(8), Background = Ui.Brush("#E8F5F0"), Child = new TextBlock { Text = steps[i, 0], Foreground = Ui.Teal, FontFamily = new FontFamily("Manrope"), FontSize = 9, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            var copy = new StackPanel { Margin = new Thickness(9, 0, 0, 0) }; copy.Children.Add(Ui.Text(steps[i, 1], 9, Ui.Ink, FontWeights.SemiBold)); copy.Children.Add(Ui.Text(steps[i, 2], 8, Ui.Muted));
            row.Children.Add(num); Grid.SetColumn(copy, 1); row.Children.Add(copy); guidePanel.Children.Add(row);
        }
        guidePanel.Children.Add(Ui.Notice("No default limits", "Enter the current product specification before evaluating conformance.", "warning"));
        var guideCard = Ui.Card(guidePanel, 16); Grid.SetColumn(guideCard, 1); duo.Children.Add(guideCard); page.Children.Add(duo);

        var workflow = new StackPanel(); workflow.Children.Add(Ui.TitleBlock("Refinery process at a glance", "Separation, conversion, treating, and blending are connected stages; refining is more than distillation."));
        var flow = new UniformGrid { Columns = 5, Margin = new Thickness(0, 12, 0, 2) };
        string[] flowLabels = ["Crude preparation", "Distillation", "Conversion", "Treating", "Blending and release"];
        string[] flowNotes = ["Characterization and desalting", "Atmospheric and vacuum", "Upgrade streams", "Contaminants and sulfur", "Test and review"];
        for (int i = 0; i < flowLabels.Length; i++)
        {
            var box = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(2) };
            box.Children.Add(new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(10), Background = Ui.Brush("#EAF5F2"), Child = new TextBlock { Text = (i + 1).ToString("00"), FontFamily = new FontFamily("Manrope"), FontSize = 9, Foreground = Ui.Teal, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
            box.Children.Add(Ui.Text(flowLabels[i], 9, Ui.Ink, FontWeights.SemiBold)); box.Children.Add(Ui.Text(flowNotes[i], 8, Ui.Muted)); flow.Children.Add(box);
        }
        page.Children.Add(Ui.Card(workflow));
        Content = page;
    }

    private static void AddStat(Panel panel, string label, string value, string note, string icon, string tone)
    {
        var stat = Ui.StatCard(label, value, note, icon, tone); stat.Margin = new Thickness(0, 0, 10, 11); panel.Children.Add(stat);
    }

    private static FrameworkElement MakeSampleRow(SampleRecord sample, Action open)
    {
        var grid = new Grid { Margin = new Thickness(0, 4, 0, 4) };
        grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var left = new StackPanel(); left.Children.Add(new TextBlock { Text = sample.SampleId, FontFamily = new FontFamily("Manrope"), FlowDirection = FlowDirection.LeftToRight, TextAlignment = TextAlignment.Right, FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = Ui.Brush("#1D536B") });
        left.Children.Add(Ui.Text($"{SampleTypes.NameOf(sample.TypeId)}  ·  {sample.Source}", 8, Ui.Muted));
        grid.Children.Add(left);
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        right.Children.Add(Ui.Badge(DecisionEngine.StateLabel(DecisionEngine.GetSampleState(sample)), DecisionEngine.GetSampleState(sample)));
        var button = new Button { Content = "›", Background = Brushes.Transparent, Foreground = Ui.Muted, FontSize = 18, Padding = new Thickness(7, 0, 7, 0), BorderThickness = new Thickness(0) }; button.Click += (_, _) => open(); right.Children.Add(button);
        Grid.SetColumn(right, 1); grid.Children.Add(right);
        return new Border { BorderBrush = Ui.Brush("#EDF1F2"), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 7, 0, 7), Child = grid };
    }
}

public sealed class SamplesView : UserControl
{
    private readonly IReadOnlyList<SampleRecord> samples;
    private readonly Action create;
    private readonly Action<SampleRecord> open;
    private readonly StackPanel rows = new();
    private readonly TextBox search = Ui.Input();

    public SamplesView(IReadOnlyList<SampleRecord> samples, Action create, Action<SampleRecord> open, Action exportCsv)
    {
        this.samples = samples; this.create = create; this.open = open;
        var page = Ui.Page("SAMPLE REGISTER", "Sample register", "Track sample identity, type, source, test status, and results.");
        var headActions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 16) };
        var add = Ui.Button("＋  Receive sample", true); add.Click += (_, _) => create(); headActions.Children.Add(add);
        var export = Ui.Button("⇩  Export all CSV"); export.Margin = new Thickness(8, 0, 0, 0); export.Click += (_, _) => exportCsv(); headActions.Children.Add(export);
        page.Children.Add(headActions);
        var tools = new Grid { Margin = new Thickness(0, 0, 0, 10) }; tools.ColumnDefinitions.Add(new ColumnDefinition()); tools.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        search.MinWidth = 280; search.Text = ""; search.ToolTip = "Search by sample ID, source, or analyst"; search.TextChanged += (_, _) => RenderRows(); tools.Children.Add(search);
        var count = new TextBlock { Text = $"{samples.Count} records", FontSize = 9, Foreground = Ui.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(11, 0, 0, 0) }; Grid.SetColumn(count, 1); tools.Children.Add(count); page.Children.Add(tools);
        var table = Ui.Card(rows, 8); page.Children.Add(table);
        page.Children.Add(Ui.Text("Conformance is evaluated only when a result and specification limit are entered for each property. No default product limits are supplied.", 9, Ui.Muted));
        RenderRows(); Content = page;
    }

    private void RenderRows()
    {
        rows.Children.Clear();
        var phrase = search.Text.Trim();
        var filtered = samples.Where(x => string.IsNullOrWhiteSpace(phrase) || x.SampleId.Contains(phrase, StringComparison.CurrentCultureIgnoreCase) || x.Source.Contains(phrase, StringComparison.CurrentCultureIgnoreCase) || x.Analyst.Contains(phrase, StringComparison.CurrentCultureIgnoreCase)).OrderByDescending(x => x.UpdatedAt).ToList();
        var header = new Grid { Margin = new Thickness(6, 5, 6, 6) };
        double[] widths = [1.25, 1.1, 1.5, 1.0, .9, .7];
        foreach (var width in widths) header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width, GridUnitType.Star) });
        string[] labels = ["Sample ID", "Sample type", "Source", "Status", "Collected", "Open"];
        for (int i = 0; i < labels.Length; i++) { var text = Ui.Text(labels[i], 8, Ui.Muted, FontWeights.SemiBold); Grid.SetColumn(text, i); header.Children.Add(text); }
        rows.Children.Add(header); rows.Children.Add(Ui.Divider());
        if (filtered.Count == 0)
        {
            rows.Children.Add(new Border { Padding = new Thickness(25), Child = Ui.Text(samples.Count == 0 ? "No samples yet. Create a sample intake record to begin." : "No records match your search.", 10, Ui.Muted) }); return;
        }
        foreach (var sample in filtered)
        {
            var grid = new Grid { Margin = new Thickness(6, 8, 6, 8) };
            foreach (var width in widths) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width, GridUnitType.Star) });
            var id = new TextBlock { Text = sample.SampleId, FontFamily = new FontFamily("Manrope"), FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = Ui.Brush("#1D536B"), VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight, TextAlignment = TextAlignment.Right };
            var type = Ui.Text(SampleTypes.NameOf(sample.TypeId), 9, Ui.Muted); type.VerticalAlignment = VerticalAlignment.Center;
            var source = Ui.Text(string.IsNullOrWhiteSpace(sample.Source) ? "—" : sample.Source, 9, Ui.Muted); source.VerticalAlignment = VerticalAlignment.Center;
            var status = Ui.Badge(DecisionEngine.StateLabel(DecisionEngine.GetSampleState(sample)), DecisionEngine.GetSampleState(sample)); status.VerticalAlignment = VerticalAlignment.Center; status.HorizontalAlignment = HorizontalAlignment.Right;
            var date = new TextBlock { Text = sample.CollectedAt.ToString("yyyy-MM-dd"), FontFamily = new FontFamily("Manrope"), FontSize = 9, Foreground = Ui.Muted, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight, TextAlignment = TextAlignment.Right };
            var button = Ui.Button("Open  →"); button.Padding = new Thickness(8, 5, 8, 5); button.FontSize = 9; button.Click += (_, _) => open(sample);
            UIElement[] cells = [id, type, source, status, date, button];
            for (int i = 0; i < cells.Length; i++) { Grid.SetColumn(cells[i], i); grid.Children.Add(cells[i]); }
            rows.Children.Add(grid); rows.Children.Add(new Border { Height = 1, Background = Ui.Brush("#EDF1F2") });
        }
    }
}

public sealed class TestLibraryView : UserControl
{
    private readonly TextBox search = Ui.Input();
    private readonly StackPanel list = new();
    public TestLibraryView()
    {
        var page = Ui.Page("METHOD LIBRARY", "Test library", "Test principles, high-level workflow, interpretation limits, and follow-up prompts.");
        search.MinWidth = 300; search.ToolTip = "Search by test name or method"; search.TextChanged += (_, _) => Render(); page.Children.Add(search);
        page.Children.Add(new Border { Height = 10, Opacity = 0 });
        page.Children.Add(Ui.Notice("Guidance summaries", "Use the controlled ASTM/ISO method or laboratory SOP. This guide does not reproduce a method or define all operating conditions.", "warning"));
        page.Children.Add(list); Render(); Content = page;
    }
    private void Render()
    {
        list.Children.Clear();
        var filtered = TestCatalog.All.Where(x => string.IsNullOrWhiteSpace(search.Text) || x.Name.Contains(search.Text, StringComparison.CurrentCultureIgnoreCase) || x.Method.Contains(search.Text, StringComparison.CurrentCultureIgnoreCase) || x.Group.Contains(search.Text, StringComparison.CurrentCultureIgnoreCase)).ToList();
        var grid = new UniformGrid { Columns = 2 };
        foreach (var test in filtered)
        {
            var stack = new StackPanel();
            var title = new Grid(); title.ColumnDefinitions.Add(new ColumnDefinition()); title.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            title.Children.Add(Ui.Text(test.Name, 12, Ui.Ink, FontWeights.SemiBold));
            var category = new Border { Background = Ui.Brush("#F0F5F5"), CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 2, 6, 2), Child = Ui.Text(test.Group, 8, Ui.Muted) }; Grid.SetColumn(category, 1); title.Children.Add(category); stack.Children.Add(title);
            var method = new TextBlock { Text = test.Method, FontFamily = new FontFamily("Manrope"), FontSize = 8, Foreground = Ui.Muted, FlowDirection = FlowDirection.LeftToRight, TextAlignment = TextAlignment.Right, Margin = new Thickness(0, 4, 0, 7) }; stack.Children.Add(method);
            stack.Children.Add(Ui.Text(test.Purpose, 9, Ui.Muted));
            var button = Ui.Button("Open method brief  →"); button.HorizontalAlignment = HorizontalAlignment.Left; button.Margin = new Thickness(0, 10, 0, 0); button.Click += (_, _) => new TestMethodWindow(test) { Owner = Window.GetWindow(this) }.ShowDialog(); stack.Children.Add(button);
            var card = Ui.Card(stack, 14); card.Margin = new Thickness(0, 0, 10, 10); grid.Children.Add(card);
        }
        if (filtered.Count == 0) list.Children.Add(Ui.Text("No tests match your search.", 10, Ui.Muted)); else list.Children.Add(grid);
    }
}

public sealed class QualityView : UserControl
{
    public QualityView(IReadOnlyList<SampleRecord> samples, Action export, Action import, Action exportEncrypted, Action importEncrypted, bool canImport)
    {
        var page = Ui.Page("QUALITY CONTROL", "Quality review", "Summary of sample and laboratory records. No default product limits or QC acceptance limits are provided.");
        var head = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 14) };
        var backup = Ui.Button("⇩  Export workspace backup"); backup.Margin = new Thickness(0, 0, 7, 0); backup.Click += (_, _) => export(); head.Children.Add(backup);
        var encryptedExport = Ui.Button("Export encrypted"); encryptedExport.Margin = new Thickness(0, 0, 7, 0); encryptedExport.Click += (_, _) => exportEncrypted(); head.Children.Add(encryptedExport);
        var restore = Ui.Button("⇧  Import backup"); restore.IsEnabled = canImport; restore.Click += (_, _) => import(); head.Children.Add(restore);
        var encryptedImport = Ui.Button("Import encrypted"); encryptedImport.IsEnabled = canImport; encryptedImport.Margin = new Thickness(7, 0, 0, 0); encryptedImport.Click += (_, _) => importEncrypted(); head.Children.Add(encryptedImport); page.Children.Add(head);
        var statuses = samples.Select(DecisionEngine.GetSampleState).ToList();
        var grid = new UniformGrid { Columns = 5 };
        grid.Children.Add(Ui.StatCard("Within entered limits", statuses.Count(x => x == ReviewState.Pass).ToString(), "Not final product release", "✓", "#E9F5F1"));
        grid.Children.Add(Ui.StatCard("Outside an entered limit", statuses.Count(x => x == ReviewState.Fail).ToString(), "Requires confirmation and review", "!", "#FCECEA"));
        grid.Children.Add(Ui.StatCard("Specification required", statuses.Count(x => x == ReviewState.NeedsSpecification).ToString(), "Conformance cannot be determined", "≋", "#FFF4E6"));
        grid.Children.Add(Ui.StatCard("Invalid limits", statuses.Count(x => x == ReviewState.InvalidSpecification).ToString(), "Check the limit range", "×", "#FCECEA"));
        grid.Children.Add(Ui.StatCard("In progress", statuses.Count(x => x is ReviewState.Pending or ReviewState.InProgress).ToString(), "Tests not completed", "◷", "#EEF4FB"));
        page.Children.Add(grid);

        var progress = new StackPanel(); progress.Children.Add(Ui.TitleBlock("Recorded tests", "Descriptive summary of current records; not a refinery performance metric.")); progress.Children.Add(Ui.Divider());
        int testTotal = samples.Sum(x => x.Tests.Count);
        var testStates = samples.SelectMany(x => x.Tests).GroupBy(DecisionEngine.GetTestState).ToDictionary(x => x.Key, x => x.Count());
        var statLines = new (string Name, ReviewState State)[] { ("Within recorded limits", ReviewState.Pass), ("Outside an entered limit", ReviewState.Fail), ("Invalid specification limits", ReviewState.InvalidSpecification), ("Specification required", ReviewState.NeedsSpecification), ("In progress / not started", ReviewState.Pending) };
        foreach (var (name, state) in statLines)
        {
            var count = state == ReviewState.Pending ? testStates.GetValueOrDefault(ReviewState.Pending) + testStates.GetValueOrDefault(ReviewState.InProgress) : testStates.GetValueOrDefault(state);
            var row = new Grid { Margin = new Thickness(0, 6, 0, 6) }; row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) }); row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            var label = Ui.Text(name, 9, Ui.Muted); label.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(label);
            var barBg = new Border { Height = 7, Background = Ui.Brush("#EEF2F3"), CornerRadius = new CornerRadius(5), VerticalAlignment = VerticalAlignment.Center };
            var bar = new Border { Height = 7, Background = Ui.Brush(DecisionEngine.StateColor(state)), CornerRadius = new CornerRadius(5), HorizontalAlignment = HorizontalAlignment.Left, Width = testTotal == 0 ? 0 : 260d * count / testTotal };
            var overlay = new Grid(); overlay.Children.Add(barBg); overlay.Children.Add(bar); Grid.SetColumn(overlay, 1); row.Children.Add(overlay);
            var number = Ui.Text(count.ToString(), 9, Ui.Muted, FontWeights.SemiBold); number.HorizontalAlignment = HorizontalAlignment.Left; number.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(number, 2); row.Children.Add(number); progress.Children.Add(row);
        }
        progress.Children.Add(Ui.Text($"Total tests across samples: {testTotal}", 8, Ui.Muted));
        var progCard = Ui.Card(progress, 16); page.Children.Add(progCard);

        var trend = new StackPanel();
        trend.Children.Add(Ui.TitleBlock("Result trend explorer", "Review recorded values for a selected test property. Values are shown in collection-date order."));
        trend.Children.Add(Ui.Divider());
        var propertyPicker = new ComboBox { MinHeight = 32, Margin = new Thickness(0, 0, 0, 8) };
        foreach (var test in TestCatalog.All)
            foreach (var field in test.Fields)
                propertyPicker.Items.Add(new ComboBoxItem { Content = $"{test.Name} — {field.Label} ({field.Unit})", Tag = $"{test.Id}|{field.Key}" });
        if (propertyPicker.Items.Count > 0) propertyPicker.SelectedIndex = 0;
        trend.Children.Add(propertyPicker);
        var chart = new Canvas { Width = 560, Height = 190, Background = Brushes.White, ClipToBounds = true };
        trend.Children.Add(chart);
        var trendSummary = Ui.Text("Select a test property to view recorded results.", 8, Ui.Muted); trendSummary.Margin = new Thickness(0, 6, 0, 0); trend.Children.Add(trendSummary);
        void RenderTrend()
        {
            chart.Children.Clear();
            if (propertyPicker.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
            var parts = tag.Split('|', 2);
            if (parts.Length != 2) return;
            var points = samples.SelectMany(sample => sample.Tests
                .Where(entry => entry.TestId.Equals(parts[0], StringComparison.OrdinalIgnoreCase))
                .Where(entry => entry.Results.TryGetValue(parts[1], out var value) && value is not null && double.IsFinite(value.Value))
                .Select(entry => (Sample: sample, Value: entry.Results[parts[1]]!.Value)))
                .OrderBy(point => point.Sample.CollectedAt).ThenBy(point => point.Sample.SampleId, StringComparer.OrdinalIgnoreCase).TakeLast(20).ToList();
            if (points.Count == 0) { trendSummary.Text = "No recorded values for this property."; return; }
            const double left = 48, right = 14, top = 14, bottom = 28;
            var minimum = points.Min(point => point.Value); var maximum = points.Max(point => point.Value);
            if (minimum == maximum) { var padding = Math.Max(Math.Abs(minimum) * 0.05, 0.5); minimum -= padding; maximum += padding; }
            var axis = Ui.Brush("#C7D4D8");
            chart.Children.Add(new Line { X1 = left, Y1 = top, X2 = left, Y2 = chart.Height - bottom, Stroke = axis, StrokeThickness = 1 });
            chart.Children.Add(new Line { X1 = left, Y1 = chart.Height - bottom, X2 = chart.Width - right, Y2 = chart.Height - bottom, Stroke = axis, StrokeThickness = 1 });
            var line = new Polyline { Stroke = Ui.Teal, StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round };
            for (var index = 0; index < points.Count; index++)
            {
                var x = points.Count == 1 ? (left + chart.Width - right) / 2 : left + index * (chart.Width - left - right) / (points.Count - 1);
                var y = top + (maximum - points[index].Value) * (chart.Height - top - bottom) / (maximum - minimum);
                line.Points.Add(new Point(x, y));
                chart.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = Ui.Teal, Stroke = Brushes.White, StrokeThickness = 1, Margin = new Thickness(x - 3.5, y - 3.5, 0, 0) });
                Canvas.SetLeft(chart.Children[^1], x - 3.5); Canvas.SetTop(chart.Children[^1], y - 3.5);
            }
            chart.Children.Insert(2, line);
            trendSummary.Text = string.Join("   ·   ", points.Select(point => $"{point.Sample.SampleId}: {point.Value:0.######} ({point.Sample.CollectedAt:yyyy-MM-dd})"));
        }
        propertyPicker.SelectionChanged += (_, _) => RenderTrend();
        RenderTrend();
        page.Children.Add(Ui.Card(trend, 16));

        page.Children.Add(Ui.Notice("Handling nonconforming results", "Verify sample identity, method, and instrument control; repeat the measurement when appropriate; then review the stream and specification with Quality. The application does not prescribe a blend recipe or additive dose.", "warning"));
        page.Children.Add(Ui.Notice("Comparison boundaries", "This summary compares results with entered limits or limits copied from a documented profile. Verify the revision and units, then approve results under the laboratory quality system.", "info"));
        Content = page;
    }
}

