using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FootRace.Core;

namespace FootRace
{
    /// <summary>One rule the host can change.</summary>
    public sealed class Dial
    {
        public readonly string Id, Name, Unit;
        public readonly float Low, High, Step, Usual;
        /// <summary>The words for each value, if it's one of a few rather than an amount. Or null.</summary>
        public readonly string[] Choices;
        /// <summary>Just on or off.</summary>
        public bool IsSwitch => Unit == null && Choices == null;

        public Dial(string id, string name, float low, float high, float step, float usual, string unit, string[] choices = null)
        {
            Choices = choices;
            Id = id; Name = name; Low = low; High = high; Step = step; Usual = usual; Unit = unit;
        }

        public static Dial Switch(string id, string name) => new Dial(id, name, 0, 1, 1, 1, null);

        public static Dial Choice(string id, string name, params string[] choices) => new Dial(id, name, 0, choices.Length - 1, 1, 0, null, choices);

        public string Describe(float value) => Choices != null ? Choices[(int)Math.Clamp(value, 0, Choices.Length - 1)] : IsSwitch ? value > 0 ? "On" : "Off" : value.ToString("0.#", CultureInfo.InvariantCulture) + Unit;
    }

    /// <summary>What a race needs to know about the host's rules.</summary>
    public sealed class RaceRules
    {
        public bool Boxes = true, Dogs = true, Dummies = true;
        public double BoxGap = 5; // seconds until a box is back
        /// <summary>Dummies someone has passed use pick-ups on them.</summary>
        public bool FightBack;
        public IReadOnlyList<ItemDef> Items = Loot.All;
    }

    /// <summary>
    /// Everything the host chooses before a match: which courses, the rules, and how often boxes give each pick-up.
    /// Only what differs from usual is kept, so changing a usual value later reaches old saves. Fields are public so it can be saved as JSON.
    /// </summary>
    [Serializable]
    public sealed class MatchSetup
    {
        [Serializable]
        public sealed class Change
        {
            public string Id;
            public float Value;
        }

        public const float MostWeight = 50; // of a pick-up's chance slider

        // Speed and jumping don't go below normal, because the courses are only known to be finishable from there up.
        public static readonly IReadOnlyList<Dial> Dials = new[]
        {
            Dial.Choice("view", "View", ViewRules.Names),
            new Dial("speed", "Run speed", 100, 200, 10, 100, "%"),
            new Dial("jump", "Jump height", 100, 200, 10, 100, "%"),
            new Dial("health", "Health", 50, 300, 25, 100, "%"),
            new Dial("heal", "Healing speed", 50, 300, 25, 100, "%"),
            new Dial("shove", "Smack strength", 50, 300, 25, 100, "%"),
            new Dial("respawn", "Respawn time", 50, 200, 25, 100, "%"),
            Dial.Switch("upgrades", "Upgrades between courses"),
            Dial.Switch("boxes", "Pick-up boxes"),
            new Dial("box_gap", "Box return time", 1, 30, 1, 5, " s"),
            new Dial("slots", "Pick-ups carried", 1, 3, 1, 1, ""),
            Dial.Switch("dogs", "Dogs"),
            Dial.Switch("dummies", "Practice dummies"),
            new Dial("fight_back", "Dummies use curses on you", 0, 1, 1, 0, null),
        };

        /// <summary>Course ids, easiest first once tidied. That's always the order they're played in.</summary>
        public List<string> Courses = new List<string>();
        public List<Change> Changes = new List<Change>();
        /// <summary>Which set of maps the courses were picked from. Old saves don't say.</summary>
        public int Maps;

        public const int MapsNow = 3; // raise it when the maps change so much that everyone should see the new ones, and best times should start again

        public static MatchSetup Usual(IEnumerable<SectionDef> library) =>
            new MatchSetup { Courses = UsualCourses(library), Maps = MapsNow };

        private const int UsualCount = 5;

        /// <summary>From the easiest to the hardest in even steps.</summary>
        private static List<string> UsualCourses(IEnumerable<SectionDef> library)
        {
            var all = InOrder(library).Select(s => s.Id).ToList();
            return Enumerable.Range(0, UsualCount).Select(i => all[i * (all.Count - 1) / (UsualCount - 1)]).Distinct().ToList();
        }

