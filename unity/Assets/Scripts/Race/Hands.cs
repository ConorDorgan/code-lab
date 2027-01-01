using System.Collections.Generic;
using System.Linq;
using FootRace.Core;

namespace FootRace
{
    /// <summary>A pick-up someone is carrying, and how much of it is left.</summary>
    public sealed class Carried
    {
        public readonly ItemDef Item;
        public readonly HeldWeapon Weapon; // null for anything that isn't one

        public Carried(ItemDef item)
        {
            Item = item;
            var weapon = DrawRules.Find(item.Id);
            if (weapon != null) Weapon = new HeldWeapon(weapon);
        }

        public int Uses => Weapon?.Shots ?? 1;
    }

    /// <summary>What the player is holding, and using it. HeldItems in core has the same pockets, but doesn't count shots.</summary>
    public sealed class Hands
    {
        public Carried InHand { get; private set; }
        public IReadOnlyList<Carried> Pocket => _pocket;
        public WeaponDef Weapon => InHand?.Weapon?.Weapon;
        /// <summary>How far back the bow or spear is being held, 0 to 1.</summary>
        public float Drawn { get; private set; }
        /// <summary>There's an arrow on the string or a spear in the hand.</summary>
        public bool IsLoaded => InHand?.Weapon != null && InHand.Uses > 0 && _race.Run.Time >= InHand.Weapon.ReadyAt && !(DrawRules.IsSpear(Weapon) && _race.Shots.RopeOf(_race.You) != null);

        private readonly Race _race;
        private readonly List<Carried> _pocket = new List<Carried>();
        private Carried _draws; // what Drawn is about
        private const double SpentTime = 0.8;
        private double _spentAt = double.NegativeInfinity; // used up, so clicking again soon gives an empty click, not a lasso nobody meant to throw

        /// <summary>Nothing in hand, and not just now.</summary>
        public bool IsEmpty => InHand == null && _race.Run.Time - _spentAt > SpentTime;

        public Hands(Race race)
        {
            _race = race;
            race.You.Dropped += Lose;
        }

        /// <summary>Goes in an empty hand, then an empty pocket. With no room it replaces what's in hand.</summary>
        public void Give(ItemDef item)
        {
            var got = new Carried(item);
            bool pocketed = InHand != null && _pocket.Count + 1 < _race.You.Motor.Stats.ItemSlots;
            if (pocketed) _pocket.Add(got); else InHand = got;
            _race.Show.Note(item.Name, DrawRules.Words(item) + (pocketed ? " Press Q to switch to it." : ""));
        }

        public void Switch()
        {
            if (_pocket.Count == 0) return;
            _pocket.Add(InHand);
            InHand = _pocket[0];
            _pocket.RemoveAt(0);
        }

        private void Lose()
        {
            InHand = _pocket.FirstOrDefault();
            if (InHand != null) _pocket.RemoveAt(0);
        }

        private bool CanUse
        {
            get
            {
                var you = _race.You;
                var state = you.Motor.State;
                return !you.Gone && !you.IsRiding && !you.Motor.IsStunned && you.Effects.Frozen <= 0 && (state == RunnerState.Normal || state == RunnerState.WallRunning);
            }
        }

        /// <summary>Draws the bow or winds up the spear while the button is held, and shoots when it's let go. Anything that takes their hands away stops it.</summary>
        public void Step(bool held)
        {
            if (!DrawRules.Draws(Weapon) || _draws != InHand || !IsLoaded || !CanUse || _race.You.IsSwinging || _race.Lassos.Yours != null)
            {
                Drawn = 0;
                _draws = InHand;
                return;
            }
            if (held)
            {
                if (Drawn == 0) _race.Show.Sound(DrawRules.IsSpear(Weapon) ? "spear_wind" : "bow_draw");
                Drawn = System.Math.Min(1, Drawn + (float)CourseRun.Tick / DrawRules.Time(Weapon));
                return;
            }
            float drawn = Drawn;
            Drawn = 0;
            if (drawn >= DrawRules.Least) Shoot(DrawRules.At(Weapon, drawn));
        }

        /// <summary>Lets it down without shooting, for when a menu opens.</summary>
        public void Relax() => Drawn = 0;

        public void Use()
        {
            if (InHand == null)
            {
                _race.Show.Sound("empty_click");
                return;
            }
            if (!CanUse || DrawRules.Draws(Weapon)) return;
            if (InHand.Weapon != null)
            {
                Shoot(Weapon);
                return;
            }
            if (!_race.Pickups.Use(InHand.Item.Id)) return;
            if (!Lucky()) Lose();
            if (InHand == null) _spentAt = _race.Run.Time;
        }

        private void Shoot(WeaponDef w)
        {
            if (!InHand.Weapon.TryUse(_race.Run.Time)) return;
            _race.You.Face(_race.Looking);
            _race.Show.Fired(w.Id);
            _race.Shots.Fire(_race.You, w, _race.Aim.Point(), _race.Aim.Steady);
            if (Lucky()) InHand.Weapon.Refund();
            if (InHand.Uses <= 0) Lose();
            if (InHand == null) _spentAt = _race.Run.Time;
        }

        /// <summary>A Lucky Clover sometimes makes a use free.</summary>
        private bool Lucky()
        {
            if (!_race.You.Motor.Stats.UseIsFree(_race.Rng)) return false;
            _race.Show.Note("Lucky!", "Your clover made that one free.");
            return true;
        }
    }
}
