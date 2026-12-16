using System.Collections.Generic;
using System.Linq;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>People who walk up to each other in a ring, one after the next, never arrive. Somebody has to stop.</summary>
    public class RingTests
    {
        const float Frame = 1f / 60f;

        static Simulation Still(string set)
        {
            var sim = set == "office" ? new Simulation(1) : PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load(set), 1);
            sim.EarlySocialHook = false;
            sim.Brain = _ => Decision.Idle;
            return sim;
        }

        static bool IsAfter(AgentSim who, AgentSim whom) =>
            who.State == AgentState.Walking && who.Action == ActionType.TalkToAgent && who.TargetAgent == whom;

        // Everyone stays where they are however much they walk, so nobody gets to anybody.
        static void OnTheSpot(Simulation sim, float minutes, System.Action each)
        {
            var spots = sim.Agents.ToDictionary(a => a, a => a.Position);
            for (int i = 0; i < minutes * 60; i++)
            {
                foreach (var spot in spots)
                    spot.Key.Position = spot.Value;
                sim.Tick(Frame);
                each();
            }
        }

        [Test]
        public void InARingOneOfThemStopsAndWaitsForWhoeverIsAfterThem([Values("studio", "velvet", "office")] string set)
        {
            var sim = Still(set);
            AgentSim a = sim.Agents[0], b = sim.Agents[1], c = sim.Agents[2];
            // Left to think, they would all set off after the same person again.
            var after = new Dictionary<AgentSim, AgentSim> { [a] = b, [b] = c, [c] = a };
            foreach (var pair in after)
                pair.Key.Execute(Decision.TalkTo(pair.Value));
            sim.Brain = who => after.TryGetValue(who, out var whom) ? Decision.TalkTo(whom) : Decision.Idle;
            OnTheSpot(sim, Config.RingGiveUpAfter - 1f, () => Assert.IsTrue(after.All(p => IsAfter(p.Key, p.Value)), "not before the time is up"));
            OnTheSpot(sim, 2f, () => { });
            Assert.AreEqual(AgentState.Idle, a.State, "one of them stops");
            Assert.IsTrue(IsAfter(b, c) && IsAfter(c, a), "and only one");
            OnTheSpot(sim, 40f, () => Assert.AreEqual(AgentState.Idle, a.State, "they wait for the one who is after them"));
            bool talking = false;
            sim.Conversations.Started += _ => talking = true;
            for (int i = 0; i < 20 * 60 && !talking; i++)
                sim.Tick(Frame);
            Assert.IsTrue(talking, "with one of them standing still, somebody gets to somebody");
        }

        [Test]
        public void SomeoneAfterAPersonWhoIsNotInARingKeepsGoing()
        {
            var sim = Still("studio");
            AgentSim a = sim.Agents[0], b = sim.Agents[1];
            a.Execute(Decision.TalkTo(b));
            OnTheSpot(sim, Config.RingGiveUpAfter * 2f, () => Assert.IsTrue(IsAfter(a, b)));
        }

        /// <summary>On these two days three of them went after each other until 22:00, and nobody else got a word in.</summary>
        [Test]
        public void AnEpisodeDoesNotGoQuietBecauseOfARing([Values(4117, 4122)] int seed)
        {
            var episode = EpisodePacing.WithMoves(seed);
            var since = new Dictionary<AgentSim, float>();
            float longest = 0f, spoke = episode.Sim.Clock.GameMinutes, quiet = 0f;
            episode.Sim.Conversations.LineSpoken += (_, __, ___, ____, _____, ______) => spoke = episode.Sim.Clock.GameMinutes;
            episode.Sim.Clock.TimeTick += _ =>
            {
                float now = episode.Sim.Clock.GameMinutes;
                quiet = Mathf.Max(quiet, now - spoke);
                foreach (var agent in episode.Sim.Agents)
                {
                    if (!IsAfter(agent, agent.TargetAgent))
                        since.Remove(agent);
                    else if (since.TryGetValue(agent, out float start))
                        longest = Mathf.Max(longest, now - start);
                    else
                        since[agent] = now;
                }
            };
            EpisodeStage.Play(episode, EpisodeChoice.Bury);
            Assert.Less(longest, Config.RingGiveUpAfter + 10f, "somebody never stopped walking after someone");
            Assert.Less(quiet, 120f, "nobody said a word for too long");
        }
    }
}