        /// <summary>Courses by their hidden ratings, so a match gets harder as it goes on. The same on every computer.</summary>
        public static IEnumerable<SectionDef> InOrder(IEnumerable<SectionDef> courses) => courses.OrderBy(s => s.Rating).ThenBy(s => s.Id, StringComparer.Ordinal);

        // ---------- Rules ----------

        public float this[Dial dial]
        {
            get => Math.Clamp(Find(dial.Id) ?? dial.Usual, dial.Low, dial.High);
            set => Set(dial.Id, Math.Clamp(value, dial.Low, dial.High), dial.Usual);
        }

        /// <summary>How often a box gives this to whoever is in the lead, or far behind, compared with other pick-ups. Runners in between get a mix.</summary>
        public float Weight(ItemDef item, bool last) => Math.Clamp(Find(Key(item, last)) ?? UsualWeight(item, last), 0, MostWeight);

        public void SetWeight(ItemDef item, bool last, float weight) => Set(Key(item, last), Math.Clamp(weight, 0, MostWeight), UsualWeight(item, last));

        /// <summary>The same as a share of all pick-ups, 0 to 1.</summary>
        public float Chance(ItemDef item, bool last)
        {
            float all = Loot.All.Sum(i => Weight(i, last));
            return all <= 0 ? 0 : Weight(item, last) / all;
        }

        public bool IsCustom(Dial dial) => Find(dial.Id) != null;
        public bool IsCustom(ItemDef item, bool last) => Find(Key(item, last)) != null;
        public bool HasCustomRules => Changes.Count > 0;

        /// <summary>The changed rules in words, for the pause menu.</summary>
        public List<string> CustomRules()
        {
            var said = Dials.Where(IsCustom).Select(d => $"{d.Name}: {d.Describe(this[d])}").ToList();
            if (Loot.All.Any(i => IsCustom(i, false) || IsCustom(i, true))) said.Add("Pick-up chances changed");
            return said;
        }

        /// <summary>The host's rules, and whatever upgrades this runner has on top.</summary>
        public CharacterStats Stats(IEnumerable<UpgradeDef> upgrades = null)
        {
            float More(string id) => Value(id) / 100 - 1;
            return CharacterStats.From(new[]
            {
                new UpgradeDef("host_rules", "Host's rules", "", Rarity.Common, 1, Ability.None, (Stat.MoveSpeed, More("speed")), (Stat.JumpHeight, More("jump")),
                    (Stat.MaxHealth, More("health")), (Stat.HealRate, More("heal")), (Stat.ShoveForce, More("shove")), (Stat.RespawnTime, More("respawn")),
                    (Stat.ItemSlots, Value("slots") - 1))
            }.Concat(upgrades ?? Enumerable.Empty<UpgradeDef>()));
        }

        /// <summary>Best times only count with the usual rules. Whether there are upgrades makes no difference to someone without any, and nor does the view.</summary>
        public bool KeepsBestTimes => Changes.All(c => c.Id is "upgrades" or "view");

        public ViewRule View => (ViewRule)(int)Value("view");

        public bool HasUpgrades => Value("upgrades") > 0;

        /// <summary>The upgrades that do something under these rules. Nobody shoves someone who's racing alone, for one, and shoves have no cooldown to shorten.</summary>
        public IReadOnlyList<UpgradeDef> Upgrades(bool alone)
        {
            bool boxes = Value("boxes") > 0, dogs = Value("dogs") > 0, targets = !alone || dogs || Value("dummies") > 0;
            bool Works(UpgradeDef u) => u.Effects.Count == 0 && u.Ability != Ability.FullCircleShove || u.Ability == Ability.FullCircleShove && targets || u.Effects.Keys.Any(s =>
                s == Stat.ItemSlots || s == Stat.FreeUse ? boxes : s == Stat.BiteDamage ? dogs : s == Stat.ShoveResist ? !alone :
                s == Stat.ShoveForce || s == Stat.ShoveRange ? targets : s != Stat.ShoveCooldown);
            return UpgradeCatalog.All.Where(Works).ToList();
        }

