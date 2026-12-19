using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace RefineryLab.Desktop;

public sealed class LabOperationsView : UserControl
{
    private readonly LabOperationsData data;
    private readonly IReadOnlyList<SampleRecord> samples;
    private readonly string account;
    private readonly string role;
    private readonly Func<bool> save;

    public LabOperationsView(LabOperationsData data, IReadOnlyList<SampleRecord> samples, string account, string role, Func<bool> save)
    {
        this.data = data;
        this.samples = samples;
        this.account = account;
        this.role = role;
        this.save = save;
        Content = Build();
    }

    private FrameworkElement Build()
    {
        var page = Ui.Page("LAB OPERATIONS", "Laboratory operations", "Manage instrument status, controlled method references, QC records, follow-up tasks, and Windows account roles.");
        page.Children.Add(Ui.Notice("Signed-in Windows account", $"{account}  ·  Role: {role}. Role mapping is stored in this local workspace and uses the active Windows account.", "info"));
        var tabs = new TabControl { Margin = new Thickness(0, 10, 0, 0), MinHeight = 590 };
        tabs.Items.Add(new TabItem { Header = "Instruments", Content = InstrumentsTab() });
        tabs.Items.Add(new TabItem { Header = "Controlled methods", Content = MethodsTab() });
        tabs.Items.Add(new TabItem { Header = "QC control chart", Content = QualityControlTab() });
        tabs.Items.Add(new TabItem { Header = "Task queue", Content = TasksTab() });
        tabs.Items.Add(new TabItem { Header = "Access roles", Content = RolesTab() });
        tabs.Items.Add(new TabItem { Header = "Audit trail", Content = AuditTab() });
        page.Children.Add(tabs);
        page.Children.Add(Ui.Notice("Use boundary", "Registering a method, device, or control limit does not validate it. Use approved laboratory documents and review overdue calibration or QC excursions before relying on results.", "warning"));
        return page;
    }

