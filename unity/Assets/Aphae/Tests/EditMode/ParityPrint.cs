using System;
using System.Linq;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    /// <summary>Prints the hashes the same-seed test keeps. Run it on an unmodified main, never on a branch that changes the sim.</summary>
    public class ParityPrint
    {
        [Test, Explicit("Prints baselines. Run it by name, on main.")]
        public void PrintBaselines()
        {
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("APHAE_PARITY_SEEDS"), out int n) ? n : 6;
            foreach (int seed in Enumerable.Range(1, seeds))
            {
                string Set(string id) => ParityTrace.OfDays(PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load(id), seed), 4);
                var choice = (EpisodeChoice)((seed - 1) % 3 + 1);
                Console.WriteLine($"PARITY {seed} studio={Set("studio")} velvet={Set("velvet")} arcade={Set("arcade")} pool={Set("pool")} story_room={Set("story_room")} office={ParityTrace.OfDays(new Simulation(seed), 4)} {choice}={ParityTrace.OfEpisode(seed, choice)}");
            }
        }
    }
}
