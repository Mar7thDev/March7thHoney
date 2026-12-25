using System.Globalization;
using March7thHoney.Internationalization;

namespace March7thHoney.Util;

public static class UtilTools
{
    public static string GetCurrentLanguage()
    {
        var culture = CultureInfo.CurrentUICulture.Name;
        // Without ICU, as on Android, the runtime knows only the invariant culture; LANG still names the language.
        if (culture.Length == 0)
            culture = (Environment.GetEnvironmentVariable("LANG") ?? "").Split('.')[0].Replace('_', '-');
        return LanguageCodes.FromCulture(culture);
    }
}