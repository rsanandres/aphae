using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;
using static Aphae.Tests.SetStage;

namespace Aphae.Tests
{
    /// <summary>Pool set: layout, the cabin, lines, weeks of play, and the Arcade unchanged from main.</summary>
    public class PoolSetTests
    {
        // The tub with its wooden edge, as the set moves it. Seen from above, in the room's own directions: x, then z.
        static readonly Rect Tub = new Rect(-1.08f, -3.78f, 10.38f, 5.96f);

        static PlayableSetDefinition Pool() => PlayableSetDefinition.Load("pool");
        static Simulation Open(int seed) => SetStage.Open("pool", seed);

        static float FromTheTub(Vector2 at) => new Vector2(
            Mathf.Max(Mathf.Max(Tub.xMin - at.x, at.x - Tub.xMax), 0f),
            Mathf.Max(Mathf.Max(Tub.yMin - at.y, at.y - Tub.yMax), 0f)).magnitude;

        static readonly Regex Work = new Regex(@"\b(work\w*|desks?|tasks?|behind|office|deadlines?|confession booth|photo booth)\b", RegexOptions.IgnoreCase);

        // Nobody is laughed at for how they look, nobody is in danger, and nobody talks about what they wear to swim.
        static readonly Regex NotAtThePool = new Regex(
            @"\b(drown\w*|sink\w*|sank|lifeguard|rescue\w*|bikini|swimsuits?|swimwear|trunks|fat|thin|skinny|weight|heavy|belly|naked|undress\w*|cabinets?|high scores?|hockey|dance floor|piano|microphone|snack bar)\b",
            RegexOptions.IgnoreCase);

        static readonly string[] ActivityKeys = { "swim", "dip", "table", "chat", "splash", "splashedFriend", "splashedRival", "stayOut" };

        // ParityTrace hashes of the Arcade taken on an unmodified copy of main at 049d318, four days a run. The other sets and the episode are in ArcadeSetTests.
        // Never take them again from a branch that changes the sim.
        static readonly (int seed, string arcade)[] ArcadeOnMain =
        {
#if UNITY_5_3_OR_NEWER
            (1, "1f3cfdb50ed692e8bf45d5a374bd6911f39582fe1dfd767e4ff82276bbed5037"),
            (2, "f32d6ad822ff99b09a0e9dad50d6ff5cca21b49b10fce2451163bd39e0af2bf2"),
            (3, "e649f03f11d1cab1347a3accf60d56413673e552697bc130dda524169b73e30a"),
            (4, "6987aa820881e42d3e6ebd5690ee5651c898c354be74c9fb7d4c451a19a9d6df"),
            (5, "e748ea0284a7039f946ffcefe3d8501b5d5f1da4661782005e7e20ad6be6ec45"),
            (6, "554842c6e8acbcdbdfea7f0ed36259bc1f754be05ed2623f6de7ad5ea7c908c7"),
#else
            (1, "8f1728ca87a73730dc6426c5a9e19a092bbeaaeb0b473ffb2ac82ecb65741828"),
            (2, "feb028da620d0ace3f4580a36f5ef655a6419205479ff4b45c99af4c55217971"),
            (3, "1e2dbeca5ac600fb0a485c4b912fdf07c014a0f491d14c4e64df0c536c6aa7d4"),
            (4, "71403ae654d7ff56bde49fe8fb8721fc24999544a6b61e4ca6f4bd2be5fefab1"),
            (5, "f9f1528c0e598a0822333e76f37743f02463461fca7d66a65d16d3e3329bae2e"),
            (6, "40564ddfe6e99405991a603de560aa126f275e91442c004e4e506e88e10f4dec"),
#endif
        };

        [Test]
        public void TheArcadePlaysAsItDoesOnMain()
        {
            Assert.GreaterOrEqual(ArcadeOnMain.Length, 6);
            foreach (var (seed, arcade) in ArcadeOnMain)
                Assert.AreEqual(arcade, ParityTrace.OfDays(SetStage.Open("arcade", seed), 4), $"Arcade, seed {seed}");
        }

        // --- The place ---

