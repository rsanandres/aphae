using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    [KeepsSavedSettings]
    public class RearrangeTests
    {
        [Test]
        public void ADropSnapsToTheGridAndSaysWhetherItIsAllowed()
        {
            var office = Office.CreateDefault();
            var desk = office.Objects[0];

            Vector2 open = FurnitureDrag.Resolve(office, desk, new Vector2(131f, 99f), out bool valid);
            Assert.AreEqual(new Vector2(128f, 96f), open);
            Assert.IsTrue(valid);

            FurnitureDrag.Resolve(office, desk, office.Objects[1].Position, out valid);
            Assert.IsFalse(valid, "on top of the other desk");
            FurnitureDrag.Resolve(office, desk, new Vector2(248f, 160f), out valid);
            Assert.IsFalse(valid, "where the couch's user stands");
            FurnitureDrag.Resolve(office, desk, desk.Position, out valid);
            Assert.IsTrue(valid, "putting it back where it was is always fine");

            Vector2 edge = FurnitureDrag.Resolve(office, desk, new Vector2(-500f, 5000f), out valid);
            Assert.IsTrue(office.Bounds.Contains(edge), "a drag off the floor stops at its edge");
        }

        [Test]
        public void AMoveBlocksTheNewSpotAndFreesTheOld()
        {
            var sim = new Simulation(3, spawnCast: false);
            var desk = sim.Office.Objects[0];
            Vector2 old = desk.Position, target = new Vector2(128f, 96f);
            Assert.IsFalse(sim.Nav.IsWalkable(old));
            Assert.IsTrue(sim.Nav.IsWalkable(target));

            Assert.IsTrue(sim.Office.MoveObject(desk, target));
            Assert.IsTrue(sim.Nav.IsWalkable(old), "the old spot opens up");
            Assert.IsFalse(sim.Nav.IsWalkable(target), "the new one is blocked");
            Assert.IsTrue(sim.Nav.IsWalkable(desk.UsePoint));
        }

        [Test]
        public void ARefusedMoveLeavesTheOfficeUntouched()
        {
            var sim = new Simulation(3, spawnCast: false);
            var desk = sim.Office.Objects[0];
            int version = sim.Pathfinder.Version;
            Vector2 before = desk.Position;
            Assert.IsFalse(sim.Office.MoveObject(desk, sim.Office.Objects[3].Position));
            Assert.AreEqual(before, desk.Position);
            Assert.AreEqual(version, sim.Pathfinder.Version, "no re-path for a move that did not happen");
        }

        [Test]
        public void ADropIsJudgedAtTheMomentOfReleaseAndACancelNeverMoves()
        {
            using var stage = new TestStage();
            var sim = new Simulation(3);
            var office = stage.BuildOffice(sim);
            var drag = FurnitureDrag.Create(stage.Root.transform, sim, office, stage.Styles, stage.Camera, null);
            var desk = sim.Office.Objects[0];
            var bob = sim.AgentNamed("Bob");
            Vector2 start = desk.Position, target = new Vector2(160f, 128f);

            bob.Position = new Vector2(160f, 130f);
            Assert.IsTrue(drag.Begin(office.ViewOf(desk)));
            drag.MoveTo(target);
            Assert.IsFalse(drag.CandidateValid, "Bob is standing there");
            bob.Position = new Vector2(40f, 150f);
            Assert.IsTrue(drag.End(), "he stepped away just before the release");
            Assert.AreEqual(target, desk.Position);

            Assert.IsTrue(drag.Begin(office.ViewOf(desk)));
            drag.MoveTo(start);
            Vector2 candidate = drag.Candidate;
            Assert.IsTrue(drag.CandidateValid);
            bob.Position = candidate;
            Assert.IsFalse(drag.End(), "he stepped in just before the release");

            bob.Position = new Vector2(40f, 150f);
            Assert.IsTrue(drag.Begin(office.ViewOf(desk)));
            drag.MoveTo(start);
            Assert.IsTrue(drag.CandidateValid);
            drag.Cancel();
            Assert.IsFalse(drag.IsDragging);
            Assert.AreEqual(target, desk.Position, "a cancelled drag moves nothing, however good the spot");
        }

        // "New day" in the game is a scene reload, which an EditMode test cannot drive. What this
        // guards is the other half: nothing static carries over from one simulation to the next.
        [Test]
        public void ANewSimulationStartsRestedAtEightOnDayOneWhateverRanBefore()
        {
            var first = new Simulation(1);
            first.Clock.SetSpeed(3);
            for (int i = 0; i < 60 * 60; i++)
                first.Tick(1f / 60f);
            Assert.Less(first.Agents[0].Needs.Get(NeedType.Energy), 90f);

            var fresh = new Simulation(2);
            Assert.AreEqual("08:00", fresh.Clock.TimeString);
            Assert.AreEqual(1, fresh.Clock.Day);
            Assert.AreEqual(1, fresh.Clock.SpeedIndex);
            foreach (var agent in fresh.Agents)
            {
                Assert.AreEqual(AgentState.Idle, agent.State);
                foreach (var need in NeedTypes.All)
                    Assert.AreEqual(100f, agent.Needs.Get(need));
            }
            Assert.AreEqual(0, fresh.Conversations.CompletedCount);
        }

        [Test]
        public void TheRunStateMovesBetweenTitlePlayingAndPaused()
        {
            var loop = new GameLoop();
            var seen = new System.Collections.Generic.List<string>();
            loop.StateChanged += (from, to) => seen.Add($"{from}>{to}");

            Assert.AreEqual(RunState.Title, loop.State);
            loop.Pause();
            loop.Resume();
            Assert.AreEqual(RunState.Title, loop.State, "nothing to pause on the title screen");

            loop.StartRun();
            loop.StartRun();
            loop.TogglePause();
            loop.Pause();
            loop.TogglePause();
            CollectionAssert.AreEqual(new[] { "Title>Playing", "Playing>Paused", "Paused>Playing" }, seen);
            Assert.IsTrue(loop.IsPlaying);
        }
    }
}
