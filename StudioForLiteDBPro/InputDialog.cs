using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace StudioForLiteDBPro;

internal static class InputDialog
{
    public static string? Show(string prompt, string title)
    {
        var window = new Window
        {
            Title = title,
            Icon = new BitmapImage(new Uri("pack://application:,,,/Assets/StudioForLitDBPro.png")),
            Width = 400,
            Height = 160,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize
        };
        window.SetResourceReference(Control.BackgroundProperty, "AppBackground");
        window.SetResourceReference(Control.ForegroundProperty, "PrimaryText");

        var input = new TextBox { Margin = new Thickness(0, 8, 0, 10) };
        var okButton = new Button { Content = "OK", IsDefault = true, Width = 80 };
        var cancelButton = new Button { Content = "Cancel", IsCancel = true, Width = 80 };

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        buttons.Children.Add(okButton);
        buttons.Children.Add(cancelButton);

        var body = new StackPanel();
        body.Children.Add(new TextBlock { Text = prompt });
        body.Children.Add(input);

        var layout = new DockPanel { Margin = new Thickness(12) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        layout.Children.Add(buttons);
        layout.Children.Add(body);
        window.Content = layout;

        okButton.Click += (_, _) => window.DialogResult = true;
        return window.ShowDialog() == true ? input.Text : null;
    }
}
