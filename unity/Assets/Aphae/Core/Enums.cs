namespace Aphae.Core
{
    public enum NeedType
    {
        Energy,
        Hunger,
        Social,
        Productivity,
        Health,
    }

    public enum AgentState
    {
        Idle,
        Deciding,
        Walking,
        Interacting,
        Talking,
    }

    public enum ActionType
    {
        Idle,
        Wander,
        GoToObject,
        TalkToAgent,
    }

    public static class NeedTypes
    {
        public static readonly NeedType[] All =
        {
            NeedType.Energy, NeedType.Hunger, NeedType.Social, NeedType.Productivity, NeedType.Health,
        };

        /// <summary>The four needs that drive decisions (Health is derived from them).</summary>
        public static readonly NeedType[] Core =
        {
            NeedType.Energy, NeedType.Hunger, NeedType.Social, NeedType.Productivity,
        };

        public static string Name(NeedType need)
        {
            switch (need)
            {
                case NeedType.Energy: return "energy";
                case NeedType.Hunger: return "hunger";
                case NeedType.Social: return "social";
                case NeedType.Productivity: return "productivity";
                case NeedType.Health: return "health";
                default: return "unknown";
            }
        }
    }
}
