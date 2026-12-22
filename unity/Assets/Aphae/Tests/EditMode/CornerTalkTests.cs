using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    public class CornerTalkTests
    {
        static readonly string[] Cast = { "alice", "bob", "clara", "dave", "emma" };
        static CornerRhythm Room() =>
            new CornerRhythm(PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("pool"), 4));

        [Test]
        public void BothEndsOfEachEventAndTheLastOneForEachPerson()
        {
            var room = Room();
            var talk = room.Talk;
            int a = room.Time.first, b = 1;
            talk.Moment(CornerMoment.Splash, a, b);
            Assert.AreEqual(PoolTopic.Threw, talk.Ask(a).First);
            Assert.AreEqual(PoolTopic.Hit, talk.Ask(b).First);
            Assert.AreEqual(PoolTopic.Towel, talk.Ask(b).Second);
            talk.Moment(CornerMoment.Drench, 2, a);
            Assert.AreEqual(PoolTopic.Woken, talk.Answer(talk.Ask(a), false, false).topic);
            Assert.AreEqual(PoolTopic.Woke, talk.Ask(2).First);
            Assert.AreEqual(PoolTopic.Hit, talk.Ask(b).First);
            talk.Moment(CornerMoment.Spill, a, b);
            Assert.AreEqual(PoolTopic.Spilled, talk.Ask(a).First);
            Assert.AreEqual(PoolTopic.Soaked, talk.Ask(b).First);
            talk.Drop(b, 2, DropBeat.Rebuff);
            Assert.AreEqual(PoolTopic.Rejected, talk.Ask(b).First);
            Assert.AreEqual(PoolTopic.Left, talk.Ask(2).First);
            talk.Tick(91);
            Assert.AreEqual(PoolTopic.Fine, talk.Ask(b).First);
            talk.Poke(b);
            talk.Poke(b);
            talk.Poke(b);
            Assert.AreEqual(PoolTopic.Poked, talk.Answer(talk.Ask(b), false, false).topic);
            talk.Tick(9);
            Assert.AreEqual(PoolTopic.Fine, talk.Answer(talk.Ask(b), false, false).topic);
        }

        [Test]
        public void BottleRequestsNeedTheMatchingPropForTheWholeReply()
        {
            var room = Room();
            var talk = room.Talk;
            var time = room.Time;
            for (int i = 0; i < Cast.Length; i++)
            {
                int other = (i + 1) % Cast.Length;
                time.last = CornerMoment.Spill;
                time.first = other;
                time.second = i;
                time.age = 2;
                talk.Moment(time.last, other, i);
                var offer = talk.Ask(i);
                Assert.AreEqual(PoolTopic.Bottle, talk.Answer(offer, false, false).topic);
                Assert.AreEqual(PoolTopic.Towel, talk.Answer(offer, true, false).topic);
                Assert.AreEqual(PoolTopic.Soaked, talk.Answer(offer, false, false, propsHidden: true).topic);
                time.second = other;
                Assert.AreEqual(PoolTopic.Soaked, talk.Answer(offer, false, false).topic);
                time.second = i;
                time.last = CornerMoment.Volley;
                Assert.AreEqual(PoolTopic.Soaked, talk.Answer(offer, false, false).topic);
                time.last = CornerMoment.Spill;
                for (int frame = 0; frame < 90 * 12; frame++)
                {
                    time.age = frame / 12f;
                    bool onHead = time.age >= 1 && time.age + CornerTalk.ReplySeconds <= CornerRhythm.Hold;
                    var reply = talk.Answer(offer, false, false);
                    Assert.AreEqual(onHead ? PoolTopic.Bottle : PoolTopic.Soaked, reply.topic);
                }
            }
        }

        [Test]
        public void RefusalsInTheRunningPool()
        {
            var room = new CornerRhythm(PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("pool"), 1));
            int tired = 0, cross = 0;
            // From 10 am to 11 pm, sampling both choices every 15 seconds.
            for (int frame = 0; frame < 13 * 3600 * 12; frame++)
            {
                bool quiet = frame >= 12 * 3600 * 12;
                room.Tick(1f / 12, quiet);
                if (frame % 180 != 0) continue;
                for (int i = 0; i < Cast.Length; i++)
                {
                    var offer = room.Talk.Ask(i);
                    if (room.Talk.Answer(offer, false, quiet).topic == PoolTopic.Sleep) tired++;
                    if (room.Talk.Answer(offer, true, quiet).topic == PoolTopic.Cross) cross++;
                }
            }
            TestContext.WriteLine($"15600 samples: {tired} tired, {cross} cross");
            Assert.Greater(tired, 0);
            Assert.Greater(cross, 0);
        }

        [Test]
        public void OnlyAMutuallyWarmConversationAfterASnubMakesATruce()
        {
            var sim = new Simulation(31) { EarlySocialHook = false, Brain = _ => Decision.Idle };
            var room = new CornerRhythm(sim);
            var a = sim.Agents[0];
            var b = sim.Agents[1];
            a.Position = new UnityEngine.Vector2(150, 120);
            b.Position = new UnityEngine.Vector2(160, 120);
            room.Talk.Drop(0, 1, DropBeat.Rebuff);
            a.Execute(Decision.TalkTo(b));
            for (int i = 0; i < 1800; i++) sim.Tick(1f / 60);
            Assert.AreEqual(PoolTopic.Truce, room.Talk.Ask(0).First);
            Assert.AreEqual(PoolTopic.Truce, room.Talk.Ask(1).First);
        }

        [Test]
        public void MoodAndTiesWithoutBuyingTrust()
        {
            var room = Room();
            var talk = room.Talk;
            int a = 1, b = 2;
            var tie = room.Sim.Agents[a].Relationships.With(room.Sim.Agents[b].Name);
            float trust = tie.Trust;
            talk.Drop(a, b, DropBeat.Chat);
            tie.Affinity = -40;
            Assert.AreEqual(PoolTopic.Wary, talk.Answer(talk.Ask(a), true, false).topic);
            tie.Affinity = 50;
            Assert.AreEqual(PoolTopic.Friend, talk.Answer(talk.Ask(a), true, false).topic);
            talk.Tick(91);
            room.Sim.Agents[a].Needs.Set(NeedType.Hunger, 15);
            Assert.AreEqual(PoolTopic.Cross, talk.Answer(talk.Ask(a), false, false).topic);
            Assert.AreEqual(trust, tie.Trust);
            Assert.AreEqual(50, tie.Affinity);
        }

        [Test]
        public void RestingIsNotSleepingAndDippingIsNotBusy()
        {
            var room = Room();
            var talk = room.Talk;
            var boo = room.Sim.Agents[0];
            Assert.AreEqual("couch", boo.UsingObject.Type);
            Assert.AreEqual(OfficeObject.PoolEdge, room.Sim.Agents[2].UsingObject.Type);
            foreach (int i in new[] { 0, 2, 3 })
                Assert.AreEqual(PoolTopic.Fine, talk.Answer(talk.Ask(i), false, false).topic);
            boo.Needs.Set(NeedType.Energy, 5);
            Assert.AreEqual(PoolTopic.Sleep, talk.Answer(talk.Ask(0), false, false).topic);
            talk.Drop(0, -1, DropBeat.Rest);
            Assert.AreEqual(PoolTopic.Landed, talk.Answer(talk.Ask(0), false, false).topic);
            talk.Moment(CornerMoment.Spill, 0, 3);
            Assert.AreEqual(PoolTopic.Soaked, talk.Ask(3).First);
            Assert.AreEqual(PoolTopic.Towel, talk.Ask(3).Second);
            talk.Moment(CornerMoment.LastDrink, 1, 2);
            Assert.AreEqual(PoolTopic.Drink, talk.Ask(1).First);
            Assert.AreEqual(PoolTopic.Rival, talk.Ask(2).First);
            talk.Moment(CornerMoment.Volley, 2, 3);
            Assert.AreEqual(PoolTopic.Serve, talk.Ask(2).First);
            Assert.AreEqual(PoolTopic.Catch, talk.Ask(3).First);
            talk.Moment(CornerMoment.Party, 0, 1);
            for (int i = 0; i < 5; i++) Assert.AreEqual(PoolTopic.Party, talk.Ask(i).First);
        }

        [Test]
        public void HeartsAreNotAPromise()
        {
            var room = Room();
            var a = room.Sim.Agents[1];
            var b = room.Sim.Agents[2];
            var tie = a.Relationships.With(b.Name);
            tie.Affinity = 40;
            room.Talk.Moment(CornerMoment.Crush, 1, 2);
            var offer = room.Talk.Ask(1);
            tie.Affinity = -40;
            Assert.AreEqual(PoolTopic.Wary, room.Talk.Answer(offer, false, false).topic);
        }

        [Test]
        public void FiveDifferentRituals()
        {
            var room = Room();
            var talk = room.Talk;
            void Twice(int i, bool second)
            {
                var offer = talk.Ask(i);
                Assert.AreNotEqual(PoolTopic.Habit, talk.Answer(offer, second, false).topic);
                Assert.AreEqual(PoolTopic.Habit, talk.Answer(offer, second, false).topic);
            }
            Twice(0, false);
            talk.Drop(1, -1, DropBeat.Land);
            Twice(1, false);
            talk.Moment(CornerMoment.Splash, 2, 4);
            Twice(2, false);
            Twice(4, true);
            room.Sim.Agents[3].Relationships.With(room.Sim.Agents[1].Name).Affinity = 30;
            talk.Drop(1, 3, DropBeat.Chat);
            Twice(3, true);
        }

        // Protect both halves of an exchange. The other person's words and
        // the question can give away as much as the answer.
        [Test]
        public void NoExcusesForDriftingOrAdmissionsAboutTheLounger()
        {
            var talk = Room().Talk;
            foreach (PoolTopic topic in Enum.GetValues(typeof(PoolTopic)))
            foreach (string line in CornerWords.Lines("alice", topic))
                Assert.False(Regex.IsMatch(line, @"(?i)off duty|drift|float|little break|keep an eye|peace and quiet"), line);

            foreach (int i in new[] { 0, 1, 2, 4 })
            {
                talk.Moment(CornerMoment.Drench, i, 3);
                foreach (int j in new[] { i, 3 })
                {
                    var offer = talk.Ask(j);
                    foreach (string line in CornerWords.Lines(Cast[j], offer.First)
                        .Concat(CornerWords.Lines(Cast[j], offer.Second)).Append(offer.Caption))
                        Assert.False(Regex.IsMatch(line, @"(?i)wake|woke|sleep|asleep|dream|nap|alarm|snooze"), line);
                }
            }
        }

        [Test]
        public void SameQuestionSeventyTimes()
        {
            foreach (string id in Cast)
            {
                var habit = new PoolHabit();
                var spoken = new Dictionary<string, int>();
                var gaps = new List<int>();
                for (int i = 0; i < 70; i++)
                {
                    string answer = habit.Answer(id, PoolTopic.Towel);
                    if (answer.Length == 0) continue;
                    if (spoken.TryGetValue(answer, out int last)) gaps.Add(i - last);
                    spoken[answer] = i;
                }
                Assert.AreEqual(2, gaps.Min());
            }
        }

        [Test]
        public void AWeekOfTenPicksPerDay()
        {
            foreach (string id in Cast)
            {
                var seen = new Dictionary<string, int>();
                var gaps = new List<int>();
                var habit = new PoolHabit();
                var topics = new[] { PoolTopic.Fine, PoolTopic.Nearby, PoolTopic.Hit, PoolTopic.Towel,
                    PoolTopic.Spilled, PoolTopic.Friend, PoolTopic.Landed, PoolTopic.Habit, PoolTopic.Wary, PoolTopic.Poked };
                for (int i = 0; i < 70; i++)
                {
                    string line = habit.Answer(id, topics[i % topics.Length]);
                    if (line.Length == 0) continue;
                    if (seen.TryGetValue(line, out int last)) gaps.Add(i - last);
                    seen[line] = i;
                }
                gaps.Sort();
                TestContext.WriteLine($"{id}: {seen.Count} different, min {gaps.First()}, median {gaps[gaps.Count/2]}");
                Assert.GreaterOrEqual(gaps.First(), 20);
            }
        }

        [Test]
        public void TenTalksADayInTheRunningRoom()
        {
            var room = Room();
            var last = new Dictionary<string, int>();
            var gaps = new List<int>();
            int gestures = 0;
            var previous = new string[5];
            for (int i = 0; i < 70; i++)
            {
                for (int frame = 0; frame < 180 * 12; frame++) room.Tick(1f / 12, false);
                int who = i % 5;
                var offer = room.Talk.Ask(who);
                var answer = room.Talk.Answer(offer, i % 2 == 1, false);
                if (answer.line == "") { gestures++; continue; }
                Assert.AreNotEqual(previous[who], answer.line);
                previous[who] = answer.line;
                if (last.TryGetValue(answer.line, out int index)) gaps.Add(i - index);
                last[answer.line] = i;
            }
            gaps.Sort();
            TestContext.WriteLine($"70 picks: {last.Count} different, {gestures} gestures, min {gaps.First()}, median {gaps[gaps.Count/2]}");
        }

        // A repeatable reading list for checking implications as well as words.
        // Allow for someone being picked up after an event: both sides can
        // be asked again on a different part of the deck.
        [Test]
        public void EverySecretHasAPoolContextForThePairedRead()
        {
            var cases = new Dictionary<string, string>();
            void Check(string ids, string context)
            {
                foreach (string id in ids.Split(' ')) cases.Add(id, context);
            }
            Check("ticked_twice fourth_coffee boo_practice", "bar, roll call, last drink, spill");
            Check("five_hoodies debug_song dawn_tabs", "deck, night, wet hat, named check-in");
            Check("damp_plants paint_chart lily_pad_mural", "deck plants, water, splashes and towels");
            Check("stress_balls sunny_survey budget_purr", "bar, volley, drop, repeated check-in");
            Check("committees spare_sorries freckles", "deck, visitor, volunteer to clean a spill, apologies");
            Check("empty_stools request_slips one_finger good_joke mic_off curtain_hug sad_song tapping_foot wrong_words umbrellas",
                "bar, visitor, song, party, last drink");
            Check("token_roll practice_early secret_steps one_token booth_faces tile_colors initials_top dance_count empty_coins snack_stash",
                "deck and bar, playing, winning, party, early or late check-in");
            Check("lounger_towel", "lounger, saving seats, spill, towel offer");
            Check("drifting_about", "Boo in a ring, repeated check-ins, refusals, both sides of snubs");
            Check("spare_hat late_float", "Dot in pink ring at night, bar, water, wet hat");
            Check("ring_names cold_water", "Pip in either ring, splash, drench, towel");
            Check("yellow_ring lounger_test", "Mona by yellow ring or on lounger, both sides of drench, sleep");
            Check("ring_circles ladder_plant", "Peel at ladder, by plant, turning in ring, waving, drop");
            Check("straight_cards camera_goodnight own_review couch_thinking happy_ending camera_kiss predictable warm_couch early_clap blank_card",
                "lounger and deck, switching seats, sleep, check-in, party");
            Check("SeatTaken Ignored TurnedDown ColdTalk GoodTalk", "lounger or bar, drop, snub, refusal and truce");
            Check("TrustedMe LeakedMine KeptMine MyLeak SecretOut HidFromMe AboutMe",
                "deck, booth, turn away after a confidence, apology, named follow-up");
            Check("StoodByMe StoodByThem TurnedOnMe WentOffThem DodgedMe BlamedMe BlamedThem ToldMeStraight",
                "deck, named follow-up after a snub or truce");
            Check("ProducerTension ProducerMadeUp ProducerRumour ProducerPassed ProducerStar ProducerLeftOut ProducerBonded ProducerRefused",
                "deck, drop, rebuff, hearts, party, reconciliation");
            Check("WonMatch LostMatch Splashed", "rings and edge, both sides of volley or splash, retaliation");
            Check("BuiltOnMine BuiltOnTheirs ShotMineDown ShotTheirsDown ProducerCut HeardOnScreen MovedMyCard",
                "deck, rejected invitations, hearts, named follow-up");
            var pool = SecretPool.Load();
            var ids = new HashSet<string>(pool.FromMemories.Select(m => m.memory));
            foreach (var place in new[] { null, "bar", "pool", "story_room", "arcade" })
            foreach (var character in pool.At(place == null ? null : PlaceLines.Load(place)).Characters)
            foreach (var secret in character.secrets) ids.Add(secret.id);
            CollectionAssert.AreEquivalent(ids, cases.Keys);
            foreach (var entry in cases) TestContext.WriteLine($"{entry.Key}: {entry.Value}");
        }

        [Test]
        public void ShortAndNoCopiedPhrasesFromAnySecret()
        {
            var pool = SecretPool.Load();
            var secrets = new HashSet<string>(pool.FromMemories.Select(m => m.text));
            foreach (var place in new[] { null, "bar", "pool", "story_room", "arcade" })
            foreach (var person in pool.At(place == null ? null : PlaceLines.Load(place)).Characters)
            foreach (var secret in person.secrets) secrets.Add(secret.text);
            Assert.GreaterOrEqual(secrets.Count, 93);
            string Clean(string text) => " " + Regex.Replace(text.ToLowerInvariant(), "[^a-z]+", " ").Trim() + " ";
            var voices = new HashSet<string>();
            foreach (string id in Cast)
            {
                int countBefore = voices.Count;
                foreach (PoolTopic topic in Enum.GetValues(typeof(PoolTopic)))
                {
                    var habit = new PoolHabit();
                    var choices = CornerWords.Lines(id, topic);
                    Assert.GreaterOrEqual(choices.Distinct().Count(), 2);
                    string previous = null;
                    for (int i = 0; i < 20; i++)
                    {
                        string answer = habit.Answer(id, topic);
                        Assert.AreNotEqual(previous, answer);
                        if (answer != "") previous = answer;
                    }
                    foreach (string line in choices)
                    {
                        Assert.IsTrue(voices.Add(line), line);
                        if (topic == PoolTopic.Sleep)
                            Assert.False(Regex.IsMatch(line, @"(?i)sleep|dream|nap|snooze"), line);
                        Assert.LessOrEqual(line.Split(' ').Length, 8, line);
                        Assert.LessOrEqual(line.Length, 80);
                        Assert.False(line.Contains("\u2014"));
                        string[] words = Clean(line).Trim().Split(' ');
                        foreach (string secret in secrets)
                        {
                            string source = Clean(secret);
                            Assert.False(Clean(line).Contains(source), line);
                            for (int i = 0; i + 4 <= words.Length; i++)
                                Assert.False(source.Contains(" " + string.Join(" ", words, i, 4) + " "), line);
                        }
                    }
                }
                Assert.GreaterOrEqual(voices.Count - countBefore, 40);
            }
        }
    }
}
