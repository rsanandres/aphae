using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>Velvet, the piano bar: its seats, its stage, its floor, and days spent in it.</summary>
    public class VelvetSetTests
    {
        const float Frame = 1f / 60f;
        const int Day = 60 * 1440;

        static PlayableSetDefinition Velvet() => PlayableSetDefinition.Load("velvet");
        static Simulation Open(int seed) => PlayableSetBuilder.CreateSimulation(Velvet(), seed);

        static Simulation Quiet()
        {
            var sim = Open(1);
            sim.EarlySocialHook = false;
            sim.Brain = _ => Decision.Idle;
            return sim;
        }

        [Test]
        public void FivePeopleAndEveryKindOfStation()
        {
            var set = Velvet();
            Assert.AreEqual("Velvet", set.displayName);
            CollectionAssert.AreEqual(PersonalityProfile.CastIds, set.spawns.Select(s => s.id));
            Assert.IsTrue(PlayableSetBuilder.ValidateReachability(set, out string error), error);

            var office = PlayableSetBuilder.CreateOffice(set);
            Assert.AreEqual(set.stations.Length, office.Objects.Count, "every station is of a kind the sim knows");
            string[] Of(string type) => office.Objects.Where(o => o.Type == type).Select(o => o.Id).ToArray();
            CollectionAssert.AreEquivalent(new[] { "microphone", "piano" }, Of("desk"));
            Assert.AreEqual(4, Of("coffee_machine").Length, "two bar stools at each end, with standing room between them");
            Assert.AreEqual(6, Of("couch").Length, "two stools at each of three tables");
            Assert.AreEqual(1, Of(OfficeObject.ConfessionBooth).Length);
        }

        [Test]
        public void TableStoolsComeInFacingPairsAndBarStoolsFaceTheCounter()
        {
            var set = Velvet();
            for (int table = 1; table <= 3; table++)
            {
                SetStationData a = set.FindStation($"table_{table}a"), b = set.FindStation($"table_{table}b");
                Vector2 aToB = new Vector2(b.useWorldX - a.useWorldX, b.useWorldZ - a.useWorldZ).normalized;
                Assert.Less(Vector2.Distance(aToB, new Vector2(a.facingX, a.facingZ)), 0.01f, a.id);
                Assert.Less(Vector2.Distance(-1f * aToB, new Vector2(b.facingX, b.facingZ)), 0.01f, b.id);
            }
            foreach (var stool in set.stations.Where(s => s.kind == "coffee_machine"))
                Assert.AreEqual(1f, stool.facingZ, stool.id + " faces the back of the room, where the counter is");
        }

        [Test]
        public void EverybodyReachesEveryStationStaysAndFinishes()
        {
            var sim = Quiet();
            foreach (var agent in sim.Agents)
            {
                foreach (var station in sim.Office.Objects)
                {
                    string what = $"{agent.Name} at {station.Id}";
                    agent.Execute(Decision.GoTo(station));
                    Assert.IsNotNull(agent.Path, what);
                    Vector2 at = agent.Position;
                    foreach (Vector2 point in agent.Path)
                    {
                        Assert.IsTrue(sim.Nav.LineClear(at, point), $"{what}: {at} to {point} goes through something");
                        at = point;
                    }
                    for (int i = 0; i < 20 * 60 && agent.State == AgentState.Walking; i++)
                        sim.Tick(Frame);
                    Assert.AreSame(station, agent.UsingObject, what);
                    Assert.Less(Vector2.Distance(agent.Position, station.UsePoint), Config.AgentArriveDistance, what);

                    bool finished = false;
                    void OnFinished(AgentSim who, OfficeObject used) => finished |= who == agent && used == station;
                    sim.InteractionFinished += OnFinished;
                    for (int i = 0; i < (station.InteractionDuration + 1f) * 60f && agent.UsingObject == station; i++)
                        sim.Tick(Frame);
                    sim.InteractionFinished -= OnFinished;
                    Assert.IsTrue(finished, what + " left before the end");
                }
            }
        }

        /// <summary>The stage is as high as their knees, so the only way on is by the steps.</summary>
        [Test]
        public void TheStageIsClimbedOneStepAtATime()
        {
            var set = Velvet();
            var office = PlayableSetBuilder.CreateOffice(set);
            var grid = new NavGrid(office.Bounds);
            grid.Rebuild(office.Obstacles(), office.StaticBlockedCells);
            float stage = set.FindStation("microphone").useWorldY;
            Assert.Greater(stage, 0.4f);
            Assert.AreEqual(stage, set.FloorElevationAt(office.Objects.Single(o => o.Id == "microphone").UsePoint), 0.001f, "the singer stands on the stage");
            Assert.AreEqual(stage, set.FloorElevationAt(office.Objects.Single(o => o.Id == "piano").UsePoint), 0.001f);

            int stepped = 0;
            for (int row = 0; row < grid.Rows; row++)
            {
                for (int col = 0; col < grid.Columns; col++)
                {
                    var cell = new Vector2Int(col, row);
                    if (!grid.IsFree(cell))
                        continue;
                    foreach (var way in new[] { new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(1, -1) })
                    {
                        if (!grid.LineClear(grid.CentreOf(cell), grid.CentreOf(cell + way)))
                            continue;
                        float rise = Mathf.Abs(set.FloorElevationAt(grid.CentreOf(cell)) - set.FloorElevationAt(grid.CentreOf(cell + way)));
                        Assert.LessOrEqual(rise, stage * 0.55f, $"a jump between {cell} and {cell + way}");
                        stepped += rise > 0.01f ? 1 : 0;
                    }
                }
            }
            Assert.Greater(stepped, 0, "there is a way up");
        }

        [Test]
        public void ThePianoTheTablesAndTheBarAreInTheWay()
        {
            var set = Velvet();
            var office = PlayableSetBuilder.CreateOffice(set);
            var grid = new NavGrid(office.Bounds);
            grid.Rebuild(office.Obstacles(), office.StaticBlockedCells);
            // Middles of the furniture as measured in the room model, mirrored in X like everything in the set data.
            foreach (var (name, x, z) in new[]
            {
                ("piano", 6.4f, 3f), ("piano bench", 6.41f, 1.49f), ("microphone stand", 4.3f, 0.72f),
                ("counter", -3.4f, 1.47f), ("counter, left end", 1.9f, 1.47f), ("behind the bar", -3.4f, 3.1f), ("booth", -8.5f, -3.32f),
                ("left table", 6.445f, -3.165f), ("middle table", 0.805f, -3.165f), ("right table", -5.675f, -3.165f),
                ("first bar stool", 1.1f, -0.33f), ("last bar stool", -7.9f, -0.33f),
            })
                Assert.IsFalse(grid.IsWalkable(set.WorldXZToSim(x, z)), name);
        }

        // Where the view draws them: on the seat while using something, else where they stand.
        static Vector2 Drawn(PlayableSetDefinition set, AgentSim agent)
        {
            var seat = set.FindStation(agent.UsingObject?.Id);
            if (seat != null)
                return new Vector2(seat.useWorldX, seat.useWorldZ);
            return set.SimToWorldXZ(agent.Position);
        }

        // Half of someone's widest side, as PrimitiveCharacter builds them: hair for two of them, arms for the rest.
        static float HalfWidth(AgentSim agent) => agent.Id == "emma" ? 0.35f : agent.Id == "alice" ? 0.3f : 0.26f;

        /// <summary>The office keeps people 12 pixels apart at 16 pixels to a unit. A bigger cast needs more, or they stand in each other.</summary>
        [Test]
        public void PeopleKeepRoomForTheirSize()
        {
            var set = Velvet();
            float widestPair = (0.35f + 0.3f) * set.primitiveCharacterScale * set.grid.pixelsPerUnit;
            var space = Open(1).Space;
            Assert.GreaterOrEqual(space.Crowded, widestPair);
            Assert.AreEqual(PersonalSpace.SettleDistance * set.personalSpace, space.Settle, 0.001f);
            Assert.AreEqual(Config.TalkDistance * set.personalSpace, space.Talk, 0.001f);
            Assert.AreEqual(1f, PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("studio"), 1).Space.Scale, "the Studio keeps the office distances");

            var sim = Quiet();
            var alice = sim.Agents[0];
            var emma = sim.Agents[4];
            alice.Position = emma.Position + new Vector2(13f, 0f);
            Assert.IsTrue(sim.Space.IsCrowded(alice, alice.Position), "13 pixels is enough in the office and too close here");
        }

        /// <summary>The floor a confession keeps clear reaches 5.4 in front of the seat and 2.9 to each side. The singer, the pianist and the busy tables are not on it, so nobody waits for a song to end.</summary>
        [Test]
        public void TheBoothIsOutOfTheWayOfTheStage()
        {
            var set = Velvet();
            var booth = set.FindStation("confession_booth");
            Assert.AreEqual(-1f, booth.facingZ, "it faces the camera");
            var office = PlayableSetBuilder.CreateOffice(set);
            var area = BoothPrivacy.AreaOf(office.Objects.Single(o => o.Type == OfficeObject.ConfessionBooth));
            var near = office.Objects.Where(o => o.Type != OfficeObject.ConfessionBooth && area.Contains(o.UsePoint)).Select(o => o.Id);
            CollectionAssert.AreEquivalent(new[] { "bar_stool_5", "bar_stool_6", "table_3b" }, near.ToArray());
        }

        /// <summary>The close-up shows the whole of their hair, not a curtain through it.</summary>
        [Test]
        public void TheWidestHairFitsBetweenTheCurtains()
        {
            var set = Velvet();
            var seat = set.FindStation("confession_booth");
            float hair = 0.35f * set.primitiveCharacterScale;
            foreach (var drape in set.props.Where(p => p.name.StartsWith("Booth drape")))
                Assert.Greater(Mathf.Abs(drape.x - seat.useWorldX) - drape.size[0] * 0.5f, hair + 0.03f, drape.name);
            // The front curtains are nearer the camera, so what they leave open looks wider.
            // CloseUpShot films from 2.33 in front of someone drawn at scale 1.
            float camera = 2.33f * set.primitiveCharacterScale;
            foreach (var drape in set.props.Where(p => p.name.StartsWith("Booth front drape")))
            {
                float nearer = seat.useWorldZ - drape.z;
                float gap = Mathf.Abs(drape.x - seat.useWorldX) - drape.size[0] * 0.5f;
                Assert.Greater(gap * camera / (camera - nearer), hair, drape.name);
            }
        }

        /// <summary>The booth is tall and near the front. Whoever stopped right behind it could not be seen at all.</summary>
        [Test]
        public void NobodyCanStandOutOfSightBehindTheBooth()
        {
            var set = Velvet();
            var office = PlayableSetBuilder.CreateOffice(set);
            var grid = new NavGrid(office.Bounds);
            grid.Rebuild(office.Obstacles(), office.StaticBlockedCells);
            var walls = set.props.Where(p => p.name == "Booth back" || p.name == "Booth roof" || p.name == "Booth floor").ToArray();
            float left = walls.Min(p => p.x - p.size[0] / 2f), right = walls.Max(p => p.x + p.size[0] / 2f);
            float front = walls.Min(p => p.z - p.size[2] / 2f), back = walls.Max(p => p.z + p.size[2] / 2f);
            float top = walls.Max(p => p.y + p.size[1] / 2f);
            var cam = set.camera;
            double pitch = cam.defaultPitch * Math.PI / 180.0;
            float eyeX = -cam.focusX, eyeY = cam.focusY + cam.defaultDistance * (float)Math.Sin(pitch), eyeZ = cam.focusZ - cam.defaultDistance * (float)Math.Cos(pitch);
            float face = 0.83f * set.primitiveCharacterScale;
            for (int row = 0; row < grid.Rows; row++)
            {
                for (int col = 0; col < grid.Columns; col++)
                {
                    var cell = new Vector2Int(col, row);
                    if (!grid.IsFree(cell))
                        continue;
                    Vector2 at = set.SimToWorldXZ(grid.CentreOf(cell));
                    bool hidden = false;
                    for (float t = 0f; t < 1f; t += 0.002f)
                    {
                        float x = Mathf.Lerp(at.x, eyeX, t), y = Mathf.Lerp(face, eyeY, t), z = Mathf.Lerp(at.y, eyeZ, t);
                        hidden |= x > left && x < right && y < top && z > front && z < back;
                    }
                    Assert.IsFalse(hidden, $"someone standing at {cell} is behind the booth");
                }
            }
        }

        [Test]
        public void TheSameStoolIsNotTakenAllDay()
        {
            var set = Velvet();
            Assert.AreEqual(2, set.seatsPassedOver);
            Assert.AreEqual(0, PlayableSetDefinition.Load("studio").seatsPassedOver, "the Studio takes the nearest, as it always did");
            var sim = PlayableSetBuilder.CreateSimulation(set, 1);
            var uses = sim.Office.Objects.Where(o => o.Type == "coffee_machine").ToDictionary(o => o, o => 0);
            sim.InteractionStarted += (agent, obj) => { if (uses.ContainsKey(obj)) uses[obj]++; };
            for (int i = 0; i < 2 * Day; i++)
                sim.Tick(Frame);
            Assert.Less(uses.Values.Max(), uses.Values.Sum() / 2, string.Join(", ", uses.Select(u => $"{u.Key.Id} {u.Value}")));
            Assert.GreaterOrEqual(uses.Values.Count(n => n > 0), 3);
        }

        [Test]
        public void NobodyIsSentToASeatInsideAConfession()
        {
            var set = Velvet();
            set.stations = set.stations.Where(s => s.id == "bar_stool_1" || s.id == "bar_stool_6" || s.id == "confession_booth").ToArray();
            var sim = PlayableSetBuilder.CreateSimulation(set, 1);
            sim.EarlySocialHook = false;
            OfficeObject At(string id) => sim.Office.Objects.First(o => o.Id == id);
            AgentSim alice = sim.Agents[0], bob = sim.Agents[1];
            alice.Position = At("bar_stool_1").UsePoint;
            bob.Position = set.CellToSim(20, 22);
            alice.Execute(Decision.GoTo(At("bar_stool_1")));
            for (int i = 0; i < 60 && alice.UsingObject == null; i++)
                sim.Tick(Frame);
            Assert.AreSame(At("bar_stool_1"), alice.UsingObject);
            alice.Execute(Decision.Idle); // so this is the stool used last
            bob.Execute(Decision.GoTo(At("confession_booth")));
            Assert.IsTrue(sim.Privacy.IsConfessing(bob));
            Assert.IsTrue(sim.Privacy.IsOffLimits(alice, At("bar_stool_6").UsePoint), "the other stool is in the booth's private area");

            alice.Needs.Set(NeedType.Energy, 1f);
            Decision decision = sim.Brain(alice);
            Assert.AreSame(At("bar_stool_1"), decision.Object, "the only stool that is not in there, used last or not");
        }

        /// <summary>Two people asked to share a table both get there, and sit facing each other.</summary>
        [Test]
        public void TheProducerCanSeatRivalsAtATable()
        {
            var set = Velvet();
            Assert.AreEqual(3, set.seatPairs.Length);
            for (int seed = 1; seed <= 20; seed++)
            {
                var sim = PlayableSetBuilder.CreateSimulation(set, seed);
                sim.EarlySocialHook = false;
                sim.Brain = _ => Decision.Idle;
                Assert.IsTrue(sim.Producer.SeatRivalsAvailable);
                AgentSim alice = sim.Agents[0], bob = sim.Agents[1];
                foreach (var agent in sim.Agents)
                {
                    sim.Producer.SetTrust(agent, 100f);
                    agent.Needs.Set(NeedType.Hunger, 100f);
                    agent.Needs.Set(NeedType.Energy, 100f);
                }
                sim.Producer.Issue(ProducerMove.SeatRivals, alice, bob);
                for (int i = 0; i < 60 * 60; i++)
                {
                    sim.Tick(Frame);
                    if (alice.UsingObject == null || bob.UsingObject == null)
                        continue;
                    string a = alice.UsingObject.Id, b = bob.UsingObject.Id;
                    Assert.AreEqual(a.Substring(0, a.Length - 1), b.Substring(0, b.Length - 1), "the same table");
                    Assert.AreNotEqual(a, b);
                    return;
                }
            }
            Assert.Fail("nobody ever sat down together");
        }

        [Test]
        public void WithNoOtherSeatFreeTheNearestWillDo()
        {
            var set = Velvet();
            set.stations = set.stations.Where(s => s.kind != "coffee_machine" || s.id == "bar_stool_1").ToArray();
            var sim = PlayableSetBuilder.CreateSimulation(set, 1);
            int uses = 0;
            sim.InteractionStarted += (agent, obj) => { if (obj.Id == "bar_stool_1") uses++; };
            for (int i = 0; i < Day; i++)
                sim.Tick(Frame);
            Assert.Greater(uses, 1);
        }

        /// <summary>Two people set off to talk to each other where nobody has room to stand beside anyone.</summary>
        [Test]
        public void TwoWhoWalkUpToEachOtherWithNoRoomGiveUp()
        {
            var set = Velvet();
            set.stations = Array.Empty<SetStationData>();
            // A room five cells across: everywhere is closer than people stand to talk.
            for (int row = 0; row < set.grid.rows; row++)
            {
                var line = new StringBuilder(new string('#', set.grid.columns));
                if (row >= 10 && row < 13)
                    for (int col = 10; col < 15; col++)
                        line[col] = '.';
                set.blockedRows[row] = line.ToString();
            }
            foreach (var spawn in set.spawns)
                (spawn.col, spawn.row) = (12, 11);
            var sim = PlayableSetBuilder.CreateSimulation(set, 1);
            sim.EarlySocialHook = false;
            sim.Brain = _ => Decision.Idle;
            AgentSim alice = sim.Agents[0], bob = sim.Agents[1];
            alice.Position = set.CellToSim(10, 11);
            bob.Position = set.CellToSim(14, 11);
            alice.Execute(Decision.Wander); // so that each of them sees the other on the move
            Assert.AreEqual(AgentState.Walking, alice.State);
            bob.Execute(Decision.TalkTo(alice));
            alice.Execute(Decision.TalkTo(bob));
            Assert.AreEqual(AgentState.Walking, alice.State);
            Assert.AreEqual(AgentState.Walking, bob.State);
            for (int i = 0; i < 5 * 60; i++)
                sim.Tick(Frame);
            Assert.IsFalse(alice.State == AgentState.Walking && bob.State == AgentState.Walking && alice.TargetAgent == bob && bob.TargetAgent == alice, "still going round each other");
        }

        [Test]
        public void OverThreeDaysNobodyOverlapsGetsStuckOrGoesWithout([Values(1, 2, 3, 4)] int seed)
        {
            var set = Velvet();
            var sim = Open(seed);
            int talks = 0, uses = 0;
            sim.InteractionFinished += (_, __) => uses++;
            sim.Conversations.Started += _ => talks++;
            var walking = new int[sim.Agents.Count];
            var inside = new int[sim.Agents.Count, sim.Agents.Count];
            var lastUse = sim.Agents.ToDictionary(a => a, _ => 0);
            int step = 0;
            sim.InteractionFinished += (agent, _) => lastUse[agent] = step;
            for (; step < Day * 3; step++)
            {
                sim.Tick(Frame);
                for (int i = 0; i < sim.Agents.Count; i++)
                {
                    var agent = sim.Agents[i];
                    Assert.IsTrue(sim.Nav.IsWalkable(agent.Position), $"{agent.Name} is in the furniture at {agent.Position}");
                    walking[i] = agent.State == AgentState.Walking ? walking[i] + 1 : 0;
                    Assert.Less(walking[i], 15 * 60, $"{agent.Name} has walked for 15 seconds");
                }
                for (int i = 0; i < sim.Agents.Count; i++)
                {
                    var a = sim.Agents[i];
                    for (int j = i + 1; j < sim.Agents.Count; j++)
                    {
                        // People pass each other on the way. Nobody stops there, bar the one step before they move aside.
                        var b = sim.Agents[j];
                        bool passing = a.State == AgentState.Walking || b.State == AgentState.Walking;
                        inside[i, j] = !passing && Vector2.Distance(Drawn(set, a), Drawn(set, b)) < (HalfWidth(a) + HalfWidth(b)) * set.primitiveCharacterScale ? inside[i, j] + 1 : 0;
                        Assert.LessOrEqual(inside[i, j], 2, $"{a.Name} {a.State} is inside {b.Name} {b.State}");
                    }
                }
                if (step % 60 != 0)
                    continue;
                foreach (var a in sim.Agents)
                {
                    Assert.Less(step - lastUse[a], 60 * 60 * 14, $"{a.Name} has used nothing for 14 hours");
                    foreach (var need in NeedTypes.Core)
                        Assert.Greater(a.Needs.Get(need), 10f, $"{a.Name}: {need}");
                }
            }
            Assert.Greater(talks, 15);
            Assert.Greater(uses, 150);
        }

        [Test]
        public void SecretsStillComeOut()
        {
            int exposed = 0, admitted = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                var sim = Open(seed);
                sim.Secrets.Exposed += _ => exposed++;
                sim.Secrets.Admitted += _ => admitted++;
                for (int i = 0; i < Day * 5; i++)
                    sim.Tick(Frame);
            }
            // About one a day in the measurements of unity/SECRET_PACING.md.
            Assert.That(exposed, Is.InRange(8, 40));
            Assert.Greater(admitted, 10);
        }

        [Test]
        public void TheSameSeedReplaysTheSameNight()
        {
            string Trace(int seed)
            {
                var sim = Open(seed);
                var trace = new StringBuilder();
                sim.Conversations.LineSpoken += (_, speaker, __, line, ___, ____) => trace.Append(speaker.Id).Append(line);
                for (int i = 0; i < Day; i++)
                {
                    sim.Tick(Frame);
                    if (i % 300 == 0)
                        foreach (var agent in sim.Agents)
                            trace.Append($"{agent.Position.x:0.000},{agent.Position.y:0.000},{agent.State};");
                }
                return trace.ToString();
            }

            string first = Trace(42);
            Assert.IsTrue(first == Trace(42));
            Assert.IsFalse(first == Trace(43));
        }

        // --- Nobody works in a bar ---

        static readonly Regex Work = new Regex(@"\b(work\w*|desks?|tasks?|behind|office|deadlines?)\b", RegexOptions.IgnoreCase);

        [Test]
        public void NoReasonForAnyNeedAtAnyLevelIsAboutWork([Values("", "piano", "microphone", "everything")] string taken)
        {
            var sim = Open(3);
            sim.EarlySocialHook = false;
            var brain = sim.Brain;
            sim.Brain = _ => Decision.Idle;
            foreach (var station in sim.Office.Objects)
                if (taken == "everything" || station.Id == taken)
                    station.Occupy("somebody");
            var stage = new System.Collections.Generic.HashSet<string>();
            foreach (var agent in sim.Agents)
            {
                foreach (var need in NeedTypes.Core)
                {
                    for (int level = 0; level <= 100; level++)
                    {
                        for (int again = 0; again < 8; again++)
                        {
                            foreach (var other in NeedTypes.Core)
                                agent.Needs.Set(other, 100f);
                            agent.Needs.Set(need, level);
                            Decision decision = brain(agent);
                            Assert.IsFalse(Work.IsMatch(decision.Reason ?? ""), $"{agent.Id} {need} {level}: {decision.Reason}");
                            if (decision.Object?.Type == "desk")
                                stage.Add(decision.Reason);
                        }
                    }
                }
            }
            string[] piano = { "Itching to play: going to the piano", "In the mood to play: going to the piano" };
            string[] song = { "Itching to sing: going to the microphone", "In the mood for a song: going to the microphone" };
            if (taken == "piano")
                CollectionAssert.AreEquivalent(song, stage);
            else if (taken == "microphone")
                CollectionAssert.AreEquivalent(piano, stage);
            else if (taken == "everything")
                CollectionAssert.IsEmpty(stage);
            else
                CollectionAssert.IsSubsetOf(stage, piano.Concat(song));
        }

        /// <summary>Days with every need low again and again and the producer at it, so there are reasons from moves and from memories.</summary>
        [Test]
        public void NoReasonInFreePlayIsAboutWork([Values(1, 2, 3)] int seed)
        {
            var sim = Open(seed);
            var rng = new System.Random(seed);
            int moves = 0, remembered = 0;
            for (int step = 0; step < Day * 4; step++)
            {
                sim.Tick(Frame);
                if (step % (Day / 8) == 100)
                    foreach (var agent in sim.Agents)
                        agent.Needs.Set(NeedTypes.Core[rng.Next(NeedTypes.Core.Length)], rng.Next(5, 100));
                if (step % (Day / 2) == Day / 4)
                {
                    int a = rng.Next(5), b = (a + 1 + rng.Next(4)) % 5;
                    if (sim.Producer.Issue((ProducerMove)rng.Next(3), sim.Agents[a], sim.Agents[b]) != null)
                        moves++;
                }
                if (step % 30 != 0)
                    continue;
                foreach (var agent in sim.Agents)
                {
                    foreach (var reason in agent.Reasons.Recent)
                    {
                        Assert.IsFalse(Work.IsMatch(reason.Text), reason.Text);
                        remembered += reason.Memory != null ? 1 : 0;
                    }
                }
            }
            Assert.Greater(moves, 0);
            Assert.Greater(remembered, 0);
        }

        /// <summary>Somebody else got to the piano first, and that is held against them.</summary>
        [Test]
        public void ThePianoTakenIsNotRememberedAsWork()
        {
            var sim = Open(1);
            sim.EarlySocialHook = false;
            var brain = sim.Brain;
            sim.Brain = _ => Decision.Idle;
            AgentSim alice = sim.Agents[0], bob = sim.Agents[1];
            var piano = sim.Office.Objects.Single(o => o.Id == "piano");
            alice.Execute(Decision.GoTo(piano));
            piano.Occupy(bob);
            for (int i = 0; i < 20 * 60 && alice.State == AgentState.Walking; i++)
                sim.Tick(Frame);
            var lost = alice.Memories.All.Single();
            Assert.AreEqual(MemoryKind.SeatTaken, lost.Kind);

            foreach (var other in sim.Agents.Skip(2))
                other.Position = sim.Office.Objects.Single(o => o.Id == "confession_booth").UsePoint;
            bob.Position = alice.Position + new Vector2(20f, 0f);
            var reasons = new System.Collections.Generic.List<Decision>();
            for (int again = 0; again < 100; again++)
            {
                foreach (var need in NeedTypes.Core)
                    alice.Needs.Set(need, 100f);
                alice.Needs.Set(NeedType.Social, 60f);
                reasons.Add(brain(alice));
            }
            var avoiding = reasons.Where(d => d.Memory == lost).ToList();
            Assert.IsNotEmpty(avoiding);
            StringAssert.Contains("took the piano I wanted", avoiding[0].Reason);
            foreach (var decision in reasons)
                Assert.IsFalse(Work.IsMatch(decision.Reason ?? ""), decision.Reason);
        }

        /// <summary>The Studio and the test office have desks, and people there say they work at them.</summary>
        [Test]
        public void WhereThereAreDesksTheReasonIsStillWork([Values(false, true)] bool studio)
        {
            var sim = studio ? PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("studio"), 1) : new Simulation(1);
            var agent = sim.Agents[0];
            string desk = studio ? "writer desk" : "desk";
            string At(float level)
            {
                foreach (var need in NeedTypes.Core)
                    agent.Needs.Set(need, 100f);
                agent.Needs.Set(NeedType.Productivity, level);
                return sim.Brain(agent).Reason;
            }
            Assert.AreEqual("Far behind on work: going to the " + desk, At(20f));
            Assert.AreEqual("Work to catch up on: going to the " + desk, At(50f));
        }

        /// <summary>The whole room, from the top of the back wall to the front edge, in a 16:9 and a 16:10 window.</summary>
        [Test]
        public void TheDefaultViewHoldsTheWholeRoom([Values(16f / 9f, 16f / 10f)] float aspect)
        {
            var cam = Velvet().camera;
            Assert.AreEqual(0f, cam.defaultYaw);
            double pitch = cam.defaultPitch * Math.PI / 180.0;
            float half = (float)Math.Tan(cam.fieldOfView * Math.PI / 360.0), cos = (float)Math.Cos(pitch), sin = (float)Math.Sin(pitch);
            foreach (float x in new[] { -9.69f, 9.69f })
            {
                foreach (var (y, z) in new[] { (-0.7f, -5.32f), (0.47f, -5.18f), (4.08f, 5.22f), (0f, 5f) })
                {
                    float up = y - cam.focusY, away = z - cam.focusZ;
                    float depth = cam.defaultDistance + away * cos - up * sin;
                    float height = up * cos + away * sin;
                    Assert.Less(Mathf.Abs(x - cam.focusX) / (depth * half * aspect), 0.98f, $"cut off at the side: {x}, {y}, {z}");
                    Assert.Less(Mathf.Abs(height) / (depth * half), 0.9f, $"cut off at the top or bottom: {x}, {y}, {z}");
                }
            }
        }
    }
}
