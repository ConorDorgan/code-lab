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
        public IReadOnlyList<ItemDef> Items = ItemCatalog.All;
    }

    /// <summary>
    /// Everything the host chooses before a match: which courses in what order, the rules, and how often boxes give each pick-up.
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
        };

        /// <summary>Course ids, in the order they're played.</summary>
        public List<string> Courses = new List<string>();
        public bool RandomOrder;
        public List<Change> Changes = new List<Change>();

        public static MatchSetup Usual(IEnumerable<SectionDef> library) =>
            new MatchSetup { Courses = library.Where(s => s.Difficulty == 1).Select(s => s.Id).ToList() };

        // ---------- Rules ----------

        public float this[Dial dial]
        {
            get => Math.Clamp(Find(dial.Id) ?? dial.Usual, dial.Low, dial.High);
            set => Set(dial.Id, Math.Clamp(value, dial.Low, dial.High), dial.Usual);
        }

        /// <summary>How often a box gives this to whoever is first or last, compared with other pick-ups. Runners in between get a mix.</summary>
        public float Weight(ItemDef item, bool last) => Math.Clamp(Find(Key(item, last)) ?? UsualWeight(item, last), 0, MostWeight);

        public void SetWeight(ItemDef item, bool last, float weight) => Set(Key(item, last), Math.Clamp(weight, 0, MostWeight), UsualWeight(item, last));

        /// <summary>The same as a share of all pick-ups, 0 to 1.</summary>
        public float Chance(ItemDef item, bool last)
        {
            float all = ItemCatalog.All.Sum(i => Weight(i, last));
            return all <= 0 ? 0 : Weight(item, last) / all;
        }

        public bool IsCustom(Dial dial) => Find(dial.Id) != null;
        public bool IsCustom(ItemDef item, bool last) => Find(Key(item, last)) != null;
        public bool HasCustomRules => Changes.Count > 0;

        /// <summary>The changed rules in words, for the pause menu.</summary>
        public List<string> CustomRules()
        {
            var said = Dials.Where(IsCustom).Select(d => $"{d.Name}: {d.Describe(this[d])}").ToList();
            if (ItemCatalog.All.Any(i => IsCustom(i, false) || IsCustom(i, true))) said.Add("Pick-up chances changed");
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
            Boxes = Value("boxes") > 0, Dogs = Value("dogs") > 0, Dummies = Value("dummies") > 0, BoxGap = Value("box_gap"),
            Items = ItemCatalog.All.Select(i => new ItemDef(i.Id, i.Name, i.Description, Weight(i, false), Weight(i, true))).ToList()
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

        /// <summary>Puts a course at a place in the running order, moving it if it's already there.</summary>
        public void Put(string course, int place)
        {
            int was = Courses.IndexOf(course);
            if (was >= 0) Courses.RemoveAt(was);
            Courses.Insert(Math.Clamp(place, 0, Courses.Count), course);
        }

        /// <summary>Forgets courses that no longer exist, or are listed twice.</summary>
        public void Tidy(IEnumerable<SectionDef> library)
        {
            var known = new HashSet<string>(library.Select(s => s.Id));
            Courses = Courses.Where(known.Contains).Distinct().ToList();
        }
    }

    /// <summary>A match being played alone: the courses in order, how long each took, and the upgrades picked between them.</summary>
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
            var courses = setup.Courses.Select(id => library.First(s => s.Id == id)).ToList();
            if (courses.Count == 0) throw new ArgumentException("A match needs at least one course.");
            if (setup.RandomOrder)
                for (int i = courses.Count - 1; i > 0; i--)
                {
                    int other = rng.NextInt(i + 1);
                    (courses[i], courses[other]) = (courses[other], courses[i]);
                }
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
