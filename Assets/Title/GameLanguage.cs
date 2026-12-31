using UnityEngine;

namespace UQM.Title
{
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class GameLanguage
    {
        // Independent of the uncommitted settings in Setup.
        const string Preference = "UQM.Language";
        static bool? russian;
        public static bool Russian => russian ??= PlayerPrefs.GetString(Preference, "en") == "ru";
        public static string Text(string english, string russian) => Russian ? russian : english;

        public static void Select(bool useRussian)
        {
            if (useRussian == Russian) return;
            russian = useRussian;
            PlayerPrefs.SetString(Preference, useRussian ? "ru" : "en");
            PlayerPrefs.Save();
        }
    }
}