        [Test]
        public void FivePeopleAndAllTenPlacesReachable()
        {
            var set = Pool();
            Assert.AreEqual("Pool", set.displayName);
            CollectionAssert.AreEqual(PersonalityProfile.CastIds, set.spawns.Select(s => s.id));
            Assert.IsTrue(PlayableSetBuilder.ValidateReachability(set, out string error), error);
            var count = PlayableSetBuilder.CreateOffice(set).Objects.GroupBy(o => o.Type).ToDictionary(g => g.Key, g => g.Count());
            CollectionAssert.AreEquivalent(new Dictionary<string, int>
            {
                [OfficeObject.SwimRing] = 2, [OfficeObject.PoolEdge] = 2, [OfficeObject.DrinkTable] = 2,
                ["couch"] = 2, ["coffee_machine"] = 1, [OfficeObject.ConfessionBooth] = 1,
            }, count);
            Assert.AreEqual(1, set.seatPairs.Length);
        }

        [Test]
        public void ThePoolIsLastAndTheEpisodeStaysInTheStudio()
        {
            var order = new[] { "pool", "arcade", "velvet", "studio" }.Select(PlayableSetDefinition.Load).ToList();
            order.Sort((a, b) => PlayableSetDefinition.CompareOrder(a.id, a.order, b.id, b.order));
            CollectionAssert.AreEqual(new[] { "studio", "velvet", "arcade", "pool" }, order.Select(d => d.id));
            Assert.AreEqual("studio", EpisodeData.Load().set);
        }

        [Test]
        public void TheTubAndTheFurnitureAreBlockedAndPlacesKeepApart()
        {
            var set = Pool();
            var office = PlayableSetBuilder.CreateOffice(set);
            var grid = new NavGrid(office.Bounds);
            grid.Rebuild(office.Obstacles(), office.StaticBlockedCells);
            foreach (var (name, x, z) in new[]
            {
                ("water", 4f, -0.8f), ("near side", 4f, -3.6f), ("far side", 4f, 2f), ("open side", -0.9f, 0f),
                ("behind the tub", 4f, 3.4f), ("in front of the tub", 4f, -4.4f), ("table", 0.4f, 3.87f),
                ("left lounger", -4.25f, -1.5f), ("right lounger", -7.7f, -1.5f), ("bar", -5f, 3.5f), ("cabin", -8.25f, 3.6f),
            })
                Assert.IsFalse(grid.IsWalkable(set.WorldXZToSim(x, z)), name + " must be blocked");

            for (int i = 0; i < office.Objects.Count; i++)
                for (int j = i + 1; j < office.Objects.Count; j++)
                    Assert.GreaterOrEqual(Vector2.Distance(office.Objects[i].UsePoint, office.Objects[j].UsePoint), PersonalSpace.SettleDistance * set.personalSpace,
                        $"{office.Objects[i].Id} and {office.Objects[j].Id}");
        }

        /// <summary>All five in every place they could be at once: nobody sits in anybody else.</summary>
        [Test]
        public void ThereIsRoomForAnybodyBesideAnybody()
        {
            var set = Pool();
            var widest = 0.456f * set.primitiveCharacterScale;
            for (int i = 0; i < set.stations.Length; i++)
                for (int j = i + 1; j < set.stations.Length; j++)
                {
                    var (a, b) = (set.stations[i], set.stations[j]);
                    Assert.GreaterOrEqual(Vector2.Distance(new Vector2(a.useWorldX, a.useWorldZ), new Vector2(b.useWorldX, b.useWorldZ)), widest * 2f - Brush, $"{a.id} and {b.id}");
                }
        }

        /// <summary>Boo is the widest. Wherever the floor lets somebody walk on their way to anything, Boo passes the tub without touching it.</summary>
        [Test]
        public void BooWalksFromAnywhereToAnywhereClearOfTheTub()
        {
            var set = Pool();
            var sim = Quiet("pool");
            var boo = Who(sim, "alice");
            float body = HalfWidth(boo) * set.primitiveCharacterScale;
            foreach (var from in sim.Office.Objects)
                foreach (var to in sim.Office.Objects)
                {
                    if (from == to)
                        continue;
                    var path = sim.Pathfinder.FindPath(from.UsePoint, to.UsePoint);
                    Assert.IsNotNull(path, $"{from.Id} to {to.Id}");
                    Vector2 at = from.UsePoint;
                    foreach (Vector2 next in path)
                    {
                        Assert.IsTrue(sim.Nav.LineClear(at, next), $"{from.Id} to {to.Id}");
                        for (int i = 0; i <= 20; i++)
                        {
                            Vector2 here = set.SimToWorldXZ(at + (next - at) * (i / 20f));
                            Assert.GreaterOrEqual(FromTheTub(here), body, $"{from.Id} to {to.Id} at {here}");
                        }
                        at = next;
                    }
                }
        }

