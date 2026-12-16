using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>Arcade set: layout, activities, shyness, air hockey memories, lines, a week of play, and the other sets unchanged from main.</summary>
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

        // ParityTrace hashes taken on an unmodified copy of main at 192f963, four days a run. Never take them again from a branch that changes the sim.
        // Unity and .NET round differently, so a seed plays out differently in each. Main was run in both.
        // Velvet's were taken again when its reasons stopped mentioning work. First everything but the reasons was shown to be the same as on main, at 7d02e72 in .NET and at 929539d in Unity.
        static readonly (int seed, string studio, string velvet, string office, EpisodeChoice choice, string episode)[] MainBaselines =
        {
#if UNITY_5_3_OR_NEWER
            (1, "33e6fcdc2ab3fb41cd056451f07e7db952a0aea0c24873aaf03efdb1362ebbb5",
                "0442835b193fae797b5e50efebeccc3d9356862f01b131deea52ec699d595022",
                "deebff4bcfa6725681617f3cdc886895e3b8473a81f846f2425125e919c2158c",
                EpisodeChoice.Air, "92faa4ee5947e64835a3023d72daf055d971647d3a7c5c3f953b0faea61a69ff"),
            (2, "61e5b8444b61b897c85a4104b1230bf9ba26f1b438cdb280609d260f9e664eb6",
                "5eb9391e250ddd6c686c297d7e4891250b1efbc50fb0a1fd8c096f4a1b134ae0",
                "2ac772bfaf13b821da0f373ede6566620a93ebf2af525118df52b2ef9c954884",
                EpisodeChoice.Bury, "51dc4a1b32fe50316ca129fa1190f8eb4040ee2f55d42fe61ebb1169b7fbcf8f"),
            (3, "b66b9ceca52d493f0ef2d98f273b5aa0ba83516917b7eae338b90fd6059e418b",
                "b40ae748acfad0b1ca9f4a011ed02b94cbe56aeee547297ba867ee82abd332ee",
                "54c3a69fc51e787d4befdc4dbbb07990970f7523bfee8c6ecf0a406411bd3739",
                EpisodeChoice.Warn, "1e486235cfa8c575af38b7474d4c7f818b29ca76a034a67bca4e3be84b896d90"),
            (4, "cc4fe514f509cda1824c6558eb13763517e7c640534e2996d4dde3e137c36340",
                "b6b5aca07e468f29a0019df4e7be2a950a34392311731a5e7fb78e360aac1988",
                "301f8c6852fb65d28cd901f4cc20dd6eec1b1b3687a1c43d39362353ba4dbbc5",
                EpisodeChoice.Air, "1fde48f8e221c091da5eec56195caa8295b4278d11ca6d2a7b8248d8b05a34d2"),
            (5, "ca0f47e611f633b08513a11a10305f7a06dabeea01370cdcd82123ac8d8dd771",
                "c533ba95626d78cccfed1b4c984a6907280da48ec16e02e2e41516a6282c4507",
                "9f74db11d377cd2bc5e25a065e445649d2338cd60cde3b92b8063abdd0596c6f",
                EpisodeChoice.Bury, "fbaf27ac37eb85e3dcc5456babc64747b0bd6101a792fdd42540352f2eda85fe"),
            (6, "25d5c0f7a7b62b324a3e7e30c6b0e31a081987d8e9a47201d22c765ee1341841",
                "c7d89229b315b8ac56dc7dc7739c33ed8192387501bc03beca192d0f48671d0e",
                "86ccdbeccab9c2ba6d71b6402c8dc337ee87a8f87da5c3324d78e45a3fb30567",
                EpisodeChoice.Warn, "4ca566155a9cbb1b78adc6b1fed4f3cb8aef6890029c43172a35a603071d86ad"),
#else
            (1, "7799e34ee81ff088963ad217ad8d2a25d77c32f5aab0b2f84b2e7a87d7743b5f",
                "6b30b93effaab929a5ed16196be7dc47d81e1421e911b394e44e234b70d61f76",
                "96793381c5648cf7ea792fc9147eb67864c29a8efa04c9f2009d076afa39761a",
                EpisodeChoice.Air, "a6b1bdb736627b1cb010887703f3f0f20e99b58a5b042c1c9677cc7732dbd453"),
            (2, "248e0d28d68066d5c6e52cb93bd1f81d9f8faf592a0fe48dae29d1d488773374",
                "b2c175de59c4c9defcca3120757d7d985ccbf7b5407e3312246c60c8e9fdd544",
                "e0084ab83f80edd1f799ba72eade5035067c9c80930cba76367956b5beaad9eb",
                EpisodeChoice.Bury, "f3568066f7f8917b9fe48866ede307b5f64cd966b115e0daca3ad17410c6fcef"),
            (3, "93537471a792f581019adb2d5c8ad6fe440cbab0658e30916d70d23176450952",
                "c0702c0fc58126b2e3122c6237df3525c666cfde6e03adc3ca4dec7398745651",
                "5e5ca76e77d09effcf4d46a308cb2719c7fddf54032b787297d7f91356d24115",
                EpisodeChoice.Warn, "d7fc0b17cd91b8eb2bf6cf618ae4b362154fa8c9e7969eb7d87c63cf3c830fee"),
            (4, "781351fd5f2c17af1c7c9192995d3a13bbca76753973c499a521736a5ffd23b5",
                "27c313302d5933981656b42e4874a912810c4a196bfe792fb9a143187edc96f2",
                "a58ccea875edca4ce2ed26ad20318c30ee1593585b1f84fe43105c55966f1409",
                EpisodeChoice.Air, "054644c66b6a70cb385b4ba23902d8cc720a23918d7021bdb2f7bcf234607331"),
            (5, "94f0bdfab01b8cbd57df1a8b5a9492afb8780202ab216d5d72b8ee0b22fe96fe",
                "3bb67571f0b9b2dcca42db6bd9f50a3a18694785fc91fe4e34f1828cf29ba79b",
                "ac08d0f0e411457febf675719eba5ff16f0729b2e50905151d14bb8704dae756",
                EpisodeChoice.Bury, "5433709542877b29bfd8b78c2e20f741e311cea1a8858f040d0e4028b77d2d24"),
            (6, "ff489de2d51c79c62158dcb2173848fcd300f23c6b8ffad039909c39b36f8d2e",
                "b51868358ed29f2d52516bd3f4094f290684be2a7c905581503ea9e00dfe62ab",
                "28a8b48c6ed0389d3fcbae5133e924a49ed1fdb9ddced14c1ba432a35f652b4f",
                EpisodeChoice.Warn, "20a08d9d30c015324ae759a2c667bce06407926b3f72b599188f7b7818d008ce"),
#endif
        };

        [Test]
        public void TheOtherSetsAndTheEpisodePlayAsTheyDoOnMain()
        {
            foreach (var b in MainBaselines)
            {
                var studio = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("studio"), b.seed);
                var velvet = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("velvet"), b.seed);
                var office = new Simulation(b.seed);
                Assert.IsNull(studio.Activities, "Studio");
                Assert.IsNull(velvet.Activities, "Velvet");
                Assert.IsNull(office.Activities, "test office");
                Assert.AreEqual(b.studio, ParityTrace.OfDays(studio, 4), $"Studio, seed {b.seed}");
                Assert.AreEqual(b.velvet, ParityTrace.OfDays(velvet, 4), $"Velvet, seed {b.seed}");
                Assert.AreEqual(b.office, ParityTrace.OfDays(office, 4), $"test office, seed {b.seed}");
                Assert.AreEqual(b.episode, ParityTrace.OfEpisode(b.seed, b.choice), $"episode, seed {b.seed}");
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
        public void PhotoBoothPrivateAreaTouchesZeroOtherStationsAndBooFitsTheOpening()
        {
            var set = Arcade();
            var booth = set.FindStation("confession_booth");
            Assert.AreEqual(-1f, booth.facingZ, "photo booth faces the camera");
            var office = PlayableSetBuilder.CreateOffice(set);
            var area = BoothPrivacy.AreaOf(office.Objects.Single(o => o.Type == OfficeObject.ConfessionBooth));
            var overlapping = office.Objects.Where(o => o.Type != OfficeObject.ConfessionBooth && area.Contains(o.UsePoint)).Select(o => o.Id).ToArray();
            CollectionAssert.IsEmpty(overlapping, "photo booth private area must not overlap any other station");

            // Boo is the widest of the cast: 0.614 from the middle to the outside of a hand when annoyed or nervous, and 0.456 to the edge of the sheet
            // in every direction (Boo.glb, and ArcadeRoomTests.EveryMoodFitsInTheBooth in Play Mode).
            float hands = 0.614f * set.primitiveCharacterScale, sheet = 0.456f * set.primitiveCharacterScale;
            var sides = set.props.Where(p => p.name.StartsWith("Photo booth drape") || p.name.EndsWith("left wall") || p.name.EndsWith("right wall")).ToList();
            Assert.AreEqual(6, sides.Count);
            foreach (var side in sides)
                Assert.Greater(Mathf.Abs(side.x - booth.useWorldX) - side.size[0] * 0.5f, hands + 0.03f, side.name + " cuts into Boo");
            var back = set.props.Single(p => p.name == "Photo booth back");
            Assert.Greater(back.z - back.size[2] * 0.5f - booth.useWorldZ, sheet + 0.03f, "Boo sits through the back");
        }

        /// <summary>No microphone and no piano in here: a player keeps a hand on the controls and does not sing at the screen.</summary>
        [Test]
        public void NobodySingsAtAGame()
        {
            foreach (var station in Arcade().stations.Where(s => s.kind == OfficeObject.Cabinet || s.kind == OfficeObject.AirHockey))
                Assert.AreEqual("Sip", station.pose, station.id);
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

            foreach (var other in sim.Agents.Skip(1))
                other.Needs.Set(NeedType.Hunger, 25f); // nobody comes over until the test sends them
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
            foreach (var other in sim.Agents.Skip(1))
                other.Needs.Set(NeedType.Hunger, 25f); // nobody is free to come over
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
            Assert.IsTrue(daveSore.Any(l => l.Replace("{other}", "Boo") == rivalRemark), "sore loser should say a sore-loser line: " + rivalRemark);
            Assert.IsTrue(daveSore.Any(l => l.Replace("{other}", "Boo") == friendRemark), "blunt Dave still gives a funny sore-loser excuse: " + friendRemark);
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

        // Half of each body without its hands, from the models: Boo, Dot, Pip, Mona, Peel.
        static float HalfWidth(AgentSim agent) =>
            agent.Id switch { "alice" => 0.456f, "bob" => 0.334f, "clara" => 0.39f, "dave" => 0.315f, _ => 0.418f };
        // The edge of Boo's sheet may brush somebody's side. Deeper than this and one stands in the other.
        const float Brush = 0.15f;

        // Others keep clear of the spot the sim holds, so whoever stands there has to be drawn on it.
        [Test]
        public void WhoeverStandsAtAStationIsDrawnWhereOthersKeepClearOfThem()
        {
            var set = Arcade();
            foreach (var station in set.stations.Where(s => s.kind != "couch" && s.kind != OfficeObject.ConfessionBooth))
            {
                var kept = set.SimToWorldXZ(set.CellToSim(station.approachCol, station.approachRow));
                Assert.LessOrEqual(Vector2.Distance(kept, new Vector2(station.useWorldX, station.useWorldZ)), 0.1f, station.id);
            }
        }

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
                        inside[i, j] = !passing && Vector2.Distance(Drawn(set, a), Drawn(set, b)) < (HalfWidth(a) + HalfWidth(b)) * set.primitiveCharacterScale - Brush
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
            string first = ParityTrace.OfDays(Open(42), 2);
            Assert.AreEqual(first, ParityTrace.OfDays(Open(42), 2));
            Assert.AreNotEqual(first, ParityTrace.OfDays(Open(43), 2));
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
