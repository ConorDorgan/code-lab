using UnityEngine;

namespace FootRace
{
    /// <summary>What the player last chose for arenas and first person, kept on this computer.</summary>
    public static class ArenaPrefs
    {
        /// <summary>Degrees across a 16:9 screen in first person.</summary>
        public static float View { get => PlayerPrefs.GetFloat("First Person View", Eyes.UsualView); set => PlayerPrefs.SetFloat("First Person View", value); }
        public static bool HeadBob { get => On("Head Bob", true); set => Keep("Head Bob", value); }
        /// <summary>Shows how much each hit took.</summary>
        public static bool Numbers { get => On("Damage Numbers", true); set => Keep("Damage Numbers", value); }
        public static bool FirstPerson { get => On("Arena First Person", true); set => Keep("Arena First Person", value); }
        public static bool FirstPersonCourses { get => On("Course First Person", false); set => Keep("Course First Person", value); }

        public static ArenaSetup Setup
        {
            get
            {
                string saved = PlayerPrefs.GetString("Arena Setup", "");
                return saved.Length > 0 ? JsonUtility.FromJson<ArenaSetup>(saved) : new ArenaSetup();
            }
            set => PlayerPrefs.SetString("Arena Setup", JsonUtility.ToJson(value));
        }

        /// <summary>Which of the kept loadouts they come with.</summary>
        public static int InUse { get => Mathf.Clamp(PlayerPrefs.GetInt("Loadout In Use", 0), 0, FootRace.Loadout.Kept - 1); set => PlayerPrefs.SetInt("Loadout In Use", value); }
        public static Loadout Loadout => LoadoutAt(InUse);
        public static Loadout LoadoutAt(int at) => FootRace.Loadout.Read(PlayerPrefs.GetString("Loadout " + at, "")) ?? FootRace.Loadout.Usual[at];
        public static void Keep(int at, Loadout loadout) => PlayerPrefs.SetString("Loadout " + at, loadout.ToString());

        private static bool On(string name, bool usual) => PlayerPrefs.GetInt(name, usual ? 1 : 0) > 0;
        private static void Keep(string name, bool on) => PlayerPrefs.SetInt(name, on ? 1 : 0);
    }
}
