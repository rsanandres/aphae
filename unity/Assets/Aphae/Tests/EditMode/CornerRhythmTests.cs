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
            Assert.AreEqual(CornerMoment.None, room.Acting);
            Assert.AreEqual(1, room.ResultScale, "a late glance still sees the full-sized result");
            Assert.IsEmpty(room.Line);
            for (int i = 0; i < 35; i++) room.Tick(.1f, false);
            Assert.That(room.ResultScale, Is.InRange(.49f, .51f));
            for (int i = 0; i < 15; i++) room.Tick(.1f, false);
            Assert.Zero(room.ResultScale);
            Assert.AreEqual(.45f, room.WalkRate);
        }

        [TestCase(CornerMoment.Drench, 3)]
        [TestCase(CornerMoment.Splash, 3)]
        [TestCase(CornerMoment.Snub, 3)]
        [TestCase(CornerMoment.Spill, 3)]
        [TestCase(CornerMoment.TurnAway, 3)]
        [TestCase(CornerMoment.LastDrink, 4)]
        [TestCase(CornerMoment.Crush, 4)]
        [TestCase(CornerMoment.Volley, 7)]
        [TestCase(CornerMoment.Party, 7)]
        public void TheyFinishActingBeforeTheMomentIsForgotten(CornerMoment kind, float end)
        {
            var room = Open(7);
            room.Time.last = kind;
            room.Time.line = "Hey!";
            room.Time.age = end - .1f;
            Assert.AreEqual(kind, room.Acting);
            room.Time.age = end;
            Assert.AreEqual(CornerMoment.None, room.Acting);
            room.Time.age = 4.99f;
            Assert.AreEqual("Hey!", room.Line);
            room.Time.age = 5;
            Assert.IsEmpty(room.Line);
            room.Time.age = 12;
            Assert.AreEqual(CornerMoment.None, room.Acting);
            Assert.AreEqual(1, room.ResultScale);
        }

        [Test]
        public void MouthClosesEvenIfTheSlowRoomHasNotChangedSpeakers()
        {
            var sim = new Simulation(4);
            var room = new CornerRhythm(sim);
            Assert.IsTrue(sim.Conversations.TryStart(sim.Agents[0], sim.Agents[1]));
            Assert.IsTrue(room.Speaking(0));
            Assert.IsFalse(room.Speaking(1));
            for (int i = 0; i < 37; i++) room.Tick(1f / 12, false);
            Assert.AreEqual(sim.Agents[0], sim.Conversations.Active[0].CurrentSpeaker);
            Assert.IsFalse(room.Speaking(0));
        }

        [Test]
        public void EachDropLandsOnceAndTheWaterIsGoneAtTwoSeconds()
        {
            for (int i = 0; i < 30; i++)
            {
                float Progress(float age) => CornerRhythm.ThrowProgress(age, i / 29f, i % 2 == 1);
                Assert.LessOrEqual(Progress(0), 0);
                Assert.GreaterOrEqual(Progress(1.9f), 1);
                float last = Progress(0);
                for (int frame = 1; frame <= 12 * CornerRhythm.Hold; frame++)
                {
                    float next = Progress(frame / 12f);
                    Assert.GreaterOrEqual(next, last);
                    last = next;
                }
            }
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

        [Test]
        public void ChatsTaperOnlyInTheCornerAndOldExtremesEase()
        {
            var room = Open(4);
            var sim = room.Sim;
            var a = sim.Agents[0];
            var b = sim.Agents[1];
            var tie = a.Relationships.With(b.Name);
            float Chat() => a.Relationships.UpdateAfterInteraction(a, b, sim.Clock.GameMinutes);
            float first = Chat();
            Assert.That(Chat(), Is.InRange(0f, first - .001f));
            for (int i = 0; i < 500; i++) Chat();
            Assert.That(tie.Affinity, Is.InRange(60f, 90f));

            tie.Affinity = 100;
            b.Relationships.With(a.Name).Affinity = -100;
            sim.Clock.Advance(12000);
            Assert.Less(tie.Affinity, 95);
            Assert.Greater(b.Relationships.With(a.Name).Affinity, -20);

            var ordinary = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("pool"), 4);
            a = ordinary.Agents[0];
            b = ordinary.Agents[1];
            float gain = 3 + Relationships.Compatibility(a.Personality, b.Personality);
            Assert.AreEqual(gain, a.Relationships.UpdateAfterInteraction(a, b, 480));
            ordinary.Clock.Advance(12000);
            Assert.AreEqual(gain, a.Relationships.With(b.Name).Affinity);
        }

        [Test]
        public void ALeakSurvivesClosingThenTheyCanMakeUp()
        {
            var room = Open(7);
            var sim = room.Sim;
            var cast = sim.Agents;
            var owner = cast[0];
            var friend = cast[1];
            var secret = sim.Secrets.HiddenBy(owner);
            var tell = typeof(Secrets).GetMethod("Confide", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            void Tell(AgentSim from, AgentSim to) =>
                Assert.IsTrue((bool)tell.Invoke(sim.Secrets, new object[] { secret, from, to, null }));

            owner.Relationships.With(friend.Name).Affinity = 65;
            Tell(owner, friend);
            Tell(friend, cast[2]);
            Assert.AreEqual(65, owner.Relationships.With(friend.Name).Affinity, "still private");
            Tell(owner, cast[3]);
            Assert.IsTrue(secret.Exposed);
            Assert.Less(owner.Relationships.With(friend.Name).Affinity, -5);
            Assert.NotNull(SocialMemory.KeepsAway(owner, friend, sim.Clock.GameMinutes));

            sim.Clock.Advance(6000); // about four open hours
            float before = owner.Relationships.With(friend.Name).Affinity;
            var bytes = SavedGame.Write("pool", 7, new[] { new SavedGame.PlayedPlace("pool", sim) });
            var resumed = new CornerRhythm(SavedGame.Read(bytes).Sim, room.Time);
            sim = resumed.Sim;
            owner = sim.Agents[0];
            friend = sim.Agents[1];
            owner.Needs.Set(NeedType.Social, 100);
            Assert.AreEqual(before, owner.Relationships.With(friend.Name).Affinity);
            Assert.NotNull(SocialMemory.KeepsAway(owner, friend, sim.Clock.GameMinutes));
            Assert.Zero(owner.Relationships.UpdateAfterInteraction(owner, friend, sim.Clock.GameMinutes));

            sim.Clock.Advance(18000);
            owner.Needs.Set(NeedType.Social, 100);
            Assert.IsNull(SocialMemory.KeepsAway(owner, friend, sim.Clock.GameMinutes));
            Assert.Greater(owner.Relationships.UpdateAfterInteraction(owner, friend, sim.Clock.GameMinutes), 0);
        }

        [Test]
        public void HeartsHaveSeparateEntryAndExitLines()
        {
            var room = Open(7);
            var a = room.Sim.Agents[0];
            var b = room.Sim.Agents[1];
            void Check(float score, bool close)
            {
                a.Relationships.With(b.Name).Affinity = score;
                b.Relationships.With(a.Name).Affinity = 70;
                room.Time.next = room.Time.age = 0;
                room.Time.last = CornerMoment.None;
                room.Tick(0, false);
                Assert.AreEqual(close, room.Close(b, a));
            }
            Check(55, false);
            Check(60, true);
            Check(50, true);
            Check(49, false);
            Check(59, false);
        }

        [Test]
        public void OldLeakKeepsItsStrengthAndMonaCanTurnAwayOnDeck()
        {
            var sim = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("pool"), 7);
            var mona = sim.Agents.Single(a => a.Id == "dave");
            var other = sim.Agents[0];
            var memory = new Memory(MemoryKind.LeakedMine, other.Id, Secrets.LeakedMine, sim.Clock.GameMinutes);
            mona.Memories.Add(memory);
            sim.Clock.Advance(480);
            Assert.AreEqual(-4, memory.StrengthAt(sim.Clock.GameMinutes));
            var room = new CornerRhythm(sim, new CornerRhythm.Timing { spread = 0 });
            Assert.AreEqual(-4, memory.StrengthAt(sim.Clock.GameMinutes));
            mona.Position = new UnityEngine.Vector2(60, 60);
            other.Position = new UnityEngine.Vector2(100, 60);
            room.Tick(0, false);
            Assert.AreEqual(CornerMoment.TurnAway, room.Moment);
            Assert.AreSame(mona, room.Second);
            var owner = room.Talk.Ask(room.Time.second);
            var visitor = room.Talk.Ask(room.Time.first);
            Assert.AreEqual(PoolTopic.Left, owner.First);
            Assert.AreEqual(PoolTopic.Rejected, visitor.First);
            Assert.AreEqual(PoolTopic.Cross, room.Talk.Answer(owner, true, false).topic);
            Assert.AreEqual(PoolTopic.Wary, room.Talk.Answer(visitor, true, false).topic);
            room.Time.age = CornerRhythm.Hold;
            room.Time.spread = 0;
            room.Tick(0, false);
            Assert.AreEqual(CornerMoment.None, room.Moment, "no immediate repeat");
            sim.Clock.Advance(3000);
            room.Time.spread = 0;
            room.Tick(0, false);
            Assert.AreEqual(CornerMoment.TurnAway, room.Moment, "the same live leak can show again");
            Assert.AreSame(mona, room.Second);
            sim.Clock.Advance(12000);
            Assert.IsFalse(room.AtOdds(mona, other));
        }

        [Test]
        public void BooCanRestInsteadOfBeingSentBackToTheRing()
        {
            // Recreate seed 1 around open minute 2047. Boo has just come out
            // of the back ring, tired, with a live grudge against Pip.
            var sim = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("pool"), 1);
            var boo = sim.Agents.Single(a => a.Id == "alice");
            var pip = sim.Agents.Single(a => a.Id == "clara");
            var dot = sim.Agents.Single(a => a.Id == "bob");
            var ring = sim.Office.Objects.Single(o => o.Id == "ring_back");
            boo.Memories.Add(new Memory(MemoryKind.LeakedMine, pip.Id, Secrets.LeakedMine, sim.Clock.GameMinutes));
            var room = new CornerRhythm(sim, new CornerRhythm.Timing());
            pip.Position = sim.Office.Objects.Single(o => o.Id == "table_side").UsePoint;
            boo.Position = pip.Position + UnityEngine.Vector2.right * 20;
            void Spread()
            {
                room.Time.age = CornerRhythm.Hold;
                room.Time.spread = 0;
                room.Tick(0, false);
            }
            Spread();
            Assert.AreEqual(CornerMoment.TurnAway, room.Moment);
            foreach (var need in NeedTypes.Core)
            {
                boo.Needs.Set(need, 70);
                Spread();
                Assert.IsNull(boo.TargetObject, need.ToString());
                boo.Needs.Set(need, 100);
            }
            Spread();
            Assert.AreSame(ring, boo.TargetObject);
            boo.Execute(Decision.Idle);
            Spread();
            Assert.IsNull(boo.TargetObject, "let Boo decide what to do next");
            sim.Clock.Advance(150);
            foreach (var need in NeedTypes.Core) boo.Needs.Set(need, 100);
            dot.Execute(Decision.GoTo(ring));
            Assert.IsTrue(ring.IsAvailable, "Dot has not reached it yet");
            Spread();
            Assert.IsNotNull(boo.TargetObject);
            Assert.AreNotSame(ring, boo.TargetObject, "Dot is on the way");
        }

        [Test, Explicit("Eight hours open per seed, daylight, twelve frames per second")]
        public void EightHours()
        {
            TestContext.Progress.WriteLine("seed,total,maxGap,repeat,pairRepeat,lines,lineRepeat,out,secrets,close,cold,splash,snub,volley,crush,party,drench,lastDrink,spill,turnAway,simSplashes");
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
