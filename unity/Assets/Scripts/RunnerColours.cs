using UnityEngine;

namespace FootRace
{
    /// <summary>What someone's shirt, place in the room and mark on the course are coloured. The same ones as the browser version.</summary>
    public static class RunnerColours
    {
        private static readonly string[] All = { "#e6194b", "#3cb44b", "#ffe119", "#4363d8", "#f58231", "#911eb4", "#46f0f0", "#f032e6" };

        public static int Count => All.Length;
        public static Color Get(int which) => ColorUtility.TryParseHtmlString(All[((which % All.Length) + All.Length) % All.Length], out var c) ? c : Color.white;
    }
}
