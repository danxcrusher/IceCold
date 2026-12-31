namespace SnowRoyale
{
    /// <summary>The numbers are saved on the player's device, so new ones go at the end.</summary>
    public enum GameMode { Online, Solo, Quick, Practice }

    /// <summary>What is different in each way to play. Online matches always use the full rules.</summary>
    public readonly struct ModeRules
    {
        public readonly int Bots;
        /// <summary>How many steps of the storm are already over when the match begins.</summary>
        public readonly int StormSteps;
        /// <summary>Everybody starts this close to the middle, in metres. Zero is the whole map.</summary>
        public readonly float Area;
        /// <summary>No storm, and the bots do not shoot.</summary>
        public readonly bool Peaceful;

        ModeRules(int bots, int stormSteps, float area, bool peaceful)
        {
            Bots = bots;
            StormSteps = stormSteps;
            Area = area;
            Peaceful = peaceful;
        }

        /// <param name="bots">The normal number of bots, set on MatchManager.</param>
        public static ModeRules Of(GameMode mode, int bots) => mode switch
        {
            GameMode.Quick => new ModeRules(11, 2, 80f, false),
            GameMode.Practice => new ModeRules(8, 0, 45f, true),
            _ => new ModeRules(bots, 0, 0f, false),
        };
    }
}
