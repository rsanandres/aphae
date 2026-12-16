using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aphae.Core;
using NUnit.Framework;
using static Aphae.Tests.EpisodeTests;

namespace Aphae.Tests
{
    /// <summary>The secret on the tape going from one person to the next: when it may, who finds out, and that the player can follow it.</summary>
    public class EpisodeSpreadTests
    {
        static readonly EpisodeChoice[] Choices = { EpisodeChoice.Air, EpisodeChoice.Bury, EpisodeChoice.Warn };

        // Everyone who knows tells whoever they talk to next.
        static EpisodeData Talkative(EpisodeData data = null)
        {
            data = data ?? EpisodeData.Load();
            data.spread.chance = 1000f;
            data.spread.most = 1f;
            data.spread.leastTrust = -1f;
            return data;
        }

        static EpisodeData Silent(EpisodeData data = null)
        {
            data = data ?? EpisodeData.Load();
            data.spread.chance = 0f;
            return data;
        }

        static void PassOn(Episode episode, AgentSim teller, AgentSim listener) =>
            Assert.IsTrue((bool)typeof(Secrets).GetMethod("Confide", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(episode.Sim.Secrets, new object[] { episode.Tape.Secret, teller, listener, null }));

        /// <summary>At the choice, with nobody but these having talked: the owner told the first, who told the second.</summary>
        static Episode Leaked(int seed, out AgentSim teller, out AgentSim heard, EpisodeData data = null)
        {
            var episode = Still(seed, Silent(data));
            EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
            var others = Others(episode);
            // Whoever they trust most is the one they will go to, so that one has to have heard it from somebody else.
            heard = others.OrderByDescending(a => episode.Owner.Relationships.With(a.Name).Trust).First();
            teller = others.First(a => a != episode.Owner && a != others.OrderByDescending(x => episode.Owner.Relationships.With(x.Name).Trust).First());
            Confide(episode, episode.Tape.Secret, teller);
            PassOn(episode, teller, heard);
            return AtChoice(episode);
        }

        static List<Telling> Passed(Episode episode) => episode.Tape.Secret.Tellings.Where(t => t.From != Secret.Tape && t.From != episode.Owner.Id).ToList();
        static string NameOf(Episode episode, string id) => CastNames.Of(episode.Sim.Agents.Single(a => a.Id == id));
        static bool Knows(Episode episode, AgentSim teller) => episode.Records.Any(r => r.Kind == RecordKind.FoundOut && r.Who == episode.Owner && r.Other == teller);
        static List<Memory> Of(AgentSim who, AgentSim about, MemoryKind kind) => who.Memories.All.Where(m => m.Who == about.Id && m.Kind == kind).ToList();

        static void Choose(Episode episode, EpisodeChoice choice)
        {
            episode.Answer((int)choice - 1);
            ToWrap(episode);
        }

        // --- When ---

        [Test]
        public void BeforeTheChoiceItGoesOneStepAtMostAndOnlyWhileOnePersonKnows()
        {
            int leaked = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                var episode = EpisodeStage.New(seed, Talkative());
                Confession first = null;
                EpisodeStage.Until(episode, () => { first = first ?? episode.Tape; return EpisodeStage.AtChoice(episode); }, "the choice");
                foreach (var secret in episode.Sim.Secrets.All)
                {
                    var passed = secret.Tellings.Where(t => t.From != secret.Owner).ToList();
                    Assert.LessOrEqual(passed.Count, 1, $"seed {seed}");
                    if (passed.Count == 0)
                        continue;
                    leaked++;
                    Assert.AreEqual(passed[0].To, secret.Tellings[1].To, $"seed {seed}: not while exactly one knew");
                    var tape = episode.Sim.Secrets.Admissions.First(a => a.Secret == secret);
                    Assert.GreaterOrEqual(passed[0].Minutes, tape.Minutes, $"seed {seed}: before there was a tape");
                }
            }
            Assert.Greater(leaked, 0);
        }