    private FrameworkElement InstrumentsTab()
    {
        var root = TabBody("Instrument register", "Track equipment identity, calibration references, and current service status.");
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        var add = Ui.Button("+ Register instrument", true); add.IsEnabled = CanManage; add.Click += (_, _) => EditInstrument(null); actions.Children.Add(add);
        root.Children.Add(actions);
        if (data.Instruments.Count == 0) root.Children.Add(Empty("No instruments registered", "Add the laboratory instruments used to generate sample and QC results."));
        foreach (var item in data.Instruments.OrderBy(x => x.InstrumentId, StringComparer.OrdinalIgnoreCase))
        {
            var card = new StackPanel();
            var heading = new Grid(); heading.ColumnDefinitions.Add(new ColumnDefinition()); heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            heading.Children.Add(Ui.Text($"{item.InstrumentId}  ·  {item.Name}", 11, Ui.Ink, FontWeights.SemiBold));
            var statusText = InstrumentStatus(item);
            var status = Ui.Badge(statusText, statusText is "Out of service" or "Calibration overdue" or "Calibration record incomplete" ? ReviewState.Fail : ReviewState.Pass);
            Grid.SetColumn(status, 1); heading.Children.Add(status); card.Children.Add(heading);
            card.Children.Add(Ui.Text($"{item.MakeModel}  ·  Serial {item.SerialNumber}  ·  Last calibrated {FormatDate(item.LastCalibratedAt)}  ·  Due {FormatDate(item.CalibrationDueAt)}", 8, Ui.Muted));
            card.Children.Add(Ui.Text($"Calibration reference: {item.CalibrationReference}  ·  {item.Notes}", 8, Ui.Muted));
            if (CanManage)
            {
                var edit = Ui.Button("Edit"); edit.Padding = new Thickness(8, 4, 8, 4); edit.HorizontalAlignment = HorizontalAlignment.Left; edit.Margin = new Thickness(0, 7, 0, 0); edit.Click += (_, _) => EditInstrument(item); card.Children.Add(edit);
            }
            root.Children.Add(Ui.Card(card, 11));
        }
        return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = root };
    }

    private void EditInstrument(InstrumentRecord? original)
    {
        var dialog = new InstrumentWindow(original) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true || dialog.Result is null) return;
        var record = dialog.Result;
        var duplicate = data.Instruments.FirstOrDefault(x => x.Key != record.Key && x.InstrumentId.Equals(record.InstrumentId, StringComparison.OrdinalIgnoreCase));
        if (duplicate is not null) { MessageBox.Show(Window.GetWindow(this), "That instrument ID is already registered.", "Duplicate instrument", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        var index = data.Instruments.FindIndex(x => x.Key == record.Key);
        if (index < 0) data.Instruments.Add(record); else data.Instruments[index] = record;
        CommitRecord("Instrument", record.InstrumentId, original, record, null, "", () =>
        {
            if (index < 0) data.Instruments.Remove(record); else data.Instruments[index] = original!;
        });
    }

    private FrameworkElement MethodsTab()
    {
        var root = TabBody("Controlled method register", "Store the locally approved revision and SOP reference for each built-in method summary.");
        if (data.Methods.Count == 0) root.Children.Add(Empty("No method register records", "The built-in method briefs are educational summaries. Register your lab-controlled revisions here."));
        foreach (var definition in TestCatalog.All)
        {
            var record = data.Methods.FirstOrDefault(x => x.TestId.Equals(definition.Id, StringComparison.OrdinalIgnoreCase));
            var stack = new StackPanel();
            var heading = new Grid(); heading.ColumnDefinitions.Add(new ColumnDefinition()); heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            heading.Children.Add(Ui.Text($"{definition.Name}  ·  {definition.Method}", 10, Ui.Ink, FontWeights.SemiBold));
            var statusText = MethodStatus(record);
            var badge = Ui.Badge(statusText, statusText == "Controlled" ? ReviewState.Pass : ReviewState.NeedsSpecification); Grid.SetColumn(badge, 1); heading.Children.Add(badge); stack.Children.Add(heading);
            stack.Children.Add(Ui.Text(record is null || string.IsNullOrWhiteSpace(record.Revision)
                ? "No controlled revision recorded. Enter the approved edition and SOP reference before use.":
                $"Revision {record.Revision}  ·  SOP {record.ControlledSopReference}  ·  Effective {FormatDate(record.EffectiveAt)}  ·  Review due {FormatDate(record.ReviewDueAt)}  ·  Reviewed by {record.ReviewedBy}", 8, Ui.Muted));
            if (CanManage)
            {
                var edit = Ui.Button(record is null ? "Register revision" : "Edit revision"); edit.Padding = new Thickness(8, 4, 8, 4); edit.HorizontalAlignment = HorizontalAlignment.Left; edit.Margin = new Thickness(0, 7, 0, 0); edit.Click += (_, _) => EditMethod(definition, record); stack.Children.Add(edit);
            }
            root.Children.Add(Ui.Card(stack, 10));
        }
        return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = root };
    }

    private void EditMethod(TestDefinition definition, ControlledMethodRecord? original)
    {
        var dialog = new ControlledMethodWindow(definition, original) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true || dialog.Result is null) return;
        var record = dialog.Result;
        if (record.Status == "Controlled" && (string.IsNullOrWhiteSpace(record.Revision) || string.IsNullOrWhiteSpace(record.ControlledSopReference) || record.ReviewDueAt is null))
        { MessageBox.Show(Window.GetWindow(this), "A controlled entry needs a revision, SOP reference, and review due date.", "Incomplete method control", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        var index = data.Methods.FindIndex(x => x.TestId.Equals(record.TestId, StringComparison.OrdinalIgnoreCase));
        if (index < 0) data.Methods.Add(record); else data.Methods[index] = record;
        CommitRecord("Controlled method", definition.Id, original, record, null, "", () =>
        {
            if (index < 0) data.Methods.Remove(record); else data.Methods[index] = original!;
        });
    }

    private FrameworkElement QualityControlTab()
    {
        var root = TabBody("Quality control results", "Record control material measurements against laboratory-defined target and control limits.");
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        var add = Ui.Button("+ Record QC result", true); add.IsEnabled = CanRecord; add.Click += (_, _) => EditQc(); toolbar.Children.Add(add); root.Children.Add(toolbar);
        var propertyPicker = new ComboBox { MinHeight = 31, Margin = new Thickness(0, 0, 0, 8) };
        foreach (var record in data.QualityControlRecords.GroupBy(x => $"{x.TestId}|{x.FieldKey}").Select(x => x.First()).OrderBy(x => x.TestId).ThenBy(x => x.FieldKey))
        {
            var field = TestCatalog.Get(record.TestId).Fields.First(x => x.Key == record.FieldKey);
            propertyPicker.Items.Add(new ComboBoxItem { Content = $"{TestCatalog.Get(record.TestId).Name} — {field.Label} ({field.Unit})", Tag = $"{record.TestId}|{record.FieldKey}" });
        }
        if (propertyPicker.Items.Count > 0) propertyPicker.SelectedIndex = 0;
        root.Children.Add(propertyPicker);
        var chart = new Canvas { Width = 640, Height = 220, Background = Brushes.White, ClipToBounds = true };
        root.Children.Add(Ui.Card(chart, 8));
        var summary = Ui.Text("Record QC measurements to plot the control chart.", 8, Ui.Muted); summary.Margin = new Thickness(0, 7, 0, 0); root.Children.Add(summary);
        void Draw()
        {
            chart.Children.Clear();
            if (propertyPicker.SelectedItem is not ComboBoxItem { Tag: string tag }) { summary.Text = "No QC records are available."; return; }
            var pair = tag.Split('|', 2);
            var records = data.QualityControlRecords.Where(x => x.TestId == pair[0] && x.FieldKey == pair[1]).OrderBy(x => x.At).TakeLast(30).ToList();
            if (records.Count == 0) { summary.Text = "No QC records are available for the selected property."; return; }
            var low = Math.Min(records.Min(x => x.LowerControlLimit), records.Min(x => x.Result));
            var high = Math.Max(records.Max(x => x.UpperControlLimit), records.Max(x => x.Result));
            if (low == high) { low -= 1; high += 1; }
            const double left = 48, right = 16, top = 18, bottom = 28;
            double Y(double value) => top + (high - value) * (chart.Height - top - bottom) / (high - low);
            void HLine(double value, Brush brush, double thickness, bool dashed = false)
            {
                var line = new Line { X1 = left, X2 = chart.Width - right, Y1 = Y(value), Y2 = Y(value), Stroke = brush, StrokeThickness = thickness };
                if (dashed) line.StrokeDashArray = [4, 3]; chart.Children.Add(line);
            }
            HLine(records[0].UpperControlLimit, Ui.Brush("#BD5D57"), 1, true); HLine(records[0].Target, Ui.Brush("#6A8390"), 1, true); HLine(records[0].LowerControlLimit, Ui.Brush("#BD5D57"), 1, true);
            chart.Children.Add(new Line { X1 = left, Y1 = top, X2 = left, Y2 = chart.Height - bottom, Stroke = Ui.Brush("#C7D4D8") });
            chart.Children.Add(new Line { X1 = left, Y1 = chart.Height - bottom, X2 = chart.Width - right, Y2 = chart.Height - bottom, Stroke = Ui.Brush("#C7D4D8") });
            var polyline = new Polyline { Stroke = Ui.Teal, StrokeThickness = 2 };
            for (var i = 0; i < records.Count; i++)
            {
                var x = records.Count == 1 ? (left + chart.Width - right) / 2 : left + i * (chart.Width - left - right) / (records.Count - 1);
                var y = Y(records[i].Result); polyline.Points.Add(new Point(x, y));
                var dot = new Ellipse { Width = 8, Height = 8, Fill = records[i].Result < records[i].LowerControlLimit || records[i].Result > records[i].UpperControlLimit ? Ui.Brush("#C3554E") : Ui.Teal };
                Canvas.SetLeft(dot, x - 4); Canvas.SetTop(dot, y - 4); chart.Children.Add(dot);
            }
            chart.Children.Insert(0, polyline);
            summary.Text = $"Showing {records.Count} readings. {records.Count(x => x.Result < x.LowerControlLimit || x.Result > x.UpperControlLimit)} point(s) outside recorded control limits. Limits are user-entered; apply the lab QC plan.";
        }
        propertyPicker.SelectionChanged += (_, _) => Draw(); Draw();
        foreach (var item in data.QualityControlRecords.OrderByDescending(x => x.At).Take(20))
        {
            var def = TestCatalog.Get(item.TestId); var field = def.Fields.First(x => x.Key == item.FieldKey);
            var outOfControl = item.Result < item.LowerControlLimit || item.Result > item.UpperControlLimit;
            var text = Ui.Text($"{item.At:yyyy-MM-dd HH:mm}  ·  {def.Name} / {field.Label}: {item.Result:G} {field.Unit}  ·  Target {item.Target:G}  ·  Limits {item.LowerControlLimit:G} to {item.UpperControlLimit:G}  ·  {item.MaterialName} lot {item.Lot}  ·  {item.InstrumentId}  ·  {item.Analyst}", 8, outOfControl ? Ui.Brush("#A94D48") : Ui.Muted);
            text.TextWrapping = TextWrapping.Wrap; text.Margin = new Thickness(0, 4, 0, 4); root.Children.Add(text);
        }
        root.Children.Add(Ui.Notice("QC interpretation", "The application plots entered values and control limits only. It does not set acceptance criteria or replace the lab control chart procedure.", "warning"));
        return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = root };
    }

    private void EditQc()
    {
        var dialog = new QualityControlWindow(data.Instruments) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true || dialog.Result is null) return;
        data.QualityControlRecords.Add(dialog.Result);
        var record = dialog.Result;
        CommitRecord("QC result", $"{record.TestId}/{record.FieldKey}", null, record, null, "", () => data.QualityControlRecords.Remove(record));
    }

    private FrameworkElement TasksTab()
    {
        var root = TabBody("Follow-up task queue", "Track verification, investigation, retesting, calibration, and method-review actions.");
        var add = Ui.Button("+ Add task", true); add.IsEnabled = CanRecord; add.Margin = new Thickness(0, 0, 0, 9); add.Click += (_, _) => EditTask(null); root.Children.Add(add);
        var taskList = data.Tasks.OrderBy(x => x.Status == "Completed" || x.Status == "Cancelled").ThenBy(x => x.DueAt ?? DateTime.MaxValue).ThenByDescending(x => x.Priority == "Urgent").ToList();
        if (taskList.Count == 0) root.Children.Add(Empty("No follow-up tasks", "Create a task for a sample review, retest, calibration, or method revision."));
        foreach (var task in taskList)
        {
            var linkedSample = task.SampleKey is null ? null : samples.FirstOrDefault(x => x.Key == task.SampleKey.Value);
            var overdue = (task.Status is "Open" or "In progress") && task.DueAt.HasValue && task.DueAt.Value.Date < DateTime.Today;
            var card = new StackPanel();
            var head = new Grid(); head.ColumnDefinitions.Add(new ColumnDefinition()); head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.Children.Add(Ui.Text(task.Title, 10, Ui.Ink, FontWeights.SemiBold));
            var badge = Ui.Badge(overdue ? "Overdue" : task.Status, overdue ? ReviewState.Fail : task.Status == "Completed" ? ReviewState.Pass : ReviewState.InProgress); Grid.SetColumn(badge, 1); head.Children.Add(badge); card.Children.Add(head);
            card.Children.Add(Ui.Text($"{task.Priority} priority  ·  Due {FormatDate(task.DueAt)}  ·  Assigned to {task.AssignedTo}  ·  Sample {linkedSample?.SampleId ?? "—"}", 8, Ui.Muted));
            if (!string.IsNullOrWhiteSpace(task.Description)) card.Children.Add(Ui.Text(task.Description, 8, Ui.Muted));
            if (CanRecord && (task.Status is "Open" or "In progress"))
            {
                var mark = Ui.Button(task.Status == "Open" ? "Start task" : "Mark complete"); mark.Padding = new Thickness(8, 4, 8, 4); mark.HorizontalAlignment = HorizontalAlignment.Left; mark.Margin = new Thickness(0, 7, 0, 0);
                mark.Click += (_, _) =>
                {
                    var oldStatus = task.Status; var oldCompletedAt = task.CompletedAt;
                    task.Status = task.Status == "Open" ? "In progress" : "Completed";
                    task.CompletedAt = task.Status == "Completed" ? DateTime.Now : null;
                    CommitRecord("Task", task.Title, new LabTaskRecord
                    {
                        Key = task.Key, SampleKey = task.SampleKey, Title = task.Title, Description = task.Description, DueAt = task.DueAt,
                        AssignedTo = task.AssignedTo, Priority = task.Priority, Status = oldStatus, CreatedAt = task.CreatedAt, CompletedAt = oldCompletedAt
                    }, task, task.SampleKey, linkedSample?.SampleId ?? "", () => { task.Status = oldStatus; task.CompletedAt = oldCompletedAt; });
                };
                card.Children.Add(mark);
            }
            root.Children.Add(Ui.Card(card, 10));
        }
        return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = root };
    }

    private void EditTask(LabTaskRecord? original)
    {
        var dialog = new LabTaskWindow(samples, data.UserRoles, original) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true || dialog.Result is null) return;
        var task = dialog.Result; var index = data.Tasks.FindIndex(x => x.Key == task.Key);
        if (index < 0) data.Tasks.Add(task); else data.Tasks[index] = task;
        CommitRecord("Task", task.Title, original, task, task.SampleKey, samples.FirstOrDefault(x => x.Key == task.SampleKey)?.SampleId ?? "", () =>
        {
            if (index < 0) data.Tasks.Remove(task); else data.Tasks[index] = original!;
        });
    }

    private FrameworkElement RolesTab()
    {
        var root = TabBody("Windows account roles", "Map Windows sign-in accounts to local workflow roles. The app does not implement digital signatures or authenticate shared credentials.");
        root.Children.Add(Ui.Notice("Current account", $"{account}  ·  {role}", "info"));
        var add = Ui.Button("+ Map Windows account", true); add.IsEnabled = CanManage; add.Margin = new Thickness(0, 0, 0, 9); add.Click += (_, _) => EditRole(null); root.Children.Add(add);
        foreach (var user in data.UserRoles.OrderBy(x => x.WindowsAccount, StringComparer.OrdinalIgnoreCase))
        {
            var card = new StackPanel();
            var row = new Grid(); row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(Ui.Text($"{user.DisplayName}  ·  {user.WindowsAccount}", 10, Ui.Ink, FontWeights.SemiBold));
            var badge = Ui.Badge(user.Role, user.Role == "Administrator" ? ReviewState.Pass : ReviewState.InProgress); Grid.SetColumn(badge, 1); row.Children.Add(badge); card.Children.Add(row);
            if (CanManage)
            {
                var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 7, 0, 0) };
                var edit = Ui.Button("Edit role"); edit.Padding = new Thickness(8, 4, 8, 4); edit.Click += (_, _) => EditRole(user); buttons.Children.Add(edit);
                var remove = Ui.Button("Remove mapping"); remove.Padding = new Thickness(8, 4, 8, 4); remove.Margin = new Thickness(7, 0, 0, 0); remove.Click += (_, _) =>
                {
                    if (user.WindowsAccount.Equals(account, StringComparison.OrdinalIgnoreCase) && user.Role == "Administrator") { MessageBox.Show(Window.GetWindow(this), "The active administrator mapping cannot be removed from this session.", "Account protected", MessageBoxButton.OK, MessageBoxImage.Information); return; }
                    var index = data.UserRoles.IndexOf(user);
                    data.UserRoles.Remove(user);
                    CommitRecord("Windows role", user.WindowsAccount, user, null, null, "", () => data.UserRoles.Insert(Math.Clamp(index, 0, data.UserRoles.Count), user));
                };
                buttons.Children.Add(remove); card.Children.Add(buttons);
            }
            root.Children.Add(Ui.Card(card, 10));
        }
        root.Children.Add(Ui.Notice("Role scope", "Administrator manages local registers, specification profiles, deletion, and workspace restore. Reviewer records peer reviews. Analyst can record and export laboratory data. Windows account roles do not replace device, folder, or organization access controls.", "warning"));
        return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = root };
    }

    private void EditRole(WindowsUserRole? original)
    {
        var dialog = new WindowsRoleWindow(original, account) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true || dialog.Result is null) return;
        var user = dialog.Result;
        if (user.WindowsAccount.Equals(account, StringComparison.OrdinalIgnoreCase) && original?.Role == "Administrator" && user.Role != "Administrator")
        { MessageBox.Show(Window.GetWindow(this), "Keep at least one active administrator mapping.", "Administrator required", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        var index = data.UserRoles.FindIndex(x => x.WindowsAccount.Equals(user.WindowsAccount, StringComparison.OrdinalIgnoreCase));
        var originalRecord = index >= 0 ? data.UserRoles[index] : null;
        if (index < 0) data.UserRoles.Add(user); else data.UserRoles[index] = user;
        CommitRecord("Windows role", user.WindowsAccount, originalRecord, user, null, "", () =>
        {
            if (index < 0) data.UserRoles.Remove(user); else data.UserRoles[index] = originalRecord!;
        });
    }

    private void CommitRecord<T>(string recordType, string recordId, T? before, T? after, Guid? sampleKey, string sampleId, Action rollback) where T : class
    {
        var firstNewEvent = data.AuditTrail.Count;
        if (before is not null || after is not null)
        {
            var properties = typeof(T).GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .Where(property => property.CanRead && property.Name != "Key" && property.PropertyType != typeof(List<ChainCustodyEvent>))
                .OrderBy(property => property.Name, StringComparer.Ordinal);
            foreach (var property in properties)
            {
                var oldValue = before is null ? "" : FormatAuditValue(property.GetValue(before));
                var newValue = after is null ? "" : FormatAuditValue(property.GetValue(after));
                if (string.Equals(oldValue, newValue, StringComparison.Ordinal)) continue;
                LocalRepository.AppendAuditEvent(data, account, sampleKey, sampleId, $"{recordType} updated", $"{recordId}.{property.Name}", oldValue, newValue);
            }
        }
        if (save()) { Content = Build(); return; }
        if (data.AuditTrail.Count > firstNewEvent) data.AuditTrail.RemoveRange(firstNewEvent, data.AuditTrail.Count - firstNewEvent);
        rollback();
    }

    private static string FormatAuditValue(object? value) => value switch
    {
        null => "",
        DateTime date => date.ToString("O", CultureInfo.InvariantCulture),
        IFormattable formatted => formatted.ToString(null, CultureInfo.InvariantCulture) ?? "",
        _ => value.ToString() ?? ""
    };

    private FrameworkElement AuditTab()
    {
        var root = TabBody("Append-only local audit chain", "Field-level before/after events are linked with SHA-256 hashes and checked when the workspace loads.");
        root.Children.Add(Ui.Text($"{data.AuditTrail.Count} audit events recorded", 9, Ui.Teal, FontWeights.SemiBold));
        if (data.AuditTrail.Count == 0) root.Children.Add(Empty("No changes recorded", "New sample changes and register actions will appear here."));
        foreach (var item in data.AuditTrail.AsEnumerable().Reverse().Take(300))
        {
            var row = new StackPanel();
            row.Children.Add(Ui.Text($"{item.AtUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}  ·  {item.Actor}  ·  {item.Action}  ·  {item.SampleId}", 8, Ui.Ink, FontWeights.SemiBold));
            if (!string.IsNullOrWhiteSpace(item.Field)) row.Children.Add(Ui.Text($"{item.Field}: {item.PreviousValue}  →  {item.NewValue}", 8, Ui.Muted));
            row.Children.Add(Ui.Text($"SHA-256 {item.Hash}", 7, Ui.Muted));
            root.Children.Add(Ui.Card(row, 8));
        }
        return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = root };
    }

    private bool CanManage => role == "Administrator";
    private bool CanRecord => role is "Administrator" or "Reviewer" or "Analyst";
    private static string FormatDate(DateTime? value) => value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "Not recorded";
    private static string InstrumentStatus(InstrumentRecord item)
    {
        if (item.Status != "Active") return item.Status;
        if (!item.LastCalibratedAt.HasValue || !item.CalibrationDueAt.HasValue) return "Calibration record incomplete";
        return item.CalibrationDueAt.Value.Date < DateTime.Today ? "Calibration overdue" : item.Status;
    }
    private static string MethodStatus(ControlledMethodRecord? record)
    {
        if (record is null) return "Needs review";
        if (record.Status == "Controlled" && record.ReviewDueAt.HasValue && record.ReviewDueAt.Value.Date < DateTime.Today) return "Review overdue";
        return record.Status;
    }
    private static StackPanel TabBody(string title, string description)
    {
        var body = new StackPanel { Margin = new Thickness(14) };
        body.Children.Add(Ui.TitleBlock(title, description)); body.Children.Add(Ui.Divider());
        return body;
    }
    private static FrameworkElement Empty(string title, string description) => Ui.Card(new StackPanel { Children = { Ui.Text(title, 10, Ui.Ink, FontWeights.SemiBold), Ui.Text(description, 8, Ui.Muted) } }, 12);
}

