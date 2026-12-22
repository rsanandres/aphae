using System;
using System.Linq;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    public class CornerRhythmTests
    {
        static CornerRhythm Open(int seed) =>
            new CornerRhythm(PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("pool"), seed));

        [Test]
        public void OpensWithFiveDifferentActivities()
        {
            var room = Open(4);
            Assert.AreEqual(5, room.Sim.Agents.Select(a => a.UsingObject?.Type).Distinct().Count());
            Assert.IsTrue(room.Sim.Agents.All(a => a.UsingObject != null));
            Assert.IsTrue(room.Sim.Agents.Any(a => a.InTheWater));
            Assert.AreEqual(GameClock.StartMinutes, room.Sim.Clock.GameMinutes);
        }

        [Test]
        public void HeartsNeedBothPeopleFreeOfGrudgesAndOtherConversations()
        {
            var sim = new Simulation(4);
            var room = new CornerRhythm(sim);
            var a = sim.Agents[0];
            var b = sim.Agents[1];
            a.Position = new UnityEngine.Vector2(60, 60);
            b.Position = new UnityEngine.Vector2(100, 60);
            a.Relationships.With(b.Name).Affinity = b.Relationships.With(a.Name).Affinity = 80;

            // Draw fresh moments without letting the cast move or memories fade.
            bool Hearts()
            {
                for (int i = 0; i < 64; i++)
                {
                    room.Time.age = CornerRhythm.Hold;
                    room.Time.next = 0;
                    room.Tick(0, false);
                    if (room.Moment == CornerMoment.Crush) return true;
                }
                return false;
            }

            a.EnterTalking(b);
            b.EnterTalking(a);
            Assert.IsTrue(Hearts(), "talking to each other is fine");
            b.EnterTalking(sim.Agents[2]);
            room.Tick(0, false);
            Assert.AreEqual(CornerMoment.None, room.Moment, "a third person interrupts the hold");
            Assert.IsFalse(Hearts());
            b.ExitTalking();
            a.ExitTalking();
            Assert.IsTrue(Hearts());
            a.Memories.Add(new Memory(MemoryKind.ColdTalk, b.Id, -SocialMemory.Threshold, sim.Clock.GameMinutes));
            Assert.IsFalse(Hearts(), "even a one-sided grudge at the threshold rules out both orders");
        }

        [Test]
        public void AGlanceLastsLongerThanItsWords()
        {
            var room = Open(7);
            for (int i = 0; i < 1200 && room.Moment == CornerMoment.None; i++) room.Tick(.1f, false);
            var moment = room.Moment;
            Assert.AreNotEqual(CornerMoment.None, moment);
            for (int i = 0; i < 120; i++) room.Tick(.1f, false);
            Assert.AreEqual(moment, room.Moment);
            Assert.IsEmpty(room.Line);
            for (int i = 0; i < 50; i++) room.Tick(.1f, false);
            Assert.AreEqual(CornerMoment.None, room.Moment);
        }

        [Test]
        public void SplashTakesTheNextBeatWhileBothAreInTheirRings()
        {
            var room = Open(4);
            room.Time.next = 1000;
            for (int i = 0; i < 9000 && room.Sim.Activities.Splashes == 0; i++)
                room.Tick(1f / 12, false);
            Assert.AreEqual(1, room.Sim.Activities.Splashes);
            Assert.That(room.Moment, Is.EqualTo(CornerMoment.Splash).Or.EqualTo(CornerMoment.Snub));
            Assert.AreEqual("swim_ring", room.First.UsingObject?.Type);
            Assert.AreEqual("swim_ring", room.Second.UsingObject?.Type);
        }

        [Test, Explicit("Eight hours open per seed, daylight, twelve frames per second")]
        public void EightHours()
        {
            TestContext.Progress.WriteLine("seed,total,maxGap,repeat,pairRepeat,lines,lineRepeat,out,secrets,close,cold,splash,snub,volley,crush,party,drench,lastDrink,spill,simSplashes");
            for (int seed = 1; seed <= 20; seed++)
            {
                var room = Open(seed);
                const int fps = 12, end = 8 * 3600 * fps;
                int last = 0, gap = 0, total = 0, repeats = 0, pairs = 0, lines = 0, same = 0;
                string prior = "", line = "";
                var previous = CornerMoment.None;
                var counts = new int[Enum.GetValues(typeof(CornerMoment)).Length];
                for (int frame = 1; frame <= end; frame++)
                {
                    room.Tick(1f / fps, false);
                    gap = Math.Max(gap, frame - last);
                    if (room.Time.age != 0) continue;
                    last = frame;
                    total++;
                    counts[(int)room.Moment]++;
                    string pair = room.First.Id + "/" + room.Second.Id;
                    if (previous == room.Moment)
                    {
                        repeats++;
                        if (prior == pair) pairs++;
                    }
                    previous = room.Moment;
                    prior = pair;
                    if (room.Time.line.Length == 0) continue;
                    lines++;
                    if (room.Time.line == line) same++;
                    line = room.Time.line;
                }
                var cast = room.Sim.Agents;
                int close = 0, cold = 0;
                for (int i = 0; i < cast.Count; i++)
                for (int j = i + 1; j < cast.Count; j++)
                {
                    float a = cast[i].Relationships.With(cast[j].Name).Affinity;
                    float b = cast[j].Relationships.With(cast[i].Name).Affinity;
                    if (Math.Min(a, b) >= 60) close++;
                    if (Math.Min(a, b) < -5) cold++;
                }
                var secrets = room.Sim.Secrets.All;
                TestContext.Progress.WriteLine($"{seed},{total},{gap / (float)fps:F1},{repeats},{pairs},{lines},{same}," +
                    $"{secrets.Count(s => s.Exposed)},{secrets.Count},{close},{cold},{string.Join(",", counts.Skip(1))},{room.Sim.Activities.Splashes}");
            }
        }
    }
}
