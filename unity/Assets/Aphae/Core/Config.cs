namespace Aphae.Core
{
    /// <summary>
    /// Global configuration. Values mirror autoloads/config.gd in the Godot
    /// project; distances and speeds are in world pixels (16 per tile).
    /// </summary>
    public static class Config
    {
        // Needs
        public const float NeedMax = 100f;
        public const float NeedCriticalThreshold = 20f;

        /// <summary>Need lost per game minute, before personality multipliers.</summary>
        public static float NeedDecayBase(NeedType need)
        {
            switch (need)
            {
                case NeedType.Energy: return 0.15f;
                case NeedType.Hunger: return 0.1f;
                case NeedType.Social: return 0.08f;
                case NeedType.Productivity: return 0.12f;
                case NeedType.Health: return 0.02f;
                default: return 0.05f;
            }
        }

        // Agent
        public const float AgentMoveSpeed = 40f;      // pixels per second at 1x
        public const float AgentThinkInterval = 5f;   // game-scaled seconds between think ticks
        public const float AgentSenseRadius = 200f;   // pixels: who counts as nearby
        public const float AgentArriveDistance = 4f;  // pixels: close enough to a target
        public const float RingGiveUpAfter = 20f;    // game minutes of walking up to someone, before a ring of people doing that is broken
        public const float AgentRadius = 6f;          // pixels: how much room an agent needs
        public const float TalkDistance = 18f;        // pixels: how close two agents stand to talk
        public const float ObjectApproach = 16f;      // pixels: from an object's centre to where its user stands
        public const float WanderRange = 80f;         // pixels either side of the agent
        public const int MaxAgentsDesktop = 3;

        // Tiles and camera
        public const int TileSize = 16;
        public const int ViewWidth = 320;   // world pixels visible at the default zoom
        public const int ViewHeight = 180;

        // Office: fits the 320x180 view with a 10px margin on every side.
        public const float OfficeMargin = 10f;
        public const float DesktopOfficeWidth = 300f;
        public const float DesktopOfficeHeight = 160f;

        // Conversation
        public const int ConversationTurns = 4;             // exchanges per conversation
        public const float ConversationLineDuration = 3f;   // seconds each line stays up
        public const float ConversationLineGap = 0.5f;      // pause before the next line
    }
}
