using System.Text;
using System.Text.Json;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace RefineryLab.Desktop;

public partial class MainWindow : Window
{
    private readonly LocalRepository repository = new();
    private List<SampleRecord> samples = [];
    private List<SpecificationProfile> profiles = [];
    private string currentView = "overview";
    private Guid? selectedSampleKey;

    public MainWindow()
    {
        InitializeComponent();
        Closing += (_, e) =>
        {
            if (currentView == "detail" && PageHost.Content is SampleDetailView detail && samples.Any(x => x.Key == selectedSampleKey))
                e.Cancel = !detail.CanLeave();
        };
        try
        {
            samples = repository.Load();
            profiles = repository.LoadProfiles();
        }
        catch (Exception ex)
        {
            MessageBox.Show("The workspace could not be loaded safely. The application will close to avoid replacing unreadable data.\n\n" + ex.Message, "Workspace load failed", MessageBoxButton.OK, MessageBoxImage.Error);
            Application.Current.Shutdown();
            return;
        }
        if (repository.LoadWarning is not null)
        {
            SaveStatus.Text = "Recovered from backup";
            SaveStatus.Foreground = Ui.Brush("#B27820");
            MessageBox.Show(repository.LoadWarning, "Data recovery", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        Navigate("overview");
    }

    private void Navigation_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string target }) Navigate(target);
    }

    private void Navigate(string view)
    {
        if (currentView == "detail" && view != "detail" && PageHost.Content is SampleDetailView detail && samples.Any(x => x.Key == selectedSampleKey) && !detail.CanLeave()) return;
        currentView = view;
        var titles = new Dictionary<string, string>
        {
            ["overview"] = "Dashboard", ["samples"] = "Samples", ["detail"] = "Sample record",
            ["tests"] = "Test library", ["calculators"] = "Calculators", ["quality"] = "Quality review", ["profiles"] = "Specification profiles"
        };
        CurrentPageTitle.Text = titles.GetValueOrDefault(view, "RefineryLab");
        SampleCountLabel.Text = samples.Count.ToString();
        foreach (var button in new[] { NavOverview, NavSamples, NavTests, NavCalculators, NavQuality, NavProfiles })
        {
            var active = string.Equals(button.Tag?.ToString(), view == "detail" ? "samples" : view, StringComparison.OrdinalIgnoreCase);
            button.Background = active ? Ui.Brush("#214A50") : Brushes.Transparent;
            button.Foreground = active ? Ui.Brush("#9FE8D2") : Ui.Brush("#AFC0C9");
            button.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
        }

        PageHost.Content = view switch
        {
            "samples" => new SamplesView(samples, CreateSample, OpenSample, ExportSamplesCsv),
            "detail" => CreateDetailView(),
            "tests" => new TestLibraryView(),
            "calculators" => new CalculatorsView(),
            "quality" => new QualityView(samples, ExportWorkspace, ImportWorkspace),
            "profiles" => new SpecificationProfilesView(profiles, SaveProfile, DeleteProfile),
            _ => new DashboardView(samples, CreateSample, () => Navigate("samples"), OpenSample)
        };
    }

    private UIElement CreateDetailView()
    {
        var sample = selectedSampleKey is null ? null : samples.FirstOrDefault(x => x.Key == selectedSampleKey.Value);
        if (sample is null) { currentView = "samples"; return new SamplesView(samples, CreateSample, OpenSample, ExportSamplesCsv); }
        return new SampleDetailView(sample, SaveDraft, SaveResults, SavePeerReview, () => Navigate("samples"), ExportCsv, ExportJson, DeleteSample);
    }

    private void CreateSample()
    {
        var dialog = new SampleIntakeWindow(profiles, samples.Select(x => x.SampleId)) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Result is null) return;
        samples.Insert(0, dialog.Result);
        selectedSampleKey = dialog.Result.Key;
        if (!Persist("Sample record created.")) { samples.Remove(dialog.Result); selectedSampleKey = null; return; }
        Navigate("detail");
    }

    private void OpenSample(SampleRecord sample)
    {
        selectedSampleKey = sample.Key;
        Navigate("detail");
    }

    private void SaveResults(SampleRecord sample)
    {
        sample.UpdatedAt = DateTime.Now;
        var auditEvent = new SampleAuditEvent { At = DateTime.Now, Actor = sample.Analyst, Action = "Results saved", Details = "Results, specification limits, and test history saved." };
        sample.History.Add(auditEvent);
        if (!Persist("Results and entered specifications saved.")) { sample.History.Remove(auditEvent); return; }
        Navigate("detail");
    }

    private bool SaveDraft(SampleRecord sample)
    {
        sample.UpdatedAt = DateTime.Now;
        return Persist("Changes saved locally.", showError: false);
    }

    private void SavePeerReview(SampleRecord sample, string reviewer, string notes)
    {
        var oldReviewer = sample.PeerReviewer;
        var oldNotes = sample.PeerReviewNotes;
        var oldReviewedAt = sample.PeerReviewedAt;
        sample.PeerReviewer = reviewer;
        sample.PeerReviewNotes = notes;
        sample.PeerReviewedAt = DateTime.Now;
        var auditEvent = new SampleAuditEvent { At = DateTime.Now, Actor = reviewer, Action = "Peer review recorded", Details = string.IsNullOrWhiteSpace(notes) ? "Peer review documented." : notes };
        sample.History.Add(auditEvent);
        if (!Persist("Peer review recorded."))
        {
            sample.History.Remove(auditEvent);
            sample.PeerReviewer = oldReviewer;
            sample.PeerReviewNotes = oldNotes;
            sample.PeerReviewedAt = oldReviewedAt;
            return;
        }
        Navigate("detail");
    }

    private void DeleteSample(SampleRecord sample)
    {
        var answer = MessageBox.Show(this, $"Delete sample {sample.SampleId} from this device? This cannot be undone.", "Confirm deletion", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes) return;
        var index = samples.FindIndex(x => x.Key == sample.Key);
        samples.RemoveAll(x => x.Key == sample.Key);
        if (!Persist("Sample deleted.")) { samples.Insert(Math.Max(0, index), sample); return; }
        selectedSampleKey = null;
        Navigate("samples");
    }

    private bool Persist(string successMessage, bool showError = true)
    {
        try
        {
            repository.Save(samples);
            repository.SaveProfiles(profiles);
            SampleCountLabel.Text = samples.Count.ToString();
            SaveStatus.Text = successMessage;
            SaveStatus.Foreground = Ui.Brush("#34856F");
            SaveStatus.ToolTip = null;
            return true;
        }
        catch (Exception ex)
        {
            SaveStatus.Text = showError ? "Save failed" : "Autosave failed";
            SaveStatus.Foreground = Ui.Brush("#BB554D");
            SaveStatus.ToolTip = ex.Message;
            if (showError) MessageBox.Show(this, "Could not save data locally. Check available disk space and access to the application data folder before closing.\n\n" + ex.Message, "Save error", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    private void SaveProfile(SpecificationProfile profile)
    {
        var duplicate = profiles.FirstOrDefault(x => x.Key != profile.Key && x.Name.Equals(profile.Name, StringComparison.OrdinalIgnoreCase));
        if (duplicate is not null)
        {
            MessageBox.Show(this, "A profile with this name already exists. Choose a unique name.", "Duplicate name", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var index = profiles.FindIndex(x => x.Key == profile.Key);
        var previous = index >= 0 ? profiles[index] : null;
        if (index < 0) profiles.Insert(0, profile); else profiles[index] = profile;
        if (!Persist("Specification profile saved."))
        {
            if (index < 0) profiles.Remove(profile); else profiles[index] = previous!;
            return;
        }
        Navigate("profiles");
    }

    private void DeleteProfile(SpecificationProfile profile)
    {
        if (MessageBox.Show(this, $"Delete specification profile “{profile.Name}”? Existing samples keep the limit snapshot captured at intake.", "Confirm deletion", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        var index = profiles.FindIndex(x => x.Key == profile.Key);
        profiles.RemoveAll(x => x.Key == profile.Key);
        if (Persist("Specification profile deleted.")) Navigate("profiles");
        else if (index >= 0) profiles.Insert(index, profile);
    }

    private void ExportCsv(SampleRecord sample)
    {
        var dialog = new SaveFileDialog { Title = "Export sample results", FileName = $"{SafeName(sample.SampleId)}.csv", Filter = "CSV UTF-8 (*.csv)|*.csv" };
        if (dialog.ShowDialog(this) != true) return;
        try { File.WriteAllText(dialog.FileName, LocalRepository.SampleCsv(sample), new UTF8Encoding(true)); MessageBox.Show(this, "CSV file exported.", "Export", MessageBoxButton.OK, MessageBoxImage.Information); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Export failed", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void ExportSamplesCsv()
    {
        var dialog = new SaveFileDialog { Title = "Export all sample results", FileName = $"RefineryLab-samples-{DateTime.Now:yyyyMMdd-HHmm}.csv", Filter = "CSV UTF-8 (*.csv)|*.csv" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            File.WriteAllText(dialog.FileName, LocalRepository.SamplesCsv(samples), new UTF8Encoding(true));
            MessageBox.Show(this, $"Exported {samples.Count} sample records to CSV.", "Export", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Export failed", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void ExportJson(SampleRecord sample)
    {
        var dialog = new SaveFileDialog { Title = "Export sample data", FileName = $"{SafeName(sample.SampleId)}.json", Filter = "JSON (*.json)|*.json" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var json = JsonSerializer.Serialize(sample, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(dialog.FileName, json, new UTF8Encoding(false));
            MessageBox.Show(this, "Sample record exported as JSON.", "Export", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Export failed", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void ExportWorkspace()
    {
        var dialog = new SaveFileDialog { Title = "Workspace backup", FileName = $"RefineryLab-backup-{DateTime.Now:yyyyMMdd-HHmm}.json", Filter = "RefineryLab JSON (*.json)|*.json" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var json = LocalRepository.WorkspaceBackupJson(samples, profiles);
            File.WriteAllText(dialog.FileName, json, new UTF8Encoding(false));
            MessageBox.Show(this, "Sample records and specification profiles were exported. Keep the backup in a secure location.", "Backup", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Export failed", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void ImportWorkspace()
    {
        var dialog = new OpenFileDialog { Title = "Import workspace backup", Filter = "RefineryLab JSON (*.json)|*.json|JSON (*.json)|*.json", CheckFileExists = true };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var imported = LocalRepository.ParseWorkspaceBackup(File.ReadAllText(dialog.FileName, Encoding.UTF8));
            if (MessageBox.Show(this, $"The current workspace will be replaced with {imported.Samples.Count} samples and {imported.SpecificationProfiles.Count} specification profiles from the selected backup. The current workspace will first be saved in the application data folder. Continue?", "Confirm workspace replacement", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            var recoveryPath = Path.Combine(repository.DataFolder, $"pre-import-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            File.WriteAllText(recoveryPath, LocalRepository.WorkspaceBackupJson(samples, profiles), new UTF8Encoding(false));
            var oldSamples = samples; var oldProfiles = profiles;
            try
            {
                repository.Save(imported.Samples); repository.SaveProfiles(imported.SpecificationProfiles);
            }
            catch (Exception writeError)
            {
                try { repository.Save(oldSamples); repository.SaveProfiles(oldProfiles); }
                catch (Exception restoreError) { throw new AggregateException($"Import or file recovery failed. A copy of the previous workspace is saved at: {recoveryPath}", writeError, restoreError); }
                throw new IOException($"Import failed and the previous workspace was restored. An additional copy is saved at: {recoveryPath}", writeError);
            }
            samples = imported.Samples; profiles = imported.SpecificationProfiles; selectedSampleKey = null;
            SampleCountLabel.Text = samples.Count.ToString(); SaveStatus.Text = "Backup imported"; SaveStatus.Foreground = Ui.Brush("#34856F");
            Navigate("overview");
            MessageBox.Show(this, $"Import complete. A copy of the previous workspace was saved here:\n{recoveryPath}", "Import complete", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, "Could not complete the backup import. Review the error details before continuing.\n\n" + ex.Message, "Import failed", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private static string SafeName(string value)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) value = value.Replace(c, '-');
        return string.IsNullOrWhiteSpace(value) ? "sample" : value;
    }

    private void Help_Click(object sender, RoutedEventArgs e)
    {
        var help = new HelpWindow { Owner = this };
        help.ShowDialog();
    }
}

public sealed class HelpWindow : Window
{
    public HelpWindow()
    {
        Title = "About RefineryLab"; Width = 610; Height = 550; MinWidth = 540; MinHeight = 490;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Ui.Canvas; FlowDirection = FlowDirection.LeftToRight; FontFamily = new System.Windows.Media.FontFamily("Segoe UI");
        var content = new StackPanel { Margin = new Thickness(23) };
        content.Children.Add(Ui.Text("REFINERYLAB • VERSION 2.0.0", 9, Ui.Teal, FontWeights.SemiBold));
        content.Children.Add(Ui.Text("Refinery Laboratory and Quality Companion", 20, Ui.Ink, FontWeights.Bold));
        content.Children.Add(Ui.Text("Organizes sample intake, test plans, results, entered specifications, and screening calculations.", 10, Ui.Muted));
        content.Children.Add(Ui.Divider());
        content.Children.Add(Ui.Notice("Important limits", "The application does not control equipment, issue setpoints, or choose chemical doses. Operational follow-up requires process data, an approved specification, qualified review, and site procedures.", "warning"));
        content.Children.Add(Ui.Notice("Conformance", "No default specification limits are provided. Enter minimum/maximum limits from the current revision applicable to the product and method. “Pass” means only that results meet the entered limits.", "info"));
        content.Children.Add(Ui.Notice("Storage and privacy", "The application works offline. Records are stored locally in the user's AppData folder. Export backups regularly; loss of the device or user account may result in data loss.", "success"));
        content.Children.Add(Ui.Text("The application contains no plant operating data or default standard limits. Test method briefs are educational summaries and do not replace controlled ASTM/ISO methods or laboratory SOPs.", 9, Ui.Muted));
        var close = Ui.Button("Close"); close.Margin = new Thickness(0, 14, 0, 0); close.Click += (_, _) => Close(); content.Children.Add(close);
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = content };
    }
}