internal sealed class InstrumentWindow : Window
{
    private readonly TextBox id = Ui.Input(); private readonly TextBox name = Ui.Input(); private readonly TextBox make = Ui.Input(); private readonly TextBox serial = Ui.Input();
    private readonly TextBox reference = Ui.Input(); private readonly TextBox notes = Ui.Input(); private readonly DatePicker last = new() { SelectedDate = null }; private readonly DatePicker due = new() { SelectedDate = null };
    private readonly ComboBox status = new();
    public InstrumentRecord? Result { get; private set; }

    public InstrumentWindow(InstrumentRecord? record)
    {
        Title = record is null ? "Register instrument" : "Edit instrument"; Width = 560; Height = 680; WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Ui.Canvas; FlowDirection = FlowDirection.LeftToRight; FontFamily = new System.Windows.Media.FontFamily("Segoe UI");
        foreach (var value in new[] { "Active", "Out of service", "Retired" }) status.Items.Add(value);
        status.SelectedItem = record?.Status ?? "Active";
        var body = new StackPanel { Margin = new Thickness(20) }; body.Children.Add(Ui.Text(Title, 18, Ui.Ink, FontWeights.Bold)); body.Children.Add(Ui.Text("Calibration status is advisory; verify the current equipment record.", 9, Ui.Muted));
        body.Children.Add(Ui.FormField("Instrument ID *", id)); body.Children.Add(Ui.FormField("Instrument name *", name)); body.Children.Add(Ui.FormField("Make / model", make)); body.Children.Add(Ui.FormField("Serial number", serial)); body.Children.Add(Ui.FormField("Last calibrated", last)); body.Children.Add(Ui.FormField("Calibration due", due)); body.Children.Add(Ui.FormField("Calibration certificate / reference", reference)); body.Children.Add(Ui.FormField("Status", status)); body.Children.Add(Ui.FormField("Notes", notes));
        var save = Ui.Button("Save instrument", true); save.Margin = new Thickness(0, 10, 6, 0); save.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(id.Text) || string.IsNullOrWhiteSpace(name.Text)) { MessageBox.Show(this, "Enter an instrument ID and name.", "Required fields", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            if (last.SelectedDate is not null && due.SelectedDate is not null && due.SelectedDate < last.SelectedDate) { MessageBox.Show(this, "Calibration due date cannot precede the last calibration date.", "Check dates", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            Result = new InstrumentRecord { Key = record?.Key ?? Guid.NewGuid(), InstrumentId = id.Text.Trim(), Name = name.Text.Trim(), MakeModel = make.Text.Trim(), SerialNumber = serial.Text.Trim(), LastCalibratedAt = last.SelectedDate, CalibrationDueAt = due.SelectedDate, CalibrationReference = reference.Text.Trim(), Status = status.SelectedItem?.ToString() ?? "Active", Notes = notes.Text.Trim() };
            DialogResult = true; Close();
        };
        var cancel = Ui.Button("Cancel"); cancel.Click += (_, _) => { DialogResult = false; Close(); };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal }; buttons.Children.Add(save); buttons.Children.Add(cancel); body.Children.Add(buttons);
        if (record is not null) { id.Text = record.InstrumentId; name.Text = record.Name; make.Text = record.MakeModel; serial.Text = record.SerialNumber; last.SelectedDate = record.LastCalibratedAt; due.SelectedDate = record.CalibrationDueAt; reference.Text = record.CalibrationReference; notes.Text = record.Notes; }
        Content = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }
}

internal sealed class ControlledMethodWindow : Window
{
    private readonly TextBox revision = Ui.Input(); private readonly TextBox reference = Ui.Input(); private readonly TextBox reviewer = Ui.Input(Environment.UserName); private readonly TextBox notes = Ui.Input();
    private readonly DatePicker effective = new() { SelectedDate = DateTime.Today }; private readonly DatePicker reviewDue = new(); private readonly ComboBox status = new();
    private readonly TestDefinition definition;
    public ControlledMethodRecord? Result { get; private set; }

