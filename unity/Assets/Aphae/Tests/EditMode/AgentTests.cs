using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    public class AgentTests
    {
        const float Frame = 1f / 60f;

        static void Run(Simulation sim, float seconds)
        {
            int frames = Mathf.RoundToInt(seconds / Frame);
            for (int i = 0; i < frames; i++)
                sim.Tick(Frame);
        }

        static Simulation QuietSim(int seed = 11)
        {
            var sim = new Simulation(seed);
            sim.Brain = _ => Decision.Idle; // tests drive the agents themselves
            sim.EarlySocialHook = false;
            return sim;
        }

        [Test]
        public void TheCastStartsWhereTheGodotSceneHasThem()
        {
            var sim = new Simulation(1);
            Assert.AreEqual(3, sim.Agents.Count);
            Assert.AreEqual("Alice", sim.Agents[0].Name);
            Assert.AreEqual(new Vector2(90f, 120f), sim.Agents[0].Position);
            Assert.AreEqual(new Vector2(160f, 130f), sim.AgentNamed("Bob").Position);
            Assert.AreEqual(new Vector2(240f, 110f), sim.AgentNamed("Clara").Position);
            foreach (var agent in sim.Agents)
                Assert.IsTrue(sim.Nav.IsWalkable(agent.Position), agent.Name);
        }

        [Test]
        public void AnAgentWalksAtFortyPixelsASecondScaledByGameSpeed()
        {
            var sim = QuietSim();
            var alice = sim.Agents[0];
            alice.Position = new Vector2(40f, 100f);
            var couch = sim.Office.Objects[3];

            alice.Execute(Decision.GoTo(couch));
            Assert.AreEqual(AgentState.Walking, alice.State);
            Run(sim, 1f);
            Assert.AreEqual(40f, Vector2.Distance(new Vector2(40f, 100f), alice.Position), 1.5f);

            sim.Clock.SetSpeed(3);
            Vector2 before = alice.Position;
            Run(sim, 1f);
            Assert.AreEqual(120f, Vector2.Distance(before, alice.Position), 4f, "three times the ground at 3x");
        }

        [Test]
        public void UsingAnObjectTakesItsTimeThenRestoresNeedsAndFreesTheSeat()
        {
            var sim = QuietSim();
            var alice = sim.Agents[0];
            var coffee = sim.Office.Objects[2];
            alice.Needs.Set(NeedType.Hunger, 40f);
            alice.Needs.Set(NeedType.Energy, 50f);
            OfficeObject started = null, finished = null;
            sim.InteractionStarted += (_, obj) => started = obj;
            sim.InteractionFinished += (_, obj) => finished = obj;

            alice.Position = coffee.UsePoint + new Vector2(0f, 20f);
            alice.Execute(Decision.GoTo(coffee));
            Run(sim, 1f);
            Assert.AreEqual(AgentState.Interacting, alice.State);
            Assert.AreSame(coffee, started);
            Assert.IsFalse(coffee.IsAvailable);
            Assert.Less(Vector2.Distance(alice.Position, coffee.UsePoint), 1f);
            Assert.Less(alice.Facing.y, -0.9f, "facing the machine");

            Run(sim, 2f);
            Assert.AreEqual(AgentState.Interacting, alice.State, "a coffee takes five game minutes");
            float hunger = alice.Needs.Get(NeedType.Hunger), energy = alice.Needs.Get(NeedType.Energy);
            Run(sim, 3.2f);
            Assert.AreEqual(AgentState.Idle, alice.State);
            Assert.AreSame(coffee, finished);
            Assert.IsTrue(coffee.IsAvailable);
            Assert.AreEqual(25f, alice.Needs.Get(NeedType.Hunger) - hunger, 1f);
            Assert.AreEqual(10f, alice.Needs.Get(NeedType.Energy) - energy, 1f);
        }

        [Test]
        public void ATakenSeatSendsTheSecondAgentAway()
        {
            var sim = QuietSim();
            var alice = sim.Agents[0];
            var bob = sim.Agents[1];
            var desk = sim.Office.Objects[0];
            alice.Position = desk.UsePoint + new Vector2(0f, 10f);
            bob.Position = desk.UsePoint + new Vector2(30f, 30f);
            alice.Execute(Decision.GoTo(desk));
            bob.Execute(Decision.GoTo(desk));
            Run(sim, 3f);
            Assert.AreEqual(AgentState.Interacting, alice.State);
            Assert.AreEqual(AgentState.Idle, bob.State);
            Assert.AreEqual(1, desk.OccupantCount);
        }

        [Test]
        public void AWalkerReroutesWhenFurnitureLandsInTheWay()
        {
            var sim = QuietSim();
            var alice = sim.Agents[0];
            alice.Position = new Vector2(128f, 40f);
            // Send her straight down the room to the couch, then drop a desk across the line.
            var couch = sim.Office.Objects[3];
            Assert.IsTrue(sim.Office.MoveObject(couch, new Vector2(128f, 144f)));
            alice.Execute(Decision.GoTo(couch));
            Run(sim, 0.3f);
            Assert.IsTrue(sim.Office.MoveObject(sim.Office.Objects[0], new Vector2(128f, 96f)));

            for (int i = 0; i < 600 && alice.State == AgentState.Walking; i++)
            {
                sim.Tick(Frame);
                Assert.IsTrue(sim.Nav.IsWalkable(alice.Position), $"walked into furniture at {alice.Position}");
            }
            Assert.AreEqual(AgentState.Interacting, alice.State);
        }

        [Test]
        public void RemovingAnObjectStopsWhoeverWasUsingIt()
        {
            var sim = QuietSim();
            var alice = sim.Agents[0];
            var desk = sim.Office.Objects[0];
            alice.Position = desk.UsePoint;
            alice.Execute(Decision.GoTo(desk));
            Run(sim, 0.2f);
            Assert.AreEqual(AgentState.Interacting, alice.State);
            sim.Office.RemoveObject(desk);
            Assert.AreEqual(AgentState.Idle, alice.State);
            Assert.IsNull(alice.TargetObject);
        }

        [Test]
        public void AgentsThinkInTurnEveryFiveGameSeconds()
        {
            var sim = new Simulation(2) { EarlySocialHook = false };
            var order = new System.Collections.Generic.List<string>();
            sim.Brain = agent => { order.Add(agent.Name); return Decision.Idle; };
            Run(sim, 16f);
            CollectionAssert.AreEqual(new[] { "Alice", "Bob", "Clara" }, order);

            order.Clear();
            sim.Clock.SetSpeed(3);
            Run(sim, 5.1f);
            Assert.AreEqual(3, order.Count, "thinking keeps pace with game time");
            sim.Clock.SetSpeed(0);
            Run(sim, 20f);
            Assert.AreEqual(3, order.Count, "and stops when paused");
        }

        [Test]
        public void TheSameSeedReplaysTheSameRun()
        {
            string Trace(int seed)
            {
                var sim = new Simulation(seed);
                Run(sim, 90f);
                var sb = new System.Text.StringBuilder();
                foreach (var agent in sim.Agents)
                    sb.Append($"{agent.Name}:{agent.Position.x:0.00},{agent.Position.y:0.00},{agent.State};");
                return sb.ToString();
            }

            string first = Trace(42);
            Assert.AreEqual(first, Trace(42));
            Assert.AreNotEqual(first, Trace(43));
        }

        [Test]
        public void WanderingStaysOnTheFloorAndOffTheFurniture()
        {
            var sim = new Simulation(9) { EarlySocialHook = false };
            sim.Brain = _ => Decision.Wander;
            sim.Clock.SetSpeed(3);
            for (int i = 0; i < 60 * 120; i++)
            {
                sim.Tick(Frame);
                foreach (var agent in sim.Agents)
                {
                    Assert.IsTrue(sim.Office.Bounds.Contains(agent.Position), $"{agent.Name} left the floor at {agent.Position}");
                    Assert.IsTrue(sim.Nav.IsWalkable(agent.Position), $"{agent.Name} is inside furniture at {agent.Position}");
                }
            }
        }


        [Test]
        public void SomeoneWalkingOverToTalkReroutesWhenFurnitureLandsInTheWay()
        {
            var sim = QuietSim();
            var alice = sim.AgentNamed("Alice");
            var clara = sim.AgentNamed("Clara");
            alice.Position = new Vector2(128f, 30f);
            clara.Position = new Vector2(128f, 150f); // standing still, straight down the room
            alice.Execute(Decision.TalkTo(clara));
            Run(sim, 0.3f);
            Assert.IsTrue(sim.Office.MoveObject(sim.Office.Objects[0], new Vector2(128f, 96f)));

            for (int i = 0; i < 900 && alice.State == AgentState.Walking; i++)
            {
                sim.Tick(Frame);
                Assert.IsTrue(sim.Nav.IsWalkable(alice.Position), $"walked into furniture at {alice.Position}");
            }
            Assert.AreEqual(AgentState.Talking, alice.State);
        }

        [Test]
        public void StartingSomethingElseGivesUpTheSeat()
        {
            var sim = QuietSim();
            var alice = sim.Agents[0];
            var desk = sim.Office.Objects[0];
            alice.Position = desk.UsePoint;
            alice.Execute(Decision.GoTo(desk));
            Run(sim, 0.2f);
            Assert.AreEqual(AgentState.Interacting, alice.State);
            Assert.AreEqual(1, desk.OccupantCount);

            alice.Execute(Decision.Wander);
            Assert.AreEqual(0, desk.OccupantCount, "the desk is free the moment she leaves it");
            Assert.IsTrue(desk.IsAvailable);
            Assert.IsNull(alice.UsingObject);
        }

        [Test]
        public void FurnitureCannotBeDroppedOnSomeone()
        {
            var sim = QuietSim();
            var bob = sim.AgentNamed("Bob"); // standing at (160,130)
            var desk = sim.Office.Objects[0];
            Vector2 before = desk.Position;
            Vector2 onBob = new Vector2(160f, 128f);

            Assert.IsFalse(sim.Office.IsValidPlacement(desk, onBob));
            Assert.IsFalse(sim.Office.MoveObject(desk, onBob));
            Assert.AreEqual(before, desk.Position);
            Assert.IsTrue(sim.Nav.IsWalkable(bob.Position));

            bob.Position = new Vector2(40f, 150f);
            Assert.IsTrue(sim.Office.MoveObject(desk, onBob), "fine once he has stepped away");
        }

        [Test]
        public void ARunCanBeSteppedAtAFixedRateWhateverTheFrameTimes()
        {
            // Sixty steps a second, fed by uneven frames: the same run as even ones.
            string Trace(float[] frames)
            {
                var sim = new Simulation(42);
                var sb = new System.Text.StringBuilder();
                // Two game hours of decisions; the frames run a little past so the cut-off is always reached.
                float until = GameClock.StartMinutes + 120f;
                sim.ActionStarted += (agent, decision) =>
                {
                    if (sim.Clock.GameMinutes < until)
                        sb.Append($"{sim.Clock.GameMinutes:0.000}:{agent.Name}:{decision.Action};");
                };
                for (int i = 0; sim.Clock.GameMinutes < until + 1f; i++)
                    sim.Advance(frames[i % frames.Length]);
                return sb.ToString();
            }

            string even = Trace(new[] { 1f / 60f });
            Assert.IsNotEmpty(even);
            Assert.AreEqual(even, Trace(new[] { 1f / 144f }));
            Assert.AreEqual(even, Trace(new[] { 1f / 30f, 1f / 75f, 1f / 59f, 1f / 240f }));
        }


        [Test]
        public void RemovingAnObjectStopsWhoeverWasWalkingToIt()
        {
            var sim = QuietSim();
            var alice = sim.Agents[0];
            alice.Position = new Vector2(40f, 150f);
            var desk = sim.Office.Objects[1];
            alice.Execute(Decision.GoTo(desk));
            Run(sim, 0.2f);
            Assert.AreEqual(AgentState.Walking, alice.State);

            sim.Office.RemoveObject(desk);
            Assert.AreEqual(AgentState.Idle, alice.State);
            Assert.IsNull(alice.TargetObject);
            Vector2 stopped = alice.Position;
            Run(sim, 1f); // and she stays put rather than walking a path that is gone
            Assert.AreEqual(stopped, alice.Position);
        }
    }
}