        public RaceRules Rules() => new RaceRules
        {
            Boxes = Value("boxes") > 0, Dogs = Value("dogs") > 0, Dummies = Value("dummies") > 0, FightBack = Value("fight_back") > 0, BoxGap = Value("box_gap"),
            Items = Loot.All.Select(i => new ItemDef(i.Id, i.Name, i.Description, Weight(i, false), Weight(i, true))).ToList()
        };

        private float Value(string id) => this[Dials.First(d => d.Id == id)];
        private static string Key(ItemDef item, bool last) => (last ? "last:" : "first:") + item.Id;
        private static float UsualWeight(ItemDef item, bool last) => (float)(last ? item.LastPlaceWeight : item.FirstPlaceWeight);
        private float? Find(string id) => Changes.FirstOrDefault(c => c.Id == id)?.Value;

        private void Set(string id, float value, float usual)
        {
            Changes.RemoveAll(c => c.Id == id);
            if (value != usual) Changes.Add(new Change { Id = id, Value = value });
        }

        // ---------- Courses ----------

        /// <summary>A few courses by luck, spread from easy to hard: one from each fifth of the list.</summary>
        public void Surprise(IEnumerable<SectionDef> library, Rng rng)
        {
            var all = InOrder(library).Select(s => s.Id).ToList();
            int count = Math.Min(UsualCount, all.Count);
            Courses = Enumerable.Range(0, count).Select(i =>
            {
                int from = i * all.Count / count, to = (i + 1) * all.Count / count;
                return all[from + rng.NextInt(to - from)];
            }).ToList();
        }

        /// <summary>For a setup from last time. If there have been new maps since, it starts from the usual courses again, but keeps the rules.</summary>
        public void CatchUp(IReadOnlyList<SectionDef> library)
        {
            if (Maps != MapsNow) Courses = UsualCourses(library);
            Maps = MapsNow;
            Tidy(library);
        }

        /// <summary>Forgets courses that no longer exist or are listed twice, and puts the rest in order. If none of them exist any more, it's back to the usual ones.</summary>
        public void Tidy(IReadOnlyList<SectionDef> library)
        {
            bool any = Courses.Count > 0;
            Courses = InOrder(library.Where(s => Courses.Contains(s.Id))).Select(s => s.Id).ToList();
            if (any && Courses.Count == 0) Courses = UsualCourses(library);
        }
    }

    /// <summary>A match being played alone: the courses from easiest to hardest, how long each took, and the upgrades picked between them.</summary>
    public sealed class MatchRun
    {
        // With nobody to finish behind, offers are as good as those of whoever comes in the middle.
        private const int MiddlePlace = 2, MiddleOf = 3;

        public readonly IReadOnlyList<SectionDef> Courses;
        public readonly List<float> Times = new List<float>();
        public readonly Kit Kit = new Kit();

        private readonly Rng _rng;
        private readonly IReadOnlyList<UpgradeDef> _pool; // null with upgrades off

        public MatchRun(MatchSetup setup, IReadOnlyList<SectionDef> library, Rng rng)
        {
            var courses = MatchSetup.InOrder(setup.Courses.Select(id => library.First(s => s.Id == id))).ToList();
            if (courses.Count == 0) throw new ArgumentException("A match needs at least one course.");
            Courses = courses;
            _rng = rng;
            _pool = setup.HasUpgrades ? setup.Upgrades(true) : null;
        }

        /// <summary>The course being played, or just finished.</summary>
        public int At { get; private set; }
        public SectionDef Current => Courses[At];
        public bool IsLast => At == Courses.Count - 1;
        public bool IsOver => Times.Count == Courses.Count;
        public float Total => Times.Sum();

        /// <summary>Only the first time through a course counts. There's an upgrade to pick afterwards, unless it was the last.</summary>
        public void Finish(float seconds)
        {
            if (Times.Count != At) return;
            Times.Add(seconds);
            if (_pool != null && !IsLast) Kit.Deal(_rng, MiddlePlace, MiddleOf, _pool);
        }

        public void Next()
        {
            if (Times.Count <= At || IsLast || Kit.CanChoose) throw new InvalidOperationException("The next course can't start yet.");
            At++;
        }
    }
}
