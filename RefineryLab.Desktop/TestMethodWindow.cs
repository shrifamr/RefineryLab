using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace RefineryLab.Desktop;

public sealed class TestMethodWindow : Window
{
    public TestMethodWindow(TestDefinition test)
    {
        Title = $"{test.Name} | Test Method"; Width = 650; Height = 720; MinWidth = 560; MinHeight = 590;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Ui.Canvas; FlowDirection = FlowDirection.LeftToRight; FontFamily = new FontFamily("Segoe UI");
        var root = new DockPanel { Margin = new Thickness(22) };
        var close = Ui.Button("Close"); close.Click += (_, _) => Close(); close.HorizontalAlignment = HorizontalAlignment.Left; DockPanel.SetDock(close, Dock.Bottom); root.Children.Add(close);
        var content = new StackPanel();
        content.Children.Add(Ui.Text("METHOD BRIEF", 9, Ui.Teal, FontWeights.SemiBold));
        content.Children.Add(Ui.Text(test.Name, 19, Ui.Ink, FontWeights.Bold));
        content.Children.Add(new TextBlock { Text = test.Method, FontFamily = new FontFamily("Manrope"), FontSize = 10, Foreground = Ui.Muted, FlowDirection = FlowDirection.LeftToRight, TextAlignment = TextAlignment.Right, Margin = new Thickness(0, 2, 0, 11) });
        content.Children.Add(Ui.Card(Section("Test purpose", test.Purpose), 13));
        content.Children.Add(Ui.Card(Section("Measurement principle", test.Principle), 13));
        var steps = new StackPanel(); steps.Children.Add(Ui.Text("High-level workflow", 11, Ui.Ink, FontWeights.SemiBold));
        for (var i = 0; i < test.Steps.Count; i++)
        {
            var line = new Grid { Margin = new Thickness(0, 5, 0, 0) }; line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); line.ColumnDefinitions.Add(new ColumnDefinition());
            var number = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(7), Background = Ui.Brush("#E8F5F0"), Child = new TextBlock { Text = (i + 1).ToString(), Foreground = Ui.Teal, FontSize = 9, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            var text = Ui.Text(test.Steps[i], 9, Ui.Muted); text.Margin = new Thickness(8, 0, 0, 0); Grid.SetColumn(text, 1); line.Children.Add(number); line.Children.Add(text); steps.Children.Add(line);
        }
        content.Children.Add(Ui.Card(steps, 13));
        content.Children.Add(Ui.Card(Section("Interpretation and follow-up", test.FollowUp ?? "Compare the result with the approved stream specification. If it differs, verify the sample and method before deciding on next steps."), 13));
        content.Children.Add(Ui.Notice("Method and safety notice", $"{test.Caution}\n\nThis summary does not replace the controlled standard method or laboratory SOP. Follow the current laboratory revision, safety procedures, and applicable SDS.", "warning"));
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = content };
        root.Children.Add(scroll); Content = root;
    }

    private static StackPanel Section(string title, string body)
    {
        var stack = new StackPanel(); stack.Children.Add(Ui.Text(title, 11, Ui.Ink, FontWeights.SemiBold)); stack.Children.Add(Ui.Text(body, 9, Ui.Muted)); return stack;
    }
}
