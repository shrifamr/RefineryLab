using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace RefineryLab.Desktop;

internal sealed class CustodyEventWindow : Window
{
    private readonly TextBox from = Ui.Input();
    private readonly TextBox to = Ui.Input();
    private readonly TextBox condition = Ui.Input();
    private readonly TextBox notes = Ui.Input();
    private readonly ComboBox action = new();
    private readonly string actor;
    public ChainCustodyEvent? Result { get; private set; }

    public CustodyEventWindow(SampleCustodyRecord custody, string actor)
    {
        this.actor = actor;
        Title = "Record chain-of-custody event"; Width = 560; Height = 530; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Ui.Canvas; FlowDirection = FlowDirection.LeftToRight; FontFamily = new FontFamily("Segoe UI");
        foreach (var item in new[] { "Transferred", "Storage check", "Condition observation", "Aliquot created", "Returned to storage", "Other" }) action.Items.Add(item);
        action.SelectedIndex = 0; from.Text = custody.StorageLocation;
        notes.AcceptsReturn = true; notes.Height = 70; notes.TextWrapping = TextWrapping.Wrap; notes.VerticalContentAlignment = VerticalAlignment.Top;
        var body = new StackPanel { Margin = new Thickness(20) };
        body.Children.Add(Ui.Text("Record a custody event", 18, Ui.Ink, FontWeights.Bold));
        body.Children.Add(Ui.Text($"Actor is taken from the mapped Windows account: {actor}", 9, Ui.Muted));
        body.Children.Add(Ui.FormField("Event", action)); body.Children.Add(Ui.FormField("From location", from)); body.Children.Add(Ui.FormField("To location", to)); body.Children.Add(Ui.FormField("Observed condition", condition)); body.Children.Add(Ui.FormField("Notes", notes));
        var save = Ui.Button("Save custody event", true); save.Margin = new Thickness(0, 9, 6, 0); save.Click += (_, _) =>
        {
            if (action.SelectedItem is null) return;
            Result = new ChainCustodyEvent { At = DateTime.Now, Actor = this.actor, Action = action.SelectedItem.ToString() ?? "Other", FromLocation = from.Text.Trim(), ToLocation = to.Text.Trim(), Condition = condition.Text.Trim(), Notes = notes.Text.Trim() };
            DialogResult = true; Close();
        };
        var cancel = Ui.Button("Cancel"); cancel.Click += (_, _) => { DialogResult = false; Close(); };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal }; buttons.Children.Add(save); buttons.Children.Add(cancel); body.Children.Add(buttons);
        Content = body;
    }
}