        /// <summary>Into the water there is one way, over the ladder. It is high enough on top to clear the edge.</summary>
        [Test]
        public void TheOnlyWayIntoTheWaterIsTheLadder()
        {
            var set = Pool();
            foreach (var obj in PlayableSetBuilder.CreateOffice(set).Objects.Where(o => o.Type == OfficeObject.SwimRing))
            {
                Assert.AreEqual("ladder", obj.Way.Through);
                for (float along = 0f; along <= obj.Way.Length; along += 0.5f)
                {
                    Vector2 at = set.SimToWorldXZ(obj.Way.PointAt(along));
                    float height = obj.Way.HeightAt(along);
                    bool overTheEdge = Mathf.Abs(at.y + 3.6f) < 0.18f && at.x > Tub.xMin;
                    if (overTheEdge)
                    {
                        Assert.AreEqual(4.12f, at.x, 0.3f, "over the edge somewhere else than the ladder");
                        Assert.GreaterOrEqual(height, 1f, "through the edge");
                    }
                    if (height == 0f)
                        Assert.GreaterOrEqual(FromTheTub(at), 0.456f * set.primitiveCharacterScale, $"{obj.Id} at {at}");
                }
            }
        }

        [Test]
        public void TheCabinIsPrivateAndBooFitsTheOpening()
        {
            var set = Pool();
            var cabin = set.FindStation("confession_booth");
            Assert.AreEqual(-1f, cabin.facingZ, "it faces the camera");
            var office = PlayableSetBuilder.CreateOffice(set);
            var area = BoothPrivacy.AreaOf(office.Objects.Single(o => o.Type == OfficeObject.ConfessionBooth));
            CollectionAssert.IsEmpty(office.Objects.Where(o => o.Type != OfficeObject.ConfessionBooth && area.Contains(o.UsePoint)).Select(o => o.Id));

            float hands = 0.614f * set.primitiveCharacterScale, sheet = 0.456f * set.primitiveCharacterScale;
            var left = set.props.Where(p => p.name.StartsWith("Cabin curtain left") || p.name == "Cabin left wall").ToList();
            var right = set.props.Where(p => p.name.StartsWith("Cabin curtain right") || p.name == "Cabin right wall").ToList();
            Assert.AreEqual(6, left.Count + right.Count);
            foreach (var side in left.Concat(right))
                Assert.Greater(Mathf.Abs(side.x - cabin.useWorldX) - side.size[0] * 0.5f, hands + 0.03f, side.name + " cuts into Boo");
            float opening = left.Min(p => p.x - p.size[0] * 0.5f) - right.Max(p => p.x + p.size[0] * 0.5f);
            Assert.GreaterOrEqual(opening, 1.70f, "the opening");

            // No gap to see through at the sides: wall, curtain and back meet.
            var back = set.props.Single(p => p.name == "Cabin back");
            Assert.Greater(back.z - back.size[2] * 0.5f - cabin.useWorldZ, sheet + 0.03f, "Boo sits through the back");
            foreach (var wall in new[] { left.Single(p => p.name.EndsWith("wall")), right.Single(p => p.name.EndsWith("wall")) })
            {
                Assert.GreaterOrEqual(wall.z + wall.size[2] * 0.5f, back.z - back.size[2] * 0.5f, "wall and back");
                foreach (var curtain in set.props.Where(p => p.name.StartsWith("Cabin curtain " + (wall.name.Contains("left") ? "left" : "right"))))
                    Assert.LessOrEqual(Mathf.Abs(curtain.x - wall.x), (curtain.size[0] + wall.size[0]) * 0.5f, curtain.name + " and the wall");
            }
        }

