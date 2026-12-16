using System.IO;
using System.Windows;
using System.Windows.Media;

namespace StudioForLiteDBPro;

public partial class MainWindow
{
    // Theme

    private void DarkTheme_Click(object sender, RoutedEventArgs e)
    {
        ApplyTheme(DarkThemeMenuItem.IsChecked);

        try
        {
            ThemePreferences.SaveDarkTheme(DarkThemeMenuItem.IsChecked);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusText.Text = "Theme changed, but the preference could not be saved.";
        }
    }

    private static void ApplyTheme(bool dark)
    {
        SetThemeBrush("AppBackground", dark ? "#111827" : "#F1F5F9");
        SetThemeBrush("Surface", dark ? "#1F2937" : "#FFFFFF");
        SetThemeBrush("ControlSurface", dark ? "#273449" : "#F8FAFC");
        SetThemeBrush("PrimaryText", dark ? "#E5E7EB" : "#1F2937");
        SetThemeBrush("MutedText", dark ? "#AAB8C8" : "#475569");
        SetThemeBrush("HeadingText", dark ? "#93C5FD" : "#1E3A5F");
        SetThemeBrush("Divider", dark ? "#374151" : "#CBD5E1");
        SetThemeBrush("Selection", dark ? "#334155" : "#E2E8F0");
        SetThemeBrush("DocumentSelection", dark ? "#1D4ED8" : "#BFDBFE");
        SetThemeBrush("DocumentSelectionText", dark ? "#FFFFFF" : "#172554");
        SetThemeBrush("ReadOnlyAccent", dark ? "#FBBF24" : "#B45309");
    }

    private static void SetThemeBrush(string key, string color)
        => Application.Current.Resources[key] =
            new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
}
