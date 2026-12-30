using System.Collections.Generic;
using System.Linq;
using FootRace.Core;

namespace FootRace
{
    /// <summary>The upgrades someone has picked during a match, and the ones they can choose from right now.</summary>
    public sealed class Kit
    {
        public readonly List<UpgradeDef> Has = new List<UpgradeDef>();
        /// <summary>Pick one with Take. Null when there's nothing to pick.</summary>
        public IReadOnlyList<UpgradeDef> Offer { get; private set; }
        /// <summary>What was taken from the last offer, or null while it's still open.</summary>
        public UpgradeDef Took { get; private set; }

        public bool CanChoose => Offer != null;
        public int Count(UpgradeDef upgrade) => Has.Count(u => u.Id == upgrade.Id);

        /// <summary>place is where they finished out of count: the further back, the rarer the offer.</summary>
        public void Deal(Rng rng, int place, int count, IReadOnlyList<UpgradeDef> pool)
        {
            var offer = UpgradeDraft.Roll(rng, place, count, Has, pool);
            Offer = offer.Count > 0 ? offer : null;
            Took = null;
        }

        /// <summary>False if there's no such upgrade to take.</summary>
        public bool Take(int index)
        {
            if (Offer == null || index < 0 || index >= Offer.Count) return false;
            Has.Add(Took = Offer[index]);
            Offer = null;
            return true;
        }

        /// <summary>Too late to pick.</summary>
        public void Close() => Offer = null;
    }
}
