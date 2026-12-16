using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>Cutting the episode: what becomes footage, how it is graded, what it costs, and the night after.</summary>
    public class CutTests
    {
        static readonly EpisodeChoice[] Choices = { EpisodeChoice.Air, EpisodeChoice.Bury, EpisodeChoice.Warn };
        static readonly CutData Data = CutData.Load();

        static Episode AtDesk(int seed, EpisodeChoice choice, bool moves = false)
        {
            var episode = EpisodeStage.Play(moves ? EpisodePacing.WithMoves(seed) : EpisodeStage.New(seed), choice);
            episode.StartCut();
            Assert.AreEqual(EpisodeCardKind.Cut, episode.Card.Kind);
            return episode;
        }

        static void Pick(Episode episode, params int[] ids)
        {
            foreach (int id in episode.Cut.picks.Where(p => p >= 0).ToList())
                episode.PickMoment(id);
            foreach (int id in ids)
                episode.PickMoment(id);
            CollectionAssert.AreEqual(ids, episode.Cut.picks);
        }

        static EpisodeCard Show(Episode episode, params int[] ids)
        {
            Pick(episode, ids);
            episode.ShowCut();
            Assert.AreEqual(EpisodeCardKind.Grades, episode.Card.Kind);
            return episode.Card;
        }

        static string Text(EpisodeCard card) => string.Join("\n", card.Audiences.SelectMany(a => new[] { a.Name, a.Letter, a.Summary }.Concat(a.Comments))
            .Concat(card.Moments.Select(m => $"{m.Place} {m.Time} {m.Caption} {m.Line}")).Concat(card.Lines.Concat(card.Warnings).Select(l => l.Text)));

        static string Letters(FootageClip[] cut) => string.Concat(Data.audiences.Select(a => CutScreening.Grade(Data, a, cut).letter));

        // Everything about everybody, to the last bit.
        static string State(Simulation sim) => string.Join("\n", sim.Agents.Select(a => FormattableString.Invariant($"{a.Id} {a.Position.x:R} {a.Position.y:R} {a.State} {sim.Producer.TrustOf(a):R} ") +
            string.Join(" ", Enum.GetValues(typeof(NeedType)).Cast<NeedType>().Select(n => a.Needs.Get(n).ToString("R"))) + " " + string.Join(" ", a.Memories.All.Select(m => FormattableString.Invariant($"{m.Kind}/{m.Who}/{m.Strength:R}/{m.Minutes:R}"))))) +
            FormattableString.Invariant($"\n{sim.Clock.GameMinutes:R} {sim.Value():R}");

        // --- Footage ---

        [Test]
        public void NothingIsFootageThatThePlayerDidNotSeeOrHear()
        {
            int clips = 0, told = 0, inPrivate = 0;
            for (int seed = 1; seed <= 10; seed++)
                foreach (var choice in Choices)
                {
                    var episode = EpisodeStage.New(seed);
                    var sim = episode.Sim;
                    var heard = new HashSet<string>();  // in a bubble, in the booth or on a card
                    var shown = new HashSet<string>();  // "Dot told Pip.", by the clock
                    episode.CardChanged += () =>
                    {
                        foreach (var line in episode.Card == null ? new EpisodeLine[0] : episode.Card.Lines.Concat(episode.Card.People))
                            foreach (string part in line.Text.Split('\n'))
                                heard.Add(part);
                    };
                    episode.Said += (_, line, __) => heard.Add(line);
                    sim.Conversations.LineSpoken += (_, __, ___, line, ____, _____) => heard.Add(line);
                    sim.Secrets.BoothLine += (_, line, __) => heard.Add(line);
                    sim.Secrets.Whispered += (_, __, line) => heard.Add(line);
                    episode.Told += (teller, listener, _) => shown.Add($"{teller.Id} {listener.Id} {sim.Clock.GameMinutes:R}");
                    EpisodeStage.Until(episode, () => EpisodeStage.AtChoice(episode), "the choice");
                    if (seed % 2 == 0)
                        sim.Producer.Issue((ProducerMove)(seed % 3), sim.Agents[0], sim.Agents[1]);
                    EpisodeStage.Play(episode, choice);
                    foreach (var note in episode.Desk.Deeds)
                        heard.Add(note.Said); // on the producer's panel, inside the note
                    foreach (var line in episode.Card.People)
                        foreach (string part in line.Text.Split('\n'))
                            heard.Add(part);

                    foreach (var clip in episode.Footage)
                    {
                        clips++;
                        Assert.Contains(clip.line, heard.ToList(), $"seed {seed} {choice}: {clip.kind}");
                        if (clip.kind == "told" || clip.kind == "out" || clip.kind == "out_own")
                        {
                            told++;
                            Assert.Contains($"{clip.who} {clip.other} {clip.minutes:R}", shown.ToList(), $"seed {seed} {choice}: nobody was shown this");
                        }
                        if (clip.secret != "")
                            Assert.IsTrue(sim.Secrets.Admissions.Any(a => a.Secret?.Id == clip.secret && a.Minutes <= clip.minutes), $"seed {seed} {choice}: the player never heard {clip.secret}");
                    }
                    foreach (var secret in sim.Secrets.All)
                        foreach (var telling in secret.Tellings.Where(t => t.From != Secret.Tape && !shown.Contains($"{t.From} {t.To} {t.Minutes:R}")))
                        {
                            inPrivate++;
                            Assert.IsFalse(episode.Footage.Any(c => c.secret == secret.Id && c.owner == secret.Owner && c.minutes == telling.Minutes && c.who == telling.From), $"seed {seed} {choice}: told in private, and it is footage");
                        }
                }
            Assert.Greater(clips, 500);
            Assert.Greater(told, 10);
            Assert.Greater(inPrivate, 10, "nobody told anything in private, so this shows nothing");
        }

        [Test]
        public void ATapeThatWasBuriedIsGone()
        {
            for (int seed = 1; seed <= 12; seed++)
            {
                var episode = AtDesk(seed, EpisodeChoice.Bury);
                Assert.IsTrue(episode.Footage.Any(c => c.kind == "confession" && c.line == episode.Tape.Text));
                Assert.IsFalse(episode.Cut.footage.Any(c => c.line == episode.Tape.Text), $"seed {seed}");
            }
        }

        [Test]
        public void EveryDayGivesSixToNineOfMoreThanOneKindAndInOrder()
        {
            for (int seed = 1; seed <= 20; seed++)
                foreach (var choice in Choices)
                {
                    var footage = AtDesk(seed, choice, seed % 2 == 0).Cut.footage;
                    Assert.That(footage.Count, Is.InRange(6, 9), $"seed {seed} {choice}");
                    Assert.Greater(footage.Select(c => Data.Of(c.kind).tag).Distinct().Count(), 2);
                    CollectionAssert.AllItemsAreUnique(footage.Select(c => c.id));
                    CollectionAssert.AreEqual(footage.OrderBy(c => c.minutes).Select(c => c.id), footage.Select(c => c.id));
                }
        }

        // Nobody does anything by themselves, the opening is skipped, and nothing is asked of anybody but what the episode must.
        [Test]
        public void TheQuietestDayThereCanBeStillGivesSix([Values(1, 2, 3, 4, 5, 6)] int seed)
        {
            foreach (var choice in Choices)
            {
                var episode = EpisodeTests.Still(seed, EpisodeTests.Asks(false));
                episode.SkipOpening();
                EpisodeStage.Play(episode, choice);
                episode.StartCut();
                Assert.GreaterOrEqual(episode.Cut.footage.Count, 6, $"{choice}");
                Show(episode, episode.Cut.footage.Take(3).Select(c => c.id).ToArray());
            }
        }

        [Test]
        public void ADayWithNoTapeAndNothingElseStillGivesSix()
        {
            var sim = SecretStage.Five(1, booth: false);
            sim.Brain = _ => Decision.Idle;
            var episode = EpisodeTests.ToWrap(new Episode(sim));
            episode.StartCut();
            Assert.GreaterOrEqual(episode.Cut.footage.Count, 6);
        }

        // What somebody tells about a third person is not how they are with whoever they tell it to.
        [Test]
        public void AKindMomentIsNotQuotedWithAGrumbleAboutSomebodyElse()
        {
            int kind = 0, news = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                var footage = EpisodeStage.Play(EpisodeStage.New(seed), Choices[seed % 3]).Footage;
                var told = footage.Where(c => c.kind == "grumble" || c.kind == "praise").ToList();
                news += told.Count;
                foreach (var clip in footage.Where(c => c.kind == "kind" || c.kind == "row" || c.kind == "cold"))
                {
                    kind++;
                    Assert.IsFalse(told.Any(t => t.who == clip.who && t.line == clip.line), $"seed {seed}: {clip.line}");
                }
            }
            Assert.Greater(kind, 100);
            Assert.Greater(news, 100);
        }

        // --- The desk ---

        [Test]
        public void TheWrapOffersTheCutFirstAndTheDeskTakesThreeInOrder()
        {
            var episode = EpisodeStage.Play(EpisodeStage.New(1), EpisodeChoice.Air);
            var wrap = episode.Card;
            CollectionAssert.AreEqual(new[] { "Cut the episode", "Play again", "Keep watching" }, wrap.Options.Select(o => o.Label));
            episode.PickMoment(0);
            episode.ShowCut();
            Assert.AreSame(wrap, episode.Card, "nothing but StartCut opens the desk");
            episode.StartCut();
            var ids = episode.Cut.footage.Select(c => c.id).ToList();
            episode.ShowCut();
            Assert.AreEqual(EpisodeCardKind.Cut, episode.Card.Kind, "there is nothing to show yet");
            Pick(episode, ids[0], ids[1], ids[2]);
            episode.PickMoment(ids[3]);
            CollectionAssert.AreEqual(new[] { ids[0], ids[1], ids[2] }, episode.Cut.picks, "there were only three places");
            episode.PickMoment(ids[0]);
            episode.PickMoment(ids[3]);
            CollectionAssert.AreEqual(new[] { ids[3], ids[1], ids[2] }, episode.Cut.picks, "the empty place is the one that is filled");
            episode.SwapMoments(1);
            CollectionAssert.AreEqual(new[] { ids[3], ids[2], ids[1] }, episode.Cut.picks);
            episode.SwapMoments(2);
            episode.PickMoment(9999);
            CollectionAssert.AreEqual(new[] { ids[3], ids[2], ids[1] }, episode.Cut.picks);
            episode.Answer(0);
            Assert.AreEqual(EpisodeCardKind.Cut, episode.Card.Kind);
            episode.LeaveCut();
            Assert.AreSame(wrap, episode.Card);
            episode.StartCut();
            CollectionAssert.AreEqual(new[] { ids[3], ids[2], ids[1] }, episode.Cut.picks, "it is all still there");
            episode.ShowCut();
            Assert.AreEqual(EpisodeCardKind.Grades, episode.Card.Kind);
            episode.StartCut();
            Assert.IsEmpty(episode.Cut.grades);
        }

        [Test]
        public void EveryMomentSaysWhoWhenAndOneLineThatWasSaid()
        {
            foreach (var choice in Choices)
            {
                var episode = AtDesk(3, choice, true);
                foreach (var moment in episode.Card.Moments)
                {
                    StringAssert.IsMatch(@"^\d\d:\d\d$", moment.Time);
                    StringAssert.StartsWith(CastNames.Of(moment.Who), moment.Caption);
                    Assert.IsNotEmpty(moment.Line);
                    Assert.IsNotEmpty(moment.TagWord);
                }
            }
        }

        // --- The grades ---

        static string Reasons(Episode episode) => string.Join("\n", episode.Cut.grades.Select(g => $"{g.audience} {g.letter} {g.score:R} " +
            string.Join(" ", g.reasons.Concat(g.comments).Select(r => $"{r.what}/{r.clip}/{r.second}/{r.who}/{r.worth:R}/{r.weak}"))));

        [Test]
        public void TheSameSeedFootageAndCutGetTheSameGradesWhateverWasShownBefore()
        {
            var words = new List<string>();
            for (int run = 0; run < 2; run++)
            {
                var episode = AtDesk(5, EpisodeChoice.Warn, true);
                var ids = episode.Cut.footage.Select(c => c.id).ToList();
                string all = Text(Show(episode, ids[4], ids[0], ids[2])), reasons = Reasons(episode);
                foreach (var between in new[] { new[] { 1, 2, 3 }, new[] { 2, 0, 4 }, new[] { 4, 0, 2 } })
                {
                    episode.StartCut();
                    all += Text(Show(episode, between.Select(i => ids[i]).ToArray()));
                }
                episode.StartCut();
                all += Text(Show(episode, ids[4], ids[0], ids[2]));
                Assert.AreEqual(reasons, Reasons(episode), "what was shown before has changed a grade or a reason");
                words.Add(all);
            }
            Assert.AreEqual(words[0], words[1], "the same cuts in the same order were spoken of in other words");
        }

        [Test]
        public void NoLineIsSaidAboutTwoCutsInARow()
        {
            int lines = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                var episode = AtDesk(seed, Choices[seed % 3], seed % 2 == 0);
                var cuts = CutPacing.Cuts(episode.Cut.footage.ToList()).Where((_, i) => i % 11 == 0).ToList();
                var before = new List<string>();
                var read = new List<string>();
                foreach (var cut in cuts.SelectMany(c => new[] { c, c })) // the same one again as well
                {
                    if (episode.Card.Kind != EpisodeCardKind.Cut)
                        episode.StartCut();
                    var card = Show(episode, cut.Select(c => c.id).ToArray());
                    var now = card.Audiences.SelectMany(a => a.Comments.Append(a.Summary)).ToList();
                    Assert.IsEmpty(now.Intersect(read), $"seed {seed}");
                    Assert.IsEmpty(episode.Cut.spoken.Intersect(before), $"seed {seed}: the same words with other names in them");
                    CollectionAssert.AllItemsAreUnique(episode.Cut.spoken);
                    before = episode.Cut.spoken.ToList();
                    read = now;
                    lines += now.Count;
                }
            }
            Assert.Greater(lines, 1000);
        }

        [Test]
        public void TheCommentsExplainTheGrade()
        {
            var grades = new Dictionary<string, int>();
            for (int seed = 1; seed <= 30; seed++)
                foreach (var cut in CutPacing.Cuts(AtDesk(seed, Choices[seed % 3], seed % 2 == 0).Cut.footage))
                    foreach (var audience in Data.audiences)
                    {
                        var grade = CutScreening.Grade(Data, audience, cut);
                        string where = $"seed {seed}, {audience.id} {grade.letter}: " + string.Join(", ", cut.Select(c => c.kind)) + " / " + string.Join(", ", grade.comments.Select(c => $"{c.what} {c.worth:0.0}"));
                        int praise = grade.comments.Count(c => c.worth > 0f), complaints = grade.comments.Count(c => c.worth < 0f);
                        Assert.That(praise + complaints, Is.InRange(2, 3), where);
                        Assert.AreEqual(praise + complaints, grade.comments.Count, where);
                        for (int i = 1; i < grade.comments.Count; i++)
                            Assert.GreaterOrEqual(Mathf.Abs(grade.comments[i - 1].worth), Mathf.Abs(grade.comments[i].worth), "the biggest is not first. " + where);
                        if (grade.letter == "A") Assert.AreEqual(0, complaints, where);
                        if (grade.letter == "B") Assert.Greater(praise, complaints, where);
                        if ("CDF".Contains(grade.letter)) Assert.Greater(complaints, 0, where);
                        if (grade.letter == "F") Assert.Greater(complaints, praise, where);
                        // The biggest thing of all that cost it is always among them.
                        if ("DF".Contains(grade.letter) && grade.reasons.Any(r => r.worth < 0f))
                            Assert.LessOrEqual(grade.comments.Min(c => c.worth), grade.reasons.Min(r => r.worth), where);
                        grades[grade.letter] = grades.TryGetValue(grade.letter, out int n) ? n + 1 : 1;
                    }
            Assert.AreEqual(5, grades.Count);
            Assert.Greater(grades.Values.Min(), 200);
        }

        [Test]
        public void AnotherCutGetsAnotherGradeAndSoDoesAnotherOrder()
        {
            int trios = 0, turned = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                var cuts = CutPacing.Cuts(AtDesk(seed, EpisodeChoice.Air).Cut.footage).ToList();
                Assert.Greater(cuts.Select(Letters).Distinct().Count(), 5, $"seed {seed}");
                foreach (var three in cuts.GroupBy(c => string.Join(",", c.Select(x => x.id).OrderBy(x => x))))
                {
                    trios++;
                    turned += three.Select(Letters).Distinct().Count() > 1 ? 1 : 0;
                }
            }
            Assert.Greater(turned, trios / 2, "the order hardly matters");
        }

        [Test]
        public void BothAudiencesUseEveryGradeAndPleasingBothIsRareButCanBeDone()
        {
            var seen = Data.audiences.Select(_ => new HashSet<char>()).ToArray();
            int cuts = 0, both = 0;
            for (int seed = 1; seed <= 12; seed++)
                foreach (var choice in Choices)
                    foreach (var cut in CutPacing.Cuts(AtDesk(seed, choice).Cut.footage))
                    {
                        string letters = Letters(cut);
                        for (int i = 0; i < seen.Length; i++)
                            seen[i].Add(letters[i]);
                        cuts++;
                        both += letters == "AA" ? 1 : 0;
                    }
            foreach (var letters in seen)
                Assert.AreEqual("ABCDF", string.Concat(letters.OrderBy(l => l)));
            Assert.Greater(both, 0);
            Assert.Less(both, cuts / 100);
        }

        // Boo only listened to the moan about Peel, and the moment does not name Boo. So it was no bad moment for Boo.
        [Test]
        public void WhoeverOnlyListenedIsNotPartOfTheStory()
        {
            var moan = new FootageClip { id = 0, kind = "grumble", who = "bob", other = "alice", about = "emma" };
            var secret = new FootageClip { id = 1, kind = "confession", who = "clara" };
            FootageClip Nice(string to) => new FootageClip { id = 2, kind = "kind", who = "clara", other = to };
            bool Says(string audience, string what, params FootageClip[] cut) => CutScreening.Grade(Data, Data.Watching(audience), cut).reasons.Any(r => r.what == what);
            Assert.IsFalse(Says("blankets", "after_row", moan, secret, Nice("alice")));
            Assert.IsTrue(Says("blankets", "after_row", moan, secret, Nice("emma")));
            Assert.IsTrue(Says("blankets", "jumps", moan, Nice("alice"), new FootageClip { id = 3, kind = "joke", who = "emma", other = "dave" }));
        }

        [Test]
        public void ThereAreWordsForEveryMomentAndEveryComment()
        {
            var words = EpisodeWords.Load(1);
            foreach (var kind in Data.kinds)
            {
                Assert.IsTrue(words.Knows("cut_clip_" + kind.id), kind.id);
                Assert.IsTrue(words.Knows("cut_tag_" + kind.tag), kind.tag);
            }
            foreach (var character in SecretPool.Load().Characters)
                foreach (var secret in character.secrets)
                    Assert.IsTrue(words.Knows("cut_secret_" + secret.id), secret.id);
            foreach (var audience in Data.audiences)
                foreach (char letter in "ABCDF")
                    Assert.IsTrue(words.Knows($"cut_{audience.id}_{letter}"));
            // Every sort of comment, in at least two ways, or it would have to be repeated.
            var tags = Data.kinds.Select(k => k.tag).Distinct().ToList();
            foreach (var audience in Data.audiences)
            {
                string place = audience.opening > 1f ? "opening" : "ending";
                var sorts = tags.SelectMany(t => new[] { t + "_good", t + "_bad" }).Concat(new[] { place + "_good", place + "_bad", place + "_weak", "weak", "thread", "jumps", "repeat" })
                    .Concat(audience.afterRow != 0f ? new[] { "after_row" } : new string[0]).Concat(audience.payoff != 0f ? new[] { "payoff" } : new string[0]).Concat("ABCDF".Select(l => l.ToString()));
                foreach (string sort in sorts)
                    Assert.GreaterOrEqual(words.Shared.SingleOrDefault(e => e.key == $"cut_{audience.id}_{sort}")?.say.Length ?? 0, 2, $"{audience.id} {sort}");
            }
        }

        [Test]
        public void EachAudienceSaysTwoOrThreeThingsAboutWhatWasPicked()
        {
            for (int seed = 1; seed <= 6; seed++)
            {
                var episode = AtDesk(seed, Choices[seed % 3], seed % 2 == 0);
                foreach (var cut in CutPacing.Cuts(episode.Cut.footage.ToList()).Where((_, i) => i % 23 == 0).ToList())
                {
                    if (episode.Card.Kind != EpisodeCardKind.Cut)
                        episode.StartCut();
                    var card = Show(episode, cut.Select(c => c.id).ToArray());
                    Assert.AreEqual(2, card.Audiences.Count);
                    foreach (var audience in card.Audiences)
                    {
                        Assert.That(audience.Comments.Count, Is.InRange(2, 3));
                        CollectionAssert.AllItemsAreUnique(audience.Comments);
                        Assert.IsNotEmpty(audience.Summary);
                        foreach (string line in audience.Comments.Append(audience.Summary))
                            StringAssert.DoesNotContain("{", line);
                    }
                    foreach (var grade in episode.Cut.grades)
                        foreach (var reason in grade.comments)
                            CollectionAssert.Contains(episode.Cut.picks, reason.clip);
                }
            }
        }

        // --- What comes of it ---

        // Kinds in which the secret on the tape is told, or somebody who was told it shows that they were. In the others nobody does:
        // asking what was cut and blaming somebody is for those who do not know, and the answers are the owner's, to the producer alone.
        static readonly string[] Carriers = { "confession", "told", "out", "out_own", "confide", "talk", "owns_up", "confront", "thanks", "thanks_false", "side_kind", "side_unkind", "visit_kind", "visit_unkind" };

        [Test]
        public void EveryKindOfMomentThatCarriesASecretIsKnownAndWarnedAboutAndLetsItOut()
        {
            CollectionAssert.AreEquivalent(Carriers, Data.kinds.Where(k => k.carries).Select(k => k.id));
            foreach (var kind in Data.kinds)
            {
                // A day on which the tape was buried and nobody but its owner knows.
                var episode = EpisodeTests.Still(2, EpisodeTests.Asks(false));
                EpisodeStage.Play(episode, EpisodeChoice.Bury);
                episode.StartCut();
                var secret = episode.Tape.Secret;
                Assert.IsFalse(secret.Exposed);
                var owner = episode.Owner;
                var others = EpisodeTests.Others(episode);
                var clip = new FootageClip { id = 900, kind = kind.id, minutes = 1200f, who = kind.id == "confession" ? owner.Id : others[0].Id, other = others[1].Id, line = "x" };
                if (kind.carries)
                    (clip.secret, clip.owner, clip.since) = (secret.Id, secret.Owner, secret.Minutes);
                episode.Cut.footage.Add(clip);
                var rest = episode.Cut.footage.Where(c => !Data.Of(c.kind).carries && c.id != 900).Take(2).Select(c => c.id);
                var card = Show(episode, rest.Append(900).ToArray());
                Assert.AreEqual(kind.carries ? 1 : 0, card.Warnings.Count, kind.id);
                if (kind.carries)
                {
                    StringAssert.StartsWith(CastNames.Of(owner) + "'s secret about ", card.Warnings[0].Text, kind.id);
                    StringAssert.Contains(CastNames.Of(owner), card.Lines[0].Text, $"{kind.id}: the owner will mind, and nobody says so");
                }
                Morning(episode);
                Assert.AreEqual(kind.carries, secret.Exposed, kind.id);
                Assert.LessOrEqual(owner.Memories.All.Count(m => m.Kind == MemoryKind.ProducerCut), 1);
            }
        }

        [Test]
        public void WhatIsRecordedSaysWhichSecretIsInItAndWasSeenAsItHappened()
        {
            var seen = new Dictionary<string, int>();
            // Days differ between .NET and the Editor, so it goes on until each of them has happened.
            for (int seed = 1; seed <= 30 || (seed <= 150 && seen.Keys.Count(k => k != "talk") < Carriers.Length - 1); seed++)
                foreach (var choice in Choices)
                {
                    var episode = seed > 25 ? EpisodePacing.WithMoves(seed) : EpisodeStage.New(seed);
                    var sim = episode.Sim;
                    var bubbles = new HashSet<string>();
                    sim.Conversations.LineSpoken += (_, who, to, line, __, ___) => bubbles.Add($"{who.Id}>{to.Id} {line}");
                    episode.Told += (who, to, _) => bubbles.Add($"{who.Id}>{to.Id} told at {sim.Clock.GameMinutes:R}");
                    EpisodeStage.Play(episode, choice);
                    foreach (var clip in episode.Footage.Where(c => Carriers.Contains(c.kind)))
                    {
                        seen[clip.kind] = seen.TryGetValue(clip.kind, out int n) ? n + 1 : 1;
                        Assert.IsNotEmpty(clip.secret, $"seed {seed} {choice}: {clip.kind}");
                        if (clip.kind == "confession")
                            continue;
                        // If the first tape got out there can be a second one, so it is whichever was the tape then.
                        var tape = sim.Secrets.Admissions.Single(x => x.Secret != null && x.Secret.Id == clip.secret && x.Secret.Owner == clip.owner && x.Secret.Minutes == clip.since);
                        Assert.LessOrEqual(tape.Minutes, clip.minutes);
                        Assert.AreNotEqual(tape.Text, clip.line, "the tape itself came back through another moment");
                        if (clip.kind == "told" || clip.kind == "out" || clip.kind == "out_own")
                            Assert.IsTrue(tape.Secret.Tellings.Any(t => t.From == clip.who && t.To == clip.other && t.Minutes == clip.minutes), $"seed {seed} {choice}: that was another secret");
                        if (!clip.kind.StartsWith("side") && seed <= 25) // the moves were made before anybody listened here
                            Assert.IsTrue(bubbles.Contains($"{clip.who}>{clip.other} {clip.line}") || bubbles.Contains($"{clip.who}>{clip.other} told at {clip.minutes:R}"), $"seed {seed} {choice}: nobody saw this {clip.kind}");
                    }
                }
            // Talking it over takes a tape that was out before 15:00. That is rare, and has a test of its own.
            CollectionAssert.AreEquivalent(Carriers.Where(k => k != "talk"), seen.Keys.Where(k => k != "talk"), "one of them never happened on these days");
        }

        static (Episode episode, int[] cut) WithABoothSecretStillIn(Func<Episode, bool> also = null)
        {
            for (int seed = 1; seed <= 40; seed++)
            {
                var episode = AtDesk(seed, EpisodeChoice.Bury);
                var clips = episode.Cut.footage;
                var secret = clips.Find(c => c.kind == "confession" && StillIn(episode, c));
                if (secret != null && (also == null || also(episode)))
                    return (episode, new[] { secret.id }.Concat(clips.Where(c => c.secret == "").Take(2).Select(c => c.id)).ToArray());
            }
            throw new AssertionException("no such day");
        }

        static bool StillIn(Episode episode, FootageClip clip) => !Said(episode, clip).Exposed;
        static Secret Said(Episode episode, FootageClip clip) => episode.Sim.Secrets.Admissions.Single(a => a.Agent.Id == clip.who && a.Minutes == clip.minutes).Secret;

        static void Morning(Episode episode, int steps = 5000)
        {
            episode.KeepWatching();
            for (int guard = 0; episode.RunNight(steps); guard++)
                Assert.Less(guard, 200000);
        }

        [Test]
        public void ASecretThatWillGetOutIsNamedWithItsOwnerBeforeAnythingHappens()
        {
            var (episode, cut) = WithABoothSecretStillIn(e => e.Cut.footage.Count(c => c.kind == "confession" && StillIn(e, c)) >= 2);
            var secrets = episode.Cut.footage.Where(c => c.kind == "confession" && StillIn(episode, c)).Take(2).ToList();
            int other = episode.Cut.footage.First(c => c.secret == "").id, another = episode.Cut.footage.Last(c => c.secret == "").id;
            string Name(FootageClip clip) => CastNames.Of(episode.Sim.Agents.Single(a => a.Id == clip.who));

            var both = Show(episode, secrets[0].id, secrets[1].id, other);
            Assert.AreEqual(2, both.Warnings.Count);
            for (int i = 0; i < 2; i++)
                StringAssert.StartsWith(Name(secrets[i]) + "'s secret about ", both.Warnings[i].Text);
            Assert.IsFalse(Said(episode, secrets[0]).Exposed, "the warning is not the thing itself");

            episode.StartCut();
            var one = Show(episode, other, secrets[1].id, another);
            Assert.AreEqual(1, one.Warnings.Count);
            StringAssert.StartsWith(Name(secrets[1]), one.Warnings[0].Text);

            episode.StartCut();
            Morning(WithNone());
            foreach (var secret in secrets)
                Assert.IsFalse(Said(episode, secret).Exposed && Said(episode, secret).Tellings.Any(t => t.From == Secret.Tape), "it was not in the cut");

            Episode WithNone()
            {
                var rest = episode.Cut.footage.Where(c => c.secret == "").Take(3).Select(c => c.id).ToArray();
                Assert.IsEmpty(Show(episode, rest).Warnings);
                return episode;
            }
        }

        [Test]
        public void WhoeverSaidItInTheBoothHoldsOneThingAgainstYouAndTheSecretIsOut()
        {
            var (episode, cut) = WithABoothSecretStillIn();
            var clip = episode.Cut.Clip(cut[0]);
            var secret = Said(episode, clip);
            var owner = episode.Sim.Agents.Single(a => a.Id == clip.who);
            var card = Show(episode, cut);
            StringAssert.Contains(CastNames.Of(owner), card.Lines[0].Text);
            float trust = 0f;
            IReadOnlyList<(AgentSim who, string line)> said = null;
            episode.Sim.Clock.TimeTick += _ => trust = episode.Sim.Producer.TrustOf(owner);
            episode.Morning += (who, _) => said = who;
            Morning(episode);
            Assert.AreEqual("08:00", episode.Sim.Clock.TimeString);
            Assert.IsTrue(secret.Exposed);
            foreach (var agent in episode.Sim.Agents)
                Assert.LessOrEqual(agent.Memories.All.Count(m => m.Kind == MemoryKind.ProducerCut), 1);
            var memory = owner.Memories.All.Single(m => m.Kind == MemoryKind.ProducerCut);
            Assert.AreEqual(Data.mind.booth, memory.Strength);
            Assert.AreEqual(trust - Data.mind.boothTrust, episode.Sim.Producer.TrustOf(owner), 0.01f);
            Assert.AreEqual(1, said.Count(s => s.who == owner));
            // One cause, one memory: nobody has two bad ones that came of this secret getting out.
            float now = episode.Sim.Clock.GameMinutes;
            foreach (var agent in episode.Sim.Agents)
                Assert.LessOrEqual(agent.Memories.All.Count(m => m.Minutes == now && m.Over == secret && m.Strength < 0f), 1 + secret.Tellings.Count(t => agent == owner && t.From != owner.Id));
        }

        [Test]
        public void WhatTheCutDoesIsWhatTheGradesCardSaid()
        {
            int marks = 0;
            for (int seed = 1; seed <= 24; seed++)
            {
                var episode = AtDesk(seed, Choices[seed % 3], seed % 2 == 0);
                var cuts = CutPacing.Cuts(episode.Cut.footage).ToList();
                var cut = cuts[seed * 37 % cuts.Count];
                Show(episode, cut.Select(c => c.id).ToArray());
                var promised = episode.Cut.marks.ToList();
                foreach (var one in promised.GroupBy(m => (m.who, m.about)))
                    Assert.AreEqual(1, one.Count(), "two memories for the same thing");
                Morning(episode);
                float now = episode.Sim.Clock.GameMinutes;
                // Somebody whose memory is full of things that matter more may not keep one, but never gets one that was not promised.
                void Kept(AgentSim agent, int due, int kept)
                {
                    if (agent.Memories.All.Count < Memories.Cap)
                        Assert.AreEqual(due, kept, $"seed {seed} {agent.Id}");
                    else
                        Assert.LessOrEqual(kept, due, $"seed {seed} {agent.Id}");
                }
                foreach (var agent in episode.Sim.Agents)
                {
                    int against = promised.Count(m => m.who == agent.Id && m.about == "");
                    Kept(agent, against, agent.Memories.All.Count(m => m.Kind == MemoryKind.ProducerCut && m.Minutes == now));
                    int about = promised.Count(m => m.who == agent.Id && m.why.StartsWith("heard"));
                    Kept(agent, about, agent.Memories.All.Count(m => m.Kind == MemoryKind.HeardOnScreen && m.Minutes == now));
                }
                marks += promised.Count;
            }
            Assert.Greater(marks, 20);
        }

        static bool Confide(Simulation sim, Secret secret, AgentSim teller, AgentSim listener) =>
            (bool)typeof(Secrets).GetMethod("Confide", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(sim.Secrets, new object[] { secret, teller, listener, null });

        [Test]
        public void ASecretThatGetsOutInTheNightIsStillKnownToEveryoneInTheMorning()
        {
            var (episode, cut) = WithABoothSecretStillIn(e => e.Cut.footage.Any(c => c.kind == "confession" && StillIn(e, c)) && Said(e, e.Cut.footage.Find(c => c.kind == "confession" && StillIn(e, c))).About == "");
            var sim = episode.Sim;
            var secret = Said(episode, episode.Cut.Clip(cut[0]));
            var owner = sim.Agents.Single(a => a.Id == secret.Owner);
            Assert.AreEqual(1, Show(episode, cut).Warnings.Count);
            IReadOnlyList<string> notes = null;
            episode.Morning += (_, all) => notes = all;
            episode.KeepWatching();
                        CollectionAssert.AreEqual(new[] { (secret.Id, secret.Owner, secret.Minutes) }, episode.Cut.letsOut.Select(s => (s.secret, s.owner, s.since)));
            episode.RunNight(128 * 240);
            // The owner tells one person after another, until it gets out the way secrets do.
            foreach (var listener in sim.Agents)
                Confide(sim, secret, owner, listener);
            Assert.IsTrue(secret.Exposed);
            Assert.AreEqual(Secrets.ExposureCount, secret.Tellings.Count);
            bool Knows(AgentSim who) => who == owner || secret.KnownBy(who.Id);
            Assert.IsFalse(sim.Agents.All(Knows), "somebody has to be left who does not know");
            while (episode.RunNight(5000)) { }

            Assert.IsTrue(sim.Agents.All(Knows), "the card said that everyone would know");
            CollectionAssert.Contains(notes, episode.Words.With("who", owner).Say("cut_is_out"));
            foreach (var agent in sim.Agents)
            {
                var about = agent.Memories.All.Where(m => m.Over == secret).ToList();
                CollectionAssert.AllItemsAreUnique(about.Select(m => (m.Kind, m.Who)), agent.Id);
                Assert.IsFalse(about.Any(m => m.Minutes == sim.Clock.GameMinutes), $"{agent.Id} got another one in the morning");
            }
        }

        // With no room left in somebody's memory, for each of the three kinds the morning can leave.
        [Test]
        public void TheMorningNeverPushesOutWhatCameOfASecret([Values(MemoryKind.ProducerCut, MemoryKind.HeardOnScreen, MemoryKind.LeakedMine)] MemoryKind kind, [Values(false, true)] bool room)
        {
            var episode = EpisodeStage.Play(EpisodeTests.Still(2, EpisodeTests.Asks(false)), EpisodeChoice.Air);
            episode.StartCut();
            var sim = episode.Sim;
            var tape = episode.Tape.Secret;
            Assert.IsTrue(tape.Exposed);
            var others = EpisodeTests.Others(episode);
            AgentSim who = kind == MemoryKind.LeakedMine ? episode.Owner : others[0], other = others[1], third = others[2];
            FootageClip Clip(int id, string sort, AgentSim speaker, AgentSim listener, AgentSim about = null) =>
                new FootageClip { id = id, kind = sort, minutes = 1200f, who = speaker.Id, other = listener.Id, about = about?.Id ?? "", line = "x" };
            var clip = kind == MemoryKind.ProducerCut ? Clip(900, "cold", who, other) : kind == MemoryKind.HeardOnScreen ? Clip(900, "grumble", other, third, who) : Clip(900, "told", other, third, who);
            if (kind == MemoryKind.LeakedMine)
                (clip.secret, clip.owner, clip.since) = (tape.Id, tape.Owner, tape.Minutes);
            episode.Cut.footage.AddRange(new[] { clip, Clip(901, "joke", third, other), Clip(902, "joke", third, other) });
            Show(episode, 900, 901, 902);
            Assert.AreEqual(1, episode.Cut.marks.Count(m => m.who == who.Id));
            episode.KeepWatching();
            // The clock counts whole minutes, and a minute is 128 steps. This stops two steps before 08:00.
            while (episode.Cut.due - sim.Clock.GameMinutes > 1f)
                Assert.IsTrue(episode.RunNight(1));
            Assert.IsTrue(episode.RunNight(126));

            // Twelve things: all of them out of another secret, and faint by now, or one that did not and is not as faint.
            float now = sim.Clock.GameMinutes;
            who.Memories.Fade(now + 1e6f);
            Assert.IsEmpty(who.Memories.All);
            var old = sim.Secrets.All.First(s => s != tape);
            for (int i = 0; i < Memories.Cap; i++)
                who.Memories.Add(i == 5 && room ? new Memory(MemoryKind.GoodTalk, third.Id, 1.5f, now) : new Memory(i == 0 ? MemoryKind.LeakedMine : MemoryKind.TrustedMe, other.Id, i == 0 ? -4f : 4f, now - 600f, "", old));
            var before = who.Memories.All.ToList();
            float trust = sim.Producer.TrustOf(who);
            Assert.IsFalse(episode.RunNight(128));

            var kept = who.Memories.All.Where(m => m.Over == old).ToList();
            CollectionAssert.AreEqual(before.Where(m => m.Over == old), kept, "something that came of a secret is gone");
            Assert.AreEqual(room ? 1 : 0, who.Memories.All.Count(m => m.Kind == kind && m.Minutes == sim.Clock.GameMinutes));
            Assert.AreEqual(Memories.Cap, who.Memories.All.Count);
            if (!room)
                CollectionAssert.AreEqual(before, who.Memories.All);
            if (kind == MemoryKind.ProducerCut)
                Assert.AreEqual(trust - Data.mind.worstTrust, sim.Producer.TrustOf(who), 0.01f, "they mind, remembered or not");
        }

        [Test]
        public void TalkingItOverIsNotTrustingSomebodyWithASecret([Values(EpisodeChoice.Bury, EpisodeChoice.Warn)] EpisodeChoice choice)
        {
            var episode = EpisodeTests.Known(3, choice == EpisodeChoice.Bury ? EpisodeTests.Asks(false) : EpisodeTests.Answers(WarnAnswer.Tell));
            var secret = episode.Tape.Secret;
            Assert.IsTrue(secret.Exposed, "it was out before the choice");
            float chosen = episode.Sim.Clock.GameMinutes;
            var spoken = new HashSet<string>();
            episode.Sim.Conversations.LineSpoken += (_, who, to, line, __, ___) => spoken.Add($"{who.Id}>{to.Id} {line}");
            EpisodeStage.Play(episode, choice);
            Assert.IsFalse(episode.Footage.Any(c => c.kind == "confide" && c.who == episode.Owner.Id && c.secret == secret.Id && c.minutes >= chosen), "nobody can be trusted with what is out");
            var talks = episode.Footage.Where(c => c.kind == "talk").ToList();
            Assert.IsNotEmpty(talks);
            foreach (var clip in talks)
            {
                Assert.AreEqual((episode.Owner.Id, secret.Id, secret.Owner), (clip.who, clip.secret, clip.owner));
                CollectionAssert.Contains(spoken, $"{clip.who}>{clip.other} {clip.line}");
                var other = episode.Sim.Agents.Single(a => a.Id == clip.other);
                Assert.AreEqual($"{CastNames.Of(episode.Owner)} talking it over with {CastNames.Of(other)}", episode.Words.With("who", episode.Owner).With("other", other).Say("cut_clip_talk"));
            }
        }

        // --- The night ---

        [Test]
        public void TheMorningIsTheSameHoweverTheNightIsSplitUp()
        {
            string first = null;
            foreach (int steps in new[] { 100000, 997, 64 })
            {
                var episode = AtDesk(2, EpisodeChoice.Air);
                Show(episode, episode.Cut.footage.Take(3).Select(c => c.id).ToArray());
                int mornings = 0;
                episode.Morning += (_, __) => mornings++;
                episode.KeepWatching();
                Assert.AreEqual(EpisodeCardKind.Night, episode.Card.Kind);
                float at = episode.Sim.Clock.GameMinutes;
                episode.Sim.Tick(1f);
                Assert.AreEqual(at, episode.Sim.Clock.GameMinutes, "the clock is held while the card is up");
                while (episode.RunNight(steps)) { }
                Assert.AreEqual(1, mornings);
                Assert.IsNull(episode.Card);
                Assert.IsFalse(episode.IsRunning);
                Assert.IsFalse(episode.Sim.Clock.IsPaused);
                Assert.AreEqual("08:00", episode.Sim.Clock.TimeString);
                Assert.IsFalse(episode.RunNight(steps));
                string state = State(episode.Sim);
                Assert.AreEqual(first ?? state, state, $"in steps of {steps}");
                first = state;
            }
        }

        const int MostMinutesStill = 30; // everybody gets to decide once in 25

        // Every set with a booth. In half of them the night goes by in one go, and in the other in frames of a few steps.
        [Test]
        public void TheNightGoesByTheSameAndNobodyIsStuckInAnySet([Values("studio", "velvet", "arcade", "pool", "story_room")] string set)
        {
            for (int seed = 1; seed <= 8; seed++)
            {
                string first = null;
                foreach (int steps in new[] { 100000, 301 })
                {
                    var sim = EpisodeStage.Set(seed, set);
                    var still = sim.Agents.ToDictionary(a => a.Id, _ => 0);
                    var brain = sim.Brain;
                    sim.Brain = agent => { still[agent.Id] = 0; return brain(agent); };
                    var episode = EpisodeStage.Play(new Episode(sim), Choices[seed % 3]);
                    episode.StartCut();
                    Show(episode, episode.Cut.footage.Take(3).Select(c => c.id).ToArray());
                    // Neither using anything, nor talking, nor getting anywhere, nor making up their mind. Somebody asleep is using a bed,
                    // and somebody with nothing they want decides every few minutes to stand about, as in free play.
                    var at = sim.Agents.ToDictionary(a => a.Id, a => a.Position);
                    sim.Clock.TimeTick += _ =>
                    {
                        foreach (var agent in sim.Agents)
                        {
                            bool busy = agent.State == AgentState.Interacting || agent.State == AgentState.Talking || agent.Position != at[agent.Id];
                            still[agent.Id] = busy ? 0 : still[agent.Id] + 1;
                            at[agent.Id] = agent.Position;
                            Assert.Less(still[agent.Id], MostMinutesStill, $"{set} {seed} at {sim.Clock.TimeString}: {agent.Id} is stuck ({agent.State})");
                        }
                    };
                    episode.KeepWatching();
                    while (episode.RunNight(steps)) { }
                    Assert.AreEqual("08:00", sim.Clock.TimeString);
                    string state = State(sim);
                    Assert.AreEqual(first ?? state, state, $"{set} {seed} in steps of {steps}");
                    first = state;
                    for (int i = 0; i < 60 * 120; i++)
                        sim.Tick(1f / 60f);
                }
            }
        }

        [Test]
        public void LookingAtTheDeskAndTheGradesLeavesTheRoomAsItWas()
        {
            for (int seed = 1; seed <= 12; seed++)
            {
                var states = new List<string>();
                foreach (bool looked in new[] { false, true })
                {
                    var episode = EpisodeStage.Play(EpisodeStage.New(seed), Choices[seed % 3]);
                    float end = episode.Sim.Clock.GameMinutes;
                    if (looked)
                    {
                        // Opened the desk, had two cuts graded, and changed their mind.
                        episode.StartCut();
                        var footage = episode.Cut.footage;
                        Show(episode, footage.Take(3).Select(c => c.id).ToArray());
                        episode.StartCut();
                        Show(episode, footage.Skip(footage.Count - 3).Reverse().Select(c => c.id).ToArray());
                        episode.StartCut();
                        episode.LeaveCut();
                        Assert.AreEqual(EpisodeCardKind.Wrap, episode.Card.Kind);
                    }
                    episode.KeepWatching();
                    Assert.IsFalse(episode.IsRunning);
                    Assert.IsNull(episode.Card);
                    Assert.AreEqual(end, episode.Sim.Clock.GameMinutes);
                    for (int i = 0; i < 60 * 60; i++)
                        episode.Sim.Tick(1f / 60f);
                    Assert.GreaterOrEqual(episode.Sim.Clock.GameMinutes, end + 59f, "that was not an hour");
                    states.Add(State(episode.Sim));
                }
                Assert.AreEqual(states[0], states[1], $"seed {seed}");
            }
        }

        // --- For a save file ---

        [Test]
        public void ACutIsPlainData()
        {
            var seen = new HashSet<Type>();
            void Check(Type type, string where)
            {
                if (type.IsPrimitive || type == typeof(string) || !seen.Add(type))
                    return;
                if (type.IsArray) { Check(type.GetElementType(), where); return; }
                if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)) { Check(type.GetGenericArguments()[0], where); return; }
                Assert.IsTrue(type.IsDefined(typeof(SerializableAttribute), false) && type.Namespace == "Aphae.Core", $"{where} is a {type}");
                foreach (var field in type.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
                {
                    Assert.IsTrue(field.IsPublic, $"{type.Name}.{field.Name} would not be written");
                    Check(field.FieldType, $"{type.Name}.{field.Name}");
                }
            }
            Check(typeof(EpisodeCut), "a cut");
            Assert.Greater(seen.Count, 5);
        }
    }
}
