using System.IO;

namespace StudioForLiteDBPro;

internal static class ThemePreferences
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "StudioForLiteDBPro", "theme.txt");

    public static bool LoadDarkTheme()
    {
        try { return File.ReadAllText(FilePath).Trim().Equals("dark", StringComparison.OrdinalIgnoreCase); }
        catch (IOException) { return true; }
        catch (UnauthorizedAccessException) { return true; }
    }

    public static void SaveDarkTheme(bool dark)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, dark ? "dark" : "light");
    }
}
