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
    /// <summary>The Story room: layout, the booth, lines, weeks of play, and the Pool unchanged from main.</summary>
    public class StoryRoomSetTests
    {
        static PlayableSetDefinition Room() => PlayableSetDefinition.Load("story_room");
        static Simulation Open(int seed) => SetStage.Open("story_room", seed);

        static readonly string[] ActivityKeys =
        {
            "pitch", "build", "shootDown", "react", "pitchNoShow", "pin", "moveCard", "putBack", "stare",
            "cardMovedFriend", "cardMovedRival", "wrote", "stuck", "table", "chat",
        };

        // ParityTrace hashes of the Pool taken on an unmodified copy of main at 532cce7, four days a run. The Arcade is in PoolSetTests, and the other sets and the episode are in ArcadeSetTests.
        // Never take them again from a branch that changes the sim.
        static readonly (int seed, string pool)[] PoolOnMain =
        {
#if UNITY_5_3_OR_NEWER
            (1, "871fd359e03b4cc337bb86349dd24795d90b9fe317ac678faf7571d9a49e5e67"),
            (2, "da8e33ba86a448e64fbf284ce57a1c37746a4348f307f442e026eddc33b350ff"),
            (3, "6e1b426e1c917ec125019fdec51197ec01e5c5961e7f33c1fabe6463cf790775"),
            (4, "e4e711701aa658bcbba58354ff004d2dfc94ac88bee529007e2d2236e73768de"),
            (5, "3cac1272c7aab54c30a3684c64df0d6ba34c0768c9f047514c1bd73f35c32de6"),
            (6, "959d186cc86e47aca2ba74e5dde55453aa08bafe8fbeaa1a9c32f1f50d87d700"),
#else
            (1, "04dd577c50d7d84ffb1c03da2f2257bb95bc488c42d4d93976a38e75a1f9af4f"),
            (2, "e874a01c01cb60d135732767fb50c3757d59858b4266fd9498bdab0abcacfa68"),
            (3, "ceba6473cbc074abf2af41d9025ba0f7512ceb9f01892f4a3cc6fff6161d66a8"),
            (4, "401e739dee1be147eb9ee8b62922fe8999fcbda76a89f435cb3025686aae3675"),
            (5, "32f41dccdb54a5d7ffc4924cf8f99327552c880c180368aaee34b8cc8f089053"),
            (6, "03b8946ca7ee8421f0add5ddca2bf6f9545fb1224f90ecaa909818c141019b88"),
#endif
        };

        [Test]
        public void ThePoolPlaysAsItDoesOnMain()
        {
            Assert.GreaterOrEqual(PoolOnMain.Length, 6);
            foreach (var (seed, pool) in PoolOnMain)
                Assert.AreEqual(pool, ParityTrace.OfDays(SetStage.Open("pool", seed), 4), $"Pool, seed {seed}");
        }

        // --- The place ---

        [Test]
        public void FivePeopleAndEveryPlaceReachable()
        {
            var set = Room();
            Assert.AreEqual("Story room", set.displayName);
            CollectionAssert.AreEqual(PersonalityProfile.CastIds, set.spawns.Select(s => s.id));
            Assert.IsTrue(PlayableSetBuilder.ValidateReachability(set, out string error), error);
            var count = PlayableSetBuilder.CreateOffice(set).Objects.GroupBy(o => o.Type).ToDictionary(g => g.Key, g => g.Count());
            CollectionAssert.AreEquivalent(new Dictionary<string, int>
            {
                [OfficeObject.PitchTable] = 5, [OfficeObject.CardWall] = 2, ["desk"] = 2, ["coffee_machine"] = 1,
                ["couch"] = 3, [OfficeObject.DrinkTable] = 2, [OfficeObject.ConfessionBooth] = 1,
            }, count);
            foreach (var pair in set.seatPairs)
                Assert.IsTrue(set.FindStation(pair.a) != null && set.FindStation(pair.b) != null, pair.a + " and " + pair.b);
        }

        /// <summary>Everything the floor lets somebody stand on can be walked to, so nobody is shut in or out.</summary>
        [Test]
        public void TheFloorIsInOnePiece()
        {
            var sim = Quiet("story_room");
            var set = Room();
            Vector2 from = sim.Agents[0].Position;
            int cells = 0;
            for (int col = 0; col < 75; col++)
                for (int row = 0; row < 40; row++)
                {
                    Vector2 at = set.CellToSim(col, row);
                    if (!sim.Nav.IsWalkable(at))
                        continue;
                    cells++;
                    Assert.IsNotNull(sim.Pathfinder.FindPath(from, at), $"column {col}, row {row}");
                }
            Assert.Greater(cells, 500);
        }

        [Test]
        public void TheStoryRoomIsLastAndTheEpisodeStaysInTheStudio()
        {
            var order = new[] { "story_room", "pool", "arcade", "velvet", "studio" }.Select(PlayableSetDefinition.Load).ToList();
            order.Sort((a, b) => PlayableSetDefinition.CompareOrder(a.id, a.order, b.id, b.order));
            CollectionAssert.AreEqual(new[] { "studio", "velvet", "arcade", "pool", "story_room" }, order.Select(d => d.id));
            Assert.AreEqual("studio", EpisodeData.Load().set);
        }

        // The furniture as it stands once the set has moved it, by its corners in the room's own directions, or a round thing by its middle and radius.
        static readonly (string name, Rect box)[] Boxes =
        {
            ("first desk", Box(0.90f, 2.64f, 4.15f, 4.22f)), ("second desk", Box(-2.33f, 2.64f, 0.92f, 4.22f)),
            ("booth", Box(-4.70f, 2.78f, -2.40f, 4.50f)), ("counter", Box(-9.23f, 2.88f, -4.77f, 4.70f)),
            ("couch", Box(-8.21f, -2.07f, -3.22f, -0.10f)), ("low table", Box(-6.6f, -4.5f, -4.8f, -3.5f)),
            ("camera", Box(-0.9f, -4.3f, 0.1f, -3.3f)),
        };

        static readonly (string name, Vector2 middle, float radius)[] Rounds =
        {
            ("round table", new Vector2(6f, -0.94f), 2.01f), ("plant by the camera", new Vector2(1.52f, -3.88f), 0.39f), ("big plant", new Vector2(-8.55f, 0.93f), 0.44f),
        };

        static Rect Box(float x0, float z0, float x1, float z1) => new Rect(x0, z0, x1 - x0, z1 - z0);

        static float From(Rect box, Vector2 at) => new Vector2(
            Mathf.Max(Mathf.Max(box.xMin - at.x, at.x - box.xMax), 0f), Mathf.Max(Mathf.Max(box.yMin - at.y, at.y - box.yMax), 0f)).magnitude;

        static (string what, float away) NearestFurniture(Vector2 at)
        {
            var nearest = (what: "", away: float.PositiveInfinity);
            foreach (var (name, box) in Boxes)
                if (From(box, at) < nearest.away)
                    nearest = (name, From(box, at));
            foreach (var (name, middle, radius) in Rounds)
                if (Vector2.Distance(middle, at) - radius < nearest.away)
                    nearest = (name, Vector2.Distance(middle, at) - radius);
            return nearest;
        }

        [Test]
        public void TheFurnitureIsBlockedAndPlacesKeepApart()
        {
            var set = Room();
            var office = PlayableSetBuilder.CreateOffice(set);
            var grid = new NavGrid(office.Bounds);
            grid.Rebuild(office.Obstacles(), office.StaticBlockedCells);
            foreach (var (name, box) in Boxes)
                Assert.IsFalse(grid.IsWalkable(set.WorldXZToSim(box.center.x, box.center.y)), name + " must be blocked");
            foreach (var (name, middle, _) in Rounds)
                Assert.IsFalse(grid.IsWalkable(set.WorldXZToSim(middle.x, middle.y)), name + " must be blocked");

            for (int i = 0; i < office.Objects.Count; i++)
                for (int j = i + 1; j < office.Objects.Count; j++)
                    Assert.GreaterOrEqual(Vector2.Distance(office.Objects[i].UsePoint, office.Objects[j].UsePoint), PersonalSpace.SettleDistance * set.personalSpace,
                        $"{office.Objects[i].Id} and {office.Objects[j].Id}");
        }

        /// <summary>All five in every place they could be at once: nobody sits in anybody else.</summary>
        [Test]
        public void ThereIsRoomForAnybodyBesideAnybody()
        {
            var set = Room();
            var widest = 0.456f * set.primitiveCharacterScale;
            for (int i = 0; i < set.stations.Length; i++)
                for (int j = i + 1; j < set.stations.Length; j++)
                {
                    var (a, b) = (set.stations[i], set.stations[j]);
                    Assert.GreaterOrEqual(Vector2.Distance(new Vector2(a.useWorldX, a.useWorldZ), new Vector2(b.useWorldX, b.useWorldZ)), widest * 2f - Brush, $"{a.id} and {b.id}");
                }
        }

        /// <summary>Boo is the widest. Wherever the floor lets somebody walk on their way to anything, Boo does no more than brush the furniture.</summary>
        [Test]
        public void BooWalksFromAnywhereToAnywhereClearOfTheFurniture()
        {
            var set = Room();
            var sim = Quiet("story_room");
            float body = HalfWidth(Who(sim, "alice")) * set.primitiveCharacterScale;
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
                            var (what, away) = NearestFurniture(here);
                            Assert.GreaterOrEqual(away, body - Brush - 0.05f, $"{from.Id} to {to.Id}: {what} at {here}");
                        }
                        at = next;
                    }
                }
        }

        [Test]
        public void TheBoothIsPrivateAndBooFitsTheOpening()
        {
            var set = Room();
            var booth = set.FindStation("confession_booth");
            Assert.AreEqual(-1f, booth.facingZ, "it faces the camera");
            var office = PlayableSetBuilder.CreateOffice(set);
            var area = BoothPrivacy.AreaOf(office.Objects.Single(o => o.Type == OfficeObject.ConfessionBooth));
            CollectionAssert.IsEmpty(office.Objects.Where(o => o.Type != OfficeObject.ConfessionBooth && area.Contains(o.UsePoint)).Select(o => o.Id));

            float hands = 0.614f * set.primitiveCharacterScale, sheet = 0.456f * set.primitiveCharacterScale;
            var left = set.props.Where(p => p.name.StartsWith("Booth curtain left") || p.name == "Booth left wall").ToList();
            var right = set.props.Where(p => p.name.StartsWith("Booth curtain right") || p.name == "Booth right wall").ToList();
            Assert.AreEqual(6, left.Count + right.Count);
            foreach (var side in left.Concat(right))
                Assert.Greater(Mathf.Abs(side.x - booth.useWorldX) - side.size[0] * 0.5f, hands + 0.03f, side.name + " cuts into Boo");
            float opening = left.Min(p => p.x - p.size[0] * 0.5f) - right.Max(p => p.x + p.size[0] * 0.5f);
            Assert.GreaterOrEqual(opening, 1.70f, "the opening");

            // No gap to see through at the sides: wall, curtain and back meet.
            var back = set.props.Single(p => p.name == "Booth back");
            Assert.Greater(back.z - back.size[2] * 0.5f - booth.useWorldZ, sheet + 0.03f, "Boo sits through the back");
            foreach (var wall in new[] { left.Single(p => p.name.EndsWith("wall")), right.Single(p => p.name.EndsWith("wall")) })
            {
                Assert.GreaterOrEqual(wall.z + wall.size[2] * 0.5f, back.z - back.size[2] * 0.5f, "wall and back");
                foreach (var curtain in set.props.Where(p => p.name.StartsWith("Booth curtain " + (wall.name.Contains("left") ? "left" : "right"))))
                    Assert.LessOrEqual(Mathf.Abs(curtain.x - wall.x), (curtain.size[0] + wall.size[0]) * 0.5f, curtain.name + " and the wall");
            }
        }

        [Test]
        public void TheDefaultViewHoldsTheWholeSet([Values(16f / 9f, 16f / 10f)] float aspect)
        {
            var cam = Room().camera;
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

        // Things that are not in this room. There are desks, a couch, a coffee counter with a machine and jars, windows, plants, a card wall, a film camera and a booth.
        static readonly Regex NotInHere = new Regex(
            @"\b(microwave|whiteboard|meetings?|meeting room|spreadsheet|break room|screen|promotion|budget|contracts|fridge|code files|printers?|e-?mails?|bugs?|any other business|stairs|stairwell|corridor|car park|columns?|agenda|calendar|group chat|vending machine|intern|clocks?|lunch|dinner|ficus|rota|kitchen|on stage|the stage|microphone|piano|curtain call|olives?|coasters?|snack bar|cabinets?|high scores?|tokens?|tickets?|joysticks?|hockey|dance floor|photo booth|pool|swim\w*|rings|ladder|loungers?|splash\w*|water cooler|office)\b|\{goal\}|\{quirk\}|\{l_quirk\}",
            RegexOptions.IgnoreCase);

        static void CheckLine(string line, string where)
        {
            Assert.IsFalse(string.IsNullOrEmpty(line) || line == "...", where);
            Assert.IsFalse(line.Contains('—') || line.Contains('–'), $"dash in {where}: {line}");
            Assert.IsFalse(NotInHere.IsMatch(line), $"not in the room, in {where}: {line}");
            Assert.IsFalse(OldNames.IsMatch(line), $"old name in {where}: {line}");
        }

        [Test]
        public void EveryLineFitsTheRoomAndWhoeverSaysIt()
        {
            var room = PlaceLines.Load("story_room");
            Assert.IsNotNull(room);
            var shared = new HashSet<string>(DialogueLines.Load().Pools().SelectMany(p => p.Value));
            var sharedSecrets = new HashSet<string>(PersonalityProfile.CastIds.SelectMany(id => SecretPool.Load().For(id)).Select(s => s.text));
            var added = new List<string>();
            foreach (var kind in DialogueLines.Load().At(room).Pools())
            {
                Assert.GreaterOrEqual(kind.Value.Length, kind.Key == "neutral_late" ? 2 : kind.Key.StartsWith("trait_") ? 5 : 10, kind.Key);
                foreach (string line in kind.Value)
                    CheckLine(line, kind.Key);
                added.AddRange(kind.Value.Where(line => !shared.Contains(line)));
            }
            Assert.Greater(added.Count, 15);
            var secrets = SecretPool.Load().At(room);
            foreach (string id in PersonalityProfile.CastIds)
            {
                Assert.GreaterOrEqual(room.Own(id).Count, 5, id);
                Assert.GreaterOrEqual(secrets.For(id).Count, 3, id);
                added.AddRange(room.Own(id));
                foreach (var secret in secrets.For(id))
                {
                    CheckLine(secret.text, id + " secret");
                    if (!sharedSecrets.Contains(secret.text))
                        added.Add(secret.text);
                }
                foreach (string key in ActivityKeys)
                {
                    Assert.GreaterOrEqual(room.Activity(id, key).Count, key == "pitch" ? 6 : key == "build" || key == "react" ? 4 : 1, $"{id} {key}");
                    added.AddRange(room.Activity(id, key));
                }
                // Both bubbles name who they mean, so it is plain whose idea or card it is.
                foreach (string key in new[] { "build", "shootDown", "react", "moveCard", "putBack", "cardMovedFriend", "cardMovedRival" })
                    foreach (string line in room.Activity(id, key))
                        StringAssert.Contains("{other}", line, $"{id} {key}");
                foreach (string key in new[] { "pitch", "pitchNoShow", "pin", "stare", "wrote", "stuck", "table" })
                    foreach (string line in room.Activity(id, key))
                        StringAssert.DoesNotContain("{", line, $"{id} {key}");
            }
            Assert.Greater(added.Count, 90);
            Assert.AreEqual(added.Count, added.Distinct().Count(), "a line written twice");
            foreach (string line in added)
            {
                CheckLine(line, "the Story room");
                Assert.IsFalse(NotTheirBodies.IsMatch(line), line);
            }
        }

        /// <summary>The lines about work are said here, and nowhere else outside the office.</summary>
        [Test]
        public void WorkTalkFitsHereAndStaysOutOfTheOtherPlaces()
        {
            var all = DialogueLines.Load();
            var room = PlaceLines.Load("story_room");
            var said = all.Pools().SelectMany(p => p.Value).ToList();
            var here = all.At(room).Pools().SelectMany(p => p.Value).ToList();
            Assert.Greater(room.OfficeToo.Count, 10);
            foreach (string line in room.OfficeToo)
            {
                Assert.IsTrue(said.Contains(line) && room.OfficeOnly.Contains(line), "not an office line any more: " + line);
                Assert.IsTrue(here.Contains(line), line);
                foreach (string other in new[] { "bar", "arcade", "pool" })
                    Assert.IsFalse(all.At(PlaceLines.Load(other)).Pools().SelectMany(p => p.Value).Contains(line), $"{other}: {line}");
            }
            foreach (string line in room.LeftOut)
                Assert.IsTrue(said.Contains(line) && !here.Contains(line), line);
            foreach (string other in new[] { "bar", "arcade", "pool" })
                Assert.AreEqual(0, PlaceLines.Load(other).OfficeToo.Count, other);
        }

        // Words any line may use. What is left is what a line is about.
        static readonly HashSet<string> Everyday = new HashSet<string>((
            "about after again always another anything because before being could every everybody everyone first front going guess hello maybe might minutes never nobody " +
            "other people quiet really right should somebody something sorry still their there these thing things think those thought three times until watch where whole which while would years names").Split(' '));

        static IEnumerable<string> AboutWhat(string line) =>
            Regex.Matches(line.ToLowerInvariant(), "[a-z']{5,}").Cast<Match>().Select(m => m.Value).Where(word => !word.Contains('\'') && !Everyday.Contains(word));

        /// <summary>No idea is about a secret anybody can hold in any set, or about somebody in the room.</summary>
        [Test]
        public void NoPitchGivesAwayASecret()
        {
            var secrets = new Dictionary<string, string>();
            foreach (string place in new[] { null, "bar", "arcade", "pool", "story_room" })
                foreach (string id in PersonalityProfile.CastIds)
                    foreach (var secret in (place == null ? SecretPool.Load() : SecretPool.Load().At(PlaceLines.Load(place))).For(id))
                        foreach (string word in AboutWhat(secret.text))
                            secrets[word] = secret.text;
            Assert.Greater(secrets.Count, 100);
            var names = PersonalityProfile.CastIds.Select(CastNames.Of).ToList();
            var room = PlaceLines.Load("story_room");
            foreach (string id in PersonalityProfile.CastIds)
            {
                foreach (string line in room.Activity(id, "pitch"))
                    foreach (string word in AboutWhat(line))
                        Assert.IsFalse(secrets.ContainsKey(word), $"\"{word}\" in \"{line}\" and in \"{(secrets.TryGetValue(word, out string text) ? text : "")}\"");
                foreach (string key in new[] { "pitch", "build", "shootDown", "react" })
                    foreach (string line in room.Activity(id, key))
                        foreach (string name in names)
                            Assert.IsFalse(Regex.IsMatch(line, $@"\b{name}\b"), $"{name} in {line}");
            }
        }

        [Test]
        public void TheProducerHearsOfNothingTheRoomDoesNotHave()
        {
            var producer = Open(1).Producer;
            foreach (string id in PersonalityProfile.CastIds.Append("*").Append("somebody new"))
                foreach (string key in ProducerAnswers)
                    CheckLine(producer.Answer(id, key), $"{id} {key}");
        }

        // --- Why they do things ---

        static readonly Regex Work = new Regex(@"\b(work\w*|tasks?|behind)\b", RegexOptions.IgnoreCase);

        static List<string> ReasonsIn(string set)
        {
            var sim = SetStage.Open(set, 3);
            sim.EarlySocialHook = false;
            var brain = sim.Brain;
            var said = new List<string>();
            foreach (var agent in sim.Agents)
                for (int level = 2; level <= 100; level += 7)
                    for (int again = 0; again < 12; again++)
                    {
                        Content(agent);
                        agent.Needs.Set(NeedType.Productivity, level);
                        said.Add(brain(agent).Reason ?? "");
                    }
            return said;
        }

        /// <summary>They come here to work, so they may say so. At the other places nobody does.</summary>
        [Test]
        public void WorkIsAReasonHereAndNotAtTheBarTheArcadeOrThePool()
        {
            Assert.IsTrue(PlaceLines.Load("story_room").IsForWork);
            CollectionAssert.IsNotEmpty(ReasonsIn("story_room").Where(text => Work.IsMatch(text)));
            foreach (string other in new[] { "velvet", "arcade", "pool" })
                CollectionAssert.IsEmpty(ReasonsIn(other).Where(text => Work.IsMatch(text)).Distinct(), other);
        }

        // --- A week ---

        [Test]
        public void AWeekInTheStoryRoom() => Days(1, 7);

        [Test]
        public void TwoDaysInTheStoryRoom([Values(2, 3)] int seed) => Days(seed, 2);

        [Test, Explicit("Forty weeks with the same checks. Takes a few minutes.")]
        public void FortyWeeksInTheStoryRoom() =>
            System.Threading.Tasks.Parallel.For(1, 41, seed => Days(seed, 7));

        // The messages are only put together when something is wrong: there are millions of steps.
        static void Days(int seed, int days)
        {
            var set = Room();
            var sim = Open(seed);
            int n = sim.Agents.Count, step = 0;
            var used = new HashSet<string>();
            var lastUse = sim.Agents.ToDictionary(a => a, _ => 0);
            var walking = new int[n];
            var sitting = new int[n];
            var inside = new int[n, n];
            float lastAtTheTable = -100f, lastAtTheWall = -100f;
            sim.InteractionFinished += (agent, obj) =>
            {
                lastUse[agent] = step;
                used.Add(obj.Id);
            };
            sim.Activities.Remarked += (who, line, _) =>
            {
                CheckLine(line, who.Id);
                Assert.IsFalse(line.Contains("{"), line);
                float now = sim.Clock.GameMinutes;
                // A bubble is up for three minutes. Nobody at the table or at the wall talks over it.
                if (who.UsingObject?.Type == OfficeObject.PitchTable)
                {
                    Assert.GreaterOrEqual(now - lastAtTheTable, Config.ConversationLineDuration - 0.01f, "two at once at the table: " + line);
                    lastAtTheTable = now;
                }
                if (who.UsingObject?.Type == OfficeObject.CardWall)
                {
                    Assert.GreaterOrEqual(now - lastAtTheWall, Config.ConversationLineDuration - 0.01f, "two at once at the wall: " + line);
                    lastAtTheWall = now;
                }
            };
            // Whoever pitched hears the answer: it names them, so they have to be there.
            sim.Activities.PitchAnswered += (pitcher, from, _) =>
            {
                if (pitcher.UsingObject?.Type != OfficeObject.PitchTable || from.UsingObject?.Type != OfficeObject.PitchTable)
                    Assert.Fail($"{from.Name} answers {pitcher.Name}, and they are not both at the table");
            };
            for (; step < Day * days; step++)
            {
                sim.Tick(Frame);
                for (int i = 0; i < n; i++)
                {
                    var a = sim.Agents[i];
                    if (!a.OffTheFloor && !sim.Nav.IsWalkable(a.Position))
                        Assert.Fail($"{a.Name} in something at {a.Position}");
                    walking[i] = a.State == AgentState.Walking ? walking[i] + 1 : 0;
                    if (walking[i] >= 30 * 60)
                        Assert.Fail($"{a.Name} on the way for 30 seconds");
                    sitting[i] = a.UsingObject?.Type == OfficeObject.PitchTable ? sitting[i] + 1 : 0;
                    if (sitting[i] >= 60 * Minute)
                        Assert.Fail($"{a.Name} at the round table for an hour");
                    for (int j = i + 1; j < n; j++)
                    {
                        var b = sim.Agents[j];
                        bool passing = a.State == AgentState.Walking || b.State == AgentState.Walking;
                        inside[i, j] = !passing && Overlap(set, a, b) ? inside[i, j] + 1 : 0;
                        if (inside[i, j] > 2)
                            Assert.Fail($"{a.Name} ({a.State} {a.UsingObject?.Id}@{Drawn(set, a)}) in {b.Name} ({b.State} {b.UsingObject?.Id}@{Drawn(set, b)})");
                    }
                }
                if (step % 60 != 0)
                    continue;
                CheckTheWall(sim);
                foreach (var a in sim.Agents)
                {
                    Assert.Less(step - lastUse[a], 60 * 60 * 14, $"{a.Name} used nothing for 14 hours");
                    foreach (var need in NeedTypes.Core)
                        Assert.Greater(a.Needs.Get(need), 10f, $"{a.Name} {need}");
                    Assert.IsFalse(a.Memories.All.Where(m => IsAnAnswer(m.Kind)).GroupBy(m => m.Who).Any(g => g.Count() > 1), "one answer remembered for each person");
                }
            }
            CollectionAssert.AreEquivalent(set.stations.Select(s => s.id), used, "every place is used");
            Assert.Greater(sim.Activities.Pitches, 4 * days);
            Assert.Greater(sim.Activities.Cards.All.Count, 5);
            if (days == 7)
                Assert.Greater(sim.Activities.TimesStuck, 5);
        }

        static bool IsAnAnswer(MemoryKind kind) => kind >= MemoryKind.BuiltOnMine && kind <= MemoryKind.ShotTheirsDown;

        static void CheckTheWall(Simulation sim)
        {
            var cards = sim.Activities.Cards.All;
            if (cards.Count >= CardWall.Places)
                Assert.Fail("the wall is full");
            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                if (card.Place < 0 || card.Place >= CardWall.Places || card.Number < 0 || card.Number >= CardWall.Places)
                    Assert.Fail("a card off the wall");
                if (card.MovedBy == card.Owner || (card.MovedBy == null) != (card.Place == card.Home))
                    Assert.Fail("a card moved by its owner, or by nobody");
                int same = 0;
                for (int j = 0; j < cards.Count; j++)
                {
                    if (j != i && (cards[j].Place == card.Place || cards[j].Number == card.Number))
                        Assert.Fail("two cards in one place");
                    if (cards[j].Owner == card.Owner)
                        same++;
                }
                if (same > CardWall.MostEach)
                    Assert.Fail($"{card.Owner} has {same} cards up");
            }
        }

        static string Wall(Simulation sim) => string.Join(" ", sim.Activities.Cards.All.Select(c => $"{c.Number}:{c.Owner}@{c.Place}<{c.MovedBy}"));

        [Test]
        public void TheSameSeedReplaysTheSameDaysAndTheSameWall()
        {
            Simulation one = Open(42), other = Open(42), third = Open(43);
            string first = ParityTrace.OfDays(one, 2);
            Assert.AreEqual(first, ParityTrace.OfDays(other, 2));
            Assert.AreEqual(Wall(one), Wall(other));
            Assert.AreNotEqual(first, ParityTrace.OfDays(third, 2));
            Assert.AreNotEqual(Wall(one), Wall(third));
        }
    }
}
