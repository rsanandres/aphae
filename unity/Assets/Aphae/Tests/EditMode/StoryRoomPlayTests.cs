using System;
using System.Collections.Generic;
using System.Linq;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;
using static Aphae.Tests.SetStage;

namespace Aphae.Tests
{
    /// <summary>The Story room one thing at a time: pitches and how they are taken, people called away, the cards, and getting stuck at a desk.</summary>
    public class StoryRoomPlayTests
    {
        static Simulation Quiet(int seed = 1) => SetStage.Quiet("story_room", seed);

        static void Feel(AgentSim a, AgentSim b, float affinity) =>
            a.Relationships.With(b.Name).Affinity = b.Relationships.With(a.Name).Affinity = affinity;

        static bool AtTheTable(AgentSim agent) => agent.UsingObject?.Type == OfficeObject.PitchTable;
        static bool IsAboutAPitch(Memory memory) => memory.Kind >= MemoryKind.BuiltOnMine && memory.Kind <= MemoryKind.ShotTheirsDown;

        // Where nobody at the table can ask them over.
        static void KeepBusy(Simulation sim, params string[] ids)
        {
            string[] seats = { "couch_left", "couch_center", "couch_right", "coffee_bar" };
            for (int i = 0; i < ids.Length; i++)
                Use(sim, Who(sim, ids[i]), seats[i]);
        }

        static bool RunUntil(Simulation sim, float minutes, Func<bool> done)
        {
            for (int i = Mathf.RoundToInt(minutes * Minute); i > 0 && !done(); i--)
                sim.Tick(Frame);
            return done();
        }

        // Boo and Pip at the table, until one of them has pitched.
        static (AgentSim pitcher, AgentSim other) PitchWithTwo(Simulation sim, float affinity = 40f)
        {
            AgentSim boo = Who(sim, "alice"), pip = Who(sim, "clara"), pitcher = null;
            Feel(boo, pip, affinity);
            sim.Activities.Pitched += who => pitcher ??= who;
            Use(sim, boo, "table_right");
            Use(sim, pip, "table_back");
            Assert.IsTrue(RunUntil(sim, 15f, () => pitcher != null), "somebody pitches");
            return (pitcher, pitcher == boo ? pip : boo);
        }

        // --- The round table ---

        [Test]
        public void SomebodyNobodyComesToGivesUpAndLeavesNoPitchBehind()
        {
            var sim = Quiet();
            var boo = Who(sim, "alice");
            var said = new List<string>();
            sim.Activities.Remarked += (who, line, _) => { if (who == boo) said.Add(line); };
            KeepBusy(sim, "bob", "clara", "dave", "emma");
            Use(sim, boo, "table_right");
            for (int i = 0; i < 25 * Minute; i++)
            {
                foreach (var other in sim.Agents.Where(a => a != boo && a.CanThink))
                    other.Execute(Decision.Wander); // on their feet, so never free to be asked
                sim.Tick(Frame);
            }
            Assert.IsFalse(AtTheTable(boo));
            Assert.AreEqual(0, sim.Activities.Pitches);
            Assert.AreEqual(1, sim.Activities.PitchesNobodyCameFor);
            CollectionAssert.IsSubsetOf(said, PlaceLines.Load("story_room").Activity("alice", "pitchNoShow"));
            Assert.AreEqual(1, said.Count);
            Assert.IsTrue(sim.Activities.IsOnSoloWaitCooldown(boo), "and does not sit straight down again");
            Assert.IsFalse(sim.Agents.Any(a => a.Memories.All.Any(IsAboutAPitch)));
        }

        [Test]
        public void SomebodyIdleIsAskedOver()
        {
            var sim = Quiet();
            Use(sim, Who(sim, "alice"), "table_right");
            Assert.IsTrue(RunUntil(sim, 30f, () => sim.Activities.Pitches > 0));
            Assert.GreaterOrEqual(sim.Agents.Count(AtTheTable), 2);
        }

