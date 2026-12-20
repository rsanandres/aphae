using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>One episode: how it gets its tape, what each choice does, which ending that makes, and that the cards say only what happened.</summary>
    public class EpisodeTests
    {
        static readonly EpisodeChoice[] Choices = { EpisodeChoice.Air, EpisodeChoice.Bury, EpisodeChoice.Warn };

        // --- Setting the scene ---

        /// <summary>A desk that shows what was set on it and when, and has no moves on it.</summary>
        sealed class Desk : IProducerDesk
        {
            readonly Dictionary<string, float> _trust = new Dictionary<string, float>();
            public float TrustOf(AgentSim agent) => _trust.TryGetValue(agent.Id, out float trust) ? trust : 50f;
            public void SetTrust(AgentSim agent, float value) => _trust[agent.Id] = Mathf.Clamp(value, 0f, 100f);
            public int MovesLeft => 2;
            public IReadOnlyList<ProducerNote> Deeds { get; } = new ProducerNote[0];
        }

        /// <summary>Five people who decide nothing by themselves, so that all that happens is the episode's doing.</summary>
        internal static Episode Still(int seed, EpisodeData data = null, IProducerDesk desk = null)
        {
            var sim = EpisodeStage.Set(seed);
            sim.EarlySocialHook = false;
            sim.Brain = _ => Decision.Idle;
            return new Episode(sim, data, desk);
        }

        internal static Episode AtChoice(Episode episode)
        {
            EpisodeStage.Until(episode, () => EpisodeStage.AtChoice(episode), "the choice");
            return episode;
        }

        internal static Episode ToWrap(Episode episode)
        {
            EpisodeStage.Until(episode, () => EpisodeStage.AtWrap(episode), "the wrap");
            return episode;
        }

        internal static void Confide(Episode episode, Secret secret, AgentSim to) =>
            Assert.IsTrue((bool)typeof(Secrets).GetMethod("Confide", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(episode.Sim.Secrets, new object[] { secret, episode.Sim.Agents.Single(a => a.Id == secret.Owner), to, null }));

        internal static List<AgentSim> Others(Episode episode) => episode.Sim.Agents.Where(a => a != episode.Owner).ToList();
        static float Trust(AgentSim from, AgentSim to) => from.Relationships.With(to.Name).Trust;

        static EpisodeData Kind(float chance)
        {
            var data = EpisodeData.Load();
            data.air.kindLeast = data.air.kindMost = data.known.air.kindLeast = data.known.air.kindMost = chance;
            return data;
        }

        internal static EpisodeData Asks(bool someone)
        {
            var data = EpisodeData.Load();
            data.bury.askChance = someone ? 1f : 0f;
            data.bury.askPerDistrust = 0f;
            return data;
        }

        internal static EpisodeData Answers(WarnAnswer answer)
        {
            var data = EpisodeData.Load();
            foreach (var (which, weight) in new[] { (WarnAnswer.Tell, data.warn.tell), (WarnAnswer.Blame, data.warn.blame), (WarnAnswer.Quiet, data.warn.quiet) })
            {
                weight.perNeuroticism = weight.perProducerTrust = weight.someoneKnows = weight.nobodyKnows = 0f;
                weight.start = which == answer ? 1000f : 0f;
            }
            return data;
        }

        /// <summary>At the choice about a secret that had already got out, its owner having told three people themselves.</summary>
        internal static Episode Known(int seed, EpisodeData data = null)
        {
            data = data ?? EpisodeData.Load();
            data.call.second = data.choice; // nobody is sent again, so it is this one or nothing
            var episode = Still(seed, data);
            EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
            var secret = episode.Tape.Secret;
            foreach (var other in Others(episode).Take(3))
                Confide(episode, secret, other);
            Assert.IsTrue(secret.Exposed);
            AtChoice(episode);
            Assert.AreSame(secret, episode.Tape.Secret);
            return episode;
        }

        // --- The words on a card, matched against the data ---

        internal static readonly EpisodeWords Lines = EpisodeWords.Load(1);

        internal static bool Says(string key, string text) => Lines.Shared.Single(e => e.key == key).say.Any(template =>
            Regex.IsMatch(text, "(^|\\. |\\? )" + Regex.Replace(Regex.Escape(template), @"\\\{[^}]+}", "[\\w:, ]+?") + "($| )"));

        static IEnumerable<string> Everything(EpisodeCard card) =>
            new[] { card.Heading, card.Small }.Concat(card.Lines.Select(l => l.Text)).Concat(card.People.Select(l => l.Text)).Concat(card.Options.SelectMany(o => new[] { o.Label, o.Body }));

        internal static List<EpisodeCard> Watch(Episode episode)
        {
            var cards = new List<EpisodeCard>();
            if (episode.Card != null)
                cards.Add(episode.Card);
            episode.CardChanged += () => { if (episode.Card != null) cards.Add(episode.Card); };
            return cards;
        }

        // --- The opening ---

        [Test]
        public void OpensOnTheTitleAndThenEachPersonWhileTheClockIsHeld()
        {
            var episode = EpisodeStage.New(3);
            Assert.AreEqual(EpisodeCardKind.Title, episode.Card.Kind);
            StringAssert.Contains("You are the producer", episode.Card.Lines[0].Text);
            StringAssert.Contains(episode.Data.end, episode.Card.Lines[0].Text);
            var seen = new List<string>();
            for (int i = 0; episode.Card != null; i++)
            {
                for (int frame = 0; frame < 30; frame++)
                    episode.Advance(0.1f);
                Assert.AreEqual(0, episode.Steps, "time passed behind a card");
                Assert.IsTrue(episode.Sim.Clock.IsPaused);
                if (episode.Card.Kind == EpisodeCardKind.Intro)
                    seen.Add(episode.Card.Who.Id);
                episode.Answer(0);
            }
            CollectionAssert.AreEquivalent(PersonalityProfile.CastIds, seen);
            Assert.AreEqual("08:00", episode.Sim.Clock.TimeString);
            episode.Advance(0.1f);
            Assert.Greater(episode.Steps, 0);
        }

        [Test]
        public void SkippingTheOpeningChangesNothingThatHappens()
        {
            string Run(bool skip)
            {
                var episode = EpisodeStage.New(5);
                if (skip)
                    episode.SkipOpening();
                return Facts(EpisodeStage.Play(episode, EpisodeChoice.Bury));
            }
            Assert.AreEqual(Run(false), Run(true));
        }

        [Test]
        public void TheSeedMovesTheCastAroundAndTheSetItselfStaysAsWritten()
        {
            var set = PlayableSetDefinition.Load("studio");
            var written = set.spawns.Select(s => (s.id, s.col, s.row)).ToList();
            var orders = new HashSet<string>();
            for (int seed = 1; seed <= 10; seed++)
            {
                var sim = Episode.Stage(set, seed);
                CollectionAssert.AreEquivalent(PersonalityProfile.CastIds, sim.Agents.Select(a => a.Id));
                CollectionAssert.AreEquivalent(written.Select(s => set.CellToSim(s.col, s.row)), sim.Agents.Select(a => a.Position));
                orders.Add(string.Join(" ", sim.Agents.Select(a => a.Id + a.Position)));
                CollectionAssert.AreEqual(written, set.spawns.Select(s => (s.id, s.col, s.row)));
            }
            Assert.AreEqual(10, orders.Count);
        }

        // --- Getting a tape ---

        [Test]
        public void ANaturalConfessionIsUsedAndNobodyIsSent()
        {
            var episode = AtChoice(EpisodeStage.New(1));
            var first = episode.Sim.Secrets.Admissions.First(a => a.Secret != null);
            Assert.AreSame(first, episode.Tape);
            Assert.AreEqual(0, episode.TimesSent);
            Assert.IsFalse(episode.TapeWasSent);
            Assert.AreEqual("15:00", episode.Sim.Clock.TimeString);
        }

        [Test]
        public void WhenNobodyGoesSomebodyIsSentAtHalfPastTen([Values(1, 2, 3)] int seed)
        {
            var episode = Still(seed);
            EpisodeStage.Until(episode, () => episode.TimesSent > 0, "someone sent");
            Assert.AreEqual("10:30", episode.Sim.Clock.TimeString);
            EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
            Assert.Less(episode.Tape.Minutes, EpisodeData.Minutes("11:30"));
            Assert.IsNotNull(episode.Tape.Secret);
            AtChoice(episode);
            Assert.IsTrue(episode.TapeWasSent);
            ToWrapWith(episode, EpisodeChoice.Bury);
            Assert.IsTrue(episode.Card.Lines.Any(l => Says("wrap_tape_sent", l.Text)));
        }

        static void ToWrapWith(Episode episode, EpisodeChoice choice)
        {
            episode.Answer((int)choice - 1);
            ToWrap(episode);
        }

        [Test]
        public void SomeoneSentAwayFromTheBoothIsTriedAgainAfterTheOthers()
        {
            var episode = Still(4);
            var sent = new List<AgentSim>();
            for (int i = 0; i < 3; i++)
            {
                int before = episode.TimesSent;
                EpisodeStage.Until(episode, () => episode.TimesSent > before, "someone sent");
                var who = episode.Records.Last(r => r.Kind == RecordKind.Sent).Who;
                sent.Add(who);
                who.Execute(Decision.Idle); // thinks better of it on the way
            }
            Assert.AreEqual(3, sent.Distinct().Count(), "the same person was sent again before the others had a turn");
            EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
        }

        [Test]
        public void ACallWaitsForWhoeverIsBusyInFrontOfTheBooth([Values(1, 2, 3)] int seed)
        {
            var episode = Still(seed);
            var sim = episode.Sim;
            var booth = sim.Office.Objects.First(o => o.Type == OfficeObject.ConfessionBooth);
            EpisodeStage.Until(episode, () => sim.Clock.TimeString == "10:28", "just before the call");
            AgentSim a = sim.Agents[0], b = sim.Agents[1];
            a.Position = booth.UsePoint;
            b.Position = booth.UsePoint + new Vector2(6f, 0f);
            a.Execute(Decision.TalkTo(b));
            EpisodeStage.Until(episode, () => a.State == AgentState.Talking, "the talk");
            Assert.IsTrue(BoothPrivacy.AreaOf(booth).Contains(a.Position), "they are not in the way");
            EpisodeStage.Until(episode, () => episode.TimesSent > 0 || a.State != AgentState.Talking, "the end of the talk");
            Assert.AreEqual(0, episode.TimesSent, "someone was sent into the middle of a talk");
            Assert.GreaterOrEqual(sim.Clock.GameMinutes, EpisodeData.Minutes("10:40"));
            Assert.AreEqual(1, sim.Conversations.CompletedCount, "the talk was cut short");
            EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
            Assert.AreEqual(1, episode.TimesSent);
        }

        [Test]
        public void IfTheTapeGetsOutOneMorePersonIsSentInTimeForTheChoice()
        {
            var episode = Still(6);
            EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
            var first = episode.Tape.Secret;
            foreach (var other in Others(episode).Take(3))
                Confide(episode, first, other);
            AtChoice(episode);
            Assert.IsTrue(episode.SentAgain);
            Assert.AreNotSame(first, episode.Tape.Secret);
            Assert.IsFalse(episode.WasKnown);
            Assert.AreEqual("15:00", episode.Sim.Clock.TimeString);
        }

        [Test]
        public void WithNoBoothToGoToThereIsStillAnEndingAndNoChoice()
        {
            var episode = new Episode(SecretStage.Five(1, booth: false));
            ToWrap(episode);
            Assert.AreEqual(EpisodeEnding.NoTape, episode.Ending);
            Assert.AreEqual(EpisodeChoice.None, episode.Choice);
            AssertTraced(episode, episode.Card);
        }

        // Nobody goes by themselves, and the first call is so late that it ends after 20:00.
        static Episode LateCall(float grace)
        {
            var data = EpisodeData.Load();
            data.call.first = "19:52";
            data.call.grace = grace;
            return Still(1, data);
        }

        [Test]
        public void AConfessionUnderWayAtTheLatestTimeStillMakesATape()
        {
            var episode = AtChoice(LateCall(EpisodeData.Load().call.grace));
            Assert.That(episode.Tape.Minutes, Is.InRange(EpisodeData.Minutes("20:00"), EpisodeData.Minutes("20:15")), "it was not late enough to tell");
            ToWrapWith(episode, EpisodeChoice.Air);
            Assert.AreNotEqual(EpisodeEnding.NoTape, episode.Ending);
            AssertTraced(episode, episode.Card);
        }

        [Test]
        public void ASecretToldTooLateForATapeIsNotCalledNoSecret()
        {
            var episode = LateCall(0f);
            var cards = Watch(episode);
            ToWrap(episode);
            Assert.AreEqual(EpisodeEnding.NoTape, episode.Ending);
            Assert.IsNotEmpty(episode.Sim.Secrets.Admissions, "nobody told it anything after all");
            Assert.IsTrue(Says("wrap_late", episode.Card.Lines[0].Text), episode.Card.Lines[0].Text);
            Assert.IsTrue(Says("headline_late", cards.Last(c => c.Kind == EpisodeCardKind.Headline).Heading));
            AssertTraced(episode, episode.Card);
        }

        [Test]
        public void RunsInAnotherRoomThatHasABooth()
        {
            var episode = new Episode(SecretStage.Five(2));
            EpisodeStage.Play(episode, EpisodeChoice.Air);
            Assert.IsNotNull(episode.Tape);
        }

        // --- What each choice does ---

        [Test]
        public void AiringTellsEverybodyAtOnceAndCostsTheOwnersTrust([Values(0f, 1f)] float kind)
        {
            var desk = new Desk();
            var episode = AtChoice(Still(1, Kind(kind), desk));
            var owner = episode.Owner;
            var before = Others(episode).ToDictionary(o => o, o => Trust(owner, o));
            episode.Answer(0);
            Assert.AreEqual(EpisodeCardKind.Exchange, episode.Card.Kind);
            var secret = episode.Tape.Secret;
            Assert.IsTrue(secret.Exposed);
            Assert.AreEqual(25f, desk.TrustOf(owner), 0.01f);
            foreach (var other in Others(episode))
            {
                Assert.IsTrue(secret.KnownBy(other.Id));
                var mine = owner.Memories.All.Single(m => m.Who == other.Id && m.Over == secret);
                var theirs = other.Memories.All.Single(m => m.Who == owner.Id && m.Over == secret && (m.Kind == MemoryKind.StoodByThem || m.Kind == MemoryKind.WentOffThem));
                Assert.AreEqual(kind > 0f ? (MemoryKind.StoodByMe, 4f) : (MemoryKind.TurnedOnMe, -5f), (mine.Kind, mine.Strength));
                Assert.AreEqual(kind > 0f ? 4f : -3f, theirs.Strength);
                Assert.AreEqual(Mathf.Clamp(before[other] + (kind > 0f ? 5f : -10f), 0f, 100f), Trust(owner, other), 0.01f);
            }
            ToWrap(episode);
            Assert.AreEqual(kind > 0f ? EpisodeEnding.OutAndStoodBy : EpisodeEnding.OutAndAlone, episode.Ending);
            Assert.IsTrue(secret.Tellings.All(t => t.From == Secret.Tape));
        }

        [Test]
        public void WhoeverHadKeptItGetsTheCreditWhenItAirs()
        {
            var episode = AtChoice(Still(2, Kind(1f)));
            var told = Others(episode)[0];
            Confide(episode, episode.Tape.Secret, told);
            episode.Answer(0);
            Assert.IsTrue(episode.Owner.Memories.All.Any(m => m.Kind == MemoryKind.KeptMine && m.Who == told.Id));
            Assert.AreEqual(1, episode.Tape.Secret.Tellings.Count(t => t.To == told.Id), "told twice");
        }

        [Test]
        public void BuryingIsSaidToTheOwnerAndOnlyThenCountsForAnything()
        {
            var desk = new Desk();
            var episode = AtChoice(Still(1, Asks(false), desk));
            float whenSaid = -1f;
            episode.CardChanged += () =>
            {
                if (episode.Card?.Kind == EpisodeCardKind.Exchange)
                    whenSaid = desk.TrustOf(episode.Owner);
            };
            Assert.AreEqual(50f, desk.TrustOf(episode.Owner));
            Assert.IsFalse(episode.Records.Any(r => r.Kind == RecordKind.ProducerTrust));
            episode.Answer(1);
            Assert.AreEqual(60f, whenSaid);
            Assert.IsTrue(Says("say_bury", episode.Card.Lines[0].Text));
            Assert.AreSame(episode.Owner, episode.Card.Lines[1].Who);
            Assert.AreEqual(1, episode.Records.Count(r => r.Kind == RecordKind.ProducerTrust));
            Assert.IsEmpty(episode.Tape.Secret.Tellings);
        }

        [Test]
        public void ABuriedTapeIsToldToOneMorePersonByItsOwner()
        {
            var episode = AtChoice(Still(1, Asks(false)));
            var owner = episode.Owner;
            var most = Others(episode).OrderByDescending(o => Trust(owner, o)).First();
            ToWrapWith(episode, EpisodeChoice.Bury);
            var telling = episode.Tape.Secret.Tellings.Single();
            Assert.AreEqual((owner.Id, most.Id), (telling.From, telling.To));
            Assert.AreEqual(EpisodeEnding.InAndFine, episode.Ending);
        }

        [Test]
        public void ABuriedTapeTwoPeopleKnewAlreadyGetsOutThroughItsOwner()
        {
            var episode = Still(1, Asks(false));
            EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
            foreach (var other in Others(episode).Take(2))
                Confide(episode, episode.Tape.Secret, other);
            AtChoice(episode);
            Assert.IsTrue(Says("bury_tells_last", episode.Card.Options[1].Body), episode.Card.Options[1].Body);
            var cards = Watch(episode);
            ToWrapWith(episode, EpisodeChoice.Bury);
            Assert.IsTrue(episode.Tape.Secret.Exposed);
            Assert.AreEqual(EpisodeEnding.OutAndStoodBy, episode.Ending);
            Assert.IsTrue(Says("out_by_owner", cards.Single(c => c.Kind == EpisodeCardKind.Headline).Lines[1].Text));
        }

        [Test]
        public void SomeoneWhoAsksAboutTheGapThinksLessOfTheOwnerAndOfYou()
        {
            var desk = new Desk();
            var episode = Still(1, Asks(true), desk);
            AtChoice(episode);
            var next = Others(episode).OrderByDescending(o => Trust(episode.Owner, o)).First();
            var least = Others(episode).First(o => o != next);
            desk.SetTrust(least, 20f);
            ToWrapWith(episode, EpisodeChoice.Bury);
            var memory = least.Memories.All.Single(m => m.Kind == MemoryKind.DodgedMe);
            Assert.AreEqual((episode.Owner.Id, -3f), (memory.Who, memory.Strength));
            Assert.AreEqual(10f, desk.TrustOf(least), 0.01f);
            Assert.AreEqual(EpisodeEnding.InAndFellOut, episode.Ending);
            Assert.IsFalse(episode.Tape.Secret.KnownBy(least.Id));
        }

        [Test]
        public void AWarnedOwnerCanTellThemAllThemselves()
        {
            var desk = new Desk();
            var episode = AtChoice(Still(1, Answers(WarnAnswer.Tell), desk));
            ToWrapWith(episode, EpisodeChoice.Warn);
            var secret = episode.Tape.Secret;
            Assert.AreEqual(3, secret.Tellings.Count);
            Assert.IsTrue(secret.Tellings.All(t => t.From == episode.Owner.Id));
            Assert.AreEqual(3, secret.Tellings.Select(t => t.Minutes).Distinct().Count(), "one real talk at a time");
            Assert.AreEqual(55f, desk.TrustOf(episode.Owner), 0.01f);
            Assert.AreEqual(EpisodeEnding.OutAndStoodBy, episode.Ending);
        }

        [Test]
        public void AWarnedOwnerWhoIsInterruptedStopsShort()
        {
            var data = Answers(WarnAnswer.Tell);
            data.warn.talksUntil = 60f;
            var episode = AtChoice(Still(1, data));
            ToWrapWith(episode, EpisodeChoice.Warn);
            Assert.IsFalse(episode.Tape.Secret.Exposed);
            Assert.That(episode.Tape.Secret.Tellings.Count, Is.InRange(1, 2));
            Assert.AreEqual(EpisodeEnding.InAndFine, episode.Ending);
        }

        [Test]
        public void AWarnedOwnerCanBlameSomeone()
        {
            var desk = new Desk();
            var episode = Still(1, Answers(WarnAnswer.Blame), desk);
            EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
            var knows = Others(episode)[2];
            Confide(episode, episode.Tape.Secret, knows);
            AtChoice(episode);
            var owner = episode.Owner;
            float mine = Trust(owner, knows), theirs = Trust(knows, owner);
            ToWrapWith(episode, EpisodeChoice.Warn);
            Assert.AreEqual((knows.Id, -5f), owner.Memories.All.Where(m => m.Kind == MemoryKind.BlamedThem).Select(m => (m.Who, m.Strength)).Single());
            Assert.AreEqual((owner.Id, -5f), knows.Memories.All.Where(m => m.Kind == MemoryKind.BlamedMe).Select(m => (m.Who, m.Strength)).Single());
            Assert.AreEqual(2, episode.Records.Count(r => r.Kind == RecordKind.Trust && r.Amount == -10f), $"{mine} {theirs}");
            Assert.AreEqual(45f, desk.TrustOf(owner), 0.01f);
            Assert.AreEqual(EpisodeEnding.InAndFellOut, episode.Ending);
        }

        [Test]
        public void SomeoneBlamedForNothingDoesNotKnowWhatItIsAbout()
        {
            for (int seed = 1; seed <= 5; seed++)
            {
                var episode = AtChoice(Still(seed, Answers(WarnAnswer.Blame)));
                string answer = null;
                episode.Sim.Conversations.LineSpoken += (_, who, __, line, ___, ____) => { if (who != episode.Owner) answer = line; };
                ToWrapWith(episode, EpisodeChoice.Warn);
                var blamed = episode.Records.Single(r => r.Memory?.Kind == MemoryKind.BlamedThem).Other;
                CollectionAssert.Contains(Lines.People.Single(p => p.id == blamed.Id).lines.Single(l => l.key == "accused").say, answer);
            }
        }

        [Test]
        public void AWarnedOwnerCanGoQuiet()
        {
            var desk = new Desk();
            var episode = AtChoice(EpisodeStage.New(1, Answers(WarnAnswer.Quiet), desk));
            var owner = episode.Owner;
            int talks = 0, booth = 0;
            float until = episode.ChoiceMinutes; // not chosen yet
            episode.Sim.Conversations.Started += talk => { if ((talk.A == owner || talk.B == owner) && episode.Sim.Clock.GameMinutes < until) talks++; };
            episode.Sim.InteractionStarted += (who, obj) => { if (who == owner && obj.Type == OfficeObject.ConfessionBooth && episode.Sim.Clock.GameMinutes < until) booth++; };
            until = episode.Sim.Clock.GameMinutes + 120f;
            episode.Answer(2);
            EpisodeStage.Until(episode, () => episode.Sim.Clock.GameMinutes >= until - 1f, "five o'clock");
            Assert.IsTrue(owner.KeepsToThemselves);
            Assert.AreEqual((0, 0), (talks, booth));
            ToWrap(episode);
            Assert.IsFalse(owner.KeepsToThemselves);
            Assert.AreEqual(35f, desk.TrustOf(owner), 0.01f);
            Assert.AreEqual(EpisodeEnding.InAndFine, ToEndingOfStillQuiet());
        }

        static EpisodeEnding ToEndingOfStillQuiet()
        {
            var episode = AtChoice(Still(1, Answers(WarnAnswer.Quiet)));
            ToWrapWith(episode, EpisodeChoice.Warn);
            return episode.Ending;
        }

        // --- A secret that is out already ---

        [Test]
        public void AKnownSecretGetsItsOwnCardAndNobodyLearnsItTwice()
        {
            foreach (var (choice, data) in new[]
            {
                (EpisodeChoice.Air, Kind(1f)), (EpisodeChoice.Air, Kind(0f)), (EpisodeChoice.Bury, Asks(true)),
                (EpisodeChoice.Warn, Answers(WarnAnswer.Tell)), (EpisodeChoice.Warn, Answers(WarnAnswer.Blame)), (EpisodeChoice.Warn, Answers(WarnAnswer.Quiet)),
            })
            {
                var episode = Known(3, data);
                Assert.IsTrue(episode.WasKnown);
                var cards = Watch(episode);
                ToWrapWith(episode, choice);
                var ask = cards[0];
                Assert.IsTrue(Says("known_choice_heading", ask.Heading));
                Assert.IsTrue(Says("known_by_owner", ask.Lines[1].Text));
                foreach (var (option, key) in ask.Options.Zip(new[] { "known_air", "known_bury", "known_warn" }, (o, k) => (o, k)))
                {
                    Assert.IsTrue(Says(key + "_label", option.Label), option.Label);
                    Assert.IsTrue(Says(key + "_body", option.Body), option.Body);
                }
                foreach (string text in cards.SelectMany(Everything))
                {
                    foreach (string hidden in new[] { "knows_nobody", "knows_one", "knows_some", "air_body", "bury_body", "warn_body", "bury_tells", "warn_tell_probably", "warn_tell_might",
                        "headline_in_fine", "headline_in_fell_out", "wrap_in_nobody", "wrap_in_some", "wrap_before", "wrap_before_nobody", "say_bury", "say_warn" })
                        Assert.IsFalse(Says(hidden, text), $"a known secret is called hidden ({hidden}): {text}");
                }
                var told = episode.Tape.Secret.Tellings.Select(t => t.To).ToList();
                CollectionAssert.AllItemsAreUnique(told);
                Assert.That(episode.Ending, Is.EqualTo(EpisodeEnding.OutAndStoodBy).Or.EqualTo(EpisodeEnding.OutAndAlone));
                foreach (var card in cards.Where(c => c.Kind >= EpisodeCardKind.Moment))
                    AssertTraced(episode, card);
            }
        }

        // --- The cards tell the truth ---

        static readonly Regex Clock = new Regex(@"\b\d\d:\d\d\b");

        // Every line has records, each record is something the simulation holds, and every name and time in the line is in one of them.
        internal static void AssertTraced(Episode episode, EpisodeCard card)
        {
            var sim = episode.Sim;
            foreach (var line in card.Lines.Concat(card.People))
            {
                Assert.IsNotEmpty(line.From, "from nowhere: " + line.Text);
                foreach (var record in line.From)
                {
                    CollectionAssert.Contains(episode.Records, record, line.Text);
                    switch (record.Kind)
                    {
                        case RecordKind.Admission:
                            CollectionAssert.Contains(sim.Secrets.Admissions, record.Confession);
                            Assert.AreEqual(record.Confession.Minutes, record.Minutes, 1f);
                            break;
                        case RecordKind.Telling:
                        case RecordKind.Out:
                            Assert.IsTrue(episode.Tape.Secret.Tellings.Any(t => t.To == record.Other.Id && t.From == (record.Who?.Id ?? Secret.Tape) && t.Minutes == record.Minutes), line.Text);
                            break;
                        case RecordKind.Memory:
                            Assert.AreEqual((record.Other.Id, record.Amount, episode.Tape.Secret), (record.Memory.Who, record.Memory.Strength, record.Memory.Over));
                            break;
                        case RecordKind.Standing:
                            Assert.AreEqual(episode.Desk.TrustOf(record.Who), record.Amount);
                            break;
                        case RecordKind.Move:
                            CollectionAssert.Contains(sim.Producer.Notes, record.Deed);
                            Assert.AreEqual((record.Deed.A, record.Deed.B, record.Deed.Minutes), (record.Who, record.Other, record.Minutes));
                            break;
                        case RecordKind.End:
                            Assert.AreEqual(episode.Tape?.Secret.Tellings.Count ?? 0, (int)record.Amount);
                            break;
                    }
                }
                string words = line.Text.Split('\n')[0]; // after it, a line of their own
                var people = line.From.SelectMany(r => new[] { r.Who, r.Other, r.Deed?.PassedTo }).Where(a => a != null).Append(episode.Owner).ToList();
                foreach (var agent in sim.Agents)
                    if (Regex.IsMatch(words, $@"\b{CastNames.Of(agent)}\b"))
                        CollectionAssert.Contains(people, agent, $"{agent.Name} is in no record of: {words}");
                var times = line.From.SelectMany(r => new[] { EpisodeData.Time(r.Minutes), EpisodeData.Time(r.Minutes + (r.Kind == RecordKind.Quiet ? r.Amount : 0f)) }).Append(episode.Data.end).ToList();
                foreach (Match time in Clock.Matches(words))
                    CollectionAssert.Contains(times, time.Value, $"{time.Value} is in no record of: {words}");
            }
        }

        [Test]
        public void EveryClosingLineComesFromSomethingThatHappened()
        {
            for (int seed = 1; seed <= 6; seed++)
                foreach (var choice in Choices)
                {
                    var episode = EpisodeStage.New(seed);
                    var cards = Watch(episode);
                    EpisodeStage.Play(episode, choice);
                    var closing = cards.Where(c => c.Kind >= EpisodeCardKind.Moment).ToList();
                    Assert.GreaterOrEqual(closing.Count, 2);
                    foreach (var card in closing)
                        AssertTraced(episode, card);
                    Assert.AreEqual(5, closing.Last().People.Count);
                    Assert.AreEqual(1, closing.Last().Lines.Count(l => Says("chose_" + choice.ToString().ToLowerInvariant(), l.Text)), "one line about the choice");
                }
        }

        [Test]
        public void TheEndingIsWhatTheMemoriesSayAndNotARoll()
        {
            for (int seed = 11; seed <= 16; seed++)
                foreach (var choice in Choices)
                {
                    var episode = EpisodeStage.New(seed);
                    var memories = new List<(AgentSim who, Memory memory)>();
                    episode.Sim.Remembered += (who, memory) => { if (episode.Choice != EpisodeChoice.None) memories.Add((who, memory)); };
                    EpisodeStage.Play(episode, choice);
                    var owner = episode.Owner;
                    var secret = episode.Tape.Secret;
                    int with = 0, against = 0;
                    foreach (var other in Others(episode))
                    {
                        var between = memories.Where(m => m.memory.Over == secret && m.memory.Kind != MemoryKind.HidFromMe && ((m.who == owner && m.memory.Who == other.Id) || (m.who == other && m.memory.Who == owner.Id))).Select(m => m.memory).ToList();
                        // Letting it out counts once, as it weighed on them most.
                        float shame = between.Where(m => m.Kind == MemoryKind.MyLeak).Select(m => m.Strength).OrderByDescending(Mathf.Abs).FirstOrDefault();
                        float stand = between.Where(m => m.Kind != MemoryKind.MyLeak).Sum(m => m.Strength) + shame
                            + episode.Records.Where(r => r.Kind == RecordKind.Trust && ((r.Who == owner && r.Other == other) || (r.Who == other && r.Other == owner))).Sum(r => r.Amount) * episode.Data.trustWeight;
                        if (stand > 0.01f) with++;
                        if (stand < -0.01f) against++;
                    }
                    var expected = secret.Exposed ? with >= against ? EpisodeEnding.OutAndStoodBy : EpisodeEnding.OutAndAlone
                        : against == 0 ? EpisodeEnding.InAndFine : EpisodeEnding.InAndFellOut;
                    Assert.AreEqual(expected, episode.Ending, $"seed {seed}, {choice}");
                }
        }

        [Test]
        public void IfNothingCameOfTheChoiceTheWrapSaysSo()
        {
            var data = Asks(false);
            data.bury.until = 0f; // no time to tell anyone
            var episode = AtChoice(Still(1, data));
            ToWrapWith(episode, EpisodeChoice.Bury);
            var line = episode.Card.Lines.Single(l => Says("chose_bury", l.Text));
            Assert.IsTrue(Says("came_nothing", line.Text), line.Text);
        }

        [Test]
        public void TheCornerSaysOnTheWayOnlyUntilTheySitDown()
        {
            var episode = EpisodeStage.New(3);
            episode.SkipOpening();
            var seen = new HashSet<string>();
            while (episode.Phase == EpisodePhase.Morning)
            {
                episode.Step();
                if (episode.Phase != EpisodePhase.Morning)
                    break;
                bool sitting = episode.Sim.Agents.Any(a => a.UsingObject?.Type == OfficeObject.ConfessionBooth);
                bool going = !sitting && episode.Sim.Agents.Any(episode.Sim.Privacy.IsConfessing);
                string key = sitting ? "status_booth" : going ? "status_sent" : "status_waiting";
                Assert.AreEqual(episode.Words.Say(key), episode.Status());
                seen.Add(key);
            }
            Assert.AreEqual(3, seen.Count);
        }

        [Test]
        public void TheLineUnderTheHeadlineAddsSomethingToIt()
        {
            string Under(Episode episode, EpisodeChoice choice)
            {
                var cards = Watch(AtChoice(episode));
                Assert.AreEqual("", episode.Status(), "the choice card is up and the corner still says to wait for it");
                ToWrapWith(episode, choice);
                return cards.Last(c => c.Kind == EpisodeCardKind.Headline).Lines.ElementAtOrDefault(1)?.Text ?? "";
            }
            StringAssert.IsMatch(@"^\w+ accused \w+ of talking at \d\d:\d\d\.$", Under(Still(1, Answers(WarnAnswer.Blame)), EpisodeChoice.Warn));
            StringAssert.IsMatch(@"^\w+ asked what had been cut at \d\d:\d\d, and \w+ wouldn't say\.$", Under(Still(1, Asks(true)), EpisodeChoice.Bury));
            StringAssert.IsMatch(@"^At 22:00 only \w+ knew\.$", Under(Still(1, Asks(false)), EpisodeChoice.Bury));
            StringAssert.IsMatch(@"^You let it out at 15:00\.$", Under(Still(1), EpisodeChoice.Air));
        }

        // --- The producer's moves ---

        static void StepTo(Episode episode, string time) =>
            EpisodeStage.Until(episode, () => episode.Sim.Clock.GameMinutes >= EpisodeData.Minutes(time), time);

        [Test]
        public void TheWrapSaysWhatEachMoveWasAndWhatCameOfIt()
        {
            var seen = new HashSet<string>();
            int tips = 0;
            for (int seed = 1; seed <= 60; seed++)
            {
                var episode = EpisodeStage.New(seed, Asks(false));
                StepTo(episode, "11:00");
                var sim = episode.Sim;
                var memories = new HashSet<(AgentSim who, Memory m)>(); // every minute: some fade before the end
                sim.Clock.TimeTick += _ => memories.UnionWith(sim.Agents.SelectMany(agent => agent.Memories.All.Select(m => (agent, m))));
                var first = (ProducerMove)(seed % 3);
                sim.Producer.Issue(first, sim.Agents[seed % 5], sim.Agents[(seed + 2) % 5]);
                sim.Producer.Issue((ProducerMove)((seed + 1) % 3), sim.Agents[(seed + 1) % 5], sim.Agents[(seed + 4) % 5]);
                AtChoice(episode);
                ToWrapWith(episode, EpisodeChoice.Bury);
                AssertTraced(episode, episode.Card);
                var moves = episode.Card.Lines.Where(l => l.From.Any(r => r.Kind == RecordKind.Move)).ToList();
                Assert.AreEqual(2, moves.Count, $"seed {seed}: " + string.Join(" | ", episode.Card.Lines.Select(l => l.Text)));
                foreach (var line in moves)
                {
                    var deed = line.From.Single(r => r.Kind == RecordKind.Move).Deed;
                    string kind = deed.Move == ProducerMove.SeatRivals ? "seat" : deed.Move == ProducerMove.PlantRumour ? "rumour" : "star";
                    string came = deed.PassedTo != null ? "passed" : deed.Outcome == ProducerOutcome.Waiting ? "nothing" : deed.Outcome.ToString().ToLowerInvariant();
                    Assert.IsTrue(Says($"move_{kind}_{came}", line.Text), $"{kind} {came}: {line.Text}");
                    var kinds = memories.Where(x => Mathf.Abs(x.m.Minutes - deed.Minutes) < 0.001f).ToList();
                    if (kind == "rumour" && deed.Outcome == ProducerOutcome.Worked)
                        Assert.IsTrue(kinds.Any(x => x.who == deed.A && x.m.Kind == MemoryKind.ProducerRumour && x.m.Who == deed.B.Id), "the rumour was not heard");
                    if (deed.PassedTo != null)
                        Assert.IsTrue(kinds.Any(x => x.who == deed.PassedTo && x.m.Kind == MemoryKind.ProducerPassed && x.m.Who == deed.B.Id), "the rumour was not passed on");
                    if (deed.Outcome == ProducerOutcome.Refused)
                        Assert.IsTrue(kinds.Any(x => x.who == deed.Who && x.m.Kind == MemoryKind.ProducerRefused), "nobody refused");
                    seen.Add(kind + " " + came);
                    foreach (var tip in line.From.Where(r => r.Kind == RecordKind.Tipped))
                    {
                        Assert.AreEqual(deed.Minutes, tip.Memory.Minutes, 0.001f, "the tip is another move's: " + line.Text);
                        Assert.IsTrue(Says("tipped_" + tip.Tip.ToString().ToLowerInvariant(), line.Text), line.Text);
                        tips++;
                    }
                }
                var all = episode.Records.Where(r => r.Kind == RecordKind.Tipped).ToList();
                CollectionAssert.AreEquivalent(all, moves.SelectMany(l => l.From).Where(r => r.Kind == RecordKind.Tipped), $"seed {seed}: a tip is on no line, or on two");
            }
            Assert.Greater(tips, 3, "hardly a move ever tipped anything");
            foreach (string each in new[] { "seat worked", "seat refused", "seat backfired", "rumour worked", "rumour passed", "rumour refused", "rumour backfired", "star worked", "star refused", "star backfired" })
                CollectionAssert.Contains(seen, each, "never came up in sixty episodes");
        }

        // What came of it, for each of the others: who was kind, asked, was blamed or was told.
        static Dictionary<string, string> Came(Episode episode)
        {
            var owner = episode.Owner;
            var came = new Dictionary<string, string>();
            foreach (var other in episode.Sim.Agents.Where(a => a != owner))
                came[other.Id] = string.Join(" ", episode.Records.Where(r => r.Minutes >= episode.ChoiceMinutes).Select(r =>
                    r.Kind == RecordKind.Telling && r.Who == owner && r.Other == other ? "Told" :
                    r.Kind != RecordKind.Memory ? "" :
                    r.Memory.Kind == MemoryKind.StoodByThem && r.Who == other ? "For" :
                    r.Memory.Kind == MemoryKind.WentOffThem && r.Who == other ? "Against" :
                    r.Memory.Kind == MemoryKind.DodgedMe && r.Who == other ? "Asked" :
                    r.Memory.Kind == MemoryKind.BlamedThem && r.Other == other ? "Blamed" : "").Where(t => t != ""));
            return came;
        }

        [Test]
        public void ATipIsRecordedExactlyWhenTheSameRollWithoutTheMemoryGoesAnotherWay([Values(EpisodeChoice.Air, EpisodeChoice.Bury, EpisodeChoice.Warn)] EpisodeChoice choice)
        {
            var tipped = new HashSet<Tip>();
            int untouched = 0;
            const int Seeds = 25;
            var plain = new Dictionary<int, Episode>(); // the day without the memory is the same one for all four
            foreach (bool good in new[] { false, true })
                for (int seed = 1; seed <= Seeds; seed++)
                {
                    // The same people doing the same nothing, with one memory more or less between them.
                    Episode Run(bool remembers, bool others)
                    {
                        var episode = AtTape(Still(seed));
                        StepTo(episode, "14:00");
                        var owner = episode.Owner;
                        var other = episode.Sim.Agents.Where(a => a != owner).ElementAt(seed % 4);
                        var (who, about) = others ? (other, owner) : (owner, other);
                        if (remembers)
                            who.Memories.Add(good ? new Memory(MemoryKind.ProducerMadeUp, about.Id, 5f, episode.Sim.Clock.GameMinutes) : new Memory(MemoryKind.ProducerRumour, about.Id, -4f, episode.Sim.Clock.GameMinutes));
                        AtChoice(episode);
                        ToWrapWith(episode, choice);
                        return episode;
                    }

                    foreach (bool others in new[] { false, true })
                    {
                        Episode with = Run(true, others), without = plain.TryGetValue(seed, out var day) ? day : plain[seed] = Run(false, others);
                        Dictionary<string, string> a = Came(with), b = Came(without);
                        Assert.IsFalse(without.Records.Any(r => r.Kind == RecordKind.Tipped), "tipped by nothing");
                        var tips = with.Records.Where(r => r.Kind == RecordKind.Tipped).ToList();
                        foreach (var tip in tips)
                        {
                            string person = (tip.Who == with.Owner ? tip.Other : tip.Who).Id;
                            Assert.IsTrue(a[person].Split(' ').Contains(tip.Tip.ToString()), $"seed {seed}: {tip.Tip}, but it was: {a[person]}");
                            if (tip.Tip == Tip.Told)
                            {
                                // Buried, the owner looks for one person to tell. Later talks may reach others in either run.
                                string First(Episode episode) => episode.Records.First(r => r.Kind == RecordKind.Telling && r.Who == episode.Owner && r.Minutes >= episode.ChoiceMinutes).Other.Id;
                                Assert.AreEqual((person, true), (First(with), First(without) != person), $"seed {seed}");
                            }
                            else
                                Assert.IsFalse(b[person].Split(' ').Contains(tip.Tip.ToString()), $"seed {seed}: {tip.Tip} for {person} happened without the memory too");
                            tipped.Add(tip.Tip);
                        }
                        // Being told by a warned owner is an order and not a tip, and someone who came to ask may be told then, like in any talk.
                        // Whoever the owner no longer tells may be the one who asks. If the one who would have asked lets it go, the next in line does:
                        // that is nothing the next one remembers.
                        string holder = with.Sim.Agents.Where(x => x != with.Owner).ElementAt(seed % 4).Id;
                        foreach (string person in a.Keys)
                            foreach (string did in a[person].Split(' ').Except(b[person].Split(' ')).Where(d => d != "" && !(d == "Told" && (choice == EpisodeChoice.Warn || a[person].Contains("Asked"))) && !(d == "Asked" && (!others || person != holder))))
                                Assert.IsTrue(tips.Any(t => t.Tip.ToString() == did), $"seed {seed}, {(others ? "theirs" : "the owner's")}: the memory made {person} {did} and nothing says so");
                        untouched += tips.Count == 0 ? 1 : 0;
                    }
                }
            var expected = choice == EpisodeChoice.Air ? new[] { Tip.For, Tip.Against } : choice == EpisodeChoice.Bury ? new[] { Tip.Asked, Tip.Told } : new[] { Tip.Blamed };
            CollectionAssert.AreEquivalent(expected, tipped);
            Assert.Greater(untouched, Seeds, "nearly everything was tipped");
        }

        static Episode AtTape(Episode episode)
        {
            EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
            return episode;
        }

        [Test]
        public void WarnNeverHintsThatAMoveMatters([Values(0, 1, 2)] int know)
        {
            // Nothing written for it speaks of one.
            foreach (var entry in Lines.Shared.Where(e => e.key.Contains("warn")))
                foreach (string line in entry.say)
                    Assert.IsFalse(Regex.IsMatch(line, @"\b(move|rumour|star|heard something)\b", RegexOptions.IgnoreCase), $"{entry.key}: {line}");

            // And where a move is what picked the person to blame, the card says who and gives no reason that is not so.
            var episode = AtTape(Still(1, Answers(WarnAnswer.Blame)));
            StepTo(episode, "14:50");
            var owner = episode.Owner;
            var others = Others(episode);
            foreach (var other in others)
                owner.Relationships.With(other.Name).Trust = 60f;
            owner.Relationships.With(others[0].Name).Trust = 55f;
            for (int i = 0; i < know; i++)
                Confide(episode, episode.Tape.Secret, others[i]);
            var put = others[know == 2 ? 1 : 0];
            put = know == 0 ? others[3] : put;
            owner.Memories.Add(new Memory(MemoryKind.ProducerRumour, put.Id, -8f, episode.Sim.Clock.GameMinutes));
            string body = AtChoice(episode).Card.Options[2].Body;
            StringAssert.Contains(CastNames.Of(put), body);
            string key = know == 0 ? "warn_blame_nobody" : know == 1 ? "warn_blame_one" : "warn_blame_plain";
            Assert.IsTrue(Says(key + "_probably", body), body);
            if (know == 2)
                Assert.IsFalse(Says("warn_blame_some_probably", body), body);
        }

        [Test]
        public void TheCardSpeaksOfAMoveOnlyWhenItShiftsTheChanceEnough()
        {
            string[] keys = { "air_move_rumour", "air_move_against", "air_move_for" };
            string Body(MemoryKind kind, float strength, float mention = 0.15f, float perKind = 0.1f, float? chance = null)
            {
                var data = chance.HasValue ? Kind(chance.Value) : EpisodeData.Load();
                data.moves.mention = mention;
                data.moves.perKind = perKind;
                var episode = AtTape(Still(1, data));
                StepTo(episode, "14:50");
                var other = episode.Sim.Agents.First(a => a != episode.Owner);
                if (strength != 0f)
                    other.Memories.Add(new Memory(kind, episode.Owner.Id, strength, episode.Sim.Clock.GameMinutes));
                return AtChoice(episode).Card.Options[0].Body;
            }
            foreach (string key in keys)
            {
                Assert.IsFalse(Says(key, Body(MemoryKind.ProducerRumour, 0f)), "said of nobody");
                Assert.IsFalse(Says(key, Body(MemoryKind.ProducerRumour, -4f, mention: 2f)), "said of too small a shift");
                Assert.IsFalse(Says(key, Body(MemoryKind.ColdTalk, -4f)), "said of a memory the player had no part in");
                Assert.IsFalse(Says(key, Body(MemoryKind.ProducerRumour, -4f, chance: 0.9f)), "said although it changes nothing");
            }
            Assert.IsTrue(Says("air_move_rumour", Body(MemoryKind.ProducerRumour, -4f)), Body(MemoryKind.ProducerRumour, -4f));
            Assert.IsTrue(Says("air_move_against", Body(MemoryKind.ProducerLeftOut, -5f)), Body(MemoryKind.ProducerLeftOut, -5f));
            Assert.IsTrue(Says("air_move_for", Body(MemoryKind.ProducerStar, 6f)), Body(MemoryKind.ProducerStar, 6f));
        }

        [Test]
        public void TheLateSceneIsAboutSomethingThatHappened()
        {
            var seen = new Dictionary<string, int> { ["late_kept"] = 0, ["late_asks"] = 0, ["late_quiet"] = 0, ["none"] = 0 };
            for (int seed = 1; seed <= 30; seed++)
                foreach (var (choice, data) in new[] { (EpisodeChoice.Bury, EpisodeData.Load()), (EpisodeChoice.Bury, Untold()), (EpisodeChoice.Warn, Answers(WarnAnswer.Quiet)), (EpisodeChoice.Air, EpisodeData.Load()) })
                {
                    var episode = EpisodeStage.New(seed, data);
                    var said = new List<(float at, AgentSim who, AgentSim to, string line)>();
                    episode.Sim.Conversations.LineSpoken += (_, who, to, line, __, ___) => said.Add((episode.Sim.Clock.GameMinutes, who, to, line));
                    EpisodeStage.Play(episode, choice);
                    if (episode.WasKnown)
                        continue;
                    var secret = episode.Tape.Secret;
                    string found = "none";
                    foreach (string key in new[] { "late_kept", "late_asks", "late_quiet" })
                    {
                        var voice = said.Where(x => Lines.People.Single(v => v.id == x.who.Id).lines.Single(l => l.key == key).say.Contains(x.line)).ToList();
                        if (voice.Count == 0)
                            continue;
                        Assert.AreEqual("none", found, "two scenes");
                        found = key;
                        var (at, who, to, _) = voice.Single();
                        Assert.That(at, Is.InRange(EpisodeData.Minutes("20:15"), EpisodeData.Minutes("22:00")));
                        if (key == "late_kept")
                        {
                            Assert.AreSame(episode.Owner, who);
                            Assert.IsTrue(secret.Tellings.Any(t => t.From == who.Id && t.To == to.Id && t.Minutes <= at), $"{to.Name} was never told");
                            // They may have passed it on. The owner does not know that, so the thank-you is meant to happen.
                            Assert.IsFalse(episode.Records.Any(r => r.Kind == RecordKind.FoundOut && r.Other == to && r.Minutes < at), $"thanked, and {to.Name} was found out");
                            string reply = secret.Tellings.Any(t => t.From == to.Id && t.Minutes < at) ? "late_kept_talked" : "late_kept_reply";
                            var answer = said.First(x => x.who == to && x.at > at); // if nobody called them away
                            if (answer.to == who && answer.at < at + 10f)
                                CollectionAssert.Contains(Lines.People.Single(v => v.id == to.Id).lines.Single(l => l.key == reply).say, answer.line);
                        }
                        else if (key == "late_asks")
                        {
                            Assert.AreSame(episode.Owner, to);
                            Assert.IsTrue(episode.Records.Any(r => r.Kind == RecordKind.Memory && r.Memory.Kind == MemoryKind.DodgedMe && r.Who == who), $"{who.Name} never asked before");
                            Assert.IsFalse(secret.Tellings.Any(t => t.To == who.Id && t.Minutes <= at), $"{who.Name} knows already"); // told later is fine
                        }
                        else
                        {
                            Assert.AreSame(episode.Owner, who);
                            Assert.IsTrue(episode.Records.Any(r => r.Kind == RecordKind.Quiet && r.Who == who && r.Minutes + r.Amount <= at));
                        }
                    }
                    if (choice == EpisodeChoice.Air)
                        Assert.AreEqual("none", found);
                    else
                        seen[found]++;
                }
            TestContext.WriteLine(string.Join(", ", seen.Select(s => $"{s.Key} {s.Value}")));
            foreach (string key in new[] { "late_kept", "late_asks", "late_quiet" })
                Assert.Greater(seen[key], 0, key);
        }

        [Test]
        public void NobodyAsksLateAboutWhatTheyHaveHeardOnTheWay()
        {
            int set = 0;
            for (int seed = 1; seed <= 30; seed++)
            {
                var episode = EpisodeStage.New(seed, Untold());
                AgentSim asker = null;
                episode.Sim.ActionStarted += (who, decision) =>
                {
                    if (asker != null || decision.Action != ActionType.TalkToAgent || !Says("reason_late_asks", decision.Reason) || episode.Tape.Secret.Exposed)
                        return;
                    asker = who;
                    Confide(episode, episode.Tape.Secret, who);
                };
                episode.Sim.Conversations.LineSpoken += (_, who, __, line, ___, ____) =>
                    Assert.IsFalse(episode.Tape?.Secret.KnownBy(who.Id) == true && Lines.People.Single(v => v.id == who.Id).lines.Single(l => l.key == "late_asks").say.Contains(line), $"seed {seed}: {who.Name} knows already");
                EpisodeStage.Play(episode, EpisodeChoice.Bury);
                set += asker != null ? 1 : 0;
            }
            Assert.Greater(set, 0, "nobody set off to ask");
        }

        // Buried, and the owner never gets round to telling anyone.
        static EpisodeData Untold()
        {
            var data = Asks(true);
            data.warn.tellTries = 0;
            return data;
        }

        [Test]
        public void AMoveStillWaitingHoldsUpNeitherTheChoiceNorTheEndAndIsCalledNothing()
        {
            foreach (var move in new[] { ProducerMove.SeatRivals, ProducerMove.PlantRumour, ProducerMove.PickStar })
                foreach (var choice in Choices)
                {
                    var episode = Still(1);
                    StepTo(episode, "14:50");
                    var sim = episode.Sim;
                    sim.Agents[0].Needs.Set(NeedType.Hunger, 5f); // and does nothing about it, so this never gets done
                    Assert.AreEqual(ProducerOutcome.Waiting, sim.Producer.Issue(move, sim.Agents[0], sim.Agents[1]).Outcome);
                    AtChoice(episode);
                    Assert.AreEqual("15:00", EpisodeData.Time(sim.Clock.GameMinutes));
                    ToWrapWith(episode, choice);
                    Assert.AreEqual("22:00", EpisodeData.Time(sim.Clock.GameMinutes));
                    Assert.AreEqual(1, sim.Producer.WaitingCount, "the move was meant to be waiting still");
                    string kind = move == ProducerMove.SeatRivals ? "seat" : move == ProducerMove.PlantRumour ? "rumour" : "star";
                    Assert.AreEqual(1, episode.Card.Lines.Count(l => Says($"move_{kind}_nothing", l.Text)));
                    AssertTraced(episode, episode.Card);
                }
        }

        [Test]
        public void AMoveTakenBackIsNotInTheWrap()
        {
            var episode = Still(1);
            StepTo(episode, "14:50");
            var sim = episode.Sim;
            sim.Agents[0].Needs.Set(NeedType.Hunger, 5f);
            sim.Producer.Issue(ProducerMove.PickStar, sim.Agents[0], null);
            Assert.IsTrue(sim.Producer.Cancel());
            AtChoice(episode);
            ToWrapWith(episode, EpisodeChoice.Bury);
            Assert.IsFalse(episode.Records.Any(r => r.Kind == RecordKind.Move));
        }

        [Test]
        public void AMoveUnderWayAtTheChoiceOrTheEndHoldsUpNeither()
        {
            int underWay = 0;
            foreach (string at in new[] { "14:59", "21:59" })
                for (int seed = 1; seed <= 30; seed++)
                {
                    var episode = EpisodeStage.New(seed);
                    if (at == "21:59")
                    {
                        AtChoice(episode);
                        episode.Answer(seed % 3);
                    }
                    StepTo(episode, at);
                    var sim = episode.Sim;
                    sim.Producer.Issue(ProducerMove.SeatRivals, sim.Agents[seed % 5], sim.Agents[(seed + 1) % 5]);
                    underWay += sim.Producer.WaitingCount;
                    if (at == "14:59")
                    {
                        AtChoice(episode);
                        Assert.AreEqual("15:00", EpisodeData.Time(sim.Clock.GameMinutes), $"seed {seed}");
                        ToWrapWith(episode, Choices[seed % 3]);
                    }
                    else
                    {
                        ToWrap(episode);
                    }
                    Assert.AreEqual("22:00", EpisodeData.Time(sim.Clock.GameMinutes), $"seed {seed}");
                    AssertTraced(episode, episode.Card);
                }
            Assert.Greater(underWay, 10, "hardly any of them were under way");
        }

        [Test]
        public void ARivalsMoveStoppedForAChatHoldsUpNeitherTheChoiceNorTheEnd()
        {
            int hung = 0;
            foreach (string at in new[] { "13:00", "14:55", "21:50" })
                for (int seed = 1; seed <= 40; seed++)
                {
                    var episode = Still(seed);
                    if (at == "21:50")
                    {
                        AtChoice(episode);
                        episode.Answer(seed % 3);
                    }
                    StepTo(episode, at);
                    var sim = episode.Sim;
                    AgentSim a = sim.Agents[seed % 5], b = sim.Agents[(seed + 1) % 5], talker = sim.Agents[(seed + 2) % 5];
                    sim.Producer.Issue(ProducerMove.SeatRivals, a, b);
                    if (sim.Producer.WaitingCount == 0 || a.State != AgentState.Walking)
                        continue; // refused, or seen through
                    Assert.IsTrue(sim.Conversations.TryStart(talker, a), $"seed {seed}: nobody stopped them");
                    hung++;
                    if (at != "21:50")
                    {
                        AtChoice(episode);
                        Assert.AreEqual("15:00", EpisodeData.Time(sim.Clock.GameMinutes), $"seed {seed}");
                        ToWrapWith(episode, Choices[seed % 3]);
                    }
                    else
                    {
                        ToWrap(episode);
                    }
                    Assert.AreEqual("22:00", EpisodeData.Time(sim.Clock.GameMinutes), $"seed {seed}");
                    AssertTraced(episode, episode.Card);
                    var line = episode.Card.Lines.Single(l => l.From.All(r => r.Kind == RecordKind.Move));
                    bool done = line.From.Single().Deed.Outcome == ProducerOutcome.Worked;
                    Assert.AreEqual(done, Says("move_seat_worked", line.Text), line.Text);
                    Assert.AreEqual(!done, Says("move_seat_nothing", line.Text), line.Text);
                    Assert.AreEqual(done, sim.Producer.WaitingCount == 0);
                    if (!done)
                        Assert.IsFalse(sim.Agents.Any(x => x.Memories.All.Any(m => m.Kind == MemoryKind.ProducerTension)), "nobody sat together");
                }
            Assert.Greater(hung, 10, "hardly any were stopped on the way");
        }

        /// <summary>Two people who have just agreed to sit together and are on the way, or null if they would not.</summary>
        static (AgentSim a, AgentSim b)? OnTheWayToSit(Episode episode)
        {
            var sim = episode.Sim;
            for (int i = 0; i < 2; i++)
            {
                AgentSim a = sim.Agents[(sim.Seed + i) % 5], b = sim.Agents[(sim.Seed + i + 2) % 5];
                sim.Producer.Issue(ProducerMove.SeatRivals, a, b);
                if (sim.Producer.IsOnTheWayToSit(a) && sim.Producer.IsOnTheWayToSit(b) && a.State == AgentState.Walking && b.State == AgentState.Walking)
                    return (a, b);
            }
            return null;
        }

        static Episode BeforeTheCall(int seed, bool second)
        {
            var episode = Still(seed);
            if (second)
            {
                EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
                var out_ = episode.Tape.Secret;
                foreach (var other in Others(episode).Take(3))
                    Confide(episode, out_, other);
            }
            StepTo(episode, second ? "13:39" : "10:29");
            return episode;
        }

        [Test]
        public void NobodyOnTheWayToAnAgreedSeatIsCalledToTheBooth([Values(false, true)] bool second)
        {
            int agreed = 0;
            for (int seed = 1; seed <= 80; seed++)
            {
                var episode = BeforeTheCall(seed, second);
                int sentBefore = episode.TimesSent;
                var pair = OnTheWayToSit(episode);
                if (pair == null)
                    continue;
                agreed++;
                var sim = episode.Sim;
                EpisodeStage.Until(episode, () => episode.TimesSent > sentBefore, "someone sent");
                var sent = episode.Records.Last(r => r.Kind == RecordKind.Sent).Who;
                Assert.IsFalse(sim.Producer.IsOnTheWayToSit(sent), $"seed {seed}: {sent.Name} was called away from the seat");
                Assert.Less(sim.Clock.GameMinutes, EpisodeData.Minutes(second ? "13:45" : "10:35"), $"seed {seed}: the booth waited for the seats");
                AtChoice(episode);
                Assert.AreEqual("15:00", sim.Clock.TimeString, $"seed {seed}");
                Assert.IsTrue(sim.Producer.Notes.Any(n => n.Move == ProducerMove.SeatRivals && n.Outcome == ProducerOutcome.Worked), $"seed {seed}: the move was lost");
            }
            Assert.Greater(agreed, 10, "hardly any agreed to sit");
        }

        [Test]
        public void SeatsNobodyReachesDoNotKeepTheBoothEmpty([Values(false, true)] bool second, [Values(false, true)] bool onlyThem)
        {
            int agreed = 0;
            for (int seed = 1; seed <= 80; seed++)
            {
                var episode = BeforeTheCall(seed, second);
                var pair = OnTheWayToSit(episode);
                if (pair == null)
                    continue;
                agreed++;
                var sim = episode.Sim;
                var (a, b) = pair.Value;
                if (onlyThem) // nobody else has anything left to admit
                    foreach (var secret in sim.Secrets.All.Where(s => s.Owner != a.Id && s.Owner != b.Id))
                        typeof(Secret).GetProperty(nameof(Secret.Admitted)).SetValue(secret, true);
                a.Execute(Decision.Idle); // the other can finish the seat, and the same yes sends them again
                int before = episode.TimesSent;
                EpisodeStage.Until(episode, () => episode.TimesSent > before, "someone sent");
                bool sat = sim.Producer.Notes.Any(n => n.Move == ProducerMove.SeatRivals && n.Outcome == ProducerOutcome.Worked);
                if (onlyThem && !sat)
                    Assert.GreaterOrEqual(sim.Clock.GameMinutes, EpisodeData.Minutes("14:30"), $"seed {seed}: called while the seat was put back");
                else if (!onlyThem)
                    Assert.AreEqual(second ? "13:40" : "10:30", sim.Clock.TimeString, $"seed {seed}");
                AtChoice(episode);
                if (!onlyThem)
                    Assert.AreEqual("15:00", sim.Clock.TimeString, $"seed {seed}");
                Assert.IsFalse(episode.WasKnown, $"seed {seed}");
            }
            Assert.Greater(agreed, 10, "hardly any agreed to sit");
        }

        // Neither one sits. The booth waits until 14:30, and the choice is still at 15:00.
        // One person held up once can push the choice to 15:02, and that case stays in SeatsNobodyReachesDoNotKeepTheBoothEmpty.
        [Test]
        public void APairThatNeverSitsLeavesTheChoiceAtThree([Values(false, true)] bool second)
        {
            int agreed = 0;
            for (int seed = 1; seed <= 80; seed++)
            {
                var episode = BeforeTheCall(seed, second);
                var pair = OnTheWayToSit(episode);
                if (pair == null)
                    continue;
                agreed++;
                var sim = episode.Sim;
                var (a, b) = pair.Value;
                foreach (var secret in sim.Secrets.All.Where(s => s.Owner != a.Id && s.Owner != b.Id))
                    typeof(Secret).GetProperty(nameof(Secret.Admitted)).SetValue(secret, true);
                a.Execute(Decision.Idle);
                b.Execute(Decision.Idle);
                sim.Brain = _ => Decision.Idle;
                int before = episode.TimesSent;
                EpisodeStage.Until(episode, () => episode.TimesSent > before, "someone sent");
                Assert.IsFalse(sim.Producer.Notes.Any(n => n.Move == ProducerMove.SeatRivals && n.Outcome == ProducerOutcome.Worked), $"seed {seed}: they sat");
                Assert.AreEqual("14:30", sim.Clock.TimeString, $"seed {seed}");
                AtChoice(episode);
                Assert.AreEqual("15:00", sim.Clock.TimeString, $"seed {seed}");
                Assert.IsFalse(episode.WasKnown, $"seed {seed}");
            }
            Assert.Greater(agreed, 10, "hardly any agreed to sit");
        }

        [Test]
        public void AMoveTakenBackFreesThemForTheBooth()
        {
            var episode = Enumerable.Range(1, 40).Select(seed => BeforeTheCall(seed, false)).First(e => OnTheWayToSit(e) != null);
            var sim = episode.Sim;
            var (a, b) = (sim.Agents.First(sim.Producer.IsOnTheWayToSit), sim.Agents.Last(sim.Producer.IsOnTheWayToSit));
            sim.Producer.Cancel();
            Assert.IsFalse(sim.Producer.IsOnTheWayToSit(a) || sim.Producer.IsOnTheWayToSit(b));
            foreach (var secret in sim.Secrets.All.Where(s => s.Owner != a.Id && s.Owner != b.Id))
                typeof(Secret).GetProperty(nameof(Secret.Admitted)).SetValue(secret, true);
            EpisodeStage.Until(episode, () => episode.TimesSent > 0, "someone sent");
            Assert.AreEqual("10:30", sim.Clock.TimeString);
        }

        [Test]
        public void MovesInTheMorningKeepNobodyFromTheBooth()
        {
            foreach (string at in new[] { "08:01", "10:29", "10:35" })
                for (int seed = 1; seed <= 40; seed++)
                {
                    var episode = EpisodeStage.New(seed);
                    StepTo(episode, at);
                    var sim = episode.Sim;
                    for (int i = 0; i < 2; i++)
                        sim.Producer.Issue(i == 0 ? ProducerMove.SeatRivals : (ProducerMove)(seed % 3), sim.Agents[(seed + i * 2) % 5], sim.Agents[(seed + i * 2 + 1) % 5]);
                    EpisodeStage.Until(episode, () => episode.Tape != null || sim.Clock.GameMinutes >= EpisodeData.Minutes("12:00"), "a tape or noon");
                    Assert.IsNotNull(episode.Tape, $"seed {seed}, moves at {at}: no tape by noon");
                }
        }

        // --- Nothing that cannot happen ---

        [Test]
        public void OnlyTheSecretOnTheTapeIsPassedOnWhileAnEpisodeRuns()
        {
            int passed = 0;
            for (int seed = 1; seed <= 8; seed++)
            {
                var episode = EpisodeStage.New(seed, Answers(WarnAnswer.Tell));
                // As fond of each other as they can be, so that anyone who could pass it on would.
                episode.Sim.Clock.TimeTick += _ =>
                {
                    foreach (var a in episode.Sim.Agents)
                        foreach (var b in episode.Sim.Agents)
                            if (a != b)
                                a.Relationships.With(b.Name).Trust = 100f;
                };
                var cards = Watch(episode);
                EpisodeStage.Play(episode, EpisodeChoice.Warn);
                var admitted = episode.Sim.Secrets.Admissions.Where(a => a.Secret != null).ToDictionary(a => a.Secret, a => a.Minutes);
                foreach (var secret in episode.Sim.Secrets.All)
                    foreach (var telling in secret.Tellings.Where(t => t.From != secret.Owner))
                    {
                        Assert.IsTrue(admitted.TryGetValue(secret, out float at) && at <= telling.Minutes, $"seed {seed}: passed on, and not on a tape");
                        passed++;
                    }
                var headline = cards.Last(c => c.Kind == EpisodeCardKind.Headline);
                Assert.AreEqual(episode.Tape.Secret.Exposed, headline.Lines.Skip(1).Any(l => Says("out_by_owner", l.Text) || Says("out_by_other", l.Text)));
                if (episode.Tape.Secret.Exposed)
                    StringAssert.StartsWith(CastNames.Of(episode.Sim.Agents.Single(a => a.Id == episode.Tape.Secret.Tellings[Secrets.ExposureCount - 1].From)), headline.Lines[1].Text);
            }
            Assert.Greater(passed, 0);
        }

        // What an option says may happen is tried for, with the roll set to it, from that very state.
        [Test]
        public void NoOptionMentionsAnythingThatCannotHappen([Values(0, 1, 2)] int know)
        {
            Episode At(EpisodeData data, int seed)
            {
                var episode = Still(seed, data);
                EpisodeStage.Until(episode, () => episode.Tape != null, "a tape");
                foreach (var other in Others(episode).Take(know))
                    Confide(episode, episode.Tape.Secret, other);
                return AtChoice(episode);
            }
            AgentSim Named(Episode episode, string body, params string[] keys)
            {
                foreach (string key in keys)
                    foreach (string template in Lines.Shared.Single(e => e.key == key).say)
                        foreach (var agent in episode.Sim.Agents)
                            if (body.Contains(FillIn(template, episode.Owner, agent)))
                                return agent;
                return null;
            }

            for (int seed = 1; seed <= 4; seed++)
            {
                // Bury: the one who would be told is told, and the one who would ask asks.
                var plain = At(EpisodeData.Load(), seed);
                string bury = plain.Card.Options[1].Body;
                var told = Named(plain, bury, "bury_tells", "bury_tells_last");
                var asks = Named(plain, bury, "bury_asks_probably", "bury_asks_might");
                Assert.IsNotNull(told, bury);
                Assert.IsNotNull(asks, bury);
                Assert.AreEqual(know == 2, Says("bury_tells_last", bury), bury);
                var buried = At(Asks(true), seed);
                ToWrapWith(buried, EpisodeChoice.Bury);
                Assert.IsTrue(buried.Tape.Secret.Tellings.Any(t => t.To == told.Id && t.Minutes > buried.ChoiceMinutes), bury);
                Assert.IsTrue(buried.Records.Any(r => r.Kind == RecordKind.Memory && r.Memory.Kind == MemoryKind.DodgedMe && r.Who.Id == asks.Id), bury);
                Assert.AreEqual(know == 2, buried.Tape.Secret.Exposed);

                // Warn: each answer it mentions has a chance, and does what it says.
                string warn = plain.Card.Options[2].Body;
                string blameKey = know == 0 ? "warn_blame_nobody" : know == 1 ? "warn_blame_one" : "warn_blame_some";
                var blamed = Named(plain, warn, blameKey + "_probably", blameKey + "_might");
                if (warn.Contains("who talked") || warn.Contains("been talking"))
                {
                    Assert.IsNotNull(blamed, "the wrong reason to blame them: " + warn);
                    var blame = At(Answers(WarnAnswer.Blame), seed);
                    ToWrapWith(blame, EpisodeChoice.Warn);
                    Assert.IsTrue(blame.Records.Any(r => r.Kind == RecordKind.Memory && r.Memory.Kind == MemoryKind.BlamedThem && r.Other.Id == blamed.Id), warn);
                }
                if (know > 0 && blamed != null)
                    Assert.IsTrue(plain.Tape.Secret.KnownBy(blamed.Id), "blamed for what they do not know: " + warn);

                // Only someone who knows might pass it on, and only Bury says so.
                var passes = Named(plain, bury, "bury_passes");
                if (passes != null)
                    Assert.IsTrue(plain.Tape.Secret.KnownBy(passes.Id), bury);
                foreach (var option in plain.Card.Options)
                    foreach (var other in Others(plain).Where(a => a != passes || option != plain.Card.Options[1]))
                        Assert.IsFalse(Regex.IsMatch(option.Body, $@"{CastNames.Of(other)} (might|would|could|may)( probably)? (tell|pass|talk|say|let|spread|repeat)"), option.Body);
            }
        }

        static string FillIn(string template, AgentSim owner, AgentSim other) => Regex.Replace(template, @"\{(\w+)(?:\.(\w+))?}", m =>
        {
            var who = m.Groups[1].Value == "owner" ? owner : other;
            return m.Groups[2].Success ? EpisodeWords.Grammar(who, m.Groups[2].Value) : CastNames.Of(who);
        });

        [Test]
        public void TheWarnOptionFollowsTheSameWeightsAsTheRoll()
        {
            foreach (var (answer, key) in new[] { (WarnAnswer.Tell, "warn_tell"), (WarnAnswer.Blame, "warn_blame_nobody"), (WarnAnswer.Quiet, "warn_quiet") })
            {
                var sure = AtChoice(Still(1, Answers(answer)));
                string body = sure.Card.Options[2].Body;
                Assert.IsTrue(Says(key + "_probably", body), body);
                foreach (string other in new[] { "warn_tell", "warn_blame_nobody", "warn_quiet" }.Where(k => k != key))
                    Assert.IsFalse(Says(other + "_probably", body) || Says(other + "_might", body), body);
                sure.Answer(2);
                Assert.AreEqual(answer, sure.WarnAnswer);
            }
            // Two that are as likely as each other are both only a "might", and the third is not mentioned.
            var even = Answers(WarnAnswer.Tell);
            even.warn.blame.start = even.warn.tell.start;
            even.warn.probably = 0.51f;
            string both = AtChoice(Still(1, even)).Card.Options[2].Body;
            Assert.IsTrue(Says("warn_tell_might", both) && Says("warn_blame_nobody_might", both), both);
            Assert.IsFalse(both.Contains("stop talking"), both);
        }

        [Test]
        public void TheAirOptionNamesThoseWhoWouldAndWouldNot()
        {
            string kind = AtChoice(Still(1, Kind(1f))).Card.Options[0].Body, unkind = AtChoice(Still(1, Kind(0f))).Card.Options[0].Body, unsure = AtChoice(Still(1, Kind(0.5f))).Card.Options[0].Body;
            Assert.IsTrue(Says("air_kind", kind) && !Says("air_unkind", kind), kind);
            Assert.IsTrue(Says("air_unkind_only", unkind) && !Says("air_unkind", unkind) && !Says("air_kind", unkind), unkind);
            Assert.IsTrue(Says("air_unsure", unsure), unsure);
        }

        [Test]
        public void ReadingTheChoiceCardRollsNothing()
        {
            // The same things happen whatever the card had to say about the chances.
            for (int seed = 1; seed <= 6; seed++)
            {
                var silent = EpisodeData.Load();
                silent.warn.probably = silent.warn.might = 2f;
                foreach (var choice in new[] { EpisodeChoice.Air, EpisodeChoice.Warn })
                    Assert.AreEqual(Facts(EpisodeStage.Play(Still(seed), choice)), Facts(EpisodeStage.Play(Still(seed, silent), choice)), $"seed {seed}");
            }
        }

        // --- Nobody says what they do not know ---

        static IEnumerable<string> Phrases(string text)
        {
            var words = Regex.Matches(text.ToLowerInvariant(), @"[a-z0-9']+").Cast<Match>().Select(m => m.Value).ToArray();
            for (int i = 0; i + 4 <= words.Length; i++)
                yield return string.Join(" ", words, i, 4);
        }

        [Test]
        public void ASecretIsQuotedOnTheChoiceCardAndNowhereElse()
        {
            var pool = SecretPool.Load();
            var hidden = new HashSet<string>(pool.Characters.SelectMany(c => c.secrets).SelectMany(s => Phrases(s.text)));
            foreach (var entry in Lines.Shared.Concat(Lines.People.SelectMany(p => p.lines)))
                foreach (string line in entry.say)
                    Assert.IsFalse(Phrases(line).Any(hidden.Contains), $"{entry.key} gives a secret away: {line}");
            for (int seed = 1; seed <= 4; seed++)
                foreach (var choice in Choices)
                {
                    var episode = EpisodeStage.New(seed);
                    var said = new List<string>();
                    episode.Said += (_, line, __) => said.Add(line);
                    episode.Sim.Conversations.LineSpoken += (_, __, ___, line, ____, _____) => said.Add(line);
                    episode.Sim.ActionStarted += (_, decision) => said.Add(decision.Reason ?? "");
                    var cards = Watch(episode);
                    EpisodeStage.Play(episode, choice);
                    said.AddRange(cards.Where(c => c.Kind != EpisodeCardKind.Choice).SelectMany(Everything));
                    foreach (string line in said)
                        Assert.IsFalse(Phrases(line).Any(hidden.Contains), "gives a secret away: " + line);
                    var quote = cards.Single(c => c.Kind == EpisodeCardKind.Choice).Lines[0];
                    Assert.AreEqual(episode.Tape.Text, quote.Text);
                }
        }

        [Test]
        public void NobodyReactsToATapeTheyHaveNotHeard()
        {
            for (int seed = 1; seed <= 4; seed++)
                foreach (var choice in Choices)
                {
                    var episode = EpisodeStage.New(seed);
                    var voices = Lines.People.ToDictionary(p => p.id);
                    bool From(AgentSim who, string line, params string[] keys) => keys.Any(key =>
                        voices[who.Id].lines.Single(l => l.key == key).say.Any(t => Regex.IsMatch(line, "^" + Regex.Replace(Regex.Escape(t), @"\\\{[^}]+}", "[\\w:]+") + "$")));
                    void Check(AgentSim who, string line)
                    {
                        if (From(who, line, "kind", "unkind", "visit_kind", "visit_unkind", "accused_knows"))
                            Assert.IsTrue(episode.Tape.Secret.KnownBy(who.Id), $"{who.Name} does not know: {line}");
                        if (From(who, line, "ask", "accused"))
                            Assert.IsFalse(episode.Tape.Secret.KnownBy(who.Id), $"{who.Name} does know: {line}");
                    }
                    episode.Said += (who, line, _) => Check(who, line);
                    episode.Sim.Conversations.LineSpoken += (_, who, __, line, ___, ____) => { if (episode.Choice != EpisodeChoice.None) Check(who, line); };
                    EpisodeStage.Play(episode, choice);
                }
        }

        // --- The words ---

        [Test]
        public void EverybodyHasTheirOwnWordsForEverythingAndNoneWithADash()
        {
            var keys = Lines.People.Single(p => p.id == EpisodeWords.Anyone).lines.Select(l => l.key).ToList();
            CollectionAssert.AreEquivalent(PersonalityProfile.CastIds.Append(EpisodeWords.Anyone), Lines.People.Select(p => p.id));
            foreach (var voice in Lines.People)
                CollectionAssert.AreEquivalent(keys, voice.lines.Select(l => l.key), voice.id);
            CollectionAssert.AllItemsAreUnique(Lines.Shared.Select(e => e.key));
            foreach (var entry in Lines.Shared.Concat(Lines.People.SelectMany(p => p.lines)))
            {
                Assert.IsNotEmpty(entry.say, entry.key);
                foreach (string line in entry.say)
                    StringAssert.DoesNotMatch("[\u2013\u2014]", line);
            }
            // No two of them ever say the same thing.
            var all = Lines.People.SelectMany(p => p.lines.SelectMany(l => l.say).Distinct()).ToList();
            CollectionAssert.AllItemsAreUnique(all);
        }

        [Test]
        public void PronounsAndVerbsComeFromTheCharacterData()
        {
            var sim = EpisodeStage.Set(1);
            AgentSim Who(string id) => sim.Agents.Single(a => a.Id == id);
            Assert.AreEqual("He himself his him", string.Join(" ", new[] { "He", "himself", "his", "him" }.Select(f => EpisodeWords.Grammar(Who("bob"), f))));
            Assert.AreEqual("She herself her her", string.Join(" ", new[] { "He", "himself", "his", "him" }.Select(f => EpisodeWords.Grammar(Who("alice"), f))));
            var they = SecretStage.Five(1, booth: false).AddAgent(new PersonalityProfile { Id = "sam", Name = "Sam" }, new Vector2(120f, 110f));
            Assert.AreEqual("They themselves are have", string.Join(" ", new[] { "He", "himself", "is", "has" }.Select(f => EpisodeWords.Grammar(they, f))));
        }

        // --- The same again ---

        // Everything that happened, with the step it happened at.
        static string Facts(Episode episode)
        {
            var text = new StringBuilder();
            foreach (var r in episode.Records)
                text.Append($"{r.Minutes:R} {r.Kind} {r.Who?.Id} {r.Other?.Id} {r.Amount:R} {r.Memory?.Kind} {r.Deed?.Text}\n");
            foreach (var agent in episode.Sim.Agents)
                text.Append($"{agent.Id} {agent.Position.x:R} {agent.Position.y:R} {agent.State} {episode.Desk.TrustOf(agent):R} " + string.Join(" ", agent.Memories.All.Select(m => $"{m.Kind}/{m.Who}/{m.Minutes:R}")) + "\n");
            return text.Append($"{episode.Ending} {episode.Steps} {episode.Sim.Clock.GameMinutes:R} next {episode.Sim.Value():R}").ToString();
        }

        // As the game runs it: by frames, at some speed, answering a card after it has been up a while.
        static string Frames(int seed, EpisodeChoice choice, Func<int, float> delta, Func<int, int> speed, out string words)
        {
            var episode = EpisodeStage.New(seed);
            var log = new StringBuilder();
            episode.Said += (who, line, _) => log.Append($"{episode.Steps} {who.Id}: {line}\n");
            episode.Sim.Conversations.LineSpoken += (_, who, __, line, ___, ____) => log.Append($"{episode.Steps} {who.Id}: {line}\n");
            episode.CardChanged += () => { if (episode.Card != null) log.Append($"{episode.Steps} " + string.Join(" / ", Everything(episode.Card)) + "\n"); };
            for (int frame = 0; !EpisodeStage.AtWrap(episode); frame++)
            {
                Assert.Less(frame, 2000000, "stuck");
                if (episode.Card == null)
                    episode.Sim.Clock.SetSpeed(speed(frame));
                else if (frame % 7 == 0)
                    episode.Answer(EpisodeStage.AtChoice(episode) ? (int)choice - 1 : 0);
                episode.Advance(delta(frame));
            }
            words = log.ToString();
            return Facts(episode);
        }

        [Test]
        public void TheSameSeedAndChoiceGiveTheSameEpisodeHoweverItIsWatched()
        {
            foreach (var choice in Choices)
            {
                string slow = Frames(9, choice, _ => 1f / 60f, _ => 1, out string slowWords);
                string again = Frames(9, choice, _ => 1f / 60f, _ => 1, out string againWords);
                string fast = Frames(9, choice, f => f % 3 == 0 ? 0.041f : 0.007f, _ => 3, out string fastWords);
                string mixed = Frames(9, choice, f => 0.005f + f % 11 * 0.004f, f => f / 200 % 4, out string mixedWords); // with pauses
                Assert.AreEqual(slow, again);
                Assert.AreEqual(slow, fast);
                Assert.AreEqual(slow, mixed);
                Assert.AreEqual(slowWords, againWords);
                Assert.AreEqual(slowWords, fastWords);
                Assert.AreEqual(slowWords, mixedWords);
            }
        }

        [Test]
        public void AFasterSpeedTakesMoreStepsAndNotBiggerOnes()
        {
            int Steps(int speed)
            {
                var episode = EpisodeStage.New(1);
                episode.SkipOpening();
                episode.Sim.Clock.SetSpeed(speed);
                for (int i = 0; i < 64; i++)
                    episode.Advance(1f / 64f);
                Assert.AreEqual(480f + episode.Steps * Episode.StepMinutes, episode.Sim.Clock.GameMinutes, 1e-3f);
                return episode.Steps;
            }
            Assert.AreEqual(128, Steps(1));
            Assert.AreEqual(128 * 2, Steps(2));
            Assert.AreEqual(0, Steps(0));
            Assert.Greater(Steps(3), Steps(2));
        }

        [Test]
        public void TheChoiceDoesNotReachBackAndTheSeedsDiffer()
        {
            string Before(EpisodeChoice choice, int seed)
            {
                var episode = EpisodeStage.Play(EpisodeStage.New(seed), choice);
                return string.Join("\n", episode.Records.TakeWhile(r => r.Kind != RecordKind.Choice).Select(r => $"{r.Minutes:R} {r.Kind} {r.Who?.Id} {r.Other?.Id}"));
            }
            Assert.AreEqual(Before(EpisodeChoice.Air, 1), Before(EpisodeChoice.Warn, 1));
            Assert.AreNotEqual(Before(EpisodeChoice.Air, 1), Before(EpisodeChoice.Air, 2));
        }

        [Test]
        public void AKeyCannotPickForYouAndTheWrapStaysUp()
        {
            var episode = AtChoice(EpisodeStage.New(1));
            Assert.IsTrue(episode.Card.MustChoose);
            episode.Answer(-1);
            episode.Answer(3);
            episode.SkipOpening();
            Assert.IsTrue(EpisodeStage.AtChoice(episode));
            ToWrapWith(episode, EpisodeChoice.Air);
            episode.Answer(0);
            Assert.IsTrue(EpisodeStage.AtWrap(episode));
        }

        [Test]
        public void KeepWatchingGoesOnAsFreePlayInTheSameSimulation()
        {
            var sim = EpisodeStage.Set(1);
            var brain = sim.Brain;
            var episode = new Episode(sim, Answers(WarnAnswer.Quiet));
            EpisodeStage.Play(episode, EpisodeChoice.Warn);
            int known = episode.Records.Count;
            var people = sim.Agents.Select(a => a.Position).ToList();
            episode.KeepWatching();
            Assert.IsFalse(episode.IsRunning);
            Assert.IsNull(episode.Card);
            Assert.AreSame(brain, sim.Brain);
            Assert.IsFalse(sim.Clock.IsPaused);
            CollectionAssert.AreEqual(people, sim.Agents.Select(a => a.Position));
            float from = sim.Clock.GameMinutes;
            episode.Advance(1f);
            Assert.AreEqual(from, sim.Clock.GameMinutes, "the episode is still stepping it");
            for (int i = 0; i < 60 * 400; i++)
                sim.Tick(1f / 60f);
            Assert.AreEqual(from + 400f, sim.Clock.GameMinutes, 1f);
            Assert.AreEqual(known, episode.Records.Count);
        }
    }
}
