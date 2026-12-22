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
            Assert.AreEqual(PoolTopic.Woken, talk.Answer(talk.Ask(a), false, false, false).topic);
            Assert.AreEqual(PoolTopic.Woke, talk.Ask(2).First);
            Assert.AreEqual(PoolTopic.Hit, talk.Ask(b).First);
            talk.Moment(CornerMoment.Spill, a, b);
            Assert.AreEqual(PoolTopic.Spilled, talk.Ask(a).First);
            Assert.AreEqual(PoolTopic.Witness, talk.Ask(b).First);
            talk.Drop(b, 2, DropBeat.Rebuff);
            Assert.AreEqual(PoolTopic.Rejected, talk.Ask(b).First);
            Assert.AreEqual(PoolTopic.Left, talk.Ask(2).First);
            talk.Tick(91);
            Assert.AreEqual(PoolTopic.Fine, talk.Ask(b).First);
            talk.Poke(b);
            talk.Poke(b);
            talk.Poke(b);
            Assert.AreEqual(PoolTopic.Poked, talk.Answer(talk.Ask(b), false, false, false).topic);
            talk.Tick(9);
            Assert.AreEqual(PoolTopic.Fine, talk.Answer(talk.Ask(b), false, false, false).topic);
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
            Assert.AreEqual(PoolTopic.Wary, talk.Answer(talk.Ask(a), true, false, false).topic);
            tie.Affinity = 50;
            Assert.AreEqual(PoolTopic.Friend, talk.Answer(talk.Ask(a), true, false, false).topic);
            talk.Tick(91);
            Assert.AreEqual(PoolTopic.Cross, talk.Answer(talk.Ask(a), false, true, false).topic);
            Assert.AreEqual(trust, tie.Trust);
            Assert.AreEqual(50, tie.Affinity);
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
                for (int s = 0; s < 180; s++) room.Tick(1, false);
                int who = i % 5;
                var offer = room.Talk.Ask(who);
                var answer = room.Talk.Answer(offer, i % 2 == 1, false, false);
                if (answer.line == "") { gestures++; continue; }
                Assert.AreNotEqual(previous[who], answer.line);
                previous[who] = answer.line;
                if (last.TryGetValue(answer.line, out int index)) gaps.Add(i - index);
                last[answer.line] = i;
            }
            gaps.Sort();
            TestContext.WriteLine($"70 picks: {last.Count} different, {gestures} gestures, min {gaps.First()}, median {gaps[gaps.Count/2]}");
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
            foreach (string id in Cast)
            {
                var lines = new HashSet<string>();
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
                        Assert.IsTrue(lines.Add(line), line);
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
                Assert.GreaterOrEqual(lines.Count, 40);
            }
        }
    }
}