        [TestCase("idle")]
        [TestCase("booth")]
        [TestCase("chat")]
        [TestCase("coffee")]
        public void WhoeverPitchedIsCalledAwayBeforeAnAnswer(string where)
        {
            var sim = Quiet();
            int answers = 0;
            sim.Activities.PitchAnswered += (_, __, ___) => answers++;
            var (pitcher, other) = PitchWithTwo(sim);
            CallAway(sim, pitcher, where);
            Run(sim, 12f);
            Assert.AreEqual(0, answers);
            Assert.IsFalse(sim.Agents.Any(a => a.Memories.All.Any(IsAboutAPitch)), "nobody remembers an answer that never came");
            Run(sim, 40f);
            Assert.IsFalse(AtTheTable(other), "and nobody is left sitting there");
        }

        [TestCase("idle")]
        [TestCase("booth")]
        [TestCase("chat")]
        [TestCase("coffee")]
        public void WhoeverWasToAnswerIsCalledAway(string where)
        {
            var sim = Quiet();
            int answers = 0;
            sim.Activities.PitchAnswered += (_, __, ___) => answers++;
            var (pitcher, other) = PitchWithTwo(sim);
            CallAway(sim, other, where);
            Run(sim, 12f);
            Assert.AreEqual(0, answers);
            Assert.IsFalse(sim.Agents.Any(a => a.Memories.All.Any(IsAboutAPitch)));
            Run(sim, 40f);
            Assert.IsFalse(AtTheTable(pitcher));
        }

        static void CallAway(Simulation sim, AgentSim who, string where)
        {
            switch (where)
            {
                case "booth": who.Execute(Decision.GoTo(At(sim, "confession_booth"))); break;
                case "coffee": who.Execute(Decision.GoTo(At(sim, "coffee_bar"))); break;
                case "chat": who.Execute(Decision.TalkTo(Who(sim, "emma"))); break;
                default: who.Execute(Decision.Idle); break;
            }
            sim.Tick(Frame);
            Assert.IsFalse(AtTheTable(who));
        }

        [Test]
        public void TheDayEndsInTheMiddleOfAPitch()
        {
            var sim = Quiet();
            AgentSim boo = Who(sim, "alice"), pip = Who(sim, "clara");
            Run(sim, 1440f - sim.Clock.GameMinutes % 1440f - 5f);
            int day = sim.Clock.Day, answers = 0;
            AgentSim pitcher = null;
            sim.Activities.Pitched += who => pitcher ??= who;
            sim.Activities.PitchAnswered += (_, __, ___) => answers++;
            Use(sim, boo, "table_right");
            Use(sim, pip, "table_back");
            Assert.IsTrue(RunUntil(sim, 5f, () => pitcher != null));
            Assert.AreEqual(day, sim.Clock.Day, "pitched before midnight");
            Assert.IsTrue(RunUntil(sim, 10f, () => answers > 0));
            Assert.AreEqual(day + 1, sim.Clock.Day, "answered after it");
            Run(sim, 60f);
            Assert.IsFalse(sim.Agents.Any(AtTheTable));
            Assert.IsTrue(sim.Agents.All(a => a.CanThink));
        }

        /// <summary>Anybody sent anywhere at any moment for a day. Nobody is kept at the table, and nobody remembers more than was said.</summary>
        [Test]
        public void WhateverTheyAreToldNobodyIsLeftAtTheTable([Values(1, 2)] int seed)
        {
            var sim = Quiet(seed);
            var rng = new System.Random(seed);
            var sitting = new int[5];
            int shot = 0, built = 0;
            sim.Activities.PitchAnswered += (_, __, how) =>
            {
                shot += how == PitchAnswer.ShootsDown ? 1 : 0;
                built += how == PitchAnswer.Builds ? 1 : 0;
            };
            for (int step = 0; step < Day; step++)
            {
                sim.Tick(Frame);
                if (rng.Next(5 * Minute) == 0)
                {
                    var who = sim.Agents[rng.Next(5)];
                    switch (rng.Next(6))
                    {
                        case 0: who.Execute(Decision.Idle); break;
                        case 1: who.Execute(Decision.TalkTo(sim.Agents[(sim.Agents.ToList().IndexOf(who) + 1 + rng.Next(4)) % 5])); break;
                        case 2: who.Execute(Decision.GoTo(sim.Office.Objects[rng.Next(sim.Office.Objects.Count)])); break;
                        default: who.Execute(Decision.GoTo(At(sim, new[] { "table_right", "table_back", "table_left", "table_front_left", "table_front_right" }[rng.Next(5)]))); break;
                    }
                }
                for (int i = 0; i < 5; i++)
                {
                    sitting[i] = AtTheTable(sim.Agents[i]) ? sitting[i] + 1 : 0;
                    if (sitting[i] > 60 * Minute)
                        Assert.Fail($"{sim.Agents[i].Name} is kept at the table");
                }
            }
            Assert.Greater(built, 0);
            Assert.LessOrEqual(sim.Agents.Sum(a => a.Memories.All.Count(m => m.Kind == MemoryKind.ShotMineDown)), shot);
        }