        [Test]
        public void TheDefaultViewHoldsTheWholeSet([Values(16f / 9f, 16f / 10f)] float aspect)
        {
            var cam = Pool().camera;
            Assert.AreEqual(0f, cam.defaultYaw);
            double pitch = cam.defaultPitch * Math.PI / 180.0;
            float half = (float)Math.Tan(cam.fieldOfView * Math.PI / 360.0), cos = (float)Math.Cos(pitch), sin = (float)Math.Sin(pitch);
            foreach (float x in new[] { -9.4f, 9.4f })
                foreach (var (y, z) in new[] { (-0.3f, -5f), (4.52f, 4.95f), (0f, 5f) })
                {
                    float up = y - cam.focusY, away = z - cam.focusZ;
                    float depth = cam.defaultDistance + away * cos - up * sin;
                    Assert.Less(Mathf.Abs(x - cam.focusX) / (depth * half * aspect), 0.98f, $"cut off at the side: {x}, {y}, {z}");
                    Assert.Less(Mathf.Abs(up * cos + away * sin) / (depth * half), 0.9f, $"cut off above or below: {x}, {y}, {z}");
                }
        }

        // --- Words ---

        static void CheckLine(string line, string where)
        {
            Assert.IsFalse(string.IsNullOrEmpty(line) || line == "...", where);
            Assert.IsFalse(line.Contains('—') || line.Contains('–'), $"dash in {where}: {line}");
            Assert.IsFalse(OfficeTalk.IsMatch(line), $"office talk in {where}: {line}");
            Assert.IsFalse(NotAtThePool.IsMatch(line), $"does not belong in {where}: {line}");
            Assert.IsFalse(OldNames.IsMatch(line), $"old name in {where}: {line}");
        }

        [Test]
        public void EveryLineFitsThePoolAndWhoeverSaysIt()
        {
            var pool = PlaceLines.Load("pool");
            Assert.IsNotNull(pool);
            var shared = new HashSet<string>(DialogueLines.Load().Pools().SelectMany(p => p.Value));
            var sharedSecrets = new HashSet<string>(PersonalityProfile.CastIds.SelectMany(id => SecretPool.Load().For(id)).Select(s => s.text));
            var added = new List<string>();
            foreach (var kind in DialogueLines.Load().At(pool).Pools())
            {
                Assert.GreaterOrEqual(kind.Value.Length, kind.Key == "neutral_late" ? 2 : kind.Key.StartsWith("trait_") ? 5 : 10, kind.Key);
                foreach (string line in kind.Value)
                    CheckLine(line, kind.Key);
                added.AddRange(kind.Value.Where(line => !shared.Contains(line)));
            }
            Assert.Greater(added.Count, 15);
            var secrets = SecretPool.Load().At(pool);
            foreach (string id in PersonalityProfile.CastIds)
            {
                Assert.GreaterOrEqual(pool.Own(id).Count, 5, id);
                Assert.GreaterOrEqual(secrets.For(id).Count, 3, id);
                added.AddRange(pool.Own(id));
                foreach (var secret in secrets.For(id))
                {
                    CheckLine(secret.text, id + " secret");
                    if (!sharedSecrets.Contains(secret.text))
                        added.Add(secret.text);
                }
                foreach (string key in ActivityKeys)
                {
                    // Mona is never in a ring, and of those who swim only Dot is shy of it.
                    bool inWater = key == "swim" || key.StartsWith("splash");
                    if ((id == "dave" && inWater) || (key == "stayOut" && id != "bob" && id != "dave"))
                        continue;
                    Assert.GreaterOrEqual(pool.Activity(id, key).Count, 1, $"{id} {key}");
                    added.AddRange(pool.Activity(id, key));
                }
            }
            Assert.Greater(added.Count, 90);
            foreach (string line in added)
            {
                CheckLine(line, "the Pool");
                Assert.IsFalse(NotTheirBodies.IsMatch(line), line);
            }
        }

        /// <summary>Lines about work that the shared list does not mark. The Pool leaves them out, and the other places keep them.</summary>
        [Test]
        public void NobodyAtThePoolTalksAboutWork()
        {
            var all = DialogueLines.Load();
            var said = all.Pools().SelectMany(p => p.Value).ToList();
            var here = all.At(PlaceLines.Load("pool")).Pools().SelectMany(p => p.Value).ToList();
            var leftOut = PlaceLines.Load("pool").LeftOut;
            Assert.Greater(leftOut.Count, 5);
            foreach (string line in leftOut)
                Assert.IsTrue(said.Contains(line), "not in dialogue.json any more: " + line);
            foreach (string line in here)
                Assert.IsFalse(Regex.IsMatch(line, @"\b(work|working|team)\b", RegexOptions.IgnoreCase) && !line.Contains("really good team"), line);
            Assert.AreEqual(0, PlaceLines.Load("arcade").LeftOut.Count);
            Assert.AreEqual(0, PlaceLines.Load("bar").LeftOut.Count);
        }

