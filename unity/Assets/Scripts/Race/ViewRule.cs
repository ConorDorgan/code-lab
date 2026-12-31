namespace FootRace
{
    /// <summary>Whose eyes a game is seen through. The host can leave it to each player, or make it the same for everyone.</summary>
    public enum ViewRule { Either, First, Third }

    public static class ViewRules
    {
        public static readonly string[] Names = { "Either", "First person", "Third person" };

        /// <summary>liked is whether this player would rather have first person, which counts if it's up to them.</summary>
        public static bool IsFirst(this ViewRule rule, bool liked) => rule == ViewRule.First || rule == ViewRule.Either && liked;

        /// <summary>For whoever tries to change it when they can't.</summary>
        public static string Only(this ViewRule rule) => Names[(int)rule] + " only";
    }
}