        /// <summary>All five at once. Everybody who was there answers once, one after the other, and nobody talks over the bubble before.</summary>
        [Test]
        public void FiveAtTheTableAnswerOneAtATime()
        {
            var sim = Quiet(2);
            string[] seats = { "table_right", "table_back", "table_left", "table_front_left", "table_front_right" };
            AgentSim pitcher = null;
            var answered = new List<AgentSim>();
            var times = new List<float>();
            sim.Activities.Pitched += who => pitcher ??= who;
            sim.Activities.PitchAnswered += (to, from, _) => { if (to == pitcher && answered.Count < 4) answered.Add(from); };
            sim.Activities.Remarked += (_, __, ___) => times.Add(sim.Clock.GameMinutes);
            for (int i = 0; i < 5; i++)
            {
                sim.Agents[i].Position = At(sim, seats[i]).UsePoint;
                sim.Agents[i].Execute(Decision.GoTo(At(sim, seats[i])));
            }
            Assert.IsTrue(RunUntil(sim, 30f, () => answered.Count == 4));
            CollectionAssert.AreEquivalent(sim.Agents.Where(a => a != pitcher), answered);
            Run(sim, 10f);
            for (int i = 1; i < times.Count; i++)
                Assert.GreaterOrEqual(times[i] - times[i - 1], Config.ConversationLineDuration);
            Assert.IsTrue(RunUntil(sim, 60f, () => !sim.Agents.Any(AtTheTable)), "and then they get up");
        }

        // Every pitch of every day, by who said it.
        static Dictionary<string, List<string>> PitchesSaid(Simulation sim)
        {
            var room = PlaceLines.Load("story_room");
            var said = PersonalityProfile.CastIds.ToDictionary(id => id, _ => new List<string>());
            sim.Activities.Remarked += (who, line, _) =>
            {
                if (room.Activity(who.Id, "pitch").Contains(line))
                    said[who.Id].Add(line);
            };
            return said;
        }

        /// <summary>All six of somebody's ideas before one comes back, over days, and never the same one twice running.</summary>
        [Test]
        public void EverybodyGoesThroughAllTheirIdeasBeforeOneComesBack([Values(1, 2)] int seed)
        {
            var sim = SetStage.Open("story_room", seed);
            var said = PitchesSaid(sim);
            Run(sim, 1440f * 10f);
            foreach (var one in said)
            {
                Assert.Greater(one.Value.Count, 6, one.Key);
                for (int i = 0; i + 6 <= one.Value.Count; i += 6)
                    Assert.AreEqual(6, one.Value.Skip(i).Take(6).Distinct().Count(), $"{one.Key}, from pitch {i}");
                for (int i = 1; i < one.Value.Count; i++)
                    Assert.AreNotEqual(one.Value[i - 1], one.Value[i], one.Key);
            }
        }

        /// <summary>The order comes from the seed, and it goes on where it was after a visit to another set.</summary>
        [Test]
        public void TheOrderOfIdeasComesFromTheSeedAndCarriesOnAfterAVisitElsewhere()
        {
            Simulation straight = SetStage.Open("story_room", 5), visited = SetStage.Open("story_room", 5), third = SetStage.Open("story_room", 6);
            var one = PitchesSaid(straight);
            var other = PitchesSaid(visited);
            var different = PitchesSaid(third);
            Run(straight, 1440f * 4f);
            Run(third, 1440f * 4f);
            for (int day = 0; day < 4; day++)
            {
                Run(visited, 1440f);
                Run(SetStage.Open("velvet", 5), 60f); // the player is somewhere else, and this one waits
            }
            foreach (string id in PersonalityProfile.CastIds)
                CollectionAssert.AreEqual(one[id], other[id], id);
            Assert.IsTrue(PersonalityProfile.CastIds.Any(id => !one[id].SequenceEqual(different[id])), "another seed, another order");
        }

