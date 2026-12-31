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
            var weapon = WeaponCatalog.All.FirstOrDefault(w => w.Id == item.Id);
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
        /// <summary>Who the rope spear is locked on to.</summary>
        public Racer Lock { get; private set; }

        private readonly Race _race;
        private readonly List<Carried> _pocket = new List<Carried>();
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
            _race.Show.Note(item.Name, item.Description + (pocketed ? " Press Q to switch to it." : ""));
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

        public void Step()
        {
            var w = Weapon;
            if (w == null || w.LockDegrees <= 0 || !_race.Aim.Active) { Lock = null; return; }
            var (eye, way) = _race.Aim.View(_race.You.Position);
            var others = _race.Seen().Where(r => !(r is DogBody)).ToList(); // ropes don't grab dogs
            var found = WeaponRules.FindLock(w, _race.You.Body, eye, way, others.Select(r => r.Body), Lock?.Body, _race.Run.Time, _race.Run.Clear);
            Lock = others.FirstOrDefault(r => r.Body == found);
        }

        public void Use()
        {
            var you = _race.You;
            if (InHand == null)
            {
                _race.Show.Sound("empty_click");
                return;
            }
            var state = you.Motor.State;
            if (you.Gone || you.Motor.IsStunned || you.Effects.Frozen > 0 || (state != RunnerState.Normal && state != RunnerState.WallRunning)) return;
            if (InHand.Weapon == null)
            {
                if (!_race.Pickups.Use(InHand.Item.Id)) return;
                if (!Lucky()) Lose();
            }
            else
            {
                if (!Fire()) return;
                if (Lucky()) InHand.Weapon.Refund();
                if (InHand.Uses <= 0) Lose();
            }
            if (InHand == null) _spentAt = _race.Run.Time;
        }

        /// <summary>A Lucky Clover sometimes makes a use free.</summary>
        private bool Lucky()
        {
            if (!_race.You.Motor.Stats.UseIsFree(_race.Rng)) return false;
            _race.Show.Note("Lucky!", "Your clover made that one free.");
            return true;
        }

        private bool Fire()
        {
            var w = Weapon;
            if (w.LockDegrees > 0 && Lock == null)
            {
                _race.Show.Sound("empty_click");
                return false;
            }
            if (!InHand.Weapon.TryUse(_race.Run.Time)) return false;
            _race.You.Face(_race.Looking);
            _race.Show.Fired(w.Id);
            _race.Shots.Fire(_race.You, w, Lock != null ? WeaponRules.Middle(Lock.Body) : _race.Aim.Point(), _race.Aim.Steady, Lock);
            return true;
        }
    }
}
