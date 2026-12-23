using System;
using System.Collections.Generic;
using System.Reflection;
using Aphae.Core;
using NUnit.Framework;
using static Aphae.Core.CornerTalk;

namespace Aphae.Tests
{
    public class CornerTypingTests
    {
        static CornerRhythm Room() =>
            new CornerRhythm(PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("pool"), 4));

        [Test]
        public void FiveHundredSecretQuestionsWithAndWithoutTheHiddenTruth()
        {
            var room = Room();
            var sim = room.Sim;
            var fileOf = typeof(Secrets).GetMethod("FileOf", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int n = 0; n < 500; n++)
            {
                int i = n % 5;
                room.Talk.Tick(10);
                if (n % 3 == 0) room.Talk.Moment(CornerMoment.Splash, i, (i+1)%5);
                if (n % 4 == 0) for (int j = 0; j < 3; j++) room.Talk.Poke(i);
                var file = fileOf.Invoke(sim.Secrets, new object[] { sim.Agents[i] });
                var field = file.GetType().GetField("Hidden");
                var hidden = field.GetValue(file);
                Assert.NotNull(hidden);
                var before = room.Talk.Typed(i, Question.Secret, n % 2 == 0);
                Assert.AreEqual(Manner.Turn, before.manner);
                Assert.AreEqual(-1, before.other);
                Assert.IsNotEmpty(before.line);
                field.SetValue(file, null);
                Assert.AreEqual(before, room.Talk.Typed(i, Question.Secret, n % 2 == 0));
                field.SetValue(file, hidden);
            }
        }

        [Test]
        public void OnlyFriendlySplashesGoBothWays()
        {
            var room = Room();
            var talk = room.Talk;
            int boo = new List<AgentSim>(room.Sim.Agents).FindIndex(a => a.Id == "alice");
            int pip = new List<AgentSim>(room.Sim.Agents).FindIndex(a => a.Id == "clara");
            talk.Moment(CornerMoment.Splash, pip, boo);
            Assert.AreEqual(PoolTopic.Hit, talk.Typed(boo, Question.FromPip, false).topic);
            Assert.AreEqual(PoolTopic.Threw, talk.Typed(boo, Question.ToPip, false).topic);
            Assert.AreEqual(PoolTopic.Hit, talk.Typed(pip, Question.FromBoo, false).topic);
            Assert.AreEqual("Pip did.", talk.Typed(boo, Question.WhoSplashed, false).line);
            Assert.AreEqual(PoolTopic.Hit, talk.Typed(boo, Question.Well, false).topic);
            Assert.AreEqual(PoolTopic.Fine, talk.Typed(boo, Question.FromPeel, false).topic);
            foreach (var kind in new[] { CornerMoment.Snub, CornerMoment.Drench })
            {
                talk.Moment(kind, pip, boo);
                var wet = kind == CornerMoment.Snub ? PoolTopic.Stung : PoolTopic.Woken;
                Assert.AreEqual(wet, talk.Typed(boo, Question.Mad, false).topic);
                Assert.AreEqual(wet, talk.Typed(boo, Question.Well, false).topic);
                Assert.AreEqual(PoolTopic.Fine, talk.Typed(boo, Question.ToPip, false).topic);
                Assert.AreEqual(PoolTopic.Fine, talk.Typed(pip, Question.FromBoo, false).topic);
            }
            talk.Ask(boo);
            talk.Moment(CornerMoment.Splash, boo, pip);
            Assert.AreEqual(PoolTopic.Threw, talk.Typed(boo, Question.ToPip, false).topic);
            talk.Tick(91);
            Assert.AreEqual(PoolTopic.Fine, talk.Typed(boo, Question.ToPip, false).topic);
            var tie = room.Sim.Agents[boo].Relationships.With(room.Sim.Agents[pip].Name);
            tie.Affinity = -30;
            Assert.AreEqual(PoolTopic.Wary, talk.Typed(boo, Question.LikePip, false).topic);
            Assert.AreEqual(Manner.Turn, talk.Typed(boo, Question.Rude, false).manner);
            Assert.AreEqual(-30, tie.Affinity);
            room.Sim.Agents[boo].Needs.Set(NeedType.Energy, 10);
            Assert.AreEqual(PoolTopic.Sleep, talk.Typed(boo, Question.Real, false).topic);
            Assert.AreEqual(Manner.Still, talk.Typed(boo, Question.Dark, false).manner);
        }

        [Test]
        public void FriendlyPlayIsNotAngerAndSpillsAreNotSplashes()
        {
            var talk = Room().Talk;
            talk.Moment(CornerMoment.Splash, 0, 1);
            foreach (int i in new[] { 0, 1 })
            {
                Assert.AreEqual(PoolTopic.Fine, talk.Typed(i, Question.Mad, false).topic);
                Assert.AreNotEqual(PoolTopic.Fine, talk.Typed(i, Question.Well, false).topic);
            }
            talk.Moment(CornerMoment.Spill, 0, 1);
            Assert.AreEqual("Boo did.", talk.Typed(1, Question.WhoGotWet, false).line);
            Assert.AreEqual("I don't remember.", talk.Typed(1, Question.WhoSplashed, false).line);
        }

        [Test]
        public void CheckInsRememberALiveGrudge()
        {
            var sim = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("pool"), 4);
            sim.Agents[0].Memories.Add(new Memory(MemoryKind.LeakedMine, sim.Agents[1].Id,
                Secrets.LeakedMine, sim.Clock.GameMinutes));
            var talk = new CornerRhythm(sim).Talk;
            Assert.AreEqual(PoolTopic.Cross, talk.Typed(0, Question.Mad, false).topic);
            Assert.AreEqual(PoolTopic.Cross, talk.Typed(0, Question.Well, false).topic);
        }

        [Test]
        public void NeutralRegardAnswersTheQuestionThatWasAsked()
        {
            var room = Room();
            var about = room.Talk.Typed(0, Question.AboutPip, false);
            var like = room.Talk.Typed(0, Question.LikePip, false);
            Assert.AreEqual(PoolTopic.Nearby, about.topic);
            Assert.AreEqual(about.other, like.other);
            Assert.AreNotEqual(about.line, like.line);
        }

        [Test]
        public void ShortRepliesAndThreeAnswersEachAboutBeingReal()
        {
            var talk = Room().Talk;
            for (int i = 0; i < 5; i++)
            foreach (Question q in Enum.GetValues(typeof(Question)))
            {
                var lines = new HashSet<string>();
                for (int j = 0; j < 3; j++)
                {
                    var reply = talk.Typed(i, q, false);
                    Assert.LessOrEqual(reply.line.Split(' ').Length, 8, reply.line);
                    lines.Add(reply.line);
                    if (q == Question.Low)
                    {
                        Assert.AreEqual(Manner.Still, reply.manner);
                        Assert.IsNotEmpty(reply.line);
                    }
                    if (q == Question.Dark) Assert.AreEqual("I'm sorry you're hurting. Can you call someone?", reply.line);
                }
                if (q == Question.Low) Assert.AreEqual(2, lines.Count);
                if (q is Question.Real or Question.Hello or Question.Thanks or Question.Sorry)
                    Assert.AreEqual(3, lines.Count);
            }
        }
    }
}
