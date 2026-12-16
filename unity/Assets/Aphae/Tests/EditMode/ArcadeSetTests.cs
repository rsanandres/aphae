using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>Arcade set: layout, activities, shyness, air hockey memories, lines, 7-day soak, and ebbb22a seed parity.</summary>
    public class ArcadeSetTests
    {
        const float Frame = 1f / 60f;
        const int Day = 60 * 1440;

        static readonly Regex OfficeTalk = new Regex(
            @"\b(office|desks?|microwave|whiteboard|meetings?|spreadsheet|break room|coffee machine|screen|couch|deadlines?|promotion|budget|projects?|contracts|fridge|code files|printers?|e-?mails?|bugs?|any other business|stairs|stairwell|corridor|car park|columns?|agenda|calendar|group chat|vending machine|intern|a message about)\b|\{goal\}|\{quirk\}|\{l_quirk\}",
            RegexOptions.IgnoreCase);

        static readonly Regex RealGameIp = new Regex(
            @"\b(pac-?man|tetris|pong|galaga|mario|donkey kong|street fighter|space invaders|frogger|centipede|asteroids|defender|mortal kombat|ddr|dance dance revolution|zelda|sonic|pinball wizard|dig dug|q\*?bert|joust|tempest|breakout|arkanoid)\b",
            RegexOptions.IgnoreCase);

        static PlayableSetDefinition Arcade() => PlayableSetDefinition.Load("arcade");
        static Simulation Open(int seed) => PlayableSetBuilder.CreateSimulation(Arcade(), seed);

        static Simulation Quiet(int seed = 1)
        {
            var sim = Open(seed);
            sim.EarlySocialHook = false;
            sim.Brain = _ => Decision.Idle;
            return sim;
        }

        static string Hash(string text)
        {
            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var sb = new StringBuilder(bytes.Length * 2);
                foreach (byte b in bytes)
                    sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        static string TraceSim(Simulation sim, int days)
        {
            var sb = new StringBuilder();
            sim.ActionStarted += (a, d) => sb.Append("A:").Append(a.Id).Append(':').Append((int)d.Action).Append(':').Append(d.Object?.Id ?? d.Agent?.Id ?? "").Append('\n');
            sim.InteractionStarted += (a, o) => sb.Append("IS:").Append(a.Id).Append(':').Append(o.Id ?? o.Type).Append('\n');
            sim.InteractionFinished += (a, o) => sb.Append("IF:").Append(a.Id).Append(':').Append(o.Id ?? o.Type).Append('\n');
            sim.Conversations.LineSpoken += (_, s, l, line, kind, tone) => sb.Append("L:").Append(s.Id).Append('>').Append(l.Id).Append(':').Append(kind).Append(':').Append(tone).Append(':').Append(line).Append('\n');
            sim.Secrets.BoothLine += (c, line, _) => sb.Append("B:").Append(c.Agent.Id).Append(':').Append(line).Append('\n');
            sim.Secrets.Whispered += (s, l, line) => sb.Append("W:").Append(s.Id).Append('>').Append(l.Id).Append(':').Append(line).Append('\n');
            sim.Remembered += (a, m) => sb.Append("M:").Append(a.Id).Append(':').Append((int)m.Kind).Append(':').Append(m.Who).Append(':').Append(m.Strength.ToString("0.00")).Append('\n');
            for (int step = 0; step < Day * days; step++)
            {
                sim.Tick(Frame);
                if (step % 600 == 0)
                {
                    foreach (var a in sim.Agents)
                        sb.Append(a.Id).Append('@').Append(a.Position.x.ToString("0.00")).Append(',').Append(a.Position.y.ToString("0.00")).Append(',').Append((int)a.State).Append(';');
                    sb.Append('\n');
                }
            }
            sb.Append("RNG:").Append(sim.Value().ToString("R"));
            return Hash(sb.ToString());
        }

        static string TraceEpisode(int seed, EpisodeChoice choice)
        {
            var ep = EpisodeStage.Play(EpisodeStage.New(seed), choice);
            var sb = new StringBuilder();
            sb.Append(ep.Ending).Append('|').Append(ep.Tape?.Agent.Id ?? "").Append('|').Append(ep.Steps).Append('\n');
            foreach (var rec in ep.Records)
                sb.Append(rec.Kind).Append(':').Append(rec.Who).Append(':').Append(rec.Other).Append(':').Append(rec.Minutes.ToString("0.00")).Append('\n');
            foreach (var a in ep.Sim.Agents)
                sb.Append(a.Id).Append('@').Append(a.Position.x.ToString("0.00")).Append(',').Append(a.Position.y.ToString("0.00")).Append(';');
            sb.Append("RNG:").Append(ep.Sim.Value().ToString("R"));
            return Hash(sb.ToString());
        }

        // Exact SHA-256 traces recorded directly on unmodified origin/main ebbb22a98a69215445548ba3f216e6b6e87f77c7.
        static readonly (int seed, string studio, string velvet, string office, EpisodeChoice choice, string episode)[] MainBaselines =
        {
            (1, "244955ede576b63675503f1110a831d789d4c30592c85e96337c8c367ee3952b",
                "2993631195c7ec8b861a7cdd2c5af8ca1eea1f5b7abfec2da5c466f41ec4ebb5",
                "65835746e5fa0b98cd56d71c4ddd8ba93f5f3ba20684de0372fe735d65e8ff41",
                EpisodeChoice.Air, "73e2a5833c2fc6b7966beb429a3a39e2fda027254c3795f9a163171ea870eca9"),
            (2, "2a92cade41d250c88c6223e0b97ec279936eebcb0b7b18f2fba106fb5b52abdf",
                "dbb5ed128fbae2dded4401aa04701f74126f005f3d67d3fdebcdbb6727023741",
                "558f409a60840754317ea154e6229b695ce8029aa270a8a6bcb810b67bd5396d",
                EpisodeChoice.Bury, "5e4aca9745043a159a0659836c5924f6112cc9158876a1301a35a8998a1e5e3d"),
            (3, "b645653feb76bc6e4eb71d90f0d0e5bfc1d045abf60e90d361314d4d32fb721c",
                "d6ead9a69c2fb8df592e1611eee18dd9fe720e54512840c4c80cfc0edea5aae8",
                "ecac979edc8223958634359c6d94356ba03a6021379d837772fe2d41e5d585b0",
                EpisodeChoice.Warn, "24093b9d5684083d67620dee910e87bbf9726850738feeeed5acaf26fb4ca182"),
            (4, "7b99408a1ac61f3e1ed2bb9a514675f5d013e446c431d64f4d701bc8c0edb2cc",
                "8c4d574eb6da12c989cdc91a660edead5a5af29beb104174916739849e93d01f",
                "696f26bd6393c983526a590f8f691493dd6026b5b0a16a701ca2a04b33d5b341",
                EpisodeChoice.Air, "643da8d0a448286f739a344be1c8e1c9e407add37b4acb06055a4ecad92ea34a"),
            (5, "c3cfb5fa7bde2cfe8e5d319e3ca469a439e725394e9258cea21617b238d9fad9",
                "e47d701f170b6245cfe9f9efdcbb8070020d03fcf665ffc1ffc0781a69ecfb23",
                "b416a0cc038ea12a3b78f813065303270543e4ebaf6ff6983f47a6dd279452ab",
                EpisodeChoice.Bury, "a7fe14084ec4deb5dc99f021bab86c56f2fb40ebb5a3bc03ddcb5e10a74075eb"),
            (6, "c6eae2886bea64b4fbdae2bd42a866cbd3da7b3ec92c6c05afb5b25740665251",
                "fdd354f76b449a83900b6d24c191189bc6f6ec6f44e238b0688dc4124bd1dc28",
                "014340f1716c31349d55413f67b74629a66af52365882451820329df3158bedb",
                EpisodeChoice.Warn, "870143aec31ac5429d99dbda520fb6439779dcd65bc3474eec759d43ebbfc220"),
        };

        [Test]
        public void ExistingSetsAndEpisodeMatchMainByteForByte()
        {
            var studio = PlayableSetDefinition.Load("studio");
            var velvet = PlayableSetDefinition.Load("velvet");
            foreach (var b in MainBaselines)
            {
                var sSim = PlayableSetBuilder.CreateSimulation(studio, b.seed);
                var vSim = PlayableSetBuilder.CreateSimulation(velvet, b.seed);
                var oSim = new Simulation(b.seed);
                Assert.IsNull(sSim.Activities, "Studio must not attach RoomActivities");
                Assert.IsNull(vSim.Activities, "Velvet must not attach RoomActivities");
                Assert.IsNull(oSim.Activities, "Office must not attach RoomActivities");

                Assert.AreEqual(b.studio, TraceSim(sSim, 3), $"Studio drift on seed {b.seed}");
                Assert.AreEqual(b.velvet, TraceSim(vSim, 3), $"Velvet drift on seed {b.seed}");
                Assert.AreEqual(b.office, TraceSim(oSim, 3), $"Office drift on seed {b.seed}");
                Assert.AreEqual(b.episode, TraceEpisode(b.seed, b.choice), $"Episode drift on seed {b.seed}");
            }
        }

        [Test]
        public void FivePeopleAndAllEighteenStationsReachable()
        {
            var set = Arcade();
            Assert.AreEqual("Arcade", set.displayName);
            CollectionAssert.AreEqual(PersonalityProfile.CastIds, set.spawns.Select(s => s.id));
            Assert.IsTrue(PlayableSetBuilder.ValidateReachability(set, out string error), error);

            var office = PlayableSetBuilder.CreateOffice(set);
            Assert.AreEqual(18, office.Objects.Count);
            Assert.AreEqual(5, office.Objects.Count(o => o.Type == OfficeObject.Cabinet));
            Assert.AreEqual(2, office.Objects.Count(o => o.Type == OfficeObject.AirHockey));
            Assert.AreEqual(4, office.Objects.Count(o => o.Type == OfficeObject.DanceFloor));
            Assert.AreEqual(5, office.Objects.Count(o => o.Type == "couch"));
            Assert.AreEqual(1, office.Objects.Count(o => o.Type == "coffee_machine"));
            Assert.AreEqual(1, office.Objects.Count(o => o.Type == OfficeObject.ConfessionBooth));
            Assert.AreEqual(1, set.matchPairs.Length);
            Assert.AreEqual(2, set.seatPairs.Length);
        }

        [Test]
        public void SetCycleOrderIsStudioVelvetArcadeAndEpisodeStaysInStudio()
        {
            var defs = new[]
            {
                PlayableSetDefinition.Load("arcade"),
                PlayableSetDefinition.Load("velvet"),
                PlayableSetDefinition.Load("studio"),
            };
            var list = defs.Select(d => (d.id, d.order)).ToList();
            list.Sort((a, b) => PlayableSetDefinition.CompareOrder(a.id, a.order, b.id, b.order));
            CollectionAssert.AreEqual(new[] { "studio", "velvet", "arcade" }, list.Select(x => x.id));
            Assert.AreEqual("studio", EpisodeData.Load().set, "episode must still open only in Studio");
        }

        [Test]
        public void ObstaclesBlockAllFurnitureAndStationsHavePersonalSpace()
        {
            var set = Arcade();
            var office = PlayableSetBuilder.CreateOffice(set);
            var grid = new NavGrid(office.Bounds);
            grid.Rebuild(office.Obstacles(), office.StaticBlockedCells);

            foreach (var (name, x, z) in new[]
            {
                ("photo booth", 8.15f, 3.55f),
                ("cabinet 1", 5.91f, 3.2f), ("cabinet 2", 3.82f, 3.2f),
                ("cabinet 3", -3.82f, 3.2f), ("cabinet 4", -5.91f, 3.2f), ("cabinet 5", -8.0f, 3.2f),
                ("left speaker", 1.86f, 3.7f), ("right speaker", -1.86f, 3.7f),
                ("snack bar", 0f, 3.9f),
                ("air hockey center", 5.99f, -2.16f),
                ("sofa back", -5.8f, -0.1f), ("coffee table", -5.8f, -2.8f),
                ("pouf left", -3.24f, -3.03f), ("pouf right", -8.37f, -3.03f),
            })
                Assert.IsFalse(grid.IsWalkable(set.WorldXZToSim(x, z)), name + " must be blocked");

            // Dance floor tiles are walkable and elevated to Y = 0.12.
            Assert.IsTrue(grid.IsWalkable(set.WorldXZToSim(0f, -0.5f)), "dance floor center must be walkable");
            Assert.AreEqual(0.12f, set.FloorElevationAt(set.WorldXZToSim(0f, -0.5f)), 0.001f);

            // No two station use points sit inside each other's personal space.
            for (int i = 0; i < office.Objects.Count; i++)
            {
                for (int j = i + 1; j < office.Objects.Count; j++)
                {
                    float dist = Vector2.Distance(office.Objects[i].UsePoint, office.Objects[j].UsePoint);
                    Assert.GreaterOrEqual(dist, PersonalSpace.SettleDistance,
                        $"{office.Objects[i].Id} and {office.Objects[j].Id} use points are too close ({dist:0.0}px)");
                }
            }
        }

        [Test]
        public void PhotoBoothPrivateAreaTouchesZeroOtherStationsAndHairFitsCurtains()
        {
            var set = Arcade();
            var booth = set.FindStation("confession_booth");
            Assert.AreEqual(-1f, booth.facingZ, "photo booth faces the camera");
            var office = PlayableSetBuilder.CreateOffice(set);
            var area = BoothPrivacy.AreaOf(office.Objects.Single(o => o.Type == OfficeObject.ConfessionBooth));
            var overlapping = office.Objects.Where(o => o.Type != OfficeObject.ConfessionBooth && area.Contains(o.UsePoint)).Select(o => o.Id).ToArray();
            CollectionAssert.IsEmpty(overlapping, "photo booth private area must not overlap any other station");

            // Widest hair fits cleanly between the curtains for CloseUpShot.
            float hair = 0.35f * set.primitiveCharacterScale;
            float camera = 2.33f * set.primitiveCharacterScale;
            foreach (var drape in set.props.Where(p => p.name.StartsWith("Photo booth drape")))
            {
                float nearer = booth.useWorldZ - drape.z;
                float gap = Mathf.Abs(drape.x - booth.useWorldX) - drape.size[0] * 0.5f;
                Assert.Greater(gap, hair + 0.03f, drape.name + " clips widest hair");
                Assert.Greater(gap * camera / (camera - nearer), hair, drape.name + " clips close-up");
            }
        }

        [Test]
        public void TheDefaultViewHoldsTheWholeRoom([Values(16f / 9f, 16f / 10f)] float aspect)
        {
            var cam = Arcade().camera;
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
                    Assert.Less(Mathf.Abs(x - cam.focusX) / (depth * half * aspect), 0.98f, $"cut off side: {x}, {y}, {z}");
                    Assert.Less(Mathf.Abs(height) / (depth * half), 0.9f, $"cut off vertical: {x}, {y}, {z}");
                }
            }
        }

        [Test]
        public void EverybodyReachesEveryStationWithoutWalkingThroughObstacles()
        {
            var sim = Quiet();
            var alice = sim.Agents[0];
            var bob = sim.Agents[1];
            foreach (var station in sim.Office.Objects)
            {
                if (station.Type == OfficeObject.AirHockey)
                    continue; // tested as a pair right below
                alice.Execute(Decision.GoTo(station));
                Assert.IsNotNull(alice.Path, station.Id);
                Vector2 at = alice.Position;
                foreach (Vector2 pt in alice.Path)
                {
                    Assert.IsTrue(sim.Nav.LineClear(at, pt), $"{station.Id}: path crosses obstacle");
                    at = pt;
                }
                for (int i = 0; i < 20 * 60 && alice.State == AgentState.Walking; i++)
                    sim.Tick(Frame);
                Assert.AreSame(station, alice.UsingObject, station.Id);
                bool finished = false;
                void Done(AgentSim w, OfficeObject o) => finished |= w == alice && o == station;
                sim.InteractionFinished += Done;
                for (int i = 0; i < (station.InteractionDuration + 1f) * 60f && alice.UsingObject == station; i++)
                    sim.Tick(Frame);
                sim.InteractionFinished -= Done;
                Assert.IsTrue(finished, station.Id + " did not finish");
            }

            // Air hockey pair: both ends reached and completed together.
            var left = sim.Office.Objects.Single(o => o.Id == "air_hockey_left");
            var right = sim.Office.Objects.Single(o => o.Id == "air_hockey_right");
            alice.Execute(Decision.GoTo(left));
            bob.Execute(Decision.GoTo(right));
            for (int i = 0; i < 40 * 60 && sim.Activities.MatchesCompleted == 0; i++)
                sim.Tick(Frame);
            Assert.AreEqual(1, sim.Activities.MatchesCompleted);
        }

        [Test]
        public void ArcadeLinesSecretsProducerAndRemarksContainNoOfficeWordsIpOrEmDashes()
        {
            var arcade = PlaceLines.Load("arcade");
            Assert.IsNotNull(arcade);
            void Check(string ctx, string text)
            {
                Assert.IsFalse(text.Contains('\u2014'), $"em dash in {ctx}: {text}");
                Assert.IsFalse(OfficeTalk.IsMatch(text), $"office talk in {ctx}: {text}");
                Assert.IsFalse(RealGameIp.IsMatch(text), $"real game IP in {ctx}: {text}");
            }

            foreach (var pool in DialogueLines.Load().At(arcade).Pools())
            {
                int least = pool.Key == "neutral_late" ? 2 : pool.Key.StartsWith("trait_") ? 5 : 12;
                Assert.GreaterOrEqual(pool.Value.Length, least, pool.Key);
                foreach (string line in pool.Value)
                    Check("pool " + pool.Key, line);
            }

            var secrets = SecretPool.Load().At(arcade);
            var sim = Open(1);
            string[] producerKeys = { "seatWorks", "seatRefuses", "seatBackfire", "rumourWorks", "rumourRefuses", "rumourBackfire", "rumourPass", "starWorks", "starRefuses", "starBackfire", "starLeftOut" };
            string[] activityKeys = { "watch", "airHockeyWin", "airHockeyLossSore", "airHockeyLossFriend", "airHockeyNoShow", "dance" };

            foreach (string id in PersonalityProfile.CastIds)
            {
                Assert.GreaterOrEqual(arcade.Own(id).Count, 5, id + " own lines");
                foreach (string line in arcade.Own(id))
                    Check(id + " line", line);
                Assert.GreaterOrEqual(secrets.For(id).Count, 3, id + " secrets");
                foreach (var secret in secrets.For(id))
                    Check(id + " secret", secret.text);
                foreach (string key in producerKeys)
                {
                    string ans = sim.Producer.Answer(id, key);
                    Assert.AreNotEqual("...", ans, $"{id} missing producer {key}");
                    Check($"{id} producer {key}", ans);
                }
                foreach (string key in activityKeys)
                {
                    var lines = arcade.Activity(id, key);
                    Assert.GreaterOrEqual(lines.Count, 1, $"{id} missing activity {key}");
                    foreach (string line in lines)
                        Check($"{id} activity {key}", line);
                }
            }
            foreach (var mem in secrets.FromMemories)
            {
                if (mem.memory == "WonMatch" || mem.memory == "LostMatch")
                    Check("secret memory " + mem.memory, mem.text);
            }
            // Station names must also carry zero real-game IP or office words.
            foreach (var st in Arcade().stations)
            {
                Check("station " + st.id, st.displayName);
            }
        }

        // --- Direct behavioral unit tests ---

        [Test]
        public void CabinetWatcherStandsBesidePlayerAndComments()
        {
            var sim = Quiet();
            var alice = sim.Agents[0];
            var bob = sim.Agents[1];
            var cab = sim.Office.Objects.Single(o => o.Id == "cabinet_1");

            alice.Position = cab.UsePoint;
            alice.Execute(Decision.GoTo(cab));
            for (int i = 0; i < 60 && alice.UsingObject != cab; i++)
                sim.Tick(Frame);
            Assert.AreSame(cab, alice.UsingObject);

            // Place Bob nearby beside the cabinet player and clear of use points.
            bob.Position = sim.Space.ClearSpot(bob, cab.UsePoint + new Vector2(18f, 6f));
            float bobSocialBefore = bob.Needs.Get(NeedType.Social);
            string remarked = null;
            AgentSim commentedBy = null;
            sim.Activities.Remarked += (who, line, _) => { if (who == bob) remarked = line; };
            sim.Activities.CabinetWatched += (w, p, c) => { if (w == bob && p == alice && c == cab) commentedBy = w; };

            for (int i = 0; i < 120 && commentedBy == null; i++)
                sim.Tick(Frame);

            Assert.AreSame(bob, commentedBy, "bystander should watch and comment on cabinet player");
            Assert.IsNotNull(remarked);
            Assert.Greater(bob.Needs.Get(NeedType.Social), bobSocialBefore - 1f);
            Assert.AreSame(cab, alice.UsingObject, "watching must not interrupt the player's game");
        }

        [Test]
        public void AirHockeyWaitsForSecondPlayerStartsTogetherAndBothRememberWinner()
        {
            var sim = Quiet();
            var alice = sim.Agents[0];
            var bob = sim.Agents[1];
            var left = sim.Office.Objects.Single(o => o.Id == "air_hockey_left");
            var right = sim.Office.Objects.Single(o => o.Id == "air_hockey_right");

            alice.Position = left.UsePoint;
            alice.Execute(Decision.GoTo(left));
            for (int i = 0; i < 60 && alice.UsingObject != left; i++)
                sim.Tick(Frame);
            Assert.AreSame(left, alice.UsingObject);
            Assert.IsTrue(sim.Activities.IsWaiting(alice));

            // Wait 5 game minutes alone: timer stays held at 0 while waiting.
            for (int i = 0; i < 5 * 60; i++)
                sim.Tick(Frame);
            Assert.IsTrue(sim.Activities.IsWaiting(alice));
            Assert.AreEqual(0f, alice.InteractTimer, 0.01f, "match must not tick until second player arrives");

            // Bob arrives at opposite end: match starts immediately for both.
            bob.Position = right.UsePoint;
            bob.Execute(Decision.GoTo(right));
            for (int i = 0; i < 60 && bob.UsingObject != right; i++)
                sim.Tick(Frame);
            Assert.AreSame(right, bob.UsingObject);
            Assert.IsFalse(sim.Activities.IsWaiting(alice), "waiting ends once opponent arrives");

            AgentSim winner = null, loser = null;
            sim.Activities.MatchFinished += (w, l, _) => { winner = w; loser = l; };
            for (int i = 0; i < 14 * 60 && winner == null; i++)
                sim.Tick(Frame);

            Assert.IsNotNull(winner, "match must finish after 12 minutes of play");
            Assert.IsNotNull(loser);
            Assert.AreNotSame(winner, loser);
            Assert.IsTrue(winner.Memories.All.Any(m => m.Kind == MemoryKind.WonMatch && m.Who == loser.Id), "winner remembers winning");
            Assert.IsTrue(loser.Memories.All.Any(m => m.Kind == MemoryKind.LostMatch && m.Who == winner.Id), "loser remembers losing");
        }

        [Test]
        public void AirHockeyWaitTimesOutWithRemarkLeavesAndCoolsDown()
        {
            var sim = Quiet();
            var alice = sim.Agents[0];
            var left = sim.Office.Objects.Single(o => o.Id == "air_hockey_left");
            alice.Position = left.UsePoint;
            alice.Execute(Decision.GoTo(left));
            for (int i = 0; i < 60 && alice.UsingObject != left; i++)
                sim.Tick(Frame);
            Assert.IsTrue(sim.Activities.IsWaiting(alice));

            string noShowLine = null;
            sim.Activities.Remarked += (who, line, _) => { if (who == alice) noShowLine = line; };

            for (int i = 0; i < 16 * 60 && alice.UsingObject == left; i++)
                sim.Tick(Frame);

            Assert.IsNull(alice.UsingObject, "waiter should leave after 15 minutes");
            Assert.IsFalse(sim.Activities.IsWaiting(alice));
            Assert.IsNotNull(noShowLine, "waiter must say something when nobody comes");
            Assert.AreEqual(1, sim.Activities.MatchesTimedOut);
            Assert.IsTrue(sim.Activities.IsOnSoloWaitCooldown(alice), "waiter must cool down and not come straight back");
        }

        [Test]
        public void AirHockeyTwoPlayersHeadingToTableTargetOppositeEnds()
        {
            var sim = Open(1);
            sim.EarlySocialHook = false;
            var alice = sim.Agents[0];
            var bob = sim.Agents[1];
            var left = sim.Office.Objects.Single(o => o.Id == "air_hockey_left");
            var right = sim.Office.Objects.Single(o => o.Id == "air_hockey_right");

            // Alice starts walking toward the left end.
            alice.Position = Arcade().CellToSim(55, 18);
            alice.Execute(Decision.GoTo(left));
            Assert.AreEqual(AgentState.Walking, alice.State);
            Assert.AreSame(left, alice.TargetObject);

            // Bob decides while wanting activity/social: must route to the RIGHT end (not collide on left).
            bob.Position = Arcade().CellToSim(62, 18);
            bob.Needs.Set(NeedType.Social, 50f);
            bob.Needs.Set(NeedType.Productivity, 50f);
            bool targetedRight = false;
            for (int tries = 0; tries < 20; tries++)
            {
                var d = sim.Brain(bob);
                if (d.Action == ActionType.GoToObject && d.Object == right)
                {
                    targetedRight = true;
                    break;
                }
                Assert.AreNotSame(left, d.Object, "second player must never target the already-claimed end");
            }
            Assert.IsTrue(targetedRight, "second player should route to the open opposite end");
        }

        [Test]
        public void AirHockeyRivalLossStingsMoreThanFriendLossAndSoreLoserRemarks()
        {
            float RunLossStrength(float startingAffinity, out string loserRemark, out float affinityDelta)
            {
                // Pick a seed where Dave (Agreeableness 0.25, sore loser) loses to Alice.
                for (int seed = 1; seed <= 40; seed++)
                {
                    var sim = Quiet(seed);
                    var alice = sim.Agents.Single(a => a.Id == "alice");
                    var dave = sim.Agents.Single(a => a.Id == "dave");
                    dave.Relationships.With(alice.Name).Affinity = startingAffinity;
                    alice.Relationships.With(dave.Name).Affinity = startingAffinity;
                    var left = sim.Office.Objects.Single(o => o.Id == "air_hockey_left");
                    var right = sim.Office.Objects.Single(o => o.Id == "air_hockey_right");

                    string remark = null;
                    AgentSim winner = null, loser = null;
                    sim.Activities.Remarked += (who, line, _) => { if (who == dave) remark = line; };
                    sim.Activities.MatchFinished += (w, l, _) => { winner = w; loser = l; };

                    alice.Position = left.UsePoint;
                    dave.Position = right.UsePoint;
                    alice.Execute(Decision.GoTo(left));
                    dave.Execute(Decision.GoTo(right));
                    for (int i = 0; i < 15 * 60 && winner == null; i++)
                        sim.Tick(Frame);

                    if (loser == dave)
                    {
                        loserRemark = remark;
                        affinityDelta = dave.Relationships.With(alice.Name).Affinity - startingAffinity;
                        return dave.Memories.All.Last(m => m.Kind == MemoryKind.LostMatch).Strength;
                    }
                }
                Assert.Fail("Dave never lost in 40 seeds");
                loserRemark = null;
                affinityDelta = 0f;
                return 0f;
            }

            float rivalLoss = RunLossStrength(-35f, out string rivalRemark, out float rivalDelta);
            float friendLoss = RunLossStrength(45f, out string friendRemark, out float friendDelta);

            Assert.Less(rivalLoss, friendLoss - 2f, $"rival loss ({rivalLoss}) must sting much more than friend loss ({friendLoss})");
            Assert.Less(rivalDelta, 0f, "losing to a rival lowers affinity");
            Assert.Greater(friendDelta, 0f, "losing to a friend keeps friendship positive");
            var daveSore = PlaceLines.Load("arcade").Activity("dave", "airHockeyLossSore");
            Assert.IsTrue(daveSore.Any(l => l.Replace("{other}", "Alice") == rivalRemark), "sore loser should say a sore-loser line: " + rivalRemark);
            Assert.IsTrue(daveSore.Any(l => l.Replace("{other}", "Alice") == friendRemark), "blunt Dave still gives a funny sore-loser excuse: " + friendRemark);
        }

        [Test]
        public void AirHockeyMemoryReplacesPriorScorePerOpponentAndNeverFloods()
        {
            var sim = Quiet(7);
            var alice = sim.Agents[0];
            var bob = sim.Agents[1];
            var left = sim.Office.Objects.Single(o => o.Id == "air_hockey_left");
            var right = sim.Office.Objects.Single(o => o.Id == "air_hockey_right");

            for (int match = 0; match < 6; match++)
            {
                alice.Position = left.UsePoint;
                bob.Position = right.UsePoint;
                alice.Execute(Decision.GoTo(left));
                bob.Execute(Decision.GoTo(right));
                for (int i = 0; i < 15 * 60 && (alice.UsingObject != null || bob.UsingObject != null || alice.State == AgentState.Walking || bob.State == AgentState.Walking); i++)
                    sim.Tick(Frame);
            }
            Assert.AreEqual(6, sim.Activities.MatchesCompleted);
            int aliceHockey = alice.Memories.All.Count(m => m.Kind == MemoryKind.WonMatch || m.Kind == MemoryKind.LostMatch);
            int bobHockey = bob.Memories.All.Count(m => m.Kind == MemoryKind.WonMatch || m.Kind == MemoryKind.LostMatch);
            Assert.AreEqual(1, aliceHockey, "must keep at most 1 hockey score memory per opponent");
            Assert.AreEqual(1, bobHockey, "must keep at most 1 hockey score memory per opponent");
        }

        [Test]
        public void DanceFloorSupportsSoloAndTogetherBonus()
        {
            var sim = Quiet();
            var clara = sim.Agents.Single(a => a.Id == "clara");
            var emma = sim.Agents.Single(a => a.Id == "emma");
            var d1 = sim.Office.Objects.Single(o => o.Id == "dance_1");
            var d2 = sim.Office.Objects.Single(o => o.Id == "dance_2");

            // Solo dance
            clara.Position = d1.UsePoint;
            clara.Execute(Decision.GoTo(d1));
            for (int i = 0; i < 18 * 60 && sim.Activities.SoloDances == 0; i++)
                sim.Tick(Frame);
            Assert.AreEqual(1, sim.Activities.SoloDances);

            // Together dance
            clara.Needs.Set(NeedType.Social, 50f);
            emma.Needs.Set(NeedType.Social, 50f);
            float affinityBefore = clara.Relationships.With(emma.Name).Affinity;
            clara.Position = d1.UsePoint;
            emma.Position = d2.UsePoint;
            clara.Execute(Decision.GoTo(d1));
            emma.Execute(Decision.GoTo(d2));
            for (int i = 0; i < 18 * 60 && sim.Activities.SharedDances < 2; i++)
                sim.Tick(Frame);
            Assert.AreEqual(2, sim.Activities.SharedDances);
            Assert.Greater(clara.Relationships.With(emma.Name).Affinity, affinityBefore, "dancing together warms relationship");
        }

        [Test]
        public void ShyDancerDeclinesCrowdButNeverAbortsMidDance()
        {
            var sim = Open(1);
            sim.EarlySocialHook = false;
            var bob = sim.Agents.Single(a => a.Id == "bob"); // Extraversion 0.30 -> shy
            Assert.IsTrue(RoomActivities.IsShy(bob));
            var d1 = sim.Office.Objects.Single(o => o.Id == "dance_1");

            // Crowd 3 others around the dance floor -> Bob declines dancing and gets a clear reason.
            var danceCenter = d1.UsePoint;
            sim.Agents.Single(a => a.Id == "alice").Position = danceCenter + new Vector2(20f, 0f);
            sim.Agents.Single(a => a.Id == "clara").Position = danceCenter + new Vector2(-20f, 0f);
            sim.Agents.Single(a => a.Id == "emma").Position = danceCenter + new Vector2(0f, 20f);
            Assert.GreaterOrEqual(sim.Activities.CountDanceWatchers(bob), 2);

            // Force Bob's inner desire toward dance floor by making Productivity urgent and placing him next to dance_1.
            bob.Position = d1.UsePoint + new Vector2(8f, 0f);
            bob.Needs.Set(NeedType.Productivity, 45f);
            bob.Needs.Set(NeedType.Energy, 90f);
            bob.Needs.Set(NeedType.Hunger, 90f);
            bob.Needs.Set(NeedType.Social, 90f);

            var decision = sim.Brain(bob);
            Assert.AreNotEqual(OfficeObject.DanceFloor, decision.Object?.Type, "shy Bob must not pick dance floor with >=2 watchers");

            // Now clear the room and let Bob start dancing; then bring 3 people next to the floor mid-dance.
            // Rule 3: somebody already dancing MUST finish the dance!
            sim.Brain = _ => Decision.Idle;
            bob.Position = d1.UsePoint;
            bob.Execute(Decision.GoTo(d1));
            for (int i = 0; i < 60 && bob.UsingObject != d1; i++)
                sim.Tick(Frame);
            Assert.AreSame(d1, bob.UsingObject);

            bool finished = false;
            sim.InteractionFinished += (w, o) => { if (w == bob && o == d1) finished = true; };
            // Watchers crowd around mid-dance
            sim.Agents.Single(a => a.Id == "alice").Position = d1.UsePoint + new Vector2(24f, 0f);
            sim.Agents.Single(a => a.Id == "clara").Position = d1.UsePoint + new Vector2(-24f, 0f);
            sim.Agents.Single(a => a.Id == "dave").Position = d1.UsePoint + new Vector2(0f, 24f);

            for (int i = 0; i < 18 * 60 && !finished; i++)
                sim.Tick(Frame);
            Assert.IsTrue(finished, "shy dancer already dancing must finish the dance and never abort mid-dance");
        }

        // Where the view draws an agent: on the station while using it, else on the floor.
        static Vector2 Drawn(PlayableSetDefinition set, AgentSim agent)
        {
            var seat = set.FindStation(agent.UsingObject?.Id);
            return seat != null ? new Vector2(seat.useWorldX, seat.useWorldZ) : set.SimToWorldXZ(agent.Position);
        }

        static float HalfWidth(AgentSim agent) => agent.Id == "emma" ? 0.35f : agent.Id == "alice" ? 0.3f : 0.26f;

        [Test]
        public void OverSevenDaysNobodyStuckStarvingOverlappingAndReasonsStayArcade([Values(1, 2, 3, 4)] int seed)
        {
            var set = Arcade();
            var sim = Open(seed);
            var usedTypes = new HashSet<string>();
            var lastUse = sim.Agents.ToDictionary(a => a, _ => 0);
            var walking = new int[sim.Agents.Count];
            var inside = new int[sim.Agents.Count, sim.Agents.Count];
            int step = 0;
            sim.InteractionFinished += (agent, obj) =>
            {
                lastUse[agent] = step;
                usedTypes.Add(obj.Type);
            };

            for (; step < Day * 7; step++)
            {
                sim.Tick(Frame);
                for (int i = 0; i < sim.Agents.Count; i++)
                {
                    var agent = sim.Agents[i];
                    Assert.IsTrue(sim.Nav.IsWalkable(agent.Position), $"seed {seed}: {agent.Name} inside obstacle at {agent.Position}");
                    walking[i] = agent.State == AgentState.Walking ? walking[i] + 1 : 0;
                    Assert.Less(walking[i], 15 * 60, $"seed {seed}: {agent.Name} walked for 15s (stuck)");
                }
                for (int i = 0; i < sim.Agents.Count; i++)
                {
                    var a = sim.Agents[i];
                    for (int j = i + 1; j < sim.Agents.Count; j++)
                    {
                        var b = sim.Agents[j];
                        bool passing = a.State == AgentState.Walking || b.State == AgentState.Walking;
                        inside[i, j] = !passing && Vector2.Distance(Drawn(set, a), Drawn(set, b)) < (HalfWidth(a) + HalfWidth(b)) * set.primitiveCharacterScale
                            ? inside[i, j] + 1 : 0;
                        Assert.LessOrEqual(inside[i, j], 2, $"seed {seed}: {a.Name} ({a.State} {a.UsingObject?.Id}@{Drawn(set, a)}) overlaps {b.Name} ({b.State} {b.UsingObject?.Id}@{Drawn(set, b)}) dist={Vector2.Distance(Drawn(set, a), Drawn(set, b)):0.00}");
                    }
                }
                if (step % 60 != 0)
                    continue;
                foreach (var a in sim.Agents)
                {
                    Assert.Less(step - lastUse[a], 60 * 60 * 14, $"seed {seed}: {a.Name} used nothing for 14 hours");
                    foreach (var need in NeedTypes.Core)
                        Assert.Greater(a.Needs.Get(need), 10f, $"seed {seed}: {a.Name} starved on {need}");
                    // Hockey memory cap: at most 4 (1 per other cast member).
                    int hockeyMem = a.Memories.All.Count(m => m.Kind == MemoryKind.WonMatch || m.Kind == MemoryKind.LostMatch);
                    Assert.LessOrEqual(hockeyMem, 4, $"seed {seed}: {a.Name} flooded with hockey memories");
                    foreach (var reason in a.Reasons.Recent)
                    {
                        Assert.IsFalse(OfficeTalk.IsMatch(reason.Text), $"seed {seed}: office word in reason: {reason.Text}");
                        Assert.IsFalse(reason.Text.IndexOf("work", StringComparison.OrdinalIgnoreCase) >= 0, $"seed {seed}: 'work' in arcade reason: {reason.Text}");
                    }
                }
            }

            Assert.IsTrue(usedTypes.Contains(OfficeObject.Cabinet), "cabinets used");
            Assert.IsTrue(usedTypes.Contains(OfficeObject.AirHockey), "air hockey used");
            Assert.IsTrue(usedTypes.Contains(OfficeObject.DanceFloor), "dance floor used");
            Assert.IsTrue(usedTypes.Contains("couch"), "lounge/poufs used");
            Assert.IsTrue(usedTypes.Contains("coffee_machine"), "snack bar used");
            Assert.IsTrue(usedTypes.Contains(OfficeObject.ConfessionBooth), "photo booth used");
            Assert.Greater(sim.Activities.MatchesCompleted, 3, "air hockey matches completed over 7 days");
            Assert.Greater(sim.Activities.CabinetComments, 2, "cabinet watchers commented over 7 days");
            Assert.Greater(sim.Activities.SoloDances + sim.Activities.SharedDances, 5, "dances completed over 7 days");
        }

        [Test]
        public void TheSameSeedReplaysTheSameArcadeWeek()
        {
            string first = TraceSim(Open(42), 2);
            Assert.AreEqual(first, TraceSim(Open(42), 2));
            Assert.AreNotEqual(first, TraceSim(Open(43), 2));
        }

        [Test, Explicit("Multi-seed 7-day hockey balance and 90-run 20-day Arcade benchmark")]
        public void BenchmarkArcadeSevenDayBalanceAndTwentyDaySoak()
        {
            // --- Part A: 7-day hockey memory & friend/rival trajectory (seeds 1..10) ---
            int totalMatches7 = 0, totalTimeouts7 = 0, totalWatches7 = 0, totalSoloDances7 = 0, totalSharedDances7 = 0, totalShyDeclines7 = 0;
            int maxHockeyMemEver = 0;
            double sumEndHockeyMem = 0;
            double minEndAffinity = double.MaxValue, sumEndAffinity = 0, maxEndAffinity = double.MinValue;
            int endPairs = 0, friendsFlippedNegative = 0;
            var allStationUses = new Dictionary<string, int>();

            for (int seed = 1; seed <= 10; seed++)
            {
                var sim = Open(seed);
                sim.InteractionFinished += (_, obj) =>
                {
                    if (!string.IsNullOrEmpty(obj.Id))
                        allStationUses[obj.Id] = allStationUses.TryGetValue(obj.Id, out int c) ? c + 1 : 1;
                };
                for (int step = 0; step < Day * 7; step++)
                {
                    sim.Tick(Frame);
                    if (step % 3600 == 0)
                    {
                        foreach (var a in sim.Agents)
                        {
                            int hm = a.Memories.All.Count(m => m.Kind == MemoryKind.WonMatch || m.Kind == MemoryKind.LostMatch);
                            if (hm > maxHockeyMemEver) maxHockeyMemEver = hm;
                        }
                    }
                }
                totalMatches7 += sim.Activities.MatchesCompleted;
                totalTimeouts7 += sim.Activities.MatchesTimedOut;
                totalWatches7 += sim.Activities.CabinetComments;
                totalSoloDances7 += sim.Activities.SoloDances;
                totalSharedDances7 += sim.Activities.SharedDances;
                totalShyDeclines7 += sim.Activities.ShyDanceDeclines;

                foreach (var a in sim.Agents)
                {
                    sumEndHockeyMem += a.Memories.All.Count(m => m.Kind == MemoryKind.WonMatch || m.Kind == MemoryKind.LostMatch);
                    foreach (var b in sim.Agents)
                    {
                        if (a == b) continue;
                        float aff = a.Relationships.With(b.Name).Affinity;
                        if (aff < minEndAffinity) minEndAffinity = aff;
                        if (aff > maxEndAffinity) maxEndAffinity = aff;
                        sumEndAffinity += aff;
                        endPairs++;
                        if (aff < 0f) friendsFlippedNegative++;
                    }
                }
            }

            // Controlled 7-day friend (+40) vs rival (-30) air hockey comparison (seeds 1..5).
            double friendEndAff = 0, rivalEndAff = 0, friendLossStr = 0, rivalLossStr = 0;
            int friendLosses = 0, rivalLosses = 0;
            for (int seed = 1; seed <= 5; seed++)
            {
                var sim = Open(seed);
                var alice = sim.Agents.Single(a => a.Id == "alice");
                var bob = sim.Agents.Single(a => a.Id == "bob");
                var dave = sim.Agents.Single(a => a.Id == "dave");
                alice.Relationships.With(bob.Name).Affinity = 40f;
                bob.Relationships.With(alice.Name).Affinity = 40f;
                alice.Relationships.With(dave.Name).Affinity = -30f;
                dave.Relationships.With(alice.Name).Affinity = -30f;

                sim.Remembered += (who, mem) =>
                {
                    if (mem.Kind != MemoryKind.LostMatch) return;
                    if ((who == alice && mem.Who == "bob") || (who == bob && mem.Who == "alice")) { friendLossStr += mem.Strength; friendLosses++; }
                    if ((who == alice && mem.Who == "dave") || (who == dave && mem.Who == "alice")) { rivalLossStr += mem.Strength; rivalLosses++; }
                };
                for (int step = 0; step < Day * 7; step++)
                    sim.Tick(Frame);
                friendEndAff += (alice.Relationships.With(bob.Name).Affinity + bob.Relationships.With(alice.Name).Affinity) * 0.5;
                rivalEndAff += (alice.Relationships.With(dave.Name).Affinity + dave.Relationships.With(alice.Name).Affinity) * 0.5;
            }

            Console.WriteLine("=== 7-DAY ARCADE HOCKEY & MEMORY REPORT (10 seeds) ===");
            Console.WriteLine($"Matches/day: {totalMatches7 / 70.0:F2} | Timeouts/day: {totalTimeouts7 / 70.0:F2} | Watches/day: {totalWatches7 / 70.0:F2} | SoloDances/day: {totalSoloDances7 / 70.0:F2} | SharedDances/day: {totalSharedDances7 / 70.0:F2} | ShyDeclines/day: {totalShyDeclines7 / 70.0:F2}");
            Console.WriteLine($"Hockey memories per person: max ever = {maxHockeyMemEver}, mean at day 7 = {sumEndHockeyMem / 50.0:F2}");
            Console.WriteLine($"Day-7 directed affinities (200 pairs): min={minEndAffinity:F1}, mean={sumEndAffinity / endPairs:F1}, max={maxEndAffinity:F1}, negativePairs={friendsFlippedNegative}");
            Console.WriteLine($"Controlled 7-day friend (+40 start): mean end affinity={friendEndAff / 5.0:F1}, avg loss strength={(friendLosses > 0 ? friendLossStr / friendLosses : 0):F2} (n={friendLosses})");
            Console.WriteLine($"Controlled 7-day rival (-30 start): mean end affinity={rivalEndAff / 5.0:F1}, avg loss strength={(rivalLosses > 0 ? rivalLossStr / rivalLosses : 0):F2} (n={rivalLosses})");
            Console.WriteLine($"Stations used across 10x7d: {allStationUses.Count}/18 -> " + string.Join(", ", allStationUses.OrderBy(k => k.Key).Select(k => $"{k.Key}:{k.Value}")));

            // --- Part B: 90-run / 20-day Arcade benchmark (seeds 1..30, 101..130, 201..230) ---
            int[] batches = Enumerable.Range(1, 30).Concat(Enumerable.Range(101, 30)).Concat(Enumerable.Range(201, 30)).ToArray();
            void RunBench(string label, PlayableSetDefinition def, int[] seeds, int days)
            {
                double minNeed = 100.0;
                long below20Samples = 0, totalNeedSamples = 0;
                int confessions = 0, exposed = 0, talks = 0, matches = 0, watches = 0, dances = 0;
                int maxWalkSteps = 0, bodyTouches = 0, stuckRuns = 0;
                foreach (int seed in seeds)
                {
                    var sim = PlayableSetBuilder.CreateSimulation(def, seed);
                    sim.Secrets.Admitted += _ => confessions++;
                    sim.Secrets.Exposed += _ => exposed++;
                    sim.Conversations.Started += _ => talks++;
                    var walk = new int[sim.Agents.Count];
                    var touch = new int[sim.Agents.Count, sim.Agents.Count];
                    bool stuck = false;
                    for (int step = 0; step < Day * days; step++)
                    {
                        sim.Tick(Frame);
                        for (int i = 0; i < sim.Agents.Count; i++)
                        {
                            var a = sim.Agents[i];
                            walk[i] = a.State == AgentState.Walking ? walk[i] + 1 : 0;
                            if (walk[i] > maxWalkSteps) maxWalkSteps = walk[i];
                            if (walk[i] >= 15 * 60) stuck = true;
                        }
                        if (step % 60 == 0)
                        {
                            for (int i = 0; i < sim.Agents.Count; i++)
                            {
                                var a = sim.Agents[i];
                                foreach (var need in NeedTypes.Core)
                                {
                                    float v = a.Needs.Get(need);
                                    if (v < minNeed) minNeed = v;
                                    if (v < 20f) below20Samples++;
                                    totalNeedSamples++;
                                }
                                for (int j = i + 1; j < sim.Agents.Count; j++)
                                {
                                    var b = sim.Agents[j];
                                    bool passing = a.State == AgentState.Walking || b.State == AgentState.Walking;
                                    bool hit = !passing && Vector2.Distance(Drawn(def, a), Drawn(def, b)) < (HalfWidth(a) + HalfWidth(b)) * def.primitiveCharacterScale;
                                    touch[i, j] = hit ? touch[i, j] + 1 : 0;
                                    if (touch[i, j] > 2) bodyTouches++;
                                }
                            }
                        }
                    }
                    if (stuck) stuckRuns++;
                    if (sim.Activities != null)
                    {
                        matches += sim.Activities.MatchesCompleted;
                        watches += sim.Activities.CabinetComments;
                        dances += sim.Activities.SoloDances + sim.Activities.SharedDances;
                    }
                }
                double totalDays = seeds.Length * (double)days;
                Console.WriteLine($"{label} ({seeds.Length}x{days}d): minNeed={minNeed:F1}, <20%={100.0 * below20Samples / totalNeedSamples:F3}%, conf/d={confessions / totalDays:F2}, out/d={exposed / totalDays:F2}, talks/d={talks / totalDays:F2}, matches/d={matches / totalDays:F2}, watch/d={watches / totalDays:F2}, dance/d={dances / totalDays:F2}, touches={bodyTouches}, maxWalk={maxWalkSteps / 60.0:F1}s, stuck={stuckRuns}");
            }

            RunBench("Arcade 90x20d", Arcade(), batches, 20);
            int[] cmpSeeds = Enumerable.Range(1, 30).ToArray();
            RunBench("Studio 30x20d", PlayableSetDefinition.Load("studio"), cmpSeeds, 20);
            RunBench("Velvet 30x20d", PlayableSetDefinition.Load("velvet"), cmpSeeds, 20);
        }
    }
}