        static (AgentSim pitcher, AgentSim from, PitchAnswer how, string line) AnswerBetween(float affinity, PitchAnswer wanted, out Simulation sim, Action<Simulation, AgentSim, AgentSim> first = null)
        {
            for (int seed = 1; seed <= 30; seed++)
            {
                sim = Quiet(seed);
                AgentSim boo = Who(sim, "alice"), pip = Who(sim, "clara");
                (AgentSim pitcher, AgentSim from, PitchAnswer how)? answer = null;
                string line = "";
                sim.Activities.Remarked += (who, text, _) => { if (answer == null) line = text; };
                sim.Activities.PitchAnswered += (pitcher, from, how) => answer ??= (pitcher, from, how);
                Feel(boo, pip, affinity);
                first?.Invoke(sim, boo, pip);
                Use(sim, boo, "table_right");
                Use(sim, pip, "table_back");
                var room = sim;
                if (RunUntil(room, 15f, () => answer != null) && answer.Value.how == wanted)
                    return (answer.Value.pitcher, answer.Value.from, answer.Value.how, line);
            }
            Assert.Fail($"nobody {wanted} in 30 tries");
            sim = null;
            return default;
        }

        static void SaidOneOf(string line, string id, string key, AgentSim other) =>
            CollectionAssert.Contains(PlaceLines.Load("story_room").Activity(id, key).Select(l => l.Replace("{other}", CastNames.Of(other))).ToList(), line);

        [Test]
        public void AFriendBuildsOnItAndBothRemember()
        {
            var (pitcher, from, _, line) = AnswerBetween(40f, PitchAnswer.Builds, out _);
            SaidOneOf(line, from.Id, "build", pitcher);
            var mine = pitcher.Memories.All.Single(IsAboutAPitch);
            var theirs = from.Memories.All.Single(IsAboutAPitch);
            Assert.AreEqual((MemoryKind.BuiltOnMine, from.Id), (mine.Kind, mine.Who));
            Assert.AreEqual((MemoryKind.BuiltOnTheirs, pitcher.Id), (theirs.Kind, theirs.Who));
            Assert.Greater(mine.Strength, 0f);
            Assert.Greater(theirs.Strength, 0f);
            Assert.That(pitcher.Relationships.With(from.Name).Affinity, Is.InRange(40.001f, 41f));
        }

        [Test]
        public void ARivalShootsItDownAndBothRemember()
        {
            var (pitcher, from, _, line) = AnswerBetween(-30f, PitchAnswer.ShootsDown, out var sim);
            SaidOneOf(line, from.Id, "shootDown", pitcher);
            var mine = pitcher.Memories.All.Single(IsAboutAPitch);
            var theirs = from.Memories.All.Single(IsAboutAPitch);
            Assert.AreEqual((MemoryKind.ShotMineDown, from.Id), (mine.Kind, mine.Who));
            Assert.AreEqual((MemoryKind.ShotTheirsDown, pitcher.Id), (theirs.Kind, theirs.Who));
            Assert.LessOrEqual(mine.Strength, -Secrets.StrongMemory, "enough to bring up in the booth");
            Assert.Less(pitcher.Relationships.With(from.Name).Affinity, -30f);
            Assert.AreEqual(1, sim.Activities.PitchesShotDown);
        }

        /// <summary>One bad talk is enough for a friend to turn an idea down, and it costs little.</summary>
        [Test]
        public void SomebodyCrossShootsItDownToo()
        {
            var (pitcher, from, _, _) = AnswerBetween(40f, PitchAnswer.ShootsDown, out _, (room, boo, pip) =>
            {
                boo.Memories.Add(new Memory(MemoryKind.ColdTalk, pip.Id, -6f, room.Clock.GameMinutes));
                pip.Memories.Add(new Memory(MemoryKind.ColdTalk, boo.Id, -6f, room.Clock.GameMinutes));
            });
            Assert.Greater(pitcher.Relationships.With(from.Name).Affinity, 38f);
            Assert.Greater(pitcher.Memories.All.Single(IsAboutAPitch).Strength, -Secrets.StrongMemory);
        }

