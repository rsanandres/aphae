using System;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    /// <summary>An episode in the set it opens in, and ways to run one through.</summary>
    public static class EpisodeStage
    {
        /// <summary>The longest an episode can be in steps, with room to spare. More than this is stuck.</summary>
        const int TooManySteps = (int)(15 * 60 / Episode.StepMinutes);

        public static Simulation Set(int seed, string set = null) =>
            PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load(set ?? EpisodeData.Load().set), seed);

        public static Episode New(int seed, EpisodeData data = null, IProducerDesk desk = null) => new Episode(Set(seed), data, desk);

        /// <summary>Step until something is true, going past every card but the choice and the last one.</summary>
        public static void Until(Episode episode, Func<bool> done, string what)
        {
            for (int guard = 0; !done(); guard++)
            {
                Assert.Less(guard, TooManySteps, $"seed {episode.Sim.Seed} never got to: {what} (now {episode.Sim.Clock.TimeString}, {episode.Phase})");
                if (episode.Card == null)
                    episode.Step();
                else if (episode.Card.Kind != EpisodeCardKind.Choice && episode.Card.Kind != EpisodeCardKind.Wrap)
                    episode.Answer(0);
                else
                    Assert.Fail($"seed {episode.Sim.Seed}: the {episode.Card.Kind} card came before: {what}");
            }
        }

        public static bool AtChoice(Episode episode) => episode.Card?.Kind == EpisodeCardKind.Choice;
        public static bool AtWrap(Episode episode) => episode.Card?.Kind == EpisodeCardKind.Wrap;

        /// <summary>From the start to the wrap card with one choice made.</summary>
        public static Episode Play(Episode episode, EpisodeChoice choice)
        {
            Until(episode, () => AtChoice(episode) || AtWrap(episode), "the choice");
            if (AtWrap(episode))
                return episode;
            episode.Answer((int)choice - 1);
            Until(episode, () => AtWrap(episode), "the wrap");
            return episode;
        }
    }
}