        // Mona may say any shared line, and so may somebody who has just floated. So nobody in them is in a ring, wants one, or says whether they have been in.
        static readonly Regex TheSpeakerSwims = new Regex(
            @"\b(I|I'm|I'd|I've|I'll|me|my|we|we're|us)\b[^.!?]*\b(rings?|swim\w*|swam|float\w*|ladder|been in|get in|got in|getting in|splash(ed|es)? me|next)\b|\b(rings?|swimming|floating)\b[^.!?]*\b(I|I'm|I'd|I've|I'll|me|my)\b",
            RegexOptions.IgnoreCase);

        [Test]
        public void NoSharedLineHasTheSpeakerInTheWater()
        {
            foreach (string line in new[]
            {
                "Swimming makes me hungry, and I haven't even been in.", "I was about to use that ring, {listener}.",
                "Every time I hear a splash I think I'm next.", "I could float here all day.",
            })
                Assert.IsTrue(TheSpeakerSwims.IsMatch(line), "the check itself: " + line);

            var shared = new HashSet<string>(DialogueLines.Load().Pools().SelectMany(p => p.Value));
            var added = DialogueLines.Load().At(PlaceLines.Load("pool")).Pools().SelectMany(p => p.Value).Where(line => !shared.Contains(line)).ToList();
            Assert.Greater(added.Count, 15);
            foreach (string line in added)
                Assert.IsFalse(TheSpeakerSwims.IsMatch(line), line);
        }

        // Things people mention that the Pool does not have. It does have plants, stools, a table, drinks and lights.
        static readonly Regex NotInHere = new Regex(
            @"\b(lunch|breakfast|dinner|ficus|rota|printers?|stairs|clocks?|windows?|kitchen|fridge|microwave|stage|microphone|piano|curtain call|olives?|coasters?|desks?|e-?mails?|meetings?|office|any other business|columns?|bugs?|messages?|rounds|snack bar|cabinets?|high scores?|tokens?|tickets?|joysticks?|sofas?)\b",
            RegexOptions.IgnoreCase);

        [Test]
        public void TheProducerHearsOfNothingThePoolDoesNotHave()
        {
            var producer = Open(1).Producer;
            foreach (string id in PersonalityProfile.CastIds.Append("*").Append("somebody new"))
                foreach (string key in ProducerAnswers)
                {
                    string line = producer.Answer(id, key);
                    CheckLine(line, $"{id} {key}");
                    Assert.IsFalse(NotInHere.IsMatch(line), $"{id} {key}: {line}");
                }
            Assert.AreEqual("Fine. I'll take it. I had a gap before my float.", producer.Answer("alice", "starWorks"));
        }

        static void CheckReason(string text, string when)
        {
            Assert.IsFalse(Work.IsMatch(text) || OfficeTalk.IsMatch(text) || OldNames.IsMatch(text) || NotAtThePool.IsMatch(text), $"{when}: {text}");
        }

        [Test]
        public void NoReasonForAnyNeedAtAnyLevelIsAboutWork([Values(false, true)] bool everythingBusy)
        {
            var sim = Open(3);
            sim.EarlySocialHook = false;
            var brain = sim.Brain;
            if (everythingBusy)
                foreach (var station in sim.Office.Objects)
                    station.Occupy("somebody");
            foreach (var agent in sim.Agents)
                foreach (var need in NeedTypes.Core)
                    for (int level = 2; level <= 100; level += 7)
                        for (int again = 0; again < 12; again++)
                        {
                            Content(agent);
                            agent.Needs.Set(need, level);
                            var decision = brain(agent);
                            CheckReason(decision.Reason ?? "", $"{agent.Id} {need} {level}");
                            Assert.IsFalse(agent.Id == "dave" && decision.Object?.Type == OfficeObject.SwimRing, "Mona does not get in");
                        }
        }