    public ControlledMethodWindow(TestDefinition definition, ControlledMethodRecord? record)
    {
        this.definition = definition; Title = $"Controlled method - {definition.Name}"; Width = 560; Height = 640; WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Ui.Canvas; FlowDirection = FlowDirection.LeftToRight; FontFamily = new System.Windows.Media.FontFamily("Segoe UI");
        foreach (var value in new[] { "Needs review", "Draft", "Controlled", "Retired" }) status.Items.Add(value); status.SelectedItem = record?.Status ?? "Needs review";
        var body = new StackPanel { Margin = new Thickness(20) }; body.Children.Add(Ui.Text(definition.Name, 18, Ui.Ink, FontWeights.Bold)); body.Children.Add(Ui.Text($"Built-in summary references {definition.Method}. Record only your lab-controlled information.", 9, Ui.Muted));
        body.Children.Add(Ui.FormField("Controlled revision / edition", revision)); body.Children.Add(Ui.FormField("Controlled SOP reference *", reference)); body.Children.Add(Ui.FormField("Effective date", effective)); body.Children.Add(Ui.FormField("Review due date", reviewDue)); body.Children.Add(Ui.FormField("Review status", status)); body.Children.Add(Ui.FormField("Reviewed by", reviewer)); body.Children.Add(Ui.FormField("Notes", notes));
        var save = Ui.Button("Save method register", true); save.Margin = new Thickness(0, 10, 6, 0); save.Click += (_, _) =>
        {
            Result = new ControlledMethodRecord { Key = record?.Key ?? Guid.NewGuid(), TestId = definition.Id, Revision = revision.Text.Trim(), ControlledSopReference = reference.Text.Trim(), EffectiveAt = effective.SelectedDate, ReviewDueAt = reviewDue.SelectedDate, Status = status.SelectedItem?.ToString() ?? "Needs review", ReviewedBy = reviewer.Text.Trim(), Notes = notes.Text.Trim() };
            DialogResult = true; Close();
        };
        var cancel = Ui.Button("Cancel"); cancel.Click += (_, _) => { DialogResult = false; Close(); };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal }; buttons.Children.Add(save); buttons.Children.Add(cancel); body.Children.Add(buttons);
        if (record is not null) { revision.Text = record.Revision; reference.Text = record.ControlledSopReference; effective.SelectedDate = record.EffectiveAt; reviewDue.SelectedDate = record.ReviewDueAt; reviewer.Text = record.ReviewedBy; notes.Text = record.Notes; }
        Content = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }
}

