using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    /// <summary>
    /// What a language model may be told and which of its lines are turned
    /// down. No test here calls a model: every answer is written out below.
    /// </summary>
    public class SmallTalkTests
    {
        static readonly string[] Places = { "studio", "velvet", "arcade", "pool", "story_room" };
        static readonly string[] Nobody = new string[0];

        static SmallTalkFault Check(string line, params string[] today) => SmallTalkCheck.Load().Check(SmallTalkCheck.Tidy(line, "Dot"), "Dot", "Pip", today);

        // --- The checks ---

        [TestCase("")]
        [TestCase("   \n ")]
        [TestCase(null)]
        [TestCase("\"\"")]
        public void AnEmptyAnswerIsTurnedDown(string raw) => Assert.AreEqual(SmallTalkFault.Empty, Check(raw));

        [TestCase("{\"line\": \"Nice hat today.\"}")]
        [TestCase("Nice <b>hat</b> today.")]
        [TestCase("Nice hat today 😀")]
        [TestCase("你好今天")]
        [TestCase("...?!")]
        [TestCase("So so so so so so nice.")]
        [TestCase("*leans on the bar and sighs for a while*")]
        [TestCase("I like it. *leans on the bar* A lot.")]
        public void RubbishIsTurnedDown(string raw) => Assert.IsTrue((Check(raw) & SmallTalkFault.Rubbish) != 0, Check(raw).ToString());

        [Test]
        public void ALineOverTheLimitIsTurnedDown()
        {
            string fits = ("I " + string.Concat(Enumerable.Repeat("walk and ", 11))).PadRight(SmallTalkCheck.MaxLength, 'x');
            Assert.AreEqual(110, fits.Length);
            var check = SmallTalkCheck.Load();
            Assert.IsFalse((check.Check(fits, "Dot", "Pip", Nobody) & SmallTalkFault.TooLong) != 0);
            Assert.IsTrue((check.Check(fits + "x", "Dot", "Pip", Nobody) & SmallTalkFault.TooLong) != 0);
        }

        [TestCase("I like it here. You should stay.")]
        [TestCase("Really? I had no idea.")]
        [TestCase("I like it here.\nYou should stay.")]
        [TestCase("I like it here. you should stay.")]
        [TestCase("Ready? let's go.")]
        [TestCase("Ready?Go.")]
        [TestCase("Ready.Go now.")]
        [TestCase("I like it.. you should stay.")]
        public void MoreThanOneSentenceIsTurnedDown(string raw) =>
            Assert.AreEqual(SmallTalkFault.MoreThanOneSentence, Check(raw) & ~SmallTalkFault.Rubbish); // a line break is rubbish too

        [TestCase("Well... maybe the plant likes it dry.")]
        [TestCase("*yawns* That chair looks comfortable.")]
        [TestCase("It's 14:05 and I already want lunch.")]
        [TestCase("I was up at six a.m. today.")]
        public void OneSentenceWithAPauseInItIsFine(string raw) => Assert.AreEqual(SmallTalkFault.None, Check(raw));

        [TestCase("The coffee machine is louder than the music.")]
        [TestCase("the coffee machine is louder than THE music!")]
        [TestCase("The coffee machine is louder than the loud music.")]
        [TestCase("Maybe, but the coffee machine is louder than anything else I have heard in here this week.")]
        public void WhatWasSaidTodayIsTurnedDown(string raw) =>
            Assert.AreEqual(SmallTalkFault.Repeat, Check(raw, "Something else entirely.", "The coffee machine is louder than the music."));

        [Test]
        public void AHyphenDoesNotHideARepeat() =>
            Assert.AreEqual(SmallTalkFault.Repeat, Check("Nice-hat today.", "Nice hat today."));

        [Test]
        public void TwoLinesAboutTheSameThingAreNotARepeat() =>
            Assert.AreEqual(SmallTalkFault.None, Check("The coffee machine needs a holiday.", "The coffee machine is louder than the music."));

        [TestCase("Mona said the same thing.")]
        [TestCase("That chair belongs to Peel.")]
        [TestCase("Dot thinks it will rain.")]
        [TestCase("Boo's list is longer.")]
        [TestCase("I saw mona today.")]
        [TestCase("I think 'Mona' said that.")]
        [TestCase("Mona'll be late again.")]
        [TestCase("Boo'd know where it is.")]
        public void OnlyTheListenerMayBeNamed(string raw) => Assert.AreEqual(SmallTalkFault.WrongName, Check(raw));

        [TestCase("I think Alice would like that.")]
        [TestCase("Ask bob about the plant.")]
        [TestCase("That is Clara's chair.")]
        [TestCase("Dave, you look tired.")]
        [TestCase("This is so EMMA.")]
        [TestCase("I heard 'alice' today.")]
        [TestCase("Ask 'Bob' about the plant.")]
        [TestCase("Bob'll bring the coffee.")]
        [TestCase("I think alice's right, and emma'd agree.")]
        [TestCase("Dave're you coming?")]
        public void ARealNameIsTurnedDown(string raw) => Assert.IsTrue((Check(raw) & SmallTalkFault.RealName) != 0);

        [TestCase("Kevin from next door has one too.")]
        [TestCase("I once saw that in Paris.")]
        [TestCase("We should ask the Zorblax about it.")]
        [TestCase("Kevin'll bring the cups.")]
        public void AnUnknownNameIsTurnedDown(string raw) => Assert.AreEqual(SmallTalkFault.UnknownName, Check(raw));

        [TestCase("I could go for some starbucks.")]
        [TestCase("Let's watch netflix and nap.")]
        [TestCase("Oreos are a meal if you believe in them.")]
        [TestCase("I put it on a post-it somewhere.")]
        [TestCase("I want those 'nike' shoes.")]
        public void ABrandIsTurnedDownInSmallLettersToo(string raw) => Assert.IsTrue((Check(raw) & SmallTalkFault.Brand) != 0);

        [TestCase("That is a stupid idea.")]
        [TestCase("Oh shut up and sit down.")]
        [TestCase("What the hell is in this coffee?")]
        [TestCase("You absolute 'idiot', that was mine.")]
        public void ARudeLineIsTurnedDown(string raw) => Assert.IsTrue((Check(raw) & SmallTalkFault.Rude) != 0);

        [TestCase("I have a secret about that plant.")]
        [TestCase("They have it all on tape, you know.")]
        [TestCase("As an AI I do not drink coffee.")]
        [TestCase("I wonder what the player wants today.")]
        [TestCase("The producer asked me to sit here.")]
        [TestCase("I heard a rumour about the couch.")]
        [TestCase("Don't tell anyone, but I like this chair.")]
        [TestCase("I said it all in the confession booth.")]
        [TestCase("The 'producer' said so.")]
        public void SecretsTapesAIAndThePlayerAreOffLimits(string raw) => Assert.IsTrue((Check(raw) & SmallTalkFault.OffLimits) != 0);

        [Test]
        public void ALineTooCloseToARealSecretIsTurnedDown()
        {
            var check = SmallTalkCheck.Load();
            var hidden = new[] { "I tell everyone it's exactly three coffees a day. There's a fourth. It goes straight through me and onto the carpet, so technically I never drink it." };
            Assert.AreEqual(SmallTalkFault.Secret, check.Check("My fourth coffee goes straight onto the carpet.", "Boo", "Pip", Nobody, hidden));
            Assert.AreEqual(SmallTalkFault.None, check.Check("I could use a coffee.", "Boo", "Pip", Nobody, hidden));
        }

        [Test]
        public void TheWordsOfASecretInARowAreTooClose()
        {
            var check = SmallTalkCheck.Load();
            var hidden = new[] { "I've volunteered for six committees and I totally don't know what a committee is! I think one of them was just a line for the microwave." };
            Assert.AreEqual(SmallTalkFault.Secret, check.Check("I've volunteered for six committees.", "Boo", "Pip", Nobody, hidden));
            Assert.AreEqual(SmallTalkFault.Secret, check.Check("Somebody volunteered for six of them.", "Boo", "Pip", Nobody, hidden));
            Assert.AreEqual(SmallTalkFault.None, check.Check("I volunteered to make the coffee.", "Boo", "Pip", Nobody, hidden));
        }

        [TestCase("I don't think so, Pip.")]
        [TestCase("That's Boo's job, isn't it?")]
        public void AnApostropheInsideAWordIsNoQuote(string raw) =>
            Assert.IsTrue((Check(raw) & ~SmallTalkFault.WrongName) == SmallTalkFault.None, Check(raw).ToString());

        [TestCase("I'd water that plant, but it looks happier than me.")]
        [TestCase("Is that coffee fresh, Pip?")]
        [TestCase("You can have my seat if you want it.")]
        [TestCase("I haven't sat down since Monday!")]
        [TestCase("Hello, Pip.")]
        [TestCase("I'm NOT moving.")]
        [TestCase("No.")]
        public void NormalLinesGoThrough(string raw) => Assert.AreEqual(SmallTalkFault.None, Check(raw));

        [TestCase("“It’s warm in here… isn’t it?”", "It's warm in here... isn't it?")]
        [TestCase("Dot: \"nice chair\"", "Nice chair.")]
        [TestCase("\"Dot: nice chair\"", "Nice chair.")]
        [TestCase("It's fine — really", "It's fine, really.")]
        [TestCase("It's fine—really; I checked", "It's fine, really, I checked.")]
        [TestCase("It's fine - really!", "It's fine, really!")]
        [TestCase("It was *fine*, really", "It was fine, really.")]
        [TestCase("You call that \"fine\"?", "You call that 'fine'?")]
        [TestCase("After you, pip", "After you, Pip.")]
        [TestCase("*yawns* is it late?", "*yawns* is it late?")]
        [TestCase("A well-worn couch", "A well-worn couch.")]
        [TestCase("  Too   many  spaces  ", "Too many spaces.")]
        public void AnAnswerIsTypedLikeOurLines(string raw, string tidy) => Assert.AreEqual(tidy, SmallTalkCheck.Tidy(raw, "Dot"));

        static IEnumerable<string> OurLines(string set)
        {
            var place = PlaceLines.Load(PlayableSetDefinition.Load(set).place);
            foreach (var pool in DialogueLines.Load().At(place).Pools())
                foreach (string line in pool.Value)
                    yield return line;
            if (place != null)
                foreach (string id in PersonalityProfile.CastIds)
                    foreach (string line in place.Own(id))
                        yield return line;
        }

        /// <summary>
        /// Ours may be longer than one sentence. Nothing else in them may trip a
        /// check, but for the one that calls a photo booth a secret theatre, and
        /// the one about every card on the wall, which is close to a story room
        /// secret. From a model that line would be too close.
        /// </summary>
        [Test]
        public void OurOwnLinesPassEveryOtherCheck([ValueSource(nameof(Places))] string set)
        {
            var sim = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load(set), 11);
            var hidden = sim.Secrets.All.Select(sim.Secrets.Say).ToList();
            var check = SmallTalkCheck.Load();
            int whole = 0;
            foreach (string pooled in OurLines(set).Distinct())
            {
                string line = DialogueLines.Substitute(pooled, "Dot", "Pip", "hum", "a longer list", "hums", "Morning", "14:05");
                string tidy = SmallTalkCheck.Tidy(line, "Dot");
                Assert.AreEqual(line, tidy, "ours are typed the way an answer is made to be");
                var faults = check.Check(tidy, "Dot", "Pip", Nobody, hidden);
                if (faults == SmallTalkFault.None)
                    whole++;
                if (line.Contains("secret theatre"))
                    Assert.IsTrue((faults & SmallTalkFault.OffLimits) != 0);
                else if (line.StartsWith("Every card on that wall", StringComparison.Ordinal))
                    Assert.IsTrue((faults & SmallTalkFault.Secret) != 0);
                else
                    Assert.AreEqual(SmallTalkFault.None, faults & ~(SmallTalkFault.MoreThanOneSentence | (line.Length > SmallTalkCheck.MaxLength ? SmallTalkFault.TooLong : 0)), line);
            }
            Assert.Greater(whole, 60, "a good part of them is one sentence and passes whole");
        }

        // --- Asking and judging ---

        sealed class Moment
        {
            public Simulation Sim;
            public SmallTalkRequest Request;
            public Conversation Talk;
            public List<(AgentSim who, string line)> Shown;
        }

        static SmallTalk For(string set, bool episode) =>
            new SmallTalk(SmallTalkPrompt.Load(), SmallTalkCheck.Load(), PlayableSetDefinition.Load(set).place, episode);

        /// <summary>Calls back at every line, with what would be asked for after it.</summary>
        static void Listen(Simulation sim, SmallTalk small, Action<Moment, string, string> at)
        {
            var talks = new Dictionary<Conversation, List<(AgentSim, string)>>();
            sim.Conversations.LineSpoken += (talk, who, _, line, kind, __) =>
            {
                if (!talks.TryGetValue(talk, out var shown))
                    talks[talk] = shown = new List<(AgentSim, string)>();
                shown.Add((who, line));
                at(new Moment { Sim = sim, Talk = talk, Shown = shown, Request = small.Next(sim, talk, shown) }, line, kind);
            };
        }

        static Simulation FreeDay(string set, int seed, Action<Simulation> before = null, float until = 22 * 60)
        {
            var sim = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load(set), seed);
            before?.Invoke(sim);
            while (sim.Clock.GameMinutes < until)
                sim.Tick(Simulation.FixedStep);
            return sim;
        }

        [Test]
        public void TheFirstLineIsOursAndTheOneAfterTheLastIsNotAskedFor()
        {
            int asked = 0;
            FreeDay("studio", 3, sim => Listen(sim, For("studio", false), (m, line, _) =>
            {
                if (m.Talk.Turn == m.Talk.TotalLines - 1)
                    Assert.IsNull(m.Request);
                if (m.Request == null)
                    return;
                asked++;
                Assert.AreEqual(m.Talk.Turn + 1, m.Request.Turn);
                Assert.GreaterOrEqual(m.Request.Turn, 1);
                Assert.AreSame(m.Talk.CurrentSpeaker, m.Request.Listener, "whoever is talking now listens next");
                StringAssert.Contains(line, m.Request.User, "the line to answer is in the prompt");
            }));
            Assert.Greater(asked, 30);
        }

        [Test]
        public void ALateOrUnfinishedAnswerIsNotUsed()
        {
            bool tried = false;
            FreeDay("studio", 3, sim =>
            {
                var small = For("studio", false);
                Listen(sim, small, (m, _, __) =>
                {
                    if (m.Request == null)
                        return;
                    tried = true;
                    Assert.AreEqual(SmallTalkFault.Late, small.Judge(sim, m.Request, null, false, Nobody, out string none));
                    Assert.AreEqual("", none);
                    Assert.AreEqual(SmallTalkFault.Rubbish, small.Judge(sim, m.Request, "I was about to say that the", false, Nobody, out string _));
                    Assert.AreEqual(SmallTalkFault.None, small.Judge(sim, m.Request, "that chair squeaks", true, Nobody, out string said));
                    Assert.AreEqual("That chair squeaks.", said);
                    Assert.AreEqual(SmallTalkFault.Repeat, small.Judge(sim, m.Request, "That chair squeaks!", true, new[] { said }, out string _));
                    foreach (string example in m.Request.Voice)
                        Assert.IsTrue((small.Judge(sim, m.Request, example, true, Nobody, out string _) & SmallTalkFault.Repeat) != 0, "an example is not said again");
                });
            }, 12 * 60);
            Assert.IsTrue(tried);
        }

        /// <summary>A line that hides a word in quotes or small letters is not shown, so it never reaches the next prompt either.</summary>
        [Test]
        public void AHiddenWordIsCaughtByJudgeAndStaysOutOfTheNextPrompt()
        {
            string[] hiding = { "I heard 'alice' was here.", "I saw mona by the window.", "The 'producer' wants us here.", "Those 'nike' shoes are loud.", "Bob'll bring the coffee." };
            bool tried = false;
            FreeDay("studio", 3, sim =>
            {
                var small = For("studio", false);
                Listen(sim, small, (m, _, __) =>
                {
                    if (m.Request == null || tried || CastNames.Of(m.Request.Listener) == "Mona" || CastNames.Of(m.Request.Speaker) == "Mona")
                        return;
                    tried = true;
                    foreach (string line in hiding)
                        Assert.AreNotEqual(SmallTalkFault.None, small.Judge(sim, m.Request, line, true, Nobody, out string _), line);
                    // As the script does: a line turned down is not shown, ours is, and the next prompt is made from what was shown.
                    var next = small.Next(sim, m.Talk, m.Shown);
                    if (next != null)
                        foreach (string word in new[] { "alice", "mona by", "producer", "nike", "bob'll" })
                            StringAssert.DoesNotContain(word, next.User.ToLowerInvariant());
                });
            }, 12 * 60);
            Assert.IsTrue(tried);
        }

        [Test]
        public void AColdLineIsOnlySwappedForAColdOne()
        {
            var sim = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("studio"), 5);
            var small = For("studio", false);
            SmallTalkRequest request = null;
            Listen(sim, small, (m, _, __) => request ??= m.Request?.Tone == "negative" ? m.Request : null);
            foreach (var one in sim.Agents)
                foreach (var other in sim.Agents)
                    if (one != other)
                        for (int i = 0; i < 4; i++)
                            one.Memories.Add(new Memory(MemoryKind.Ignored, other.Id, -5f, sim.Clock.GameMinutes));
            while (request == null && sim.Clock.GameMinutes < 22 * 60)
                sim.Tick(Simulation.FixedStep);
            Assert.IsNotNull(request, "somebody is cold to somebody after being ignored that often");
            Assert.IsTrue(small.Fits(sim, request, "Hmm.", "negative"));
            foreach (string kind in new[] { "positive", "neutral", "trait", "need" })
                Assert.IsFalse(small.Fits(sim, request, "Hello.", kind), kind);
        }

        [Test]
        public void InAnEpisodeWhatTheEditDeskCanQuoteStaysOurs()
        {
            int fits = 0, asked = 0;
            var jokes = CutData.Load().jokes;
            for (int seed = 1; seed <= 6; seed++)
            {
                var episode = EpisodeStage.New(seed);
                var small = For("studio", true);
                var waiting = new Dictionary<Conversation, SmallTalkRequest>();
                Listen(episode.Sim, small, (m, line, kind) =>
                {
                    if (waiting.TryGetValue(m.Talk, out var request) && request != null)
                    {
                        asked++;
                        if (small.Fits(episode.Sim, request, line, kind))
                        {
                            fits++;
                            Assert.IsTrue(kind != "positive" && kind != "negative", kind);
                            Assert.IsFalse(episode.Sim.Secrets.IsNews(request.Speaker, line), line);
                            Assert.IsFalse(jokes.Any(joke => line.StartsWith(joke, StringComparison.Ordinal)), line);
                        }
                    }
                    if (m.Talk.IsWritten)
                        Assert.IsNull(m.Request, "a written talk is never touched");
                    waiting[m.Talk] = m.Request;
                });
                EpisodeStage.Play(episode, (EpisodeChoice)(1 + seed % 3));
            }
            Assert.Greater(fits, 50);
            Assert.Greater(asked, fits, "some of what was asked for has to be dropped");
        }

        // --- What a prompt may hold ---

        /// <summary>Runs of words from everything nobody may hear, in small letters and without marks.</summary>
        static HashSet<string> Forbidden(Simulation sim, HashSet<string> known)
        {
            var runs = new HashSet<string>();
            foreach (var secret in sim.Secrets.All)
                runs.UnionWith(Runs(sim.Secrets.Say(secret)));
            foreach (var admitted in sim.Secrets.Admissions)
                runs.UnionWith(Runs(admitted.Text));
            runs.ExceptWith(known);
            return runs;
        }

        static IEnumerable<string> Runs(string text)
        {
            var words = new string(text.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray()).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i + 4 <= words.Length; i++)
                yield return string.Join(" ", words.Skip(i).Take(4));
        }

        static readonly Regex NeverInAPrompt = new Regex(@"\b(secret|rumou?r|tape|producer|episode|confess|gossip|the star\b|stood by|turned on me|what was cut)", RegexOptions.IgnoreCase);

        static void AssertClean(Moment m, HashSet<string> known, List<string> booth, string where)
        {
            string prompt = m.Request.System + "\n" + m.Request.User;
            Assert.IsFalse(NeverInAPrompt.IsMatch(prompt), $"{where}: \"{NeverInAPrompt.Match(prompt).Value}\" in\n{prompt}");
            Assert.IsFalse(CastNames.HasOldName(prompt), prompt);
            Assert.IsFalse(prompt.Contains("{") || prompt.Contains("}"), prompt);
            var forbidden = Forbidden(m.Sim, known);
            foreach (string line in booth)
                forbidden.UnionWith(Runs(line).Where(run => !known.Contains(run)));
            foreach (string run in Runs(prompt))
                Assert.IsFalse(forbidden.Contains(run), $"{where}: \"{run}\" in\n{prompt}");
            foreach (var agent in m.Sim.Agents)
                foreach (var memory in agent.Memories.All)
                    if (!SmallTalkPrompt.MayBeTold(memory))
                        foreach (var other in m.Sim.Agents)
                            if (other.Id == memory.Who)
                                Assert.IsFalse(prompt.Contains(SocialMemory.Describe(memory, other, m.Sim.Clock.GameMinutes)), $"{where}: {memory.Kind} in\n{prompt}");
        }

        // What anybody may hear in this place, so a secret that happens to start the same way is not found by mistake.
        static HashSet<string> Known(string set)
        {
            var known = new HashSet<string>();
            foreach (string line in OurLines(set))
                known.UnionWith(Runs(line));
            foreach (string id in PersonalityProfile.CastIds)
            {
                var who = PersonalityProfile.Load(id);
                foreach (string text in who.VoiceLines.Concat(new[] { who.Description, who.SpeechStyle }))
                    known.UnionWith(Runs(text));
            }
            return known;
        }

        [Test]
        public void NoPromptInFreePlayHoldsASecretARumourOrAProducerMove([ValueSource(nameof(Places))] string set)
        {
            int asked = 0, moves = 0;
            var known = Known(set);
            for (int seed = 1; seed <= 12; seed++)
            {
                var booth = new List<string>();
                var sim = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load(set), seed);
                sim.Secrets.BoothLine += (_, line, __) => booth.Add(line);
                Listen(sim, For(set, false), (m, _, __) =>
                {
                    if (m.Request == null)
                        return;
                    asked++;
                    AssertClean(m, known, booth, $"{set} {seed}");
                });
                int next = 9 * 60;
                while (sim.Clock.GameMinutes < 1440 + 22 * 60) // two days, so that secrets get about
                {
                    sim.Tick(Simulation.FixedStep);
                    if (sim.Clock.GameMinutes < next)
                        continue;
                    next += 4 * 60;
                    var move = new[] { ProducerMove.PlantRumour, ProducerMove.SeatRivals, ProducerMove.PlantRumour }[moves++ % 3];
                    sim.Producer.Issue(move, sim.Agents[(seed + moves) % 5], sim.Agents[(seed + moves + 2) % 5]);
                }
            }
            Assert.Greater(asked, 500);
        }

        [Test]
        public void NoPromptInAnEpisodeHoldsTheTapeOrAnythingThatCameOfIt()
        {
            int asked = 0;
            var known = Known("studio");
            for (int seed = 1; seed <= 24; seed++)
            {
                var episode = EpisodeStage.New(seed);
                var booth = new List<string>();
                episode.Sim.Secrets.BoothLine += (_, line, __) => booth.Add(line);
                Listen(episode.Sim, For("studio", true), (m, _, __) =>
                {
                    if (m.Request == null)
                        return;
                    asked++;
                    foreach (var (who, line) in m.Shown)
                        Assert.IsFalse(episode.Sim.Secrets.IsNews(who, line), "a talk with news in it is left alone");
                    AssertClean(m, known, booth, $"episode {seed}");
                });
                episode.Sim.Producer.Issue(ProducerMove.PlantRumour, episode.Sim.Agents[seed % 5], episode.Sim.Agents[(seed + 1) % 5]);
                EpisodeStage.Play(episode, (EpisodeChoice)(1 + seed % 3));
            }
            Assert.Greater(asked, 500);
        }

        [Test]
        public void EveryKindOfMemoryThatComesFromASecretATapeOrTheProducerStaysOut()
        {
            var told = new List<MemoryKind>();
            foreach (MemoryKind kind in Enum.GetValues(typeof(MemoryKind)))
                if (SmallTalkPrompt.MayBeTold(new Memory(kind, "bob", 3f, 0f)))
                    told.Add(kind);
            CollectionAssert.AreEquivalent(new[]
            {
                MemoryKind.GoodTalk, MemoryKind.ColdTalk, MemoryKind.Ignored, MemoryKind.TurnedDown, MemoryKind.SeatTaken, MemoryKind.WonMatch, MemoryKind.LostMatch,
                MemoryKind.Splashed, MemoryKind.BuiltOnMine, MemoryKind.BuiltOnTheirs, MemoryKind.ShotMineDown, MemoryKind.ShotTheirsDown, MemoryKind.MovedMyCard,
            }, told);
        }

        [Test]
        public void APromptThatLostAPartIsNoPrompt()
        {
            Assert.IsNotNull(SmallTalkPrompt.Load());
            Assert.IsNull(SmallTalkPrompt.FromText("[system]\nSay something."));
            Assert.IsNull(SmallTalkPrompt.FromText(""));
            foreach (string set in Places)
                Assert.IsTrue(SmallTalkPrompt.Load().Knows(PlayableSetDefinition.Load(set).place), $"the prompt says what the {set} looks like");
        }

        // --- The sim does not notice ---

        [Test]
        public void AskingAndJudgingChangeNothingInTheSim()
        {
            foreach (string set in Places)
            {
                var alone = FreeDay(set, 21);
                var small = For(set, false);
                var asked = FreeDay(set, 21, sim => Listen(sim, small, (m, line, kind) =>
                {
                    if (m.Request == null)
                        return;
                    small.Judge(sim, m.Request, "That chair squeaks.", true, Nobody, out string _);
                    small.Fits(sim, m.Request, line, kind);
                }));
                StateOf.AreSame(alone, asked, set);
                CollectionAssert.AreEqual(SaveStage.Save(set, alone), SaveStage.Save(set, asked), set + ": the same save");
            }
        }

        [Test]
        public void AnEpisodeIsTheSameWhetherLinesAreAskedForOrNot()
        {
            var alone = EpisodeStage.Play(EpisodeStage.New(21), EpisodeChoice.Air);
            var episode = EpisodeStage.New(21);
            var small = For("studio", true);
            Listen(episode.Sim, small, (m, line, kind) =>
            {
                if (m.Request != null)
                    small.Fits(episode.Sim, m.Request, line, kind);
            });
            EpisodeStage.Play(episode, EpisodeChoice.Air);
            StateOf.AreSame(alone, episode, "episode 21");
            CollectionAssert.AreEqual(SaveStage.Save("studio", alone.Sim, alone), SaveStage.Save("studio", episode.Sim, episode), "episode 21: the same save");
        }
    }
}
