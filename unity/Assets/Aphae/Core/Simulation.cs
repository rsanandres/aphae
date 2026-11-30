using System;

namespace Aphae.Core
{
    /// <summary>
    /// The whole office sim, free of scene objects so it can run headless in
    /// tests. Views read from it; they never drive it.
    /// </summary>
    public sealed class Simulation
    {
        public int Seed { get; }
        public Random Rng { get; }
        public GameClock Clock { get; } = new GameClock();

        public Simulation(int seed)
        {
            Seed = seed;
            Rng = new Random(seed);
        }

        /// <summary>Advance the sim by real seconds (scaled by the clock speed).</summary>
        public void Tick(float realDelta)
        {
            Clock.Advance(realDelta);
        }
    }
}
