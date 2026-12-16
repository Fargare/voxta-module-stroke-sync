using System.Globalization;
using System.Runtime.InteropServices;

namespace Voxta.Modules.StrokeSync.Configuration;

/// <summary>
/// The language the person reads, as two letters. Voxta runs with the invariant culture and its profile has no
/// language, so ask Windows.
/// </summary>
public static class SystemLanguage
{
    public static string Current
    {
        get
        {
            try
            {
                var culture = OperatingSystem.IsWindows()
                    ? CultureInfo.GetCultureInfo(GetUserDefaultUILanguage())
                    : CultureInfo.InstalledUICulture;
                return culture.TwoLetterISOLanguageName;
            }
            catch (CultureNotFoundException)
            {
                return "en";
            }
        }
    }

    [DllImport("kernel32.dll")]
    private static extern ushort GetUserDefaultUILanguage();
}
