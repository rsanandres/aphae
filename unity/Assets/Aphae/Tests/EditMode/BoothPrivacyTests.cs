using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>A confession is private: the others keep out, move out and leave them alone, and think no worse of them for it.</summary>
    public class BoothPrivacyTests
    {
        const float Frame = 1f / 60f;

        // Not a room anyone has drawn: five people, a few seats, and a booth on the right that faces left.
        const string Sideways = @"{
            ""id"": ""sideways"", ""primitiveCharacterScale"": 1.45,
            ""blockedRects"": [
                {""name"": ""booth_top"", ""minCol"": 60, ""minRow"": 10, ""maxCol"": 74, ""maxRow"": 12},
                {""name"": ""booth_bottom"", ""minCol"": 60, ""minRow"": 28, ""maxCol"": 74, ""maxRow"": 30},
                {""name"": ""booth_back"", ""minCol"": 72, ""minRow"": 10, ""maxCol"": 74, ""maxRow"": 30},
                {""name"": ""booth_chair"", ""minCol"": 66, ""minRow"": 16, ""maxCol"": 71, ""maxRow"": 24}
            ],
            ""spawns"": [
                {""id"": ""alice"", ""col"": 25, ""row"": 20}, {""id"": ""bob"", ""col"": 32, ""row"": 16}, {""id"": ""clara"", ""col"": 32, ""row"": 24},
                {""id"": ""dave"", ""col"": 39, ""row"": 20}, {""id"": ""emma"", ""col"": 18, ""row"": 20}
            ],
            ""stations"": [
                {""id"": ""desk_a"", ""kind"": ""desk"", ""approachCol"": 10, ""approachRow"": 34, ""useWorldX"": -6.75, ""useWorldZ"": -4.2, ""facingZ"": 1},
                {""id"": ""desk_b"", ""kind"": ""desk"", ""approachCol"": 30, ""approachRow"": 34, ""useWorldX"": -1.75, ""useWorldZ"": -4.2, ""facingZ"": 1},
                {""id"": ""coffee"", ""kind"": ""coffee_machine"", ""approachCol"": 12, ""approachRow"": 5, ""useWorldX"": -6.25, ""useWorldZ"": 4.2, ""facingZ"": 1},
                {""id"": ""sofa"", ""kind"": ""couch"", ""approachCol"": 35, ""approachRow"": 5, ""useWorldX"": -0.5, ""useWorldZ"": 4.2, ""facingZ"": -1},
                {""id"": ""diary_room"", ""kind"": ""confession_booth"", ""approachCol"": 64, ""approachRow"": 20, ""useWorldX"": 7.75, ""useWorldZ"": -0.125, ""facingX"": -1, ""facingZ"": 0}
            ]
        }";

        static readonly string[] Rooms = { "studio", "sideways", "office" };

        static Simulation Room(string room, int seed) =>
            room == "office" ? SecretStage.Five(seed)
            : PlayableSetBuilder.CreateSimulation(room == "studio" ? PlayableSetDefinition.Load("studio") : PlayableSetDefinition.FromJson(Sideways), seed);

        // Nobody decides anything, so only what the test asks for happens.
        static Simulation Quiet(string room, int seed = 1)
        {
            var sim = Room(room, seed);
            sim.EarlySocialHook = false;
            sim.Brain = _ => Decision.Idle;
            return sim;
        }

        static void Run(Simulation sim, float seconds)
        {
            for (int i = Mathf.RoundToInt(seconds / Frame); i > 0; i--)
                sim.Tick(Frame);
        }

        static OfficeObject Booth(Simulation sim) => sim.Office.Objects.Single(o => o.Type == OfficeObject.ConfessionBooth);
        static AgentSim Who(Simulation sim, string id) => sim.Agents.Single(a => a.Id == id);
        static bool InArea(Simulation sim, AgentSim agent) => BoothPrivacy.AreaOf(Booth(sim)).Contains(agent.Position);

        // The free cells of the private area, nearest the seat first.
        static List<Vector2> Inside(Simulation sim)
        {
            var booth = Booth(sim);
            var found = new List<Vector2>();
            for (int x = 0; x < sim.Nav.Columns; x++)
                for (int y = 0; y < sim.Nav.Rows; y++)
                {
                    var cell = new Vector2Int(x, y);
                    if (sim.Nav.IsFree(cell) && BoothPrivacy.AreaOf(booth).Contains(sim.Nav.CentreOf(cell)))
                        found.Add(sim.Nav.CentreOf(cell));
                }
            return found.OrderBy(p => Vector2.Distance(p, booth.UsePoint)).ToList();
        }

        static void SetOff(Simulation sim, AgentSim agent)
        {
            agent.Execute(Decision.GoTo(Booth(sim)));
            Assert.IsTrue(sim.Privacy.IsConfessing(agent), $"{agent.Name} never set off: {agent.Reasons.Latest.Text}");
        }

        static void PutFarAway(Simulation sim, params AgentSim[] agents)
        {
            Vector2 booth = Booth(sim).UsePoint;
            foreach (var agent in agents)
                agent.Position = sim.Space.ClearSpot(agent, new Vector2(booth.x < 150f ? 290f : 30f, 120f));
        }

        // --- The area ---

        [TestCase(0f, -1f, 0f, 1f)]
        [TestCase(0f, 1f, 0f, -1f)]
        [TestCase(1f, 0f, 1f, 0f)]
        [TestCase(-1f, 0f, -1f, 0f)]
        [TestCase(0.7f, 0.7f, 0.7071f, -0.7071f)]
        public void TheAreaIsInFrontOfTheBoothWhicheverWayItFaces(float facingX, float facingZ, float aheadX, float aheadY)
        {
            var set = new PlayableSetDefinition();
            Vector2 seat = set.WorldXZToSim(0f, 0f), ahead = new Vector2(aheadX, aheadY), aside = new Vector2(aheadY, -aheadX);
            Vector2Int cell = set.SimToCell(seat + ahead * 12f);
            set.primitiveCharacterScale = 1.45f;
            set.stations = new[]
            {
                new SetStationData { id = "x", kind = OfficeObject.ConfessionBooth, approachCol = cell.x, approachRow = cell.y, facingX = facingX, facingZ = facingZ },
            };
            var booth = PlayableSetBuilder.CreateOffice(set).Objects[0];
            var area = BoothPrivacy.AreaOf(booth);
            Assert.IsTrue(area.Contains(seat));
            Assert.IsTrue(area.Contains(booth.UsePoint), "the way in");
            Assert.IsTrue(area.Contains(seat + ahead * 62f));
            Assert.IsFalse(area.Contains(seat + ahead * 63f));
            Assert.IsFalse(area.Contains(seat - ahead * 24f), "behind it");
            Assert.IsTrue(area.Contains(seat + ahead * 30f + aside * 33f));
            Assert.IsFalse(area.Contains(seat + ahead * 30f + aside * 35f));
            Assert.IsFalse(area.Contains(seat + ahead * 30f - aside * 35f));

            // A bigger cast is filmed from further away.
            set.primitiveCharacterScale = 2f;
            Assert.IsTrue(BoothPrivacy.AreaOf(PlayableSetBuilder.CreateOffice(set).Objects[0]).Contains(seat + ahead * 80f));
            // With no facing in the data, it is the side people get in from.
            set.stations[0].facingX = set.stations[0].facingZ = 0f;
            area = BoothPrivacy.AreaOf(PlayableSetBuilder.CreateOffice(set).Objects[0]);
            Assert.IsTrue(area.Contains(seat + ahead * 60f));
            Assert.IsFalse(area.Contains(seat - ahead * 60f));
        }

        // --- Nobody else in there ---

        [Test]
        public void WhoeverIsInsideOrInFrontIsOutBeforeTheConfessionStarts([ValueSource(nameof(Rooms))] string room)
        {
            var sim = Quiet(room);
            var alice = Who(sim, "alice");
            PutFarAway(sim, alice);
            var spots = Inside(sim);
            var others = sim.Agents.Where(a => a != alice).ToList();
            for (int i = 0; i < others.Count; i++)
                others[i].Position = spots[i * (spots.Count - 1) / (others.Count - 1)];
            Assert.IsTrue(others.All(a => InArea(sim, a)));

            bool started = false;
            sim.Secrets.ConfessionStarted += _ =>
            {
                started = true;
                foreach (var other in others)
                    Assert.IsFalse(InArea(sim, other), $"{other.Name} is still there");
            };
            SetOff(sim, alice);
            while (!started && alice.State == AgentState.Walking)
                sim.Tick(Frame);
            Assert.IsTrue(started);
            while (sim.Secrets.InBooth.Count > 0)
            {
                sim.Tick(Frame);
                foreach (var other in others)
                    Assert.IsFalse(InArea(sim, other), $"{other.Name} came back");
            }
            Assert.AreEqual(1, sim.Secrets.Admissions.Count);
        }

        [Test]
        public void WithNobodyConfessingTheFloorIsForEveryone()
        {
            var sim = Quiet("studio");
            var bob = Who(sim, "bob");
            Vector2 front = PlayableSetDefinition.Load("studio").CellToSim(65, 14);
            Assert.IsTrue(bob.WalkTo(front));
            Run(sim, 15f);
            Assert.Less(Vector2.Distance(front, bob.Position), 1f);
            Assert.IsTrue(InArea(sim, bob));
        }

        [Test]
        public void SomeoneOnTheirWayInStopsOutsideAndSomeoneWalkingPastGoesOn([ValueSource(nameof(Rooms))] string room)
        {
            var sim = Quiet(room);
            AgentSim alice = Who(sim, "alice"), bob = Who(sim, "bob"), clara = Who(sim, "clara");
            PutFarAway(sim, alice, bob);
            var area = BoothPrivacy.AreaOf(Booth(sim));
            Vector2 inFront = Inside(sim).Last();
            Assert.IsTrue(bob.WalkTo(inFront));

            // From one side of the front to the other.
            Vector2 use = Booth(sim).UsePoint, ahead = room == "sideways" ? new Vector2(-1f, 0f) : new Vector2(0f, 1f), aside = new Vector2(ahead.y, ahead.x);
            float depth = room == "office" ? 20f : 38f;
            Vector2 from = sim.Nav.CentreOf(sim.Nav.NearestFree(use + ahead * depth - aside * 45f));
            Vector2 to = room == "studio" ? PlayableSetDefinition.Load("studio").CellToSim(72, 26) : sim.Nav.CentreOf(sim.Nav.NearestFree(use + ahead * depth + aside * 45f));
            Assert.IsFalse(area.Contains(from) || area.Contains(to));
            clara.Position = from;

            SetOff(sim, alice);
            Assert.IsTrue(clara.WalkTo(to));
            bool crossed = false;
            while (sim.Secrets.Admissions.Count == 0)
            {
                sim.Tick(Frame);
                crossed |= InArea(sim, clara);
                Assert.IsFalse(InArea(sim, bob) && bob.State != AgentState.Walking, "he stopped in front");
            }
            Assert.IsTrue(crossed, "the test should take her through it");
            Assert.AreEqual(AgentState.Idle, bob.State);
            Assert.Less(Vector2.Distance(clara.Position, to), 1f, "she was only passing");
        }

        [Test]
        public void ASeatInThePrivateAreaWaitsAndOneInUseIsFinishedFirst()
        {
            var set = PlayableSetDefinition.FromJson(Sideways);
            var desk = set.FindStation("desk_b");
            desk.approachCol = 55;
            desk.approachRow = 22;
            var sim = PlayableSetBuilder.CreateSimulation(set, 1);
            sim.EarlySocialHook = false;
            sim.Brain = _ => Decision.Idle;
            AgentSim alice = Who(sim, "alice"), bob = Who(sim, "bob"), clara = Who(sim, "clara");
            var seat = sim.Office.Objects.Single(o => o.Id == "desk_b");

            // Someone works there: the confession waits for them.
            bob.Position = seat.UsePoint;
            bob.Execute(Decision.GoTo(seat));
            Run(sim, 0.1f);
            Assert.AreSame(seat, bob.UsingObject);
            alice.Execute(Decision.GoTo(Booth(sim)));
            Assert.IsFalse(sim.Privacy.IsConfessing(alice));
            Run(sim, 61f);
            Assert.IsNull(bob.UsingObject, "he finished");

            // And the seat waits for the confession, even for someone already walking to it.
            PutFarAway(sim, clara);
            clara.Execute(Decision.GoTo(seat));
            SetOff(sim, alice);
            Run(sim, 0.1f);
            Assert.AreEqual(AgentState.Idle, clara.State);
            Assert.IsEmpty(clara.Memories.All);
            clara.Needs.Set(NeedType.Productivity, 10f);
            clara.Position = set.CellToSim(48, 26); // the nearest desk by far
            for (int i = 0; i < 20; i++)
                Assert.AreNotSame(seat, new HeuristicBrain(sim).Decide(clara).Object);
            while (sim.Privacy.IsConfessing(alice))
                sim.Tick(Frame);
            clara.Execute(Decision.GoTo(seat));
            Assert.AreEqual(AgentState.Walking, clara.State);
        }

        // --- Left alone ---

        [Test]
        public void NobodyPicksThemForAChat([Values(true, false)] bool inTheBooth)
        {
            int chats = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                var sim = Quiet("studio", seed);
                var alice = Who(sim, "alice");
                SetOff(sim, alice);
                if (inTheBooth)
                    while (sim.Secrets.InBooth.Count == 0)
                        sim.Tick(Frame);
                foreach (var other in sim.Agents.Where(a => a != alice))
                {
                    other.Needs.Set(NeedType.Social, 20f); // lonely enough to walk up to anyone
                    var decision = new HeuristicBrain(sim).Decide(other);
                    Assert.AreNotSame(alice, decision.Agent);
                    if (decision.Action == ActionType.TalkToAgent)
                        chats++;
                }
            }
            Assert.Greater(chats, 60, "they choose someone else");
        }

        [Test]
        public void WithNobodyElseAroundTheyWait()
        {
            var sim = new Simulation(1, SecretStage.Five(1).Office, spawnCast: false) { EarlySocialHook = false };
            sim.Brain = _ => Decision.Idle;
            var alice = sim.AddAgent(PersonalityProfile.Load("alice"), new Vector2(90f, 120f));
            var emma = sim.AddAgent(PersonalityProfile.Load("emma"), new Vector2(200f, 120f));
            SetOff(sim, alice);
            emma.Needs.Set(NeedType.Social, 20f);
            for (int i = 0; i < 50; i++)
                Assert.AreNotEqual(ActionType.TalkToAgent, new HeuristicBrain(sim).Decide(emma).Action);
        }

        [Test]
        public void TheOpeningRoundLeavesThemAloneToo()
        {
            var sim = Quiet("studio");
            var alice = Who(sim, "alice");
            SetOff(sim, alice);
            sim.EarlySocialHook = true;
            sim.ActionStarted += (_, decision) => Assert.AreNotSame(alice, decision.Agent);
            Run(sim, 5f * sim.Agents.Count + 0.5f);
            Assert.AreEqual(sim.Agents.Count, sim.ThinkCount);
        }

        [Test]
        public void SomeoneWalkingOverToThemDropsItAndHoldsNothingAgainstThem([Values(true, false)] bool inTheBooth)
        {
            var sim = Quiet("studio");
            AgentSim alice = Who(sim, "alice"), bob = Who(sim, "bob");
            if (inTheBooth)
                alice.Position = Booth(sim).UsePoint + new Vector2(0f, 8f);
            bob.Execute(Decision.TalkTo(alice).Because("In the mood for a chat: going over to Alice"));
            Assert.AreEqual(AgentState.Walking, bob.State);
            var trust = bob.Relationships.With(alice.Name);
            (float, float) before = (trust.Trust, trust.Affinity);

            SetOff(sim, alice);
            sim.Tick(Frame);
            Assert.AreEqual(AgentState.Idle, bob.State, "he goes on after her");
            Assert.IsFalse(sim.Conversations.TryStart(bob, alice), "nor by any other way");
            Assert.AreEqual(1, bob.Reasons.Recent.Count, "nothing is added that could blame her");
            while (sim.Secrets.Admissions.Count == 0)
                sim.Tick(Frame);
            Assert.IsEmpty(bob.Memories.All);
            Assert.AreEqual(before, (trust.Trust, trust.Affinity));
            Assert.AreEqual(0, sim.Conversations.CompletedCount);
        }

        [Test]
        public void AskedForAnywayTheyWaitForAReasonThatNamesNobody()
        {
            var sim = Quiet("studio");
            AgentSim alice = Who(sim, "alice"), bob = Who(sim, "bob");
            SetOff(sim, alice);
            foreach (var asked in new[] { Decision.TalkTo(alice), Decision.GoTo(Booth(sim)) })
            {
                bob.Execute(asked);
                Assert.AreEqual(AgentState.Idle, bob.State);
                foreach (var agent in sim.Agents)
                    StringAssert.DoesNotContain(agent.Personality.Name, bob.Reasons.Latest.Text);
            }
            Assert.IsEmpty(bob.Memories.All);
        }

        // --- One at a time, and not over anybody's talk ---

        [Test]
        public void OnlyOnePersonHeadsInAtATime()
        {
            var sim = Quiet("studio");
            AgentSim alice = Who(sim, "alice"), bob = Who(sim, "bob");
            PutFarAway(sim, alice);
            SetOff(sim, alice);
            var brain = new HeuristicBrain(sim);
            for (int i = 0; i < 100; i++)
                Assert.AreNotEqual(OfficeObject.ConfessionBooth, brain.Decide(bob).Object?.Type);
            alice.Execute(Decision.Idle); // thinks better of it
            Assert.IsTrue(Enumerable.Range(0, 100).Any(_ => brain.Decide(bob).Object?.Type == OfficeObject.ConfessionBooth), "then it is free again");
        }

        [Test]
        public void ATalkInTheBoothIsFinishedBeforeAnyoneConfesses([ValueSource(nameof(Rooms))] string room)
        {
            var sim = Quiet(room);
            AgentSim alice = Who(sim, "alice"), bob = Who(sim, "bob"), clara = Who(sim, "clara");
            var spots = Inside(sim);
            bob.Position = spots[0];
            clara.Position = spots.First(p => Vector2.Distance(p, spots[0]) >= PersonalSpace.SettleDistance);
            Assert.IsTrue(sim.Conversations.TryStart(bob, clara));
            var brain = new HeuristicBrain(sim);
            while (sim.Conversations.Active.Count > 0)
            {
                Assert.AreNotEqual(OfficeObject.ConfessionBooth, brain.Decide(alice).Object?.Type);
                sim.Tick(Frame);
            }
            Assert.AreEqual(1, sim.Conversations.CompletedCount, "it was cut off");
            Assert.IsTrue(Enumerable.Range(0, 100).Any(_ => brain.Decide(alice).Object?.Type == OfficeObject.ConfessionBooth), "and then she may");
        }

        // --- Left to themselves ---

        [Test]
        public void OverThreeDaysEveryConfessionIsPrivateAndNobodyGetsStuck([ValueSource(nameof(Rooms))] string room, [Values(1, 2, 3)] int seed)
        {
            var sim = Room(room, seed);
            var booth = Booth(sim);
            var area = BoothPrivacy.AreaOf(booth);
            int confessions = 0, talks = 0;
            var used = new HashSet<OfficeObject>();
            sim.Secrets.ConfessionStarted += _ => confessions++;
            sim.InteractionStarted += (_, obj) => used.Add(obj);
            sim.Conversations.Started += _ => talks++;
            var walking = new int[sim.Agents.Count];
            var wasIn = new bool[sim.Agents.Count];
            var entries = new int[sim.Agents.Count];
            AgentSim visitor = null;
            float since = 0f;
            for (int step = 0; step < 60 * 1440 * 3; step++)
            {
                sim.Tick(Frame);
                var now = sim.Agents.SingleOrDefault(sim.Privacy.IsConfessing); // never two
                if (now != visitor)
                    since = 0f;
                since += Frame;
                for (int i = 0; i < sim.Agents.Count; i++)
                {
                    var agent = sim.Agents[i];
                    walking[i] = agent.State == AgentState.Walking ? walking[i] + 1 : 0;
                    Assert.Less(walking[i], 15 * 60, $"{agent.Name} has walked for 15 seconds");
                    bool inside = area.Contains(agent.Position);
                    if (now != visitor)
                        entries[i] = 0;
                    else if (now != null && agent != now && inside && !wasIn[i])
                        Assert.LessOrEqual(++entries[i], 2, $"{agent.Name} keeps going back in");
                    wasIn[i] = inside;
                    if (now == null || agent == now || !inside)
                        continue;
                    // One step may pass between stopping and moving on.
                    if (since > 2f * Frame && agent.State != AgentState.Walking)
                    {
                        sim.Tick(Frame);
                        Assert.IsTrue(agent.State == AgentState.Walking || !area.Contains(agent.Position), $"{agent.Name} is {agent.State} in there, {since:0.0} s after {now.Name} set off");
                    }
                }
                visitor = now;
                if (step % 600 == 0)
                    foreach (var agent in sim.Agents)
                        foreach (var need in NeedTypes.Core)
                            Assert.Greater(agent.Needs.Get(need), 10f, $"{agent.Name}: {need}");
            }
            Assert.Greater(confessions, 5);
            Assert.Greater(talks, 20);
            Assert.GreaterOrEqual(used.Count, sim.Office.Objects.Count - 1, "a seat nobody can get to?");
        }

        [Test]
        public void ItReplaysFromItsSeed([ValueSource(nameof(Rooms))] string room)
        {
            string Trace(int seed)
            {
                var sim = Room(room, seed);
                var trace = new StringBuilder();
                for (int step = 0; step < 60 * 1440; step++)
                {
                    sim.Tick(Frame);
                    if (step % 120 == 0)
                        foreach (var agent in sim.Agents)
                            trace.Append($"{agent.Position.x:R},{agent.Position.y:R},{agent.State},{agent.Reasons.Latest?.Text};");
                }
                Assert.Greater(sim.Secrets.Admissions.Count, 0);
                return trace.ToString();
            }

            string first = Trace(4);
            Assert.IsTrue(first == Trace(4));
            Assert.IsFalse(first == Trace(5));
        }

        [Test]
        public void ARoomWithNoBoothIsNotTouched()
        {
            var sim = SecretStage.Five(1, booth: false);
            for (int step = 0; step < 60 * 600; step++)
            {
                sim.Tick(Frame);
                if (step % 60 != 0)
                    continue;
                foreach (var agent in sim.Agents)
                {
                    Assert.IsFalse(sim.Privacy.IsConfessing(agent));
                    Assert.IsFalse(sim.Privacy.IsOffLimits(agent, agent.Position));
                    Assert.AreSame(sim.Office.Objects, sim.Privacy.Open(agent, sim.Office.Objects));
                }
            }
        }
    }
}
