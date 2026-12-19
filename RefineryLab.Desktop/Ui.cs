using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace RefineryLab.Desktop;

public static class Ui
{
    public static readonly Brush Ink = Brush("#172B3B");
    public static readonly Brush Muted = Brush("#71818D");
    public static readonly Brush Line = Brush("#E5EBED");
    public static readonly Brush Teal = Brush("#168F78");
    public static readonly Brush Canvas = Brush("#F3F6F7");

    public static SolidColorBrush Brush(string color) => new((Color)ColorConverter.ConvertFromString(color)!);
    public static TextBlock Text(string content, double size = 12, Brush? color = null, FontWeight? weight = null) => new()
    {
        Text = content, FontSize = size, Foreground = color ?? Ink, FontWeight = weight ?? FontWeights.Normal,
        TextWrapping = TextWrapping.Wrap, LineHeight = size * 1.7
    };

    public static Border Card(UIElement child, double padding = 18) => new()
    {
        Background = Brushes.White, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
        Padding = new Thickness(padding), Child = child, Margin = new Thickness(0, 0, 0, 12)
    };

    public static Button Button(string label, bool primary = false, RoutedEventHandler? click = null)
    {
        var button = new Button
        {
            Content = label, Padding = new Thickness(13, 8, 13, 8), MinHeight = 36,
            Background = primary ? Teal : Brushes.White,
            Foreground = primary ? Brushes.White : Brush("#526674"),
            BorderBrush = primary ? Teal : Brush("#E3E9EB"),
            BorderThickness = primary ? new Thickness(0) : new Thickness(1),
            FontSize = 11, FontWeight = FontWeights.SemiBold
        };
        if (click is not null) button.Click += click;
        return button;
    }

    public static TextBox Input(string value = "", string? placeholder = null, double width = double.NaN)
    {
        var input = new TextBox { Text = value, MinHeight = 34, Padding = new Thickness(9, 6, 9, 6), BorderBrush = Brush("#DDE5E8"), Background = Brush("#FCFDFD"), FontSize = 11 };
        if (!double.IsNaN(width)) input.Width = width;
        if (placeholder is not null) input.ToolTip = placeholder;
        return input;
    }

    public static StackPanel Page(string eyebrow, string title, string subtitle)
    {
        var page = new StackPanel { Margin = new Thickness(30, 24, 30, 26) };
        page.Children.Add(Text(eyebrow.ToUpperInvariant(), 9, Teal, FontWeights.SemiBold));
        page.Children.Add(Text(title, 23, Ink, FontWeights.Bold));
        page.Children.Add(Text(subtitle, 11, Muted));
        page.Children.Add(new Border { Height = 18, Opacity = 0 });
        return page;
    }

    public static StackPanel TitleBlock(string title, string subtitle)
    {
        var stack = new StackPanel();
        stack.Children.Add(Text(title, 13, Ink, FontWeights.SemiBold));
        stack.Children.Add(Text(subtitle, 9, Muted));
        return stack;
    }

    public static Border Badge(string label, ReviewState state)
    {
        var color = Brush(DecisionEngine.StateColor(state));
        return new Border { Background = Brush(DecisionEngine.StateColor(state) switch { "#288467" => "#E8F5EF", "#BB554D" => "#FCECEA", "#B27820" => "#FFF3DF", "#4D82B7" => "#EDF4FB", _ => "#F1F4F5" }), CornerRadius = new CornerRadius(12), Padding = new Thickness(9, 3, 9, 3), Child = new TextBlock { Text = label, Foreground = color, FontSize = 9, FontWeight = FontWeights.SemiBold } };
    }

    public static FrameworkElement StatCard(string label, string value, string note, string icon, string tone)
    {
        var panel = new Grid();
        panel.ColumnDefinitions.Add(new ColumnDefinition());
        panel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var copy = new StackPanel();
        copy.Children.Add(Text(label, 9, Muted));
        copy.Children.Add(new TextBlock { Text = value, FontFamily = new FontFamily("Manrope"), FontSize = 25, FontWeight = FontWeights.Bold, Foreground = Ink, Margin = new Thickness(0, 3, 0, 0), FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left });
        copy.Children.Add(Text(note, 8, Brush("#97A5AE")));
        panel.Children.Add(copy);
        var iconBorder = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(10), Background = Brush(tone), Child = new TextBlock { Text = icon, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Teal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        Grid.SetColumn(iconBorder, 1); panel.Children.Add(iconBorder);
        return Card(panel, 14);
    }

    public static Grid FormField(string label, Control control, string? hint = null)
    {
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        if (hint is not null) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var title = Text(label, 9, Brush("#637681"), FontWeights.SemiBold); title.Margin = new Thickness(0, 0, 0, 5); grid.Children.Add(title);
        Grid.SetRow(control, 1); grid.Children.Add(control);
        if (hint is not null) { var help = Text(hint, 8, Muted); help.Margin = new Thickness(0, 4, 0, 0); Grid.SetRow(help, 2); grid.Children.Add(help); }
        return grid;
    }

    public static FrameworkElement Divider() => new Border { Height = 1, Background = Line, Margin = new Thickness(0, 11, 0, 11) };

    public static FrameworkElement Notice(string title, string body, string tone = "info")
    {
        var palette = tone switch
        {
            "danger" => ("#FCECEA", "#BC554D"),
            "warning" => ("#FFF5E6", "#A87420"),
            "success" => ("#E9F5EF", "#2B896C"),
            _ => ("#EEF5F8", "#4A8196")
        };
        var box = new StackPanel();
        box.Children.Add(Text(title, 10, Brush(palette.Item2), FontWeights.SemiBold));
        box.Children.Add(Text(body, 9, Muted));
        return new Border { Background = Brush(palette.Item1), CornerRadius = new CornerRadius(8), Padding = new Thickness(11), Margin = new Thickness(0, 0, 0, 8), Child = box };
    }
}