        [Test]
        public void NobodyPassesItOnTwiceOrToTheOwnerOrToTheOneItIsAbout()
        {
            int most = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                var episode = EpisodeStage.Play(EpisodeStage.New(seed, Talkative()), EpisodeChoice.Bury);
                var secret = episode.Tape.Secret;
                var passed = Passed(episode);
                CollectionAssert.AllItemsAreUnique(passed.Select(t => t.From));
                CollectionAssert.AllItemsAreUnique(secret.Tellings.Select(t => t.To));
                CollectionAssert.DoesNotContain(secret.Tellings.Select(t => t.To), secret.Owner);
                CollectionAssert.DoesNotContain(secret.Tellings.Select(t => t.To), secret.About);
                Assert.LessOrEqual(secret.Tellings.Count, Secrets.ExposureCount, "it went on after it was out");
                most = System.Math.Max(most, passed.Count);
            }
            Assert.Greater(most, 0);
        }

        [Test]
        public void SomeoneWhoWasNeverToldCannotPassItOn()
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            var episode = Still(1, Talkative());
            EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
            var others = Others(episode).Where(a => a.Id != episode.Tape.Secret.About).ToList();
            AgentSim knows = others[0], not = others[1], listener = others[2];
            Confide(episode, episode.Tape.Secret, knows);
            var fallout = typeof(Episode).GetProperty("Fallout", hidden).GetValue(episode);
            var spread = fallout.GetType().GetProperty("Spread", hidden).GetValue(fallout);
            bool May(AgentSim who) => (bool)spread.GetType().GetMethod("MayPassItOn", hidden).Invoke(spread, new object[] { who, listener });
            Assert.IsTrue(May(knows));
            Assert.IsFalse(May(not), "they may, and were never told");
            Assert.IsFalse((bool)typeof(Secrets).GetMethod("Confide", hidden).Invoke(episode.Sim.Secrets, new object[] { episode.Tape.Secret, not, listener, null }), "they did, and were never told");
            Assert.AreEqual(1, episode.Tape.Secret.Tellings.Count);
        }

        [Test]
        public void NoOtherSecretGoesRound()
        {
            int others = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                var episode = EpisodeStage.New(seed, Silent());
                var sim = episode.Sim;
                EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
                foreach (var a in sim.Agents) // they trust each other enough to tell anything
                    foreach (var b in sim.Agents.Where(x => x != a))
                        a.Relationships.With(b.Name).Trust = 100f;
                var told = sim.Secrets.All.Where(s => s != episode.Tape.Secret && !s.Exposed && s.Tellings.Count == 0).ToList();
                foreach (var secret in told)
                    Confide(episode, secret, sim.Agents.First(a => a.Id != secret.Owner && a.Id != secret.About));
                EpisodeStage.Play(episode, EpisodeChoice.Bury);
                foreach (var secret in told.Where(s => s != episode.Tape.Secret))
                {
                    others++;
                    Assert.IsTrue(secret.Tellings.All(t => t.From == secret.Owner), $"seed {seed}: {NameOf(episode, secret.Owner)}'s other secret was passed on");
                }
            }
            Assert.Greater(others, 10);
        }

        [Test]
        public void UntilSomeonePassesItOnTheDayIsTheSameAsWithoutAnyOfThis()
        {
            int parted = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                (List<string> lines, float passed) Run(EpisodeData data)
                {
                    var episode = EpisodeStage.New(seed, data);
                    var lines = new List<string>();
                    float at = float.MaxValue;
                    episode.Sim.Conversations.LineSpoken += (_, who, __, line, ___, ____) => lines.Add($"{episode.Sim.Clock.GameMinutes} {who.Name}: {line}");
                    episode.Told += (who, _, __) => at = who != episode.Owner ? System.Math.Min(at, episode.Sim.Clock.GameMinutes) : at;
                    EpisodeStage.Play(episode, EpisodeChoice.Bury);
                    return (lines, at);
                }
                var with = Run(Talkative());
                var without = Run(Silent());
                parted += with.passed < float.MaxValue ? 1 : 0;
                bool Before(string line) => float.Parse(line.Split(' ')[0]) < with.passed;
                CollectionAssert.AreEqual(without.lines.Where(Before), with.lines.Where(Before), $"seed {seed}");
            }
            Assert.Greater(parted, 0);
        }

        // --- The player can follow it ---

        [Test]
        public void EveryTimeItIsPassedOnShowsInTheRoomAndInTheRecap()
        {
            int seen = 0;
            for (int seed = 1; seed <= 5; seed++)
                foreach (var choice in Choices)
                {
                    var episode = EpisodeStage.New(seed, Talkative());
                    var cards = Watch(episode);
                    var told = new List<(string, string)>();
                    var aloud = new List<(string, string, string)>();
                    episode.Told += (who, whom, line) =>
                    {
                        told.Add((who.Id, whom.Id));
                        Assert.AreEqual($"{CastNames.Of(who)} told {CastNames.Of(whom)}.", line);
                    };
                    episode.Sim.Secrets.Whispered += (who, whom, line) => aloud.Add((who.Id, whom.Id, line));
                    EpisodeStage.Play(episode, choice);
                    foreach (var telling in Passed(episode))
                    {
                        seen++;
                        CollectionAssert.Contains(told, (telling.From, telling.To), $"seed {seed}, {choice}: not in the room");
                        Assert.IsTrue(Lines.People.Single(p => p.id == telling.From).lines.Single(l => l.key == "pass_on").say.Any(say => aloud.Contains((telling.From, telling.To, say))), $"seed {seed}, {choice}: not said");
                        string line = $"{NameOf(episode, telling.From)} told {NameOf(episode, telling.To)} at {EpisodeData.Time(telling.Minutes)}.";
                        Assert.AreEqual(1, cards.Last().Lines.Count(l => l.Text.Contains(line)), $"seed {seed}, {choice}: \"{line}\" in " + string.Join(" | ", cards.Last().Lines.Select(l => l.Text)));
                    }
                    foreach (var card in cards.Where(c => c.Kind >= EpisodeCardKind.Moment))
                        AssertTraced(episode, card);
                }
            Assert.Greater(seen, 10);
        }

        [Test]
        public void TheChoiceCardSaysWhoHeardItFromWhomAndThatTheOwnerDoesNotKnow()
        {
            var episode = Leaked(1, out var teller, out var heard);
            Assert.AreEqual($"{CastNames.Of(teller)} knows. {CastNames.Of(heard)} heard it from {CastNames.Of(teller)}. {CastNames.Of(episode.Owner)} doesn't know that.", episode.Card.Lines[1].Text);
            string bury = episode.Card.Options[1].Body, warn = episode.Card.Options[2].Body;
            Assert.IsTrue(Says("bury_tells_heard", bury), bury);
            StringAssert.Contains($"tell {CastNames.Of(heard)}. {CastNames.Of(heard)} already knows.", bury);
            StringAssert.DoesNotContain($"decide it was {CastNames.Of(heard)}", warn, "blamed, and the owner has no idea they know");
        }

        [Test]
        public void TheCardSaysSomeoneMightTalkFromTheSameChance()
        {
            foreach (var (data, says) in new[] { (Talkative(), true), (Silent(), false) })
            {
                var episode = Still(1, data);
                EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
                var knows = Others(episode)[0];
                Confide(episode, episode.Tape.Secret, knows);
                AtChoice(episode);
                Assert.AreEqual(says, episode.Card.Options[1].Body.Contains($"{CastNames.Of(knows)} might tell someone."), episode.Card.Options[1].Body);
            }
        }

        [Test]
        public void TheHeadlineNamesTheOneWhoBroughtItOut()
        {
            var episode = Leaked(1, out var teller, out var heard);
            var cards = Watch(episode);
            episode.Answer((int)EpisodeChoice.Bury - 1);
            episode.Answer(0);
            var last = Others(episode).First(a => a != teller && a != heard);
            PassOn(episode, heard, last);
            Assert.IsTrue(episode.Tape.Secret.Exposed);
            ToWrap(episode);
            StringAssert.IsMatch($"^{CastNames.Of(heard)} told {CastNames.Of(last)} at \\d\\d:\\d\\d, and then it was out\\.$", cards.Last(c => c.Kind == EpisodeCardKind.Headline).Lines[1].Text);
        }

        // --- What the owner knows ---

        [Test]
        public void TheOwnerFindsOutFromSomeoneWhoHasHeardItAndGoesToTheOneWhoTalked([Values(1, 2, 3)] int seed)
        {
            var data = Asks(false);
            var episode = Leaked(seed, out var teller, out var heard, data);
            var said = new List<(string who, string line)>();
            episode.Sim.Conversations.LineSpoken += (_, who, __, line, ___, ____) => said.Add((who.Id, line));
            float trust = episode.Owner.Relationships.With(teller.Name).Trust;
            Assert.IsFalse(Knows(episode, teller));
            Choose(episode, EpisodeChoice.Bury);

            Assert.IsTrue(Knows(episode, teller));
            Assert.AreEqual(2, episode.Tape.Secret.Tellings.Count, "someone was told what they knew");
            Assert.Less(episode.Owner.Relationships.With(teller.Name).Trust, trust);
            Assert.AreEqual(1, episode.Records.Count(r => r.Kind == RecordKind.Memory && r.Who == episode.Owner && r.Other == teller && r.Memory.Kind == MemoryKind.LeakedMine));
            Assert.AreEqual(1, episode.Records.Count(r => r.Kind == RecordKind.Memory && r.Who == teller && r.Memory.Kind == MemoryKind.MyLeak));
            string Line(AgentSim who, string key) => Lines.People.Single(p => p.id == who.Id).lines.Single(l => l.key == key).say.Single().Replace("{teller}", CastNames.Of(teller)).Replace("{heard}", CastNames.Of(heard));
            var order = new[] { (heard, "heard"), (episode.Owner, "heard_reply"), (episode.Owner, "confront"), (teller, "confronted") }.Select(x => said.IndexOf((x.Item1.Id, Line(x.Item1, x.Item2)))).ToList();
            CollectionAssert.DoesNotContain(order, -1, string.Join(" | ", said));
            CollectionAssert.IsOrdered(order);
            Assert.AreEqual(EpisodeEnding.InAndFellOut, episode.Ending);
        }

        [Test]
        public void TheOwnerFollowsItBackToWhoeverTheyTold()
        {
            var data = Asks(false);
            data.warn.tellTries = 0; // the owner goes to nobody by themselves
            var episode = Leaked(1, out var first, out var second, data);
            var said = new List<(string who, string line)>();
            episode.Sim.Conversations.LineSpoken += (_, who, __, line, ___, ____) => said.Add((who.Id, line));
            episode.Answer((int)EpisodeChoice.Bury - 1);
            episode.Answer(0);
            var last = Others(episode).First(a => a != first && a != second);
            PassOn(episode, second, last);
            var sim = episode.Sim; // the last one runs into the owner
            var brain = sim.Brain;
            bool went = false;
            sim.Brain = agent =>
            {
                if (agent != last || went || episode.Phase != EpisodePhase.Evening)
                    return brain(agent);
                went = true;
                return Decision.TalkTo(episode.Owner);
            };
            ToWrap(episode);
            Assert.IsTrue(Knows(episode, second) && Knows(episode, first), string.Join(" | ", said));
            string Line(AgentSim who, string key, AgentSim teller, AgentSim heard) => Lines.People.Single(p => p.id == who.Id).lines.Single(l => l.key == key).say.Single().Replace("{teller}", CastNames.Of(teller)).Replace("{heard}", CastNames.Of(heard));
            var order = new[]
            {
                (last, Line(last, "heard_open", second, last)), (episode.Owner, Line(episode.Owner, "confront_heard", second, last)), (second, Line(second, "confront_heard_reply", first, second)),
                (episode.Owner, Line(episode.Owner, "confront", first, second)), (first, Line(first, "confronted", first, second)),
            }.Select(x => said.IndexOf((x.Item1.Id, x.Item2))).ToList();
            CollectionAssert.DoesNotContain(order, -1, string.Join(" | ", said));
            CollectionAssert.IsOrdered(order);
            Assert.AreEqual(1, said.Count(x => x.who == episode.Owner.Id && x.line == Line(episode.Owner, "confront", first, second)));
        }

        [Test]
        public void TheOwnerDoesNotAskWhoToldThemIfThatHasComeOut()
        {
            var data = Asks(false);
            data.warn.tellTries = 0; // the owner goes to nobody by themselves
            var episode = Leaked(1, out var first, out var second, data);
            var said = new List<(string who, string line)>();
            episode.Sim.Conversations.LineSpoken += (_, who, __, line, ___, ____) => said.Add((who.Id, line));
            List<string> Says(AgentSim who, string key) => Lines.People.Single(p => p.id == who.Id).lines.Single(l => l.key == key).say.ToList();
            var sim = episode.Sim;
            var brain = sim.Brain;
            AgentSim goes = second; // until they have told the owner
            sim.Brain = agent =>
            {
                bool done = Knows(episode, goes == second ? first : second);
                return agent != goes || done || episode.Phase != EpisodePhase.Evening ? brain(agent) : Decision.TalkTo(episode.Owner);
            };
            episode.Answer((int)EpisodeChoice.Bury - 1);
            episode.Answer(0);
            EpisodeStage.Until(episode, () => said.Any(x => x.who == first.Id && Says(first, "confronted").Contains(x.line)), "the owner asks the first");
            var last = Others(episode).First(a => a != first && a != second);
            PassOn(episode, second, last);
            goes = last;
            ToWrap(episode);
            Assert.IsTrue(Knows(episode, second), string.Join(" | ", said));
            int told = said.IndexOf((second.Id, Says(second, "accused_talked").Single().Replace("{heard}", CastNames.Of(last))));
            Assert.Greater(told, 0, string.Join(" | ", said));
            Assert.AreEqual(episode.Owner.Id, said[told - 1].who);
            Assert.AreEqual(Says(episode.Owner, "confront_known").Single().Replace("{heard}", CastNames.Of(last)), said[told - 1].line);
            CollectionAssert.DoesNotContain(said, (episode.Owner.Id, Says(episode.Owner, "confront_heard").Single().Replace("{heard}", CastNames.Of(last))));
        }

        [Test]
        public void LettingItOutIsOneThingToBeAshamedOf([Values(true, false)] bool facedFirst)
        {
            var episode = Leaked(1, out var teller, out var heard, Asks(false));
            var cards = Watch(episode);
            AgentSim talked = teller, goes = heard; // and tells the owner, whoever else has heard by then
            var brain = episode.Sim.Brain;
            episode.Sim.Brain = agent => agent != goes || Knows(episode, talked) || episode.Phase != EpisodePhase.Evening ? brain(agent) : Decision.TalkTo(episode.Owner);
            episode.Answer((int)EpisodeChoice.Bury - 1);
            episode.Answer(0);
            List<EpisodeRecord> Ashamed() => episode.Records.Where(r => r.Kind == RecordKind.Memory && r.Who == talked && r.Memory.Kind == MemoryKind.MyLeak).ToList();
            if (facedFirst)
                EpisodeStage.Until(episode, () => Ashamed().Count == 1, "faced about it");
            PassOn(episode, heard, Others(episode).First(a => a != teller && a != heard));
            Assert.IsTrue(episode.Tape.Secret.Exposed);
            if (!facedFirst)
                talked.Memories.Fade(float.MaxValue); // as hours later, with a lot going on
            bool faced = facedFirst;
            string line = Lines.People.Single(p => p.id == teller.Id).lines.Single(l => l.key == "confronted").say.Single();
            episode.Sim.Conversations.LineSpoken += (_, who, __, text, ___, ____) => faced |= who == teller && text == line;
            ToWrap(episode);
            Assert.IsTrue(faced);
            var counted = cards.Last(c => c.Kind == EpisodeCardKind.Headline).Lines[0].From.Where(Ashamed().Contains).ToList();
            Assert.AreEqual(1, counted.Count, "the ending counts it twice");
            Assert.AreEqual(Ashamed().Min(r => r.Amount), counted[0].Amount, "and by what it weighed most");
            if (!facedFirst)
                Assert.AreEqual(1, Ashamed().Count);
        }

        [Test]
        public void WhoPassedItOnIsNamedWhenItWasOutBeforeTheChoice()
        {
            var data = Silent(Asks(false));
            data.call.second = data.choice; // nobody is sent again, so it is this one or nothing
            var episode = Still(1, data);
            var cards = Watch(episode);
            EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
            var others = Others(episode).Where(a => a.Id != episode.Tape.Secret.About).ToList();
            Confide(episode, episode.Tape.Secret, others[0]);
            PassOn(episode, others[0], others[1]);
            Confide(episode, episode.Tape.Secret, others[2]);
            AtChoice(episode);
            Assert.IsTrue(episode.WasKnown);
            Assert.AreEqual($"It's out already. {CastNames.Of(others[0])} told {CastNames.Of(others[1])}.", episode.Card.Lines[1].Text);
            Choose(episode, EpisodeChoice.Bury);
            string line = cards.Last().Lines[1].Text;
            StringAssert.StartsWith("It was out by ", line);
            StringAssert.Contains($"when {CastNames.Of(others[2])} heard it from {CastNames.Of(episode.Owner)}. {CastNames.Of(others[0])} told {CastNames.Of(others[1])} at ", line);
            AssertTraced(episode, cards.Last());
        }

        [Test]
        public void TheRecapNamesEveryoneWhoKnewAtTheChoice()
        {
            var episode = Leaked(1, out var teller, out var heard);
            var cards = Watch(episode);
            Choose(episode, EpisodeChoice.Bury);
            StringAssert.IsMatch($"^By 15:00, {CastNames.Of(teller)} and {CastNames.Of(heard)} knew\\. {CastNames.Of(teller)} told {CastNames.Of(heard)} at \\d\\d:\\d\\d\\.$", cards.Last().Lines[1].Text);
        }

        [Test]
        public void ItGettingOutDoesNotTellTheOwnerWho()
        {
            var data = Asks(false);
            data.warn.tellTries = 0; // the owner goes to nobody
            data.spread.letsOn = 0f;
            var episode = Leaked(1, out var teller, out var heard, data);
            var cards = Watch(episode);
            episode.Answer((int)EpisodeChoice.Bury - 1);
            episode.Answer(0);
            PassOn(episode, heard, Others(episode).First(a => a != teller && a != heard));
            Assert.IsTrue(episode.Tape.Secret.Exposed);
            foreach (var other in Others(episode))
                foreach (var kind in new[] { MemoryKind.LeakedMine, MemoryKind.KeptMine })
                    Assert.IsEmpty(Of(episode.Owner, other, kind));
            Assert.IsNotEmpty(Of(teller, episode.Owner, MemoryKind.MyLeak));
            ToWrap(episode);
            Assert.IsTrue(cards.Last().Lines.Any(l => Says("came_unknown", l.Text)), string.Join(" | ", cards.Last().Lines.Select(l => l.Text)));
        }

        [Test]
        public void HearingItSecondHandHurtsAndIsNotFallingOut()
        {
            var data = Asks(false);
            data.warn.tellTries = 0;
            data.spread.letsOn = 0f;
            var episode = Leaked(1, out var teller, out var heard, data);
            episode.Answer((int)EpisodeChoice.Bury - 1);
            episode.Answer(0);
            var last = Others(episode).First(a => a != teller && a != heard);
            Confide(episode, episode.Tape.Secret, last); // who keeps it, and stands by the owner
            Assert.IsNotEmpty(Of(heard, episode.Owner, MemoryKind.HidFromMe));
            ToWrap(episode);
            Assert.AreEqual(EpisodeEnding.OutAndStoodBy, episode.Ending, "one ashamed, one for the owner, and one who only heard");
        }

        [Test]
        public void SomeoneBlamedWhoDidTalkSaysSo()
        {
            var episode = Leaked(1, out var teller, out var heard, Answers(WarnAnswer.Blame));
            string admits = null;
            episode.Sim.Conversations.LineSpoken += (_, who, __, line, ___, ____) =>
            {
                if (who == teller && Lines.People.Single(p => p.id == who.Id).lines.Single(l => l.key == "accused_talked").say.Single().Replace("{heard}", CastNames.Of(heard)) == line)
                    admits = line;
            };
            Choose(episode, EpisodeChoice.Warn);
            Assert.IsNotNull(admits);
            Assert.IsTrue(Knows(episode, teller));
            Assert.IsFalse(Knows(episode, heard));
        }

        [Test]
        public void AMoveThatGotSomeoneTalkingIsInTheRecap()
        {
            int turned = 0;
            for (int seed = 1; seed <= 12 && turned == 0; seed++)
            {
                var data = Asks(false);
                data.spread.chance = 0.02f; // next to nothing, until a rumour makes it nearly certain
                data.spread.perMove = -100f;
                data.spread.mostUrge = 1000f;
                data.spread.leastTrust = -1f;
                var episode = EpisodeStage.New(seed, data);
                EpisodeStage.Until(episode, () => EpisodeStage.AtChoice(episode) || (episode.Tape != null && episode.Tape.Secret.Tellings.Count > 0), "someone who knows");
                if (EpisodeStage.AtChoice(episode))
                    continue;
                var knows = episode.Sim.Agents.Single(a => a.Id == episode.Tape.Secret.Tellings[0].To);
                episode.Sim.Producer.Issue(ProducerMove.PlantRumour, knows, episode.Owner);
                var cards = Watch(episode);
                EpisodeStage.Play(episode, EpisodeChoice.Bury);
                bool tipped = episode.Records.Any(r => r.Kind == RecordKind.Tipped && r.Tip == Tip.Talked && episode.Tape.Secret.PassedOnBy(r.Who.Id));
                Assert.AreEqual(tipped, cards.Last().Lines.Any(l => Says("tipped_talked", l.Text)));
                turned += tipped ? 1 : 0;
            }
            Assert.Greater(turned, 0);
        }

        [Test]
        public void AMoveThatGotAnEarlierTapeTalkedAboutIsNotInTheRecapOfThisOne()
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            int tried = 0;
            for (int seed = 1; seed <= 12 && tried == 0; seed++)
            {
                var episode = Still(seed, Silent(Asks(false)));
                EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
                var first = episode.Tape.Secret;
                var others = Others(episode).Where(a => a.Id != first.About).ToList();
                AgentSim teller = others[0], about = episode.Owner;
                Confide(episode, first, teller);
                episode.Sim.Producer.Issue(ProducerMove.PlantRumour, teller, about);
                EpisodeStage.Until(episode, () => episode.Desk.Deeds.Last().Outcome != ProducerOutcome.Waiting, "the rumour"); // the owner is still in the booth
                var memory = teller.Memories.All.LastOrDefault(m => m.Kind == MemoryKind.ProducerRumour);
                if (memory == null)
                    continue; // they did not buy it
                PassOn(episode, teller, others[1]);
                var fallout = typeof(Episode).GetProperty("Fallout", hidden).GetValue(episode);
                fallout.GetType().GetMethod("RecordTip", hidden).Invoke(fallout, new object[] { Tip.Talked, teller, others[1], memory });
                Confide(episode, first, others[2]);
                EpisodeStage.Until(episode, () => episode.Tape != null && episode.Tape.Secret != first, "another tape");
                var now = episode.Tape.Secret;
                if (teller.Id == now.Owner || teller.Id == now.About)
                    continue;
                tried++;
                Confide(episode, now, teller);
                PassOn(episode, teller, episode.Sim.Agents.First(a => a != teller && a.Id != now.Owner && a.Id != now.About));
                var cards = Watch(episode);
                AtChoice(episode);
                Choose(episode, EpisodeChoice.Bury);
                Assert.IsTrue(cards.Last().Lines.Any(l => Says("move_rumour_worked", l.Text) || Says("move_rumour_passed", l.Text)), "the move is not in the recap: " + string.Join(" | ", cards.Last().Lines.Select(l => l.Text)));
                Assert.IsFalse(cards.Last().Lines.Any(l => Says("tipped_talked", l.Text)), $"seed {seed}");
            }
            Assert.AreEqual(1, tried);
        }

        [Test]
        public void FreePlayAfterAnEpisodeHasItsOwnRulesBack()
        {
            var episode = Leaked(1, out _, out _);
            Choose(episode, EpisodeChoice.Bury);
            episode.KeepWatching();
            foreach (string field in new[] { "HasUnknownTeller", "WasTold" })
                Assert.IsNull(typeof(Secrets).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(episode.Sim.Secrets), field);
        }
    }
}
