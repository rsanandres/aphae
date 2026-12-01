using System.Collections.Generic;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    public class BrainTests
    {
        const float Frame = 1f / 60f;

        static Simulation NewSim(int seed = 21) => new Simulation(seed) { EarlySocialHook = false };

        [Test]
        public void AHungryAgentGoesForCoffee()
        {
            var sim = NewSim();
            var bob = sim.AgentNamed("Bob");
            bob.Needs.Set(NeedType.Hunger, 30f);
            var decision = new HeuristicBrain(sim).Decide(bob);
            Assert.AreEqual(ActionType.GoToObject, decision.Action);
            Assert.AreEqual("coffee_machine", decision.Object.Type);
        }

        [Test]
        public void ATiredAgentRestsOnTheCouch()
        {
            var sim = NewSim();
            // Alice is an extravert, so the couch is her first choice. Bob the introvert
            // would prefer a bed; the office has none, so he falls back to the couch too.
            foreach (string name in new[] { "Alice", "Bob" })
            {
                var agent = sim.AgentNamed(name);
                agent.Needs.Set(NeedType.Energy, 25f);
                var decision = new HeuristicBrain(sim).Decide(agent);
                Assert.AreEqual("couch", decision.Object?.Type, name);
                agent.Needs.Set(NeedType.Energy, 100f);
            }
        }

        [Test]
        public void BehindOnWorkMeansTheNearestFreeDesk()
        {
            var sim = NewSim();
            var alice = sim.AgentNamed("Alice"); // at (90,120): desk one is nearer
            alice.Needs.Set(NeedType.Productivity, 40f);
            var brain = new HeuristicBrain(sim);
            Assert.AreSame(sim.Office.Objects[0], brain.Decide(alice).Object);

            sim.Office.Objects[0].Occupy("someone else");
            Assert.AreSame(sim.Office.Objects[1], brain.Decide(alice).Object, "the taken desk is skipped");

            sim.Office.Objects[1].Occupy("another");
            Assert.AreEqual(ActionType.Wander, brain.Decide(alice).Action, "no free desk: wander and look again later");
        }

        [Test]
        public void ALonelyAgentSeeksSomeoneOut()
        {
            var sim = NewSim();
            var clara = sim.AgentNamed("Clara");
            clara.Needs.Set(NeedType.Social, 30f);
            var decision = new HeuristicBrain(sim).Decide(clara);
            Assert.AreEqual(ActionType.TalkToAgent, decision.Action);
            Assert.AreNotSame(clara, decision.Agent);
        }

        [Test]
        public void WithCalmNeedsPersonalityDecides()
        {
            var sim = NewSim(77);
            var brain = new HeuristicBrain(sim);
            var counts = new Dictionary<string, Dictionary<ActionType, int>>();
            foreach (var agent in sim.Agents)
            {
                counts[agent.Name] = new Dictionary<ActionType, int>();
                for (int i = 0; i < 400; i++)
                {
                    var decision = brain.Decide(agent);
                    counts[agent.Name].TryGetValue(decision.Action, out int n);
                    counts[agent.Name][decision.Action] = n + 1;
                    if (decision.Action == ActionType.GoToObject)
                        Assert.AreEqual("desk", decision.Object.Type, "the only thing worth doing with calm needs is work");
                }
            }
            int Count(string name, ActionType action) => counts[name].TryGetValue(action, out int n) ? n : 0;

            // Alice (extraversion 0.7) chats far more than Bob (0.3).
            Assert.Greater(Count("Alice", ActionType.TalkToAgent), Count("Bob", ActionType.TalkToAgent) + 40);
            // Only the conscientious (Alice, 0.9) sit down to work unprompted.
            Assert.AreEqual(0, Count("Bob", ActionType.GoToObject));
            Assert.AreEqual(0, Count("Clara", ActionType.GoToObject));
            // Alice's chat chance (40%) covers her work window (roll under 35%), as in the Godot brain.
            Assert.AreEqual(0, Count("Alice", ActionType.GoToObject));
            Assert.Greater(Count("Bob", ActionType.Idle), 100);
        }

        [Test]
        public void TheDayOpensWithEachAgentSeekingTheirOpposite()
        {
            var sim = new Simulation(5);
            var started = new List<(string who, string target)>();
            sim.ActionStarted += (agent, decision) =>
            {
                if (decision.Action == ActionType.TalkToAgent)
                    started.Add((agent.Name, decision.Agent.Name));
            };
            for (int i = 0; i < 60 * 6; i++) // six seconds: the first think tick
                sim.Tick(Frame);
            Assert.AreEqual(1, started.Count);
            Assert.AreEqual("Alice", started[0].who);
            // Alice's most different colleague is Clara (very open, anxious, less organised).
            Assert.AreEqual("Clara", started[0].target);
        }

        [Test]
        public void OverAWorkingDayEveryoneUsesTheOfficeAndNobodyRunsDry()
        {
            var sim = new Simulation(2024);
            var used = new Dictionary<string, int>();
            sim.InteractionFinished += (agent, _) =>
            {
                used.TryGetValue(agent.Name, out int n);
                used[agent.Name] = n + 1;
            };
            sim.Clock.SetSpeed(3);
            for (int i = 0; i < 60 * 200; i++) // ten game hours at 3x: 08:00 to 18:00
                sim.Tick(Frame);

            Assert.GreaterOrEqual(sim.Clock.Hours, 17);
            foreach (var agent in sim.Agents)
            {
                Assert.IsTrue(used.ContainsKey(agent.Name), agent.Name + " never used anything");
                foreach (var need in NeedTypes.Core)
                    Assert.Greater(agent.Needs.Get(need), 5f, $"{agent.Name}'s {NeedTypes.Name(need)} ran dry");
            }
        }
    }
}