        [TestCase(MemoryKind.AboutMe)]
        [TestCase(MemoryKind.TrustedMe)]
        [TestCase(MemoryKind.LeakedMine)]
        public void AnAnswerNeverPushesOutASecretOrATrust(MemoryKind kind)
        {
            var (pitcher, _, _, _) = AnswerBetween(40f, PitchAnswer.Builds, out _, (room, boo, pip) =>
            {
                float now = room.Clock.GameMinutes;
                foreach (var who in new[] { boo, pip })
                {
                    who.Memories.Add(new Memory(kind, "emma", 1f, now, "", room.Secrets.HiddenBy(Who(room, "emma"))));
                    while (who.Memories.All.Count < Memories.Cap)
                        who.Memories.Add(new Memory(MemoryKind.GoodTalk, "emma", 8f, now));
                }
            });
            Assert.AreEqual(Memories.Cap, pitcher.Memories.All.Count);
            Assert.IsTrue(pitcher.Memories.All.Any(m => m.Kind == kind));
            Assert.IsFalse(pitcher.Memories.All.Any(IsAboutAPitch));
        }

        /// <summary>Often enough to hear those lines, and not so often that the room is all quarrels. WeekTable.PrintPitches measures it properly.</summary>
        [Test, Explicit("Plays thirty weeks. PrintPitches measures it properly.")]
        public void PitchesAreShotDownNowAndThen()
        {
            var count = WeekTable.PitchesOf(30);
            Assert.That(count["answer ShootsDown"], Is.InRange(1 / 8.0, 1 / 4.0));
            Assert.That(count["card grudges"], Is.InRange(1 / 25.0, 1 / 6.0));
        }

        // --- The card wall ---

        static Card CardOf(Simulation sim, string id) => sim.Activities.Cards.All.First(c => c.Owner == id);

        // Somebody goes to the wall over and over until they do this.
        static Card UntilSomebody(Simulation sim, string id, string station, Func<Card> found)
        {
            for (int tries = 0; tries < 60; tries++)
            {
                Use(sim, Who(sim, id), station);
                if (RunUntil(sim, 9f, () => found() != null))
                    return found();
            }
            Assert.Fail("never happened");
            return null;
        }

        static Card Moved(Simulation sim, string by) => sim.Activities.Cards.All.FirstOrDefault(c => c.MovedBy == by);

        [Test]
        public void EverybodyStartsWithOneCardUp()
        {
            var sim = Quiet();
            CollectionAssert.AreEquivalent(PersonalityProfile.CastIds, sim.Activities.Cards.All.Select(c => c.Owner));
            Assert.AreEqual(5, sim.Activities.Cards.All.Select(c => c.Place).Distinct().Count());
        }

        [Test]
        public void TheWallNeverFillsUp()
        {
            var sim = Quiet();
            var pinned = new HashSet<Reason>();
            for (int round = 0; round < 40; round++)
            {
                Use(sim, sim.Agents[round % 5], "wall_left");
                Use(sim, sim.Agents[(round + 2) % 5], "wall_right");
                Run(sim, 11f);
                foreach (var agent in sim.Agents)
                    pinned.UnionWith(agent.Reasons.Recent.Where(r => r.Text == "Pinned a card on the wall"));
            }
            Assert.Greater(pinned.Count, 15);
            Assert.LessOrEqual(sim.Activities.Cards.All.Count, 10);
            foreach (var owner in sim.Activities.Cards.All.GroupBy(c => c.Owner))
                Assert.LessOrEqual(owner.Count(), CardWall.MostEach);
        }

        /// <summary>Somebody with one thing to say about a card of their own does not say it at every card.</summary>
        [Test]
        public void TheOnlyLineAboutACardIsNotSaidTwiceInHalfADay()
        {
            var sim = SetStage.Open("story_room", 3);
            var room = PlaceLines.Load("story_room");
            var last = new Dictionary<string, float>();
            int said = 0;
            sim.Activities.Remarked += (who, line, _) =>
            {
                foreach (string key in new[] { "pin", "stare", "wrote", "stuck" })
                {
                    if (!room.Activity(who.Id, key).Contains(line))
                        continue;
                    said++;
                    if (last.TryGetValue(line, out float before))
                        Assert.GreaterOrEqual(sim.Clock.GameMinutes - before, 720f, $"{who.Name}: {line}");
                    last[line] = sim.Clock.GameMinutes;
                }
            };
            Run(sim, 1440f * 4f);
            Assert.Greater(said, 20);
        }

