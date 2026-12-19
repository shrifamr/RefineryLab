using System.Text;
using System.Text.Json;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Globalization;
using System.Security.Principal;
using Microsoft.Win32;

namespace RefineryLab.Desktop;

public partial class MainWindow : Window
{
    private readonly LocalRepository repository = new();
    private List<SampleRecord> samples = [];
    private List<SpecificationProfile> profiles = [];
    private LabOperationsData operations = new();
    private readonly Dictionary<Guid, SortedDictionary<string, string>> auditSnapshots = [];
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
            operations = repository.LoadOperations();
        }
        catch (Exception ex)
        {
            MessageBox.Show("The workspace could not be loaded safely. The application will close to avoid replacing unreadable data.\n\n" + ex.Message, "Workspace load failed", MessageBoxButton.OK, MessageBoxImage.Error);
            Application.Current.Shutdown();
            return;
        }
        foreach (var sample in samples) auditSnapshots[sample.Key] = AuditProjection.Capture(sample);
        if (operations.Methods.Count == 0)
            operations.Methods = TestCatalog.All.Select(test => new ControlledMethodRecord { TestId = test.Id, Status = "Needs review" }).ToList();
        if (operations.UserRoles.Count == 0)
            operations.UserRoles.Add(new WindowsUserRole { WindowsAccount = CurrentWindowsAccount, DisplayName = Environment.UserName, Role = "Administrator" });
        if (operations.Methods.Count > 0 || operations.UserRoles.Count > 0) Persist("Workspace ready.", showError: false);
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
        if (sender is Button { Tag: string target })
        {
            if (target == "profiles" && !IsAdministrator) { MessageBox.Show(this, "Only a mapped Administrator can change specification profiles.", "Permission required", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            Navigate(target);
        }
    }

    private void Navigate(string view)
    {
        if (currentView == "detail" && view != "detail" && PageHost.Content is SampleDetailView detail && samples.Any(x => x.Key == selectedSampleKey) && !detail.CanLeave()) return;
        currentView = view;
        var titles = new Dictionary<string, string>
        {
            ["overview"] = "Dashboard", ["samples"] = "Samples", ["detail"] = "Sample record",
            ["tests"] = "Test library", ["calculators"] = "Calculators", ["quality"] = "Quality review", ["profiles"] = "Specification profiles", ["operations"] = "Lab operations"
        };
        CurrentPageTitle.Text = titles.GetValueOrDefault(view, "RefineryLab");
        SampleCountLabel.Text = samples.Count.ToString();
        foreach (var button in new[] { NavOverview, NavSamples, NavTests, NavCalculators, NavQuality, NavProfiles, NavOperations })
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
            "quality" => new QualityView(samples, ExportWorkspace, ImportWorkspace, ExportEncryptedWorkspace, ImportEncryptedWorkspace, IsAdministrator),
            "profiles" => new SpecificationProfilesView(profiles, SaveProfile, DeleteProfile),
            "operations" => new LabOperationsView(operations, samples, CurrentWindowsAccount, CurrentRole, SaveOperations),
            _ => new DashboardView(samples, CreateSample, () => Navigate("samples"), OpenSample)
        };
    }

    private UIElement CreateDetailView()
    {
        var sample = selectedSampleKey is null ? null : samples.FirstOrDefault(x => x.Key == selectedSampleKey.Value);
        if (sample is null) { currentView = "samples"; return new SamplesView(samples, CreateSample, OpenSample, ExportSamplesCsv); }
        var custody = operations.CustodyRecords.FirstOrDefault(x => x.SampleKey == sample.Key);
        return new SampleDetailView(sample, custody, operations, CurrentActorName, operations.Instruments, operations.Methods, SaveDraft, SaveResults, SavePeerReview, SaveCustody, CreateFollowUpTask, () => Navigate("samples"), ExportCsv, ExportJson, ExportPdf, DeleteSample, IsAdministrator);
    }

    private void CreateSample()
    {
        var dialog = new SampleIntakeWindow(profiles, samples.Select(x => x.SampleId), CurrentWindowsAccount) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Result is null) return;
        samples.Insert(0, dialog.Result);
        if (dialog.CustodyRecord is not null) operations.CustodyRecords.Insert(0, dialog.CustodyRecord);
        selectedSampleKey = dialog.Result.Key;
        var createdAudit = LocalRepository.AppendAuditEvent(operations, CurrentWindowsAccount, dialog.Result.Key, dialog.Result.SampleId, "Sample registered", "Sample intake", "", $"Received by {dialog.CustodyRecord?.ReceivedBy ?? Environment.UserName}; {dialog.Result.Tests.Count} tests planned");
        if (!Persist("Sample record created.")) { samples.Remove(dialog.Result); if (dialog.CustodyRecord is not null) operations.CustodyRecords.Remove(dialog.CustodyRecord); operations.AuditTrail.Remove(createdAudit); selectedSampleKey = null; return; }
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
        var audit = LocalRepository.AppendAuditEvent(operations, CurrentWindowsAccount, sample.Key, sample.SampleId, "Results saved");
        if (!Persist("Results and entered specifications saved.")) { sample.History.Remove(auditEvent); operations.AuditTrail.Remove(audit); return; }
        Navigate("detail");
    }

    private bool SaveDraft(SampleRecord sample)
    {
        sample.UpdatedAt = DateTime.Now;
        return Persist("Changes saved locally.", showError: false);
    }

    private void SavePeerReview(SampleRecord sample, string reviewer, string notes)
    {
        if (CurrentRole is not ("Reviewer" or "Administrator"))
        { MessageBox.Show(this, "A mapped Reviewer or Administrator account is required to record peer review.", "Reviewer role required", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        var currentIdentity = CurrentWindowsAccount;
        if (sample.Analyst.Equals(Environment.UserName, StringComparison.OrdinalIgnoreCase) || sample.Analyst.Equals(currentIdentity, StringComparison.OrdinalIgnoreCase) ||
            sample.Tests.Any(test => test.Performer.Equals(Environment.UserName, StringComparison.OrdinalIgnoreCase) || test.Performer.Equals(currentIdentity, StringComparison.OrdinalIgnoreCase)))
        { MessageBox.Show(this, "Independent review is required. The active Windows account is recorded as the reviewer and cannot review its own analyst entry.", "Independent reviewer required", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        reviewer = CurrentActorName;
        var oldReviewer = sample.PeerReviewer;
        var oldNotes = sample.PeerReviewNotes;
        var oldReviewedAt = sample.PeerReviewedAt;
        sample.PeerReviewer = reviewer;
        sample.PeerReviewNotes = notes;
        sample.PeerReviewedAt = DateTime.Now;
        var auditEvent = new SampleAuditEvent { At = DateTime.Now, Actor = reviewer, Action = "Peer review recorded", Details = string.IsNullOrWhiteSpace(notes) ? "Peer review documented." : notes };
        sample.History.Add(auditEvent);
        var audit = LocalRepository.AppendAuditEvent(operations, CurrentWindowsAccount, sample.Key, sample.SampleId, "Peer review recorded", "Reviewer", oldReviewer, reviewer);
        if (!Persist("Peer review recorded."))
        {
            sample.History.Remove(auditEvent);
            operations.AuditTrail.Remove(audit);
            sample.PeerReviewer = oldReviewer;
            sample.PeerReviewNotes = oldNotes;
            sample.PeerReviewedAt = oldReviewedAt;
            return;
        }
        Navigate("detail");
    }

    private void DeleteSample(SampleRecord sample)
    {
        if (!IsAdministrator) { MessageBox.Show(this, "Only a mapped Administrator can delete samples.", "Permission required", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        var answer = MessageBox.Show(this, $"Delete sample {sample.SampleId} from this device? This cannot be undone.", "Confirm deletion", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes) return;
        var index = samples.FindIndex(x => x.Key == sample.Key);
        var audit = LocalRepository.AppendAuditEvent(operations, CurrentWindowsAccount, sample.Key, sample.SampleId, "Sample deleted");
        samples.RemoveAll(x => x.Key == sample.Key);
        if (!Persist("Sample deleted.")) { samples.Insert(Math.Max(0, index), sample); operations.AuditTrail.Remove(audit); return; }
        selectedSampleKey = null;
        Navigate("samples");
    }

    private bool Persist(string successMessage, bool showError = true)
    {
        var addedAudit = new List<AuditTrailEntry>();
        var snapshots = new Dictionary<Guid, SortedDictionary<string, string>>();
        foreach (var sample in samples)
        {
            var current = AuditProjection.Capture(sample);
            snapshots[sample.Key] = current;
            if (!auditSnapshots.TryGetValue(sample.Key, out var previous)) continue;
            foreach (var field in previous.Keys.Union(current.Keys, StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                var oldValue = previous.GetValueOrDefault(field, ""); var newValue = current.GetValueOrDefault(field, "");
                if (string.Equals(oldValue, newValue, StringComparison.Ordinal)) continue;
                addedAudit.Add(LocalRepository.AppendAuditEvent(operations, CurrentWindowsAccount, sample.Key, sample.SampleId, "Sample field updated", field, oldValue, newValue));
            }
        }
        try
        {
            repository.Save(samples);
            repository.SaveProfiles(profiles);
            repository.SaveOperations(operations);
            foreach (var pair in snapshots) auditSnapshots[pair.Key] = pair.Value;
            foreach (var removedKey in auditSnapshots.Keys.Except(samples.Select(x => x.Key)).ToList()) auditSnapshots.Remove(removedKey);
            SampleCountLabel.Text = samples.Count.ToString();
            SaveStatus.Text = successMessage;
            SaveStatus.Foreground = Ui.Brush("#34856F");
            SaveStatus.ToolTip = null;
            return true;
        }
        catch (Exception ex)
        {
            foreach (var entry in addedAudit) operations.AuditTrail.Remove(entry);
            SaveStatus.Text = showError ? "Save failed" : "Autosave failed";
            SaveStatus.Foreground = Ui.Brush("#BB554D");
            SaveStatus.ToolTip = ex.Message;
            if (showError) MessageBox.Show(this, "Could not save data locally. Check available disk space and access to the application data folder before closing.\n\n" + ex.Message, "Save error", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    private bool SaveOperations() => Persist("Laboratory operations saved.");

    private void SaveCustody(SampleCustodyRecord custody, ChainCustodyEvent custodyEvent)
    {
        var inserted = !operations.CustodyRecords.Any(x => x.SampleKey == custody.SampleKey);
        if (inserted) operations.CustodyRecords.Add(custody);
        var oldLocation = custody.StorageLocation;
        if (!custody.Events.Contains(custodyEvent)) custody.Events.Add(custodyEvent);
        if (!string.IsNullOrWhiteSpace(custodyEvent.ToLocation)) custody.StorageLocation = custodyEvent.ToLocation;
        var sample = samples.FirstOrDefault(x => x.Key == custody.SampleKey);
        var audit = LocalRepository.AppendAuditEvent(operations, CurrentWindowsAccount, custody.SampleKey, sample?.SampleId ?? "", "Chain-of-custody event recorded", custodyEvent.Action, custodyEvent.FromLocation, custodyEvent.ToLocation);
        if (Persist("Chain-of-custody event saved.")) Navigate("detail");
        else { custody.Events.Remove(custodyEvent); custody.StorageLocation = oldLocation; if (inserted) operations.CustodyRecords.Remove(custody); operations.AuditTrail.Remove(audit); }
    }

    private void CreateFollowUpTask(SampleRecord sample)
    {
        var dialog = new LabTaskWindow(samples, operations.UserRoles, new LabTaskRecord { SampleKey = sample.Key, Title = $"Review sample {sample.SampleId}", AssignedTo = CurrentWindowsAccount }) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Result is null) return;
        operations.Tasks.Add(dialog.Result);
        var audit = LocalRepository.AppendAuditEvent(operations, CurrentWindowsAccount, sample.Key, sample.SampleId, "Follow-up task created", dialog.Result.Title, "", dialog.Result.Status);
        if (Persist("Follow-up task created.")) Navigate("operations"); else { operations.Tasks.Remove(dialog.Result); operations.AuditTrail.Remove(audit); }
    }

    private void SaveProfile(SpecificationProfile profile)
    {
        if (!IsAdministrator) { MessageBox.Show(this, "Only a mapped Administrator can change specification profiles.", "Permission required", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        var duplicate = profiles.FirstOrDefault(x => x.Key != profile.Key && x.Name.Equals(profile.Name, StringComparison.OrdinalIgnoreCase));
        if (duplicate is not null)
        {
            MessageBox.Show(this, "A profile with this name already exists. Choose a unique name.", "Duplicate name", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var index = profiles.FindIndex(x => x.Key == profile.Key);
        var previous = index >= 0 ? profiles[index] : null;
        if (index < 0) profiles.Insert(0, profile); else profiles[index] = profile;
        var audit = LocalRepository.AppendAuditEvent(operations, CurrentWindowsAccount, null, "", "Specification profile saved", profile.Name, previous?.Revision ?? "", profile.Revision);
        if (!Persist("Specification profile saved."))
        {
            operations.AuditTrail.Remove(audit);
            if (index < 0) profiles.Remove(profile); else profiles[index] = previous!;
            return;
        }
        Navigate("profiles");
    }

    private void DeleteProfile(SpecificationProfile profile)
    {
        if (!IsAdministrator) { MessageBox.Show(this, "Only a mapped Administrator can delete specification profiles.", "Permission required", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        if (MessageBox.Show(this, $"Delete specification profile “{profile.Name}”? Existing samples keep the limit snapshot captured at intake.", "Confirm deletion", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        var index = profiles.FindIndex(x => x.Key == profile.Key);
        profiles.RemoveAll(x => x.Key == profile.Key);
        var audit = LocalRepository.AppendAuditEvent(operations, CurrentWindowsAccount, null, "", "Specification profile deleted", profile.Name, profile.Revision, "");
        if (Persist("Specification profile deleted.")) Navigate("profiles");
        else { if (index >= 0) profiles.Insert(index, profile); operations.AuditTrail.Remove(audit); }
    }

    private void ExportCsv(SampleRecord sample)
    {
        var dialog = new SaveFileDialog { Title = "Export sample results", FileName = $"{SafeName(sample.SampleId)}.csv", Filter = "CSV UTF-8 (*.csv)|*.csv" };
        if (dialog.ShowDialog(this) != true) return;
        try { File.WriteAllText(dialog.FileName, LocalRepository.SampleCsv(sample, operations.CustodyRecords.FirstOrDefault(x => x.SampleKey == sample.Key)), new UTF8Encoding(true)); MessageBox.Show(this, "CSV file exported.", "Export", MessageBoxButton.OK, MessageBoxImage.Information); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Export failed", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void ExportSamplesCsv()
    {
        var dialog = new SaveFileDialog { Title = "Export all sample results", FileName = $"RefineryLab-samples-{DateTime.Now:yyyyMMdd-HHmm}.csv", Filter = "CSV UTF-8 (*.csv)|*.csv" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            File.WriteAllText(dialog.FileName, LocalRepository.SamplesCsv(samples, operations.CustodyRecords), new UTF8Encoding(true));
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
            var json = JsonSerializer.Serialize(new
            {
                SchemaVersion = 2,
                ExportedAt = DateTime.Now,
                Sample = sample,
                Custody = operations.CustodyRecords.FirstOrDefault(x => x.SampleKey == sample.Key),
                AuditTrail = operations.AuditTrail.Where(x => x.SampleKey == sample.Key).ToList()
            }, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(dialog.FileName, json, new UTF8Encoding(false));
            MessageBox.Show(this, "Sample record exported as JSON.", "Export", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Export failed", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void ExportPdf(SampleRecord sample)
    {
        var dialog = new SaveFileDialog { Title = "Export sample review report as PDF", FileName = $"{SafeName(sample.SampleId)}-report.pdf", Filter = "PDF document (*.pdf)|*.pdf" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var custody = operations.CustodyRecords.FirstOrDefault(x => x.SampleKey == sample.Key);
            File.WriteAllBytes(dialog.FileName, SamplePdfReport.Create(sample, custody, operations));
            MessageBox.Show(this, "PDF review report exported. It is a summary of entered data, not a product-release certificate.", "PDF export", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "PDF export failed", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void ExportWorkspace()
    {
        var dialog = new SaveFileDialog { Title = "Workspace backup", FileName = $"RefineryLab-backup-{DateTime.Now:yyyyMMdd-HHmm}.json", Filter = "RefineryLab JSON (*.json)|*.json" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var json = LocalRepository.WorkspaceBackupJson(samples, profiles, operations);
            File.WriteAllText(dialog.FileName, json, new UTF8Encoding(false));
            MessageBox.Show(this, "Sample records and specification profiles were exported. Keep the backup in a secure location.", "Backup", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Export failed", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void ImportWorkspace()
    {
        if (!IsAdministrator) { MessageBox.Show(this, "Only a mapped Administrator can restore a workspace backup.", "Permission required", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        var dialog = new OpenFileDialog { Title = "Import workspace backup", Filter = "RefineryLab JSON (*.json)|*.json|JSON (*.json)|*.json", CheckFileExists = true };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var imported = LocalRepository.ParseWorkspaceBackup(File.ReadAllText(dialog.FileName, Encoding.UTF8));
            RestoreWorkspace(imported);
        }
        catch (Exception ex) { MessageBox.Show(this, "Could not complete the backup import. Review the error details before continuing.\n\n" + ex.Message, "Import failed", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void ExportEncryptedWorkspace()
    {
        var passphrase = new BackupPassphraseWindow(confirm: true) { Owner = this };
        if (passphrase.ShowDialog() != true || passphrase.Passphrase is null) return;
        var dialog = new SaveFileDialog { Title = "Export encrypted RefineryLab backup", FileName = $"RefineryLab-encrypted-{DateTime.Now:yyyyMMdd-HHmm}.rflab", Filter = "Encrypted RefineryLab backup (*.rflab)|*.rflab" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var plain = Encoding.UTF8.GetBytes(LocalRepository.WorkspaceBackupJson(samples, profiles, operations));
            File.WriteAllBytes(dialog.FileName, EncryptedBackup.Encrypt(plain, passphrase.Passphrase));
            MessageBox.Show(this, "Encrypted backup exported. Keep the passphrase separately; it cannot be recovered if lost.", "Encrypted backup", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Encrypted export failed", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void ImportEncryptedWorkspace()
    {
        if (!IsAdministrator) { MessageBox.Show(this, "Only a mapped Administrator can restore a workspace backup.", "Permission required", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        var dialog = new OpenFileDialog { Title = "Import encrypted workspace backup", Filter = "Encrypted RefineryLab backup (*.rflab)|*.rflab", CheckFileExists = true };
        if (dialog.ShowDialog(this) != true) return;
        var passphrase = new BackupPassphraseWindow(confirm: false) { Owner = this };
        if (passphrase.ShowDialog() != true || passphrase.Passphrase is null) return;
        try
        {
            var plain = EncryptedBackup.Decrypt(File.ReadAllBytes(dialog.FileName), passphrase.Passphrase);
            var imported = LocalRepository.ParseWorkspaceBackup(Encoding.UTF8.GetString(plain));
            RestoreWorkspace(imported);
        }
        catch (Exception ex) { MessageBox.Show(this, "Could not restore the encrypted backup. Check the passphrase and file integrity.\n\n" + ex.Message, "Encrypted import failed", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void RestoreWorkspace(WorkspaceBackup imported)
    {
        if (imported.Operations.Methods.Count == 0)
            imported.Operations.Methods = TestCatalog.All.Select(test => new ControlledMethodRecord { TestId = test.Id, Status = "Needs review" }).ToList();
        if (!imported.Operations.UserRoles.Any(x => x.WindowsAccount.Equals(CurrentWindowsAccount, StringComparison.OrdinalIgnoreCase)))
            imported.Operations.UserRoles.Add(new WindowsUserRole { WindowsAccount = CurrentWindowsAccount, DisplayName = Environment.UserName, Role = "Administrator" });
        LocalRepository.AppendAuditEvent(imported.Operations, CurrentWindowsAccount, null, "", "Workspace backup restored", "Restore", "", $"{imported.Samples.Count} samples");
        if (MessageBox.Show(this, $"The current workspace will be replaced with {imported.Samples.Count} samples and {imported.SpecificationProfiles.Count} specification profiles, plus lab operations data. A recovery copy will be written first. Continue?", "Confirm workspace replacement", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        var recoveryPath = Path.Combine(repository.DataFolder, $"pre-import-{DateTime.Now:yyyyMMdd-HHmmss}.json");
        File.WriteAllText(recoveryPath, LocalRepository.WorkspaceBackupJson(samples, profiles, operations), new UTF8Encoding(false));
        var oldSamples = samples; var oldProfiles = profiles; var oldOperations = operations;
        try
        {
            repository.Save(imported.Samples); repository.SaveProfiles(imported.SpecificationProfiles); repository.SaveOperations(imported.Operations);
        }
        catch (Exception writeError)
        {
            try { repository.Save(oldSamples); repository.SaveProfiles(oldProfiles); repository.SaveOperations(oldOperations); }
            catch (Exception restoreError) { throw new AggregateException($"Import or file recovery failed. A copy of the previous workspace is saved at: {recoveryPath}", writeError, restoreError); }
            throw new IOException($"Import failed and the previous workspace was restored. An additional copy is saved at: {recoveryPath}", writeError);
        }
        samples = imported.Samples; profiles = imported.SpecificationProfiles; operations = imported.Operations; selectedSampleKey = null;
        auditSnapshots.Clear(); foreach (var sample in samples) auditSnapshots[sample.Key] = AuditProjection.Capture(sample);
        SampleCountLabel.Text = samples.Count.ToString(); SaveStatus.Text = "Backup imported"; SaveStatus.Foreground = Ui.Brush("#34856F");
        Navigate("overview");
        MessageBox.Show(this, $"Import complete. A copy of the previous workspace was saved here:\n{recoveryPath}", "Import complete", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private static string CurrentWindowsAccount => WindowsIdentity.GetCurrent().Name ?? Environment.UserName;
    private string CurrentRole => operations.UserRoles.FirstOrDefault(x => x.WindowsAccount.Equals(CurrentWindowsAccount, StringComparison.OrdinalIgnoreCase))?.Role ?? "Analyst";
    private string CurrentActorName => operations.UserRoles.FirstOrDefault(x => x.WindowsAccount.Equals(CurrentWindowsAccount, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? Environment.UserName;
    private bool IsAdministrator => CurrentRole == "Administrator";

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
        content.Children.Add(Ui.Text("REFINERYLAB • VERSION 2.1.0", 9, Ui.Teal, FontWeights.SemiBold));
        content.Children.Add(Ui.Text("Refinery Laboratory and Quality Companion", 20, Ui.Ink, FontWeights.Bold));
        content.Children.Add(Ui.Text("Organizes sample intake, chain of custody, QC records, results, controlled method references, and screening calculations.", 10, Ui.Muted));
        content.Children.Add(Ui.Divider());
        content.Children.Add(Ui.Notice("Important limits", "The application does not control equipment, issue setpoints, or choose chemical doses. Operational follow-up requires process data, an approved specification, qualified review, and site procedures.", "warning"));
        content.Children.Add(Ui.Notice("Conformance", "No default specification limits are provided. Enter minimum/maximum limits from the current revision applicable to the product and method. “Pass” means only that results meet the entered limits.", "info"));
        content.Children.Add(Ui.Notice("Storage and privacy", "The application works offline. Live JSON records are stored locally and are not encrypted. Encrypted backup exports are available; protect live records and exported files according to your organization's information-handling rules.", "success"));
        content.Children.Add(Ui.Notice("Access and review", "Roles are mapped to the active Windows account in the local workspace. Peer review is an internal workflow record, not an authenticated digital signature or product-release approval.", "info"));
        content.Children.Add(Ui.Text("The application contains no plant operating data or default standard limits. Test method briefs are educational summaries and do not replace controlled ASTM/ISO methods or laboratory SOPs.", 9, Ui.Muted));
        var close = Ui.Button("Close"); close.Margin = new Thickness(0, 14, 0, 0); close.Click += (_, _) => Close(); content.Children.Add(close);
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = content };
    }
}

