namespace Aphae.Core
{
    /// <summary>
    /// One visit to the confession booth: an opening line, then the
    /// admission. It counts (<see cref="Said"/>) only when the admission has
    /// been said to the end with the agent still in the booth.
    /// </summary>
    public sealed class Confession
    {
        public const float OpenerSeconds = 4f;
        public const float AdmissionSeconds = 8f;

        public AgentSim Agent { get; }
        public OfficeObject Booth { get; }
        /// <summary>The secret being admitted, or null when it is a memory.</summary>
        public Secret Secret { get; }
        /// <summary>The memory being admitted, or null when it is a secret.</summary>
        public Memory Memory { get; }
        /// <summary>What they came to say. For the booth only: show it when they say it, not before.</summary>
        public string Text { get; internal set; }
        public BoothQuestion Question { get; internal set; }
        internal WitnessBeat Evidence;
        internal ProducerOutcome Reply;
        /// <summary>The admission is being spoken, or has been.</summary>
        public bool Speaking { get; internal set; }
        /// <summary>The admission was said to the end, in the booth.</summary>
        public bool Said { get; internal set; }
        /// <summary>When it was said, in game minutes.</summary>
        public float Minutes { get; internal set; }

        public float SecondsLeft => Timer;
        internal float Timer = OpenerSeconds;

        internal Confession(AgentSim agent, OfficeObject booth, Secret secret, Memory memory, string text)
        {
            Agent = agent;
            Booth = booth;
            Secret = secret;
            Memory = memory;
            Text = text;
        }
    }
}