        [Test]
        public void WithNobodyElsesCardUpThereIsNoneToMove()
        {
            var sim = Quiet();
            foreach (var card in sim.Activities.Cards.All.Where(c => c.Owner != "alice").ToList())
                sim.Activities.Cards.TakeDown(card);
            for (int i = 0; i < 20; i++)
            {
                Use(sim, Who(sim, "alice"), "wall_left");
                Run(sim, 11f);
            }
            Assert.IsTrue(sim.Activities.Cards.All.All(c => c.Owner == "alice" && c.MovedBy == null));
        }

        // Mona moves one of Boo's cards, and Boo comes to look.
        static Card MonaMovesBoosCard(Simulation sim, float affinity, out bool minds)
        {
            AgentSim boo = Who(sim, "alice"), mona = Who(sim, "dave");
            Feel(boo, mona, affinity);
            bool? seen = null;
            sim.Activities.CardMissed += (owner, by, cares) =>
            {
                Assert.AreEqual((boo, mona), (owner, by));
                seen ??= cares;
            };
            var card = CardOf(sim, "alice");
            foreach (var other in sim.Activities.Cards.All.Where(c => c.Owner != "alice").ToList())
                sim.Activities.Cards.TakeDown(other);
            Assert.IsTrue(sim.Activities.Cards.Move(card, "dave", new System.Random(1)));
            for (int tries = 0; tries < 20 && seen == null; tries++)
            {
                Use(sim, boo, "wall_right");
                RunUntil(sim, 4f, () => seen != null);
                if (seen == null)
                    boo.Execute(Decision.Idle); // before they do anything to it themselves
            }
            Assert.IsTrue(seen.HasValue, "Boo sees it in the end");
            minds = seen.Value;
            return card;
        }

        [Test]
        public void AFriendWhoMovedACardIsForgivenAndARivalIsNot([Values(40f, -30f)] float affinity)
        {
            var sim = Quiet();
            var boo = Who(sim, "alice");
            string line = "";
            sim.Activities.Remarked += (who, text, _) => line = who == boo ? text : line;
            MonaMovesBoosCard(sim, affinity, out bool minds);
            Assert.AreEqual(affinity < 0f, minds);
            SaidOneOf(line, "alice", minds ? "cardMovedRival" : "cardMovedFriend", Who(sim, "dave"));
            Assert.AreEqual(minds ? 1 : 0, boo.Memories.All.Count(m => m.Kind == MemoryKind.MovedMyCard && m.Who == "dave"));
            Assert.AreEqual(minds ? 1 : 0, sim.Activities.CardGrudges);
            float feeling = boo.Relationships.With(Who(sim, "dave").Name).Affinity;
            if (minds)
                Assert.That(feeling, Is.InRange(-31f, -30.1f));
            else
                Assert.AreEqual(40f, feeling, 0.01f);
        }

        [Test]
        public void NobodyStaysCrossAboutACardThatIsBackOrGone([Values("back", "gone")] string how)
        {
            var sim = Quiet();
            var boo = Who(sim, "alice");
            var card = MonaMovesBoosCard(sim, -30f, out _);
            Assert.AreEqual(1, boo.Memories.All.Count(m => m.Kind == MemoryKind.MovedMyCard));
            if (how == "back")
                UntilSomebody(sim, "emma", "wall_left", () => card.MovedBy == null ? card : null);
            else
                UntilSomebody(sim, "alice", "wall_left", () => sim.Activities.Cards.All.Contains(card) ? null : card);
            Assert.AreEqual(0, boo.Memories.All.Count(m => m.Kind == MemoryKind.MovedMyCard));
        }

        [Test]
        public void ACardPutBackBeforeItsOwnerLooksIsNeverMissed()
        {
            var sim = Quiet();
            Feel(Who(sim, "alice"), Who(sim, "dave"), -30f);
            var cards = sim.Activities.Cards;
            var card = CardOf(sim, "alice");
            Assert.IsTrue(cards.Move(card, "dave", new System.Random(1)));
            Assert.AreSame(card, cards.Missing("alice"));
            cards.PutBack(card);
            Assert.IsNull(cards.Missing("alice"));
            Assert.AreEqual(card.Home, card.Place);
            Assert.IsFalse(cards.Move(card, "alice", new System.Random(1)), "their own card is pinned, not moved");
        }

