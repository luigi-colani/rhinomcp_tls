using System;
using System.Globalization;

namespace RhinoMCPPlugin
{
    /// <summary>
    /// Resolves the plugin dialogs' texts to Rhino's current UI language, falling
    /// back to the OS UI culture, then English. Kept separate from
    /// <see cref="UiStrings"/> so the string tables stay free of any Rhino
    /// dependency (and unit-testable off-Rhino).
    /// </summary>
    internal static class RhinoUiLanguage
    {
        public static UiStrings Strings()
        {
            try
            {
                var culture = CultureInfo.GetCultureInfo(
                    Rhino.ApplicationSettings.AppearanceSettings.LanguageIdentifier);
                return UiStrings.ForCulture(culture);
            }
            catch (Exception)
            {
                return UiStrings.ForCulture(CultureInfo.CurrentUICulture);
            }
        }
    }
}
