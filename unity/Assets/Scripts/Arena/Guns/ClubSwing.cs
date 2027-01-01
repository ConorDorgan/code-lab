using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// How a fist holds a club, the same through the player's own eyes and from outside. The arm leads: the handle runs slantwise across the palm, so the club
    /// goes on much the way the forearm does, and the club only tips as far from there as a wrist bends.
    /// </summary>
    internal static class ClubSwing
    {
        private const float Slant = 48; // degrees between the club and the forearm with the wrist straight: 90 less the tip of hold_club in guns.py
        private const float Bends = 14; // and how far the wrist goes either way from that

        /// <summary>Turns a club, whose handle runs along its own up, until an arm pointing this way could hold it. wanted is how it would be turned if wrists were ball joints.</summary>
        public static Quaternion Held(Quaternion wanted, Vector3 arm)
        {
            var club = wanted * Vector3.up;
            float angle = Vector3.Angle(arm, club), fits = Mathf.Clamp(angle, Slant - Bends, Slant + Bends);
            var round = Vector3.Cross(arm, club);
            if (round.sqrMagnitude < 1e-6f) round = Vector3.Cross(arm, wanted * Vector3.forward);
            return Quaternion.AngleAxis(fits - angle, round) * wanted;
        }

        /// <summary>How far round the handle the fist goes, from the club, so that its knuckles are in line with the arm.</summary>
        public static Quaternion Fist(Quaternion club, Vector3 arm)
        {
            var way = Quaternion.Inverse(club) * arm;
            return Quaternion.Euler(0, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 0);
        }
    }
}
