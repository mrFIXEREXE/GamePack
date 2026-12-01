using System.Globalization;
using System.Windows;
using System.Windows.Data;
using GamePack.Core.Enums;
using Microsoft.Win32;

namespace GamePack.App.Services;

public static class ThemeManager
{
    public static void ApplyTheme(AppThemeMode mode)
    {
        var effective = mode == AppThemeMode.System ? DetectWindowsTheme() : mode;
        var uri = effective == AppThemeMode.Light
            ? new Uri("Themes/LightTheme.xaml", UriKind.Relative)
            : new Uri("Themes/DarkTheme.xaml", UriKind.Relative);

        var dictionaries = System.Windows.Application.Current.Resources.MergedDictionaries;
        if (dictionaries.Count > 0)
        {
            dictionaries[0] = new ResourceDictionary { Source = uri };
        }
        else
        {
            dictionaries.Add(new ResourceDictionary { Source = uri });
        }
    }

    private static AppThemeMode DetectWindowsTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int val && val == 1)
            {
                return AppThemeMode.Light;
            }
        }
        catch
        {
            // Default to dark if registry lookup fails.
        }
        return AppThemeMode.Dark;
    }
}

public static class ByteFormatter
{
    public static string Format(long? bytes)
    {
        if (!bytes.HasValue) return "Unknown";
        double size = bytes.Value;
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        int idx = 0;
        while (size >= 1024 && idx < units.Length - 1)
        {
            size /= 1024;
            idx++;
        }
        return $"{size:0.##} {units[idx]}";
    }
}

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool flag = value is bool b && b;
        if (parameter is string s && s.Equals("Invert", StringComparison.OrdinalIgnoreCase))
        {
            flag = !flag;
        }
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class BytesToStringConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value switch
        {
            long l => ByteFormatter.Format(l),
            int i => ByteFormatter.Format(i),
            _ => "Unknown"
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