        // --- The desks ---

        [Test]
        public void WhoeverGetsStuckLooksForHelpOnceAndThenLetsItGo()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                var sim = SetStage.Open("story_room", seed);
                sim.EarlySocialHook = false;
                var brain = sim.Brain;
                sim.Brain = _ => Decision.Idle;
                var pip = Who(sim, "clara");
                Use(sim, pip, "writer_desk_1");
                RunUntil(sim, 120f, () => pip.UsingObject == null);
                if (sim.Activities.TimesStuck == 0)
                    continue;
                Content(pip);
                var decision = brain(pip);
                StringAssert.StartsWith("Stuck", decision.Reason);
                Assert.That(decision.Object.Type, Is.EqualTo(OfficeObject.CardWall).Or.EqualTo(OfficeObject.PitchTable));
                for (int again = 0; again < 100; again++)
                    StringAssert.DoesNotStartWith("Stuck", brain(pip).Reason ?? "");
                return;
            }
            Assert.Fail("nobody got stuck in 20 tries");
        }

        [Test]
        public void SomebodyHungryOrTiredGoesForThatAndNotToTheWall([Values(NeedType.Hunger, NeedType.Energy)] NeedType need)
        {
            int stuck = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                var sim = SetStage.Open("story_room", seed);
                sim.EarlySocialHook = false;
                var brain = sim.Brain;
                sim.Brain = _ => Decision.Idle;
                var pip = Who(sim, "clara");
                Use(sim, pip, "writer_desk_1");
                RunUntil(sim, 120f, () => pip.UsingObject == null);
                if (sim.Activities.TimesStuck == 0)
                    continue;
                stuck++;
                Content(pip);
                pip.Needs.Set(need, 25f);
                var decision = brain(pip);
                StringAssert.DoesNotStartWith("Stuck", decision.Reason ?? "");
                Assert.That(decision.Object.Type, Is.Not.EqualTo(OfficeObject.CardWall).And.Not.EqualTo(OfficeObject.PitchTable));
            }
            Assert.Greater(stuck, 2);
        }

        /// <summary>Over days as they come: one look for help for each time at the desk, never one after another.</summary>
        [Test]
        public void GettingStuckIsNoLoop()
        {
            var sim = SetStage.Open("story_room", 4);
            var helped = sim.Agents.ToDictionary(a => a, _ => 0);
            var seen = new HashSet<Reason>();
            int all = 0;
            sim.InteractionFinished += (who, obj) => { if (obj.Type == "desk") helped[who] = 0; };
            for (int step = 0; step < Day * 3; step++)
            {
                sim.Tick(Frame);
                if (step % 10 != 0)
                    continue;
                foreach (var agent in sim.Agents)
                    foreach (var reason in agent.Reasons.Recent)
                        if (reason.Text.StartsWith("Stuck:") && seen.Add(reason))
                        {
                            all++;
                            Assert.AreEqual(1, ++helped[agent], agent.Name);
                        }
            }
            Assert.Greater(all, 2);
        }

        // --- Feelings ---

        /// <summary>What WeekTable.Print measures over 30 seeds, on a few. The other sets end at a mean of 39 to 40, 13 to 15 friends, about 4 confessions and one secret out a day.</summary>
        [Test]
        public void AWeekLeavesFeelingsMuchAsItDoesInTheOtherSets()
        {
            var room = WeekTable.Of("story_room", 2);
            string all = $"mean {room.Mean:0.0}, friends {room.Friends:0.0}, from -30 {room.Rivals:0.0}, from +40 {room.Close:0.0}, confessions {room.Confessions:0.0}, out {room.Out:0.0}";
            Assert.That(room.Mean, Is.InRange(31, 48), all);
            Assert.That(room.Friends, Is.InRange(9, 18), all);
            Assert.That(room.Confessions, Is.InRange(3, 6), all);
            Assert.That(room.Out, Is.InRange(0.4, 1.6), all);
            Assert.Less(room.Rivals, -5, all);
            Assert.Greater(room.Close, 40, all);
        }
    }
}
