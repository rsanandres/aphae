using System.Linq;
using System.Text;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>Nobody settles on someone else or on a use point, and nobody gets stuck avoiding it.</summary>
    public class PersonalSpaceTests
    {
        const float Frame = 1f / 60f;
        const int Day = 60 * 1440;

        static void Run(Simulation sim, float seconds)
        {
            int frames = Mathf.RoundToInt(seconds / Frame);
            for (int i = 0; i < frames; i++)
                sim.Tick(Frame);
        }

        static Simulation Quiet()
        {
            var sim = new Simulation(5) { EarlySocialHook = false };
            sim.Brain = _ => Decision.Idle;
            return sim;
        }

        static float Apart(AgentSim a, AgentSim b) => Vector2.Distance(a.Position, b.Position);

        static void AssertSettled(Simulation sim)
        {
            foreach (var agent in sim.Agents)
            {
                Assert.AreEqual(AgentState.Idle, agent.State, agent.Name);
                Assert.IsTrue(sim.Nav.IsWalkable(agent.Position), agent.Name);
                foreach (var obj in sim.Office.Objects)
                    Assert.GreaterOrEqual(Vector2.Distance(agent.Position, obj.UsePoint), PersonalSpace.CrowdedDistance, $"{agent.Name} blocks the {obj.DisplayName}");
                foreach (var other in sim.Agents)
                    if (other != agent)
                        Assert.GreaterOrEqual(Apart(agent, other), PersonalSpace.CrowdedDistance, $"{agent.Name} is on {other.Name}");
            }
        }

        [Test]
        public void AfterACoffeeTheMachineIsFreeForTheNext()
        {
            var sim = Quiet();
            var coffee = sim.Office.Objects.Single(o => o.Type == "coffee_machine");
            AgentSim alice = sim.AgentNamed("Alice"), clara = sim.AgentNamed("Clara");
            alice.Position = coffee.UsePoint;
            alice.Execute(Decision.GoTo(coffee));
            Run(sim, 5.2f);
            Assert.IsNull(alice.UsingObject);
            Run(sim, 1f);
            Assert.AreEqual(AgentState.Idle, alice.State);
            Assert.GreaterOrEqual(Vector2.Distance(alice.Position, coffee.UsePoint), PersonalSpace.CrowdedDistance);

            clara.Execute(Decision.GoTo(coffee));
            Run(sim, 2f);
            Assert.AreSame(coffee, clara.UsingObject);
            Assert.GreaterOrEqual(Apart(alice, clara), PersonalSpace.CrowdedDistance);
        }

        [Test]
        public void WhoeverFindsTheSeatTakenStopsBesideIt()
        {
            var sim = Quiet();
            var desk = sim.Office.Objects[0];
            AgentSim alice = sim.AgentNamed("Alice"), bob = sim.AgentNamed("Bob");
            alice.Position = desk.UsePoint + new Vector2(0f, 10f);
            bob.Position = desk.UsePoint + new Vector2(0f, 40f);
            alice.Execute(Decision.GoTo(desk));
            bob.Execute(Decision.GoTo(desk));
            for (int i = 0; i < 180; i++)
            {
                sim.Tick(Frame);
                if (alice.UsingObject == desk)
                    Assert.GreaterOrEqual(Apart(alice, bob), PersonalSpace.CrowdedDistance, "he never walks into her");
            }
            Assert.AreEqual(AgentState.Idle, bob.State);
        }

        [Test]
        public void PeopleStoppedOnOneSpotSpreadOut()
        {
            var sim = Quiet();
            foreach (var agent in sim.Agents)
                agent.Position = sim.Office.Objects[0].UsePoint;
            Run(sim, 2f);
            AssertSettled(sim);
            var settled = sim.Agents.Select(a => a.Position).ToArray();
            Run(sim, 20f);
            CollectionAssert.AreEqual(settled, sim.Agents.Select(a => a.Position).ToArray(), "and then they stay put");
        }

        [Test]
        public void FurnitureMovedBesideSomeoneGetsItsUsePointBack()
        {
            var sim = Quiet();
            var bob = sim.AgentNamed("Bob");
            bob.Position = new Vector2(160f, 112f);
            Assert.IsTrue(sim.Office.MoveObject(sim.Office.Objects[0], new Vector2(160f, 96f)));
            Run(sim, 1f);
            AssertSettled(sim);
        }

        [Test]
        public void EveryoneStartsWithRoom()
        {
            AssertSettled(new Simulation(1));
            AssertSettled(SecretStage.Five(1));

            var sim = new Simulation(1);
            var bob = sim.AgentNamed("Bob");
            var dave = sim.AddAgent(PersonalityProfile.Load("dave"), bob.Position);
            var emma = sim.AddAgent(PersonalityProfile.Load("emma"), bob.Position);
            AssertSettled(sim);
            Assert.Less(Apart(bob, dave), 40f, "but close to where they were put");
            Assert.Less(Apart(bob, emma), 40f);
        }

        [Test]
        public void SomeoneOnAUsePointIsTalkedToOnceTheyHaveLeftIt()
        {
            var sim = Quiet();
            AgentSim alice = sim.AgentNamed("Alice"), clara = sim.AgentNamed("Clara");
            var coffee = sim.Office.Objects.Single(o => o.Type == "coffee_machine");
            clara.Position = coffee.UsePoint;
            alice.Position = coffee.UsePoint + new Vector2(-17f, 4f);
            alice.Execute(Decision.TalkTo(clara));
            Run(sim, 2f);
            Assert.AreSame(clara, alice.TalkingTo);
            Assert.That(Apart(alice, clara), Is.InRange(PersonalSpace.CrowdedDistance, Config.TalkDistance));
            Assert.GreaterOrEqual(Vector2.Distance(clara.Position, coffee.UsePoint), PersonalSpace.CrowdedDistance);
        }

        [Test]
        public void OverADayNobodySettlesOnAnyoneOrGetsStuck([Values(1, 2, 3)] int seed)
        {
            var sim = SecretStage.Five(seed);
            int talks = 0, uses = 0;
            var asides = sim.Agents.ToDictionary(a => a, _ => 0);
            sim.InteractionStarted += (_, __) => uses++;
            sim.Conversations.Started += c =>
            {
                talks++;
                Assert.That(Apart(c.A, c.B), Is.InRange(PersonalSpace.CrowdedDistance, Config.TalkDistance));
                Vector2 toB = (c.B.Position - c.A.Position).normalized;
                Assert.Less(Vector2.Distance(toB, c.A.Facing), 0.01f, "facing each other");
                Assert.Less(Vector2.Distance(-1f * toB, c.B.Facing), 0.01f);
            };
            sim.AgentStateChanged += (agent, from, to) =>
            {
                if (to == AgentState.Deciding)
                    asides[agent] = 0;
                else if (from == AgentState.Idle && to == AgentState.Walking && agent.Action == ActionType.Wander)
                    Assert.LessOrEqual(++asides[agent], 4, $"{agent.Name} keeps stepping aside");
            };

            var walking = new int[sim.Agents.Count];
            var crowded = new int[sim.Agents.Count];
            for (int step = 0; step < Day; step++)
            {
                sim.Tick(Frame);
                for (int i = 0; i < sim.Agents.Count; i++)
                {
                    var agent = sim.Agents[i];
                    walking[i] = agent.State == AgentState.Walking ? walking[i] + 1 : 0;
                    Assert.Less(walking[i], 15 * 60, $"{agent.Name} has walked for 15 seconds");
                    // One step may pass between stopping and moving on.
                    bool standing = agent.State == AgentState.Idle || agent.State == AgentState.Talking;
                    crowded[i] = standing && sim.Space.IsCrowded(agent, agent.Position) ? crowded[i] + 1 : 0;
                    Assert.LessOrEqual(crowded[i], 2, $"{agent.Name} stands on someone or something at {agent.Position}");
                }
                if (step % 600 == 0)
                    foreach (var agent in sim.Agents)
                        foreach (var need in NeedTypes.Core)
                            Assert.Greater(agent.Needs.Get(need), 10f, $"{agent.Name}: {need}");
            }
            Assert.Greater(talks, 5);
            Assert.Greater(uses, 40);
        }

        [Test]
        public void ADayOfSteppingAsideReplaysFromItsSeed()
        {
            string Trace(int seed)
            {
                var sim = SecretStage.Five(seed);
                var trace = new StringBuilder();
                for (int step = 0; step < Day; step++)
                {
                    sim.Tick(Frame);
                    if (step % 300 == 0)
                        foreach (var agent in sim.Agents)
                            trace.Append($"{agent.Position.x:0.000},{agent.Position.y:0.000},{agent.State};");
                }
                return trace.ToString();
            }

            string first = Trace(8);
            Assert.IsTrue(first == Trace(8));
            Assert.IsFalse(first == Trace(9));
        }
    }
}