        // --- A week ---

        [Test]
        public void AWeekAtThePool() => Days(1, 7);

        [Test]
        public void TwoDaysAtThePool([Values(2, 3)] int seed) => Days(seed, 2);

        [Test, Explicit("Forty weeks with the same checks. Takes a few minutes.")]
        public void FortyWeeksAtThePool() =>
            System.Threading.Tasks.Parallel.For(1, 41, seed => Days(seed, 7));

        // The messages are only put together when something is wrong: there are millions of steps.
        static void Days(int seed, int days)
        {
            var set = Pool();
            var sim = Open(seed);
            int n = sim.Agents.Count, step = 0;
            var used = new HashSet<string>();
            var lastUse = sim.Agents.ToDictionary(a => a, _ => 0);
            var walking = new int[n];
            var inside = new int[n, n];
            sim.InteractionFinished += (agent, obj) =>
            {
                lastUse[agent] = step;
                used.Add(obj.Id);
            };
            sim.Activities.Remarked += (who, line, _) =>
            {
                CheckLine(line, who.Id);
                Assert.IsFalse(line.Contains("{"), line);
            };
            for (; step < Day * days; step++)
            {
                sim.Tick(Frame);
                for (int i = 0; i < n; i++)
                {
                    var a = sim.Agents[i];
                    if (a.OffTheFloor)
                    {
                        if (a.Id == "dave" && a.TargetObject?.Type == OfficeObject.SwimRing)
                            Assert.Fail("Mona in the water");
                    }
                    else
                    {
                        if (!sim.Nav.IsWalkable(a.Position))
                            Assert.Fail($"{a.Name} in something at {a.Position}");
                        if (step % 6 == 0 && FromTheTub(set.SimToWorldXZ(a.Position)) < HalfWidth(a) * set.primitiveCharacterScale)
                            Assert.Fail($"{a.Name} in the side of the pool at {a.Position}");
                    }
                    walking[i] = a.State == AgentState.Walking ? walking[i] + 1 : 0;
                    if (walking[i] >= 30 * 60)
                        Assert.Fail($"{a.Name} on the way for 30 seconds, off the floor: {a.OffTheFloor}");
                    for (int j = i + 1; j < n; j++)
                    {
                        var b = sim.Agents[j];
                        bool inTheWater = a.Height > 0f && b.Height > 0f;
                        bool passing = !inTheWater && (a.State == AgentState.Walking || b.State == AgentState.Walking);
                        inside[i, j] = !passing && Overlap(set, a, b) ? inside[i, j] + 1 : 0;
                        if (inside[i, j] > 2)
                            Assert.Fail($"{a.Name} ({a.State} {a.UsingObject?.Id}@{Drawn(set, a)}) in {b.Name} ({b.State} {b.UsingObject?.Id}@{Drawn(set, b)})");
                    }
                }
                if (step % 60 != 0)
                    continue;
                foreach (var a in sim.Agents)
                {
                    Assert.Less(step - lastUse[a], 60 * 60 * 14, $"{a.Name} used nothing for 14 hours");
                    foreach (var need in NeedTypes.Core)
                        Assert.Greater(a.Needs.Get(need), 10f, $"{a.Name} {need}");
                    Assert.LessOrEqual(a.Memories.All.Count(m => m.Kind == MemoryKind.Splashed), 4, "one splash remembered for each person");
                    foreach (var reason in a.Reasons.Recent)
                        CheckReason(reason.Text, $"seed {seed}");
                }
            }
            CollectionAssert.AreEquivalent(set.stations.Select(s => s.id), used, "every place is used");
            var act = sim.Activities;
            Assert.Greater(act.SharedSwims, 2 * days);
            Assert.Greater(act.Dips, 2 * days);
            Assert.Greater(act.TableDrinks, 2 * days);
            Assert.Greater(act.PoolChats, 2 * days);
            if (days == 7)
                Assert.Greater(act.Splashes, 3);
        }

        [Test]
        public void TheSameSeedReplaysTheSameWeek()
        {
            string first = ParityTrace.OfDays(Open(42), 2);
            Assert.AreEqual(first, ParityTrace.OfDays(Open(42), 2));
            Assert.AreNotEqual(first, ParityTrace.OfDays(Open(43), 2));
        }
    }
}