internal sealed class QualityControlWindow : Window
{
    private readonly ComboBox test = new(); private readonly ComboBox field = new(); private readonly TextBox result = Ui.Input(); private readonly TextBox target = Ui.Input();
    private readonly TextBox lower = Ui.Input(); private readonly TextBox upper = Ui.Input(); private readonly TextBox material = Ui.Input(); private readonly TextBox lot = Ui.Input();
    private readonly ComboBox instrument = new(); private readonly TextBox analyst = Ui.Input(Environment.UserName); private readonly TextBox notes = Ui.Input();
    public QualityControlRecord? Result { get; private set; }

    public QualityControlWindow(IReadOnlyList<InstrumentRecord> instruments)
    {
        Title = "Record QC result"; Width = 600; Height = 750; WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Ui.Canvas; FlowDirection = FlowDirection.LeftToRight; FontFamily = new System.Windows.Media.FontFamily("Segoe UI");
        foreach (var item in TestCatalog.All) test.Items.Add(new ComboBoxItem { Content = $"{item.Name} - {item.Method}", Tag = item.Id });
        test.SelectedIndex = 0; test.SelectionChanged += (_, _) => RefreshFields();
        instrument.Items.Add("Not recorded"); foreach (var item in instruments) instrument.Items.Add(item.InstrumentId); instrument.SelectedIndex = 0;
        var body = new StackPanel { Margin = new Thickness(20) }; body.Children.Add(Ui.Text("Record quality-control result", 18, Ui.Ink, FontWeights.Bold));
        body.Children.Add(Ui.FormField("Test", test)); body.Children.Add(Ui.FormField("Property", field)); body.Children.Add(Ui.FormField("Measured result", result)); body.Children.Add(Ui.FormField("Assigned target", target)); body.Children.Add(Ui.FormField("Lower control limit", lower)); body.Children.Add(Ui.FormField("Upper control limit", upper)); body.Children.Add(Ui.FormField("Control material", material)); body.Children.Add(Ui.FormField("Material lot", lot)); body.Children.Add(Ui.FormField("Instrument ID", instrument)); body.Children.Add(Ui.FormField("Analyst", analyst)); body.Children.Add(Ui.FormField("Notes", notes));
        body.Children.Add(Ui.Notice("Limits", "Enter target and control limits from the approved laboratory QC plan. The app does not calculate acceptance criteria.", "warning"));
        var save = Ui.Button("Save QC result", true); save.Margin = new Thickness(0, 10, 6, 0); save.Click += (_, _) =>
        {
            if (field.SelectedItem is not ComboBoxItem fieldChoice || !Try(result.Text, out var measured) || !Try(target.Text, out var assigned) || !Try(lower.Text, out var lcl) || !Try(upper.Text, out var ucl) || lcl > assigned || assigned > ucl || string.IsNullOrWhiteSpace(material.Text) || string.IsNullOrWhiteSpace(lot.Text))
            { MessageBox.Show(this, "Enter a valid result, target, ordered control limits, material, and lot.", "Check QC entry", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            Result = new QualityControlRecord { TestId = (test.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "", FieldKey = fieldChoice.Tag?.ToString() ?? "", Result = measured, Target = assigned, LowerControlLimit = lcl, UpperControlLimit = ucl, MaterialName = material.Text.Trim(), Lot = lot.Text.Trim(), InstrumentId = instrument.SelectedItem?.ToString() == "Not recorded" ? "" : instrument.SelectedItem?.ToString() ?? "", Analyst = analyst.Text.Trim(), Notes = notes.Text.Trim() };
            DialogResult = true; Close();
        };
        var cancel = Ui.Button("Cancel"); cancel.Click += (_, _) => { DialogResult = false; Close(); };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal }; buttons.Children.Add(save); buttons.Children.Add(cancel); body.Children.Add(buttons); RefreshFields();
        Content = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private void RefreshFields()
    {
        field.Items.Clear();
        if (test.SelectedItem is not ComboBoxItem { Tag: string id }) return;
        foreach (var item in TestCatalog.Get(id).Fields) field.Items.Add(new ComboBoxItem { Content = $"{item.Label} ({item.Unit})", Tag = item.Key });
        if (field.Items.Count > 0) field.SelectedIndex = 0;
    }
    private static bool Try(string value, out double number) => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && double.IsFinite(number);
}

internal sealed class LabTaskWindow : Window
{
    private readonly TextBox title = Ui.Input(); private readonly TextBox description = Ui.Input(); private readonly DatePicker due = new();
    private readonly ComboBox sample = new(); private readonly ComboBox assignee = new(); private readonly ComboBox priority = new(); private readonly LabTaskRecord? original;
    public LabTaskRecord? Result { get; private set; }

    public LabTaskWindow(IReadOnlyList<SampleRecord> samples, IReadOnlyList<WindowsUserRole> users, LabTaskRecord? task)
    {
        original = task; Title = "Follow-up task"; Width = 570; Height = 620; WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Ui.Canvas; FlowDirection = FlowDirection.LeftToRight; FontFamily = new System.Windows.Media.FontFamily("Segoe UI");
        sample.Items.Add(new ComboBoxItem { Content = "No linked sample", Tag = "" }); foreach (var item in samples) sample.Items.Add(new ComboBoxItem { Content = $"{item.SampleId} · {SampleTypes.NameOf(item.TypeId)}", Tag = item.Key.ToString() }); sample.SelectedIndex = 0;
        assignee.Items.Add("Unassigned"); foreach (var user in users) assignee.Items.Add(user.WindowsAccount); assignee.SelectedItem = Environment.UserName; if (assignee.SelectedIndex < 0) assignee.SelectedIndex = 0;
        foreach (var value in new[] { "Low", "Normal", "High", "Urgent" }) priority.Items.Add(value); priority.SelectedItem = "Normal";
        description.AcceptsReturn = true; description.Height = 86; description.TextWrapping = TextWrapping.Wrap; description.VerticalContentAlignment = VerticalAlignment.Top;
        var body = new StackPanel { Margin = new Thickness(20) }; body.Children.Add(Ui.Text("Create follow-up task", 18, Ui.Ink, FontWeights.Bold)); body.Children.Add(Ui.FormField("Task title *", title)); body.Children.Add(Ui.FormField("Description", description)); body.Children.Add(Ui.FormField("Linked sample", sample)); body.Children.Add(Ui.FormField("Due date", due)); body.Children.Add(Ui.FormField("Assigned Windows account", assignee)); body.Children.Add(Ui.FormField("Priority", priority));
        var save = Ui.Button("Save task", true); save.Margin = new Thickness(0, 10, 6, 0); save.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(title.Text)) { MessageBox.Show(this, "Enter a task title.", "Task title required", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            Guid? sampleKey = (sample.SelectedItem as ComboBoxItem)?.Tag is string keyText && Guid.TryParse(keyText, out var key) ? key : null;
            Result = new LabTaskRecord { Key = task?.Key ?? Guid.NewGuid(), SampleKey = sampleKey, Title = title.Text.Trim(), Description = description.Text.Trim(), DueAt = due.SelectedDate, AssignedTo = assignee.SelectedItem?.ToString() ?? "", Priority = priority.SelectedItem?.ToString() ?? "Normal", Status = task?.Status ?? "Open", CreatedAt = task?.CreatedAt ?? DateTime.Now };
            DialogResult = true; Close();
        };
        var cancel = Ui.Button("Cancel"); cancel.Click += (_, _) => { DialogResult = false; Close(); };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal }; buttons.Children.Add(save); buttons.Children.Add(cancel); body.Children.Add(buttons);
        if (task is not null)
        {
            title.Text = task.Title; description.Text = task.Description; due.SelectedDate = task.DueAt; assignee.SelectedItem = task.AssignedTo; priority.SelectedItem = task.Priority;
            if (task.SampleKey is not null) sample.SelectedItem = sample.Items.Cast<ComboBoxItem>().FirstOrDefault(x => x.Tag?.ToString() == task.SampleKey.Value.ToString()) ?? sample.Items[0];
        }
        Content = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }
}

internal sealed class WindowsRoleWindow : Window
{
    private readonly TextBox account = Ui.Input(); private readonly TextBox display = Ui.Input(); private readonly ComboBox role = new();
    public WindowsUserRole? Result { get; private set; }
    public WindowsRoleWindow(WindowsUserRole? original, string activeAccount)
    {
        Title = "Map Windows account"; Width = 520; Height = 410; WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Ui.Canvas; FlowDirection = FlowDirection.LeftToRight; FontFamily = new System.Windows.Media.FontFamily("Segoe UI");
        foreach (var item in new[] { "Administrator", "Reviewer", "Analyst" }) role.Items.Add(item); role.SelectedItem = original?.Role ?? "Analyst";
        var body = new StackPanel { Margin = new Thickness(20) }; body.Children.Add(Ui.Text(Title, 18, Ui.Ink, FontWeights.Bold)); body.Children.Add(Ui.Text("Use the exact account name reported by Windows; for example DOMAIN\\username.", 9, Ui.Muted));
        body.Children.Add(Ui.FormField("Windows account *", account)); body.Children.Add(Ui.FormField("Display name *", display)); body.Children.Add(Ui.FormField("Role", role));
        var save = Ui.Button("Save role", true); save.Margin = new Thickness(0, 10, 6, 0); save.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(account.Text) || string.IsNullOrWhiteSpace(display.Text)) { MessageBox.Show(this, "Enter a Windows account and display name.", "Required fields", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            Result = new WindowsUserRole { WindowsAccount = account.Text.Trim(), DisplayName = display.Text.Trim(), Role = role.SelectedItem?.ToString() ?? "Analyst" }; DialogResult = true; Close();
        };
        var cancel = Ui.Button("Cancel"); cancel.Click += (_, _) => { DialogResult = false; Close(); };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal }; buttons.Children.Add(save); buttons.Children.Add(cancel); body.Children.Add(buttons);
        if (original is not null) { account.Text = original.WindowsAccount; display.Text = original.DisplayName; }
        else { account.Text = activeAccount; display.Text = activeAccount; }
        Content = body;
    }
}

