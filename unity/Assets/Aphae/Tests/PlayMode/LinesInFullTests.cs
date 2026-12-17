using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aphae.Tests
{
    /// <summary>A line that matters is up for all of its time in the real game, whatever small talk comes after it.</summary>
    [KeepsSavedSettings]
    public class LinesInFullTests : EpisodeInPlay
    {
        const float Frame = 1f / 60f;
        const string Words = "This one matters.", SmallTalk = "Another day at the office, huh?";
        const BindingFlags Inside = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        public enum Kind { Tape, Cut, Booth, Written, Warning, AnswerToAMove, WhatOthersDid, Whisper }

        Simulation Sim => Episode.Sim;

        static void Raise(object source, string name, params object[] with) =>
            ((Delegate)source.GetType().GetField(name, Inside).GetValue(source)).DynamicInvoke(with);

        static object Make(Type type, params object[] with) => type.GetConstructors(Inside).Single().Invoke(with);

        // Somebody says something in a talk. With a script it is one that somebody came over for.
        void Talk(AgentSim who, AgentSim to, string line, string tone = "", bool written = false, Conversation talk = null)
        {
            talk ??= NewTalk(who, to, line, written);
            Raise(Sim.Conversations, "LineSpoken", talk, who, to, line, "neutral", tone);
        }

        Conversation NewTalk(AgentSim who, AgentSim to, string line, bool written)
        {
            var talk = (Conversation)Make(typeof(Conversation), Sim.Conversations, who, to);
            if (written)
                typeof(Conversation).GetField("Script", Inside).SetValue(talk, new[] { new ScriptLine(who, line, "neutral") });
            return talk;
        }

        // Says it the way the game does, and gives the words and how long they are to be up.
        (string line, float seconds) Say(Kind kind, AgentSim who)
        {
            var other = Sim.Agents.First(a => a != who);
            switch (kind)
            {
                case Kind.Tape:
                    Raise(Episode, "Said", who, Words, 5f);
                    return (Words, 5f);
                case Kind.Cut:
                    Raise(Episode, "Morning", new List<(AgentSim, string)> { (who, Words) }, new List<string>());
                    return (Words, 8f);
                case Kind.Booth:
                    Raise(Sim.Secrets, "BoothLine", Visit(who), Words, Confession.AdmissionSeconds);
                    return (Words, Confession.AdmissionSeconds);
                case Kind.Written:
                case Kind.Warning:
                    Talk(who, other, Words, kind == Kind.Warning ? "hostile" : "", written: true);
                    return (Words, Config.ConversationLineDuration);
                case Kind.AnswerToAMove:
                case Kind.WhatOthersDid:
                    var memory = new Memory(kind == Kind.AnswerToAMove ? MemoryKind.ProducerRumour : MemoryKind.StoodByThem, other.Id, 4f, Sim.Clock.GameMinutes);
                    who.Memories.AddIfRoom(memory);
                    string line = (string)typeof(Secrets).GetMethod("Retell", Inside).Invoke(Sim.Secrets, new object[] { memory });
                    Talk(who, Sim.Agents.Last(a => a != who && a != other), line);
                    return (line, Config.ConversationLineDuration);
                default:
                    Raise(Sim.Secrets, "Whispered", who, other, Words);
                    return (Words, Config.ConversationLineDuration);
            }
        }

        Confession Visit(AgentSim who) =>
            (Confession)Make(typeof(Confession), who, Sim.Office.Objects.First(o => o.Type == OfficeObject.ConfessionBooth), null, null, Words);

        string Over(AgentSim who) => _root.Bubbles.TextFor(who.Name);

        // At 08:00, with nobody doing or saying anything by themselves.
        IEnumerator Quiet(int speed)
        {
            Time.captureDeltaTime = Frame;
            _root.Episode.Begin();
            Episode.SkipOpening();
            Sim.EarlySocialHook = false;
            Sim.Brain = _ => Decision.Idle;
            Sim.Clock.SetSpeed(speed);
            yield return null;
            Assert.AreEqual(0, _root.Bubbles.VisibleCount);
            Assert.AreEqual(speed, Sim.Clock.CurrentSpeed);
        }

        // Frames that end with these words over them, until something else is there.
        IEnumerator Watch(AgentSim who, string line, Action<int> eachFrame, Action<float> upFor)
        {
            int frames = 0;
            for (; Over(who) == line; frames++)
            {
                Assert.Less(frames, 1200, "it never goes");
                eachFrame?.Invoke(frames);
                yield return null;
            }
            upFor(frames * Frame);
        }

        static void AssertFull(float seconds, int speed, float was, string what) =>
            Assert.AreEqual(seconds / speed, was, Frame * 2.1f, $"{what} at {speed}x");

        [UnityTest]
        public IEnumerator SmallTalkDoesNotTakeItAway([Values] Kind kind, [Values(1, 2, 3)] int speed)
        {
            yield return Quiet(speed);
            var who = Sim.Agents[3];
            Talk(who, Sim.Agents[0], "Hey there, Dot.");
            yield return null;
            Assert.AreEqual("Hey there, Dot.", Over(who));
            var (line, seconds) = Say(kind, who);
            Assert.AreEqual(line, Over(who), "it waited for small talk");
            float was = 0f;
            yield return Watch(who, line, frame =>
            {
                if (frame % 20 == 19 && frame < seconds / speed / Frame - 40)
                    Talk(who, Sim.Agents[0], SmallTalk);
            }, time => was = time);
            AssertFull(seconds, speed, was, kind.ToString());
            Assert.IsNull(Over(who), "small talk from a while ago came up after it");
            Talk(who, Sim.Agents[0], SmallTalk);
            Assert.AreEqual(SmallTalk, Over(who), "and small talk never came back");
        }

        [UnityTest]
        public IEnumerator FourOthersDoNotTakeItAway([Values] Kind kind)
        {
            yield return Quiet(2);
            var who = Sim.Agents[3];
            var (line, seconds) = Say(kind, who);
            float was = 0f;
            yield return Watch(who, line, frame =>
            {
                if (frame % 20 == 5)
                    foreach (var other in Sim.Agents.Where(a => a != who))
                        Talk(other, who, SmallTalk);
                Assert.LessOrEqual(_root.Bubbles.VisibleCount, SpeechBubbleLayer.MaxBubbles);
            }, time => was = time);
            AssertFull(seconds, 2, was, kind.ToString());
        }

        [UnityTest]
        public IEnumerator AnotherOneThatMattersComesAfterIt([Values(1, 2, 3)] int speed)
        {
            yield return Quiet(speed);
            var who = Sim.Agents[3];
            Say(Kind.Tape, who);
            yield return null;
            Talk(who, Sim.Agents[0], "And this is the second.", written: true);
            float first = 0f, second = 0f;
            yield return Watch(who, Words, null, time => first = time + Frame);
            yield return Watch(who, "And this is the second.", null, time => second = time);
            AssertFull(5f, speed, first, "the first");
            AssertFull(Config.ConversationLineDuration, speed, second, "the second");
        }

        [UnityTest]
        public IEnumerator AChangeOfSpeedOrAPauseTakesNothingAway()
        {
            yield return Quiet(1);
            var who = Sim.Agents[3];
            Say(Kind.Tape, who);
            float game = 0f;
            yield return Watch(who, Words, frame =>
            {
                if (frame == 30) Sim.Clock.SetSpeed(3);
                if (frame == 50) Sim.Clock.TogglePause();
                if (frame == 120) Sim.Clock.TogglePause();
                if (frame == 130) Sim.Clock.SetSpeed(2);
                if (frame % 20 == 10) Talk(who, Sim.Agents[0], SmallTalk);
                game += Frame * Sim.Clock.CurrentSpeed;
            }, _ => { });
            Assert.AreEqual(5f, game, Frame * 6f);
        }

        [UnityTest]
        public IEnumerator SittingDownInTheBoothDoesNotTakeItAway()
        {
            yield return Quiet(1);
            var who = Sim.Agents[3];
            Say(Kind.Tape, who);
            var visit = Visit(who);
            float first = 0f, second = 0f;
            yield return Watch(who, Words, frame =>
            {
                if (frame == 30)
                    Raise(Sim.Secrets, "BoothLine", visit, "Is this on?", Confession.OpenerSeconds);
            }, time => first = time);
            yield return Watch(who, "Is this on?", null, time => second = time);
            AssertFull(5f, 1, first, "to the tape");
            AssertFull(Confession.OpenerSeconds, 1, second, "in the booth");
            // Pulled away, and what somebody says to the room meanwhile stays.
            Raise(Sim.Secrets, "BoothLine", visit, "It was me.", Confession.AdmissionSeconds);
            Say(Kind.Tape, who);
            yield return null;
            Assert.AreEqual("It was me.", Over(who));
            Raise(Sim.Secrets, "ConfessionEnded", visit);
            Assert.AreEqual(Words, Over(who));
        }

        // Seed 7, both moves, the tape played: at 15:15 Peel answers the tape, and is in a talk a moment later.
        [UnityTest, Timeout(600000)]
        public IEnumerator PeelsLineFromTheFilm([Values(1, 2, 3)] int speed)
        {
            const string line = "I wrote down everything Dot said on my first day. Do I cross it out?";
            Time.captureDeltaTime = Frame;
            typeof(GameRoot).GetProperty(nameof(GameRoot.RunSeed)).SetValue(_root, 7);
            _root.Episode.Begin();
            Episode.SkipOpening();
            RunTo(() => Sim.Clock.TimeString == "11:13");
            Sim.Producer.Issue(ProducerMove.SeatRivals, Sim.Agents[0], Sim.Agents[2]);
            RunTo(() => Sim.Clock.TimeString == "13:13");
            Sim.Producer.Issue(ProducerMove.PlantRumour, Sim.Agents[0], Sim.Agents[3]);
            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Choice);
            Episode.Answer((int)EpisodeChoice.Air - 1);
            Episode.Answer(0);
            Sim.Clock.SetSpeed(speed);
            _root.Bubbles.Rebind(Sim); // the day until now went by in one frame, and all that was said in it
            AgentSim peel = null;
            Episode.Said += (who, said, _) => peel = said == line ? who : peel;
            string then = null;
            Sim.Conversations.LineSpoken += (_, who, __, said, ___, ____) =>
            {
                if (who == peel)
                    then ??= said;
            };
            for (int frames = 0; peel == null; frames++)
            {
                Assert.Less(frames, 60 * 40, "they never said it");
                yield return null;
            }
            Assert.AreEqual("15:15", Sim.Clock.TimeString);
            float was = 0f;
            yield return Watch(peel, line, null, time => was = time);
            Assert.AreEqual("You and I never seem to agree on anything.", then, "nothing came to take it away, so this shows nothing");
            AssertFull(5f, speed, was, "Peel's line");
            Debug.Log($"[lines] Peel at {speed}x: {was:0.00} s");
        }
    }
}
