using System;
using System.Collections.Generic;
using System.Linq;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    public class EpisodeVenueTests
    {
        static Episode Start(string place, int seed)
        {
            var episode = new Episode(EpisodeStage.Set(seed, place));
            SaveStage.Listen(episode);
            Assert.AreEqual(place, episode.Data.set);
            episode.SkipOpening();
            episode.Sim.Duet?.Request();
            return episode;
        }

        static void Grade(Episode episode)
        {
            episode.StartCut();
            foreach (var clip in episode.Cut.footage.Take(3)) episode.PickMoment(clip.id);
            episode.ShowCut();
            Assert.IsTrue(episode.Cut.IsFull);
            Assert.AreEqual(2, episode.Cut.grades.Count);
        }

        [Test]
        public void ContinueInTheSameRoom([ValueSource(typeof(SaveStage), nameof(SaveStage.Sets))] string place)
        {
            var whole = Start(place, 7);
            EpisodeStage.Until(whole, () => whole.Sim.Clock.Hours == 10, "10:00");
            Episode Reload(Episode e) => SaveStage.Load(SaveStage.Save(place, e.Sim, e)).Episode;
            var loaded = Reload(whole);
            foreach (var e in new[] { whole, loaded })
            {
                EpisodeStage.Play(e, EpisodeChoice.Warn);
                Assert.AreEqual(900, e.ChoiceMinutes);
                Grade(e);
            }
            StateOf.AreSame(whole, loaded, place);
            StateOf.AreSame(whole, Reload(loaded), place + " grades");
        }

        [Test]
        public void OpeningKeepsTheCastAndSpeaksForTheRoom([ValueSource(typeof(SaveStage), nameof(SaveStage.Sets))] string place)
        {
            var e = new Episode(EpisodeStage.Set(20, place));
            CollectionAssert.AreEquivalent(new[] { "alice", "bob", "clara", "dave", "emma" }, e.Sim.Agents.Select(a => a.Id));
            string opening = place == "studio" ? "opening" : "opening_" + place;
            Assert.AreEqual(e.Words.Say(opening), e.Card.Lines[0].Text);
            foreach (var agent in e.Sim.Agents)
            {
                e.Answer(0);
                Assert.AreSame(agent, e.Card.Who);
                if (place != "studio")
                    Assert.AreEqual(e.Words.Say(agent, "intro_" + place), e.Card.Lines[0].Text);
            }
        }

        [Test]
        public void AQuietRoomGetsItsOwnCall([ValueSource(typeof(SaveStage), nameof(SaveStage.Sets))] string place)
        {
            var sim = EpisodeStage.Set(17, place);
            sim.EarlySocialHook = false;
            sim.Brain = who => Decision.Idle;
            var e = new Episode(sim);
            EpisodeStage.Until(e, () => EpisodeStage.AtChoice(e), "choice after a call");
            Assert.AreEqual(EpisodeData.Minutes(e.Data.call.first), e.Records.First(r => r.Kind == RecordKind.Sent).Minutes);
            Assert.IsTrue(e.TapeWasSent);
            Assert.AreEqual("15:00", sim.Clock.TimeString);
        }

        [Test]
        public void AnInterruptedChorusDoesNotGetAStill()
        {
            var e = Start("velvet", 3);
            EpisodeStage.Until(e, () => e.Sim.Duet.Singing, "both singers");
            var copy = SaveStage.Load(SaveStage.Save("velvet", e.Sim, e)).Episode;
            e.Sim.Agents.Single(a => a.UsingObject?.Id == "harmony").Execute(Decision.Idle);
            foreach (var day in new[] { e, copy })
                EpisodeStage.Until(day, () => day.Sim.Clock.Hours == 10, "10:00");
            Assert.IsFalse(e.Footage.Any(c => c.kind == "duet"));
            Assert.AreEqual(1, copy.Footage.Count(c => c.kind == "duet"));
        }

        [Test]
        public void OnlyCompletedActionsBecomeStills()
        {
            var data = CutData.Load();
            var seen = new HashSet<string>();
            foreach (var place in SaveStage.Sets)
            {
                for (int seed = 1; seed <= 3; seed++)
                {
                    var e = Start(place, seed);
                    var sim = e.Sim;
                    var expected = new List<(string, float, string, string)>();
                    void Shot(string kind, AgentSim a, AgentSim b = null) =>
                        expected.Add((kind, sim.Clock.GameMinutes, a.Id, b?.Id ?? ""));
                    sim.InteractionFinished += (a, obj) =>
                    {
                        if (obj.Type == OfficeObject.SwimRing) Shot("float", a);
                        if (obj.Id == "piano") Shot("piano", a);
                    };
                    if (sim.Duet != null)
                        sim.Duet.Sung += (a, b) => Shot("duet", a, b);
                    var room = sim.Activities;
                    if (room != null)
                    {
                        room.DancedTogether += (a, b) => Shot("dance", a, b);
                        room.CabinetWatched += (a, b, game) => Shot("cabinet", a, b);
                        room.MatchFinished += (a, b, table) => Shot("hockey", a, b);
                        room.Splashed += (a, b, friendly) => Shot("splash", a, b);
                        room.CardPlaced += (a, card, pinned) => { if (pinned) Shot("pin", a); };
                        room.PitchAnswered += (a, b, answer) =>
                        {
                            if (answer == PitchAnswer.ShootsDown) Shot("veto", b, a);
                            if (answer == PitchAnswer.Builds) Shot("build", b, a);
                        };
                    }
                    EpisodeStage.Play(e, EpisodeChoice.Bury);
                    var shots = e.Footage.Where(c => data.Of(c.kind).still).ToList();
                    CollectionAssert.AreEqual(expected, shots.Select(c => (c.kind, c.minutes, c.who, c.other)), place);
                    Assert.AreEqual(sim.Duet?.Completed ?? 0, shots.Count(c => c.kind == "duet"));
                    foreach (var c in shots)
                    {
                        seen.Add(c.kind);
                        Assert.AreEqual("", c.secret + c.owner + c.about);
                        Assert.AreEqual(e.Words.Say("still_" + c.kind), c.line);
                    }
                    e.StartCut();
                    Assert.AreEqual(place != "studio", e.Cut.footage.Any(c => data.Of(c.kind).still), place);
                }
            }
            CollectionAssert.AreEquivalent(data.kinds.Where(k => k.still).Select(k => k.id), seen);
        }

        [Test, Explicit("Five places, fifty full episodes each")]
        public void VenueSoak()
        {
            var data = CutData.Load();
            foreach (var place in SaveStage.Sets)
            {
                int latest = 0, sent = 0, longest = 0, stuck = 0, late = 0, valid = 0, shots = 0;
                var seen = new HashSet<string>();
                for (int seed = 1; seed <= 50; seed++)
                {
                    var e = Start(place, seed);
                    var walking = new int[e.Sim.Agents.Count];
                    var stationary = new int[walking.Length];
                    var previous = e.Sim.Agents.Select(a => a.Position).ToArray();
                    int peak = 0, stalled = 0;
                    bool AtCard()
                    {
                        for (int i = 0; i < walking.Length; i++)
                        {
                            var who = e.Sim.Agents[i];
                            walking[i] = who.State == AgentState.Walking ? walking[i] + 1 : 0;
                            stationary[i] = walking[i] > 0 && who.Position == previous[i] ? stationary[i] + 1 : 0;
                            previous[i] = who.Position;
                            peak = Math.Max(peak, walking[i]);
                            stalled = Math.Max(stalled, stationary[i]);
                        }
                        return EpisodeStage.AtChoice(e) || EpisodeStage.AtWrap(e);
                    }
                    EpisodeStage.Until(e, AtCard, "choice");
                    if (!EpisodeStage.AtChoice(e) || e.Sim.Clock.TimeString != "15:00") late++;
                    if (e.Tape == null) continue;
                    latest = Math.Max(latest, (int)e.Tape.Minutes);
                    if (e.TapeWasSent) sent++;
                    var replay = SaveStage.Load(SaveStage.Save(place, e.Sim, e)).Episode;
                    e.Answer(seed % 3);
                    EpisodeStage.Until(e, AtCard, "wrap");
                    longest = Math.Max(peak, longest);
                    // A trip out of a ring includes its way back onto the deck.
                    // PoolSetTests and StoryRoomSetTests allow 30 minutes for a walk.
                    int limit = place == "pool" || place == "story_room" ? 30 : 15;
                    if (peak * Episode.StepMinutes >= limit || stalled * Episode.StepMinutes >= 15) stuck++;
                    Grade(e);
                    EpisodeStage.Play(replay, (EpisodeChoice)(seed % 3 + 1));
                    Grade(replay);
                    StateOf.AreSame(e, replay, $"{place}, seed {seed}, grades after Continue");
                    if (e.Ending != EpisodeEnding.NoTape) valid++;
                    if (e.Cut.footage.Any(c => data.Of(c.kind).still)) shots++;
                    foreach (var c in e.Footage.Where(c => data.Of(c.kind).still)) seen.Add(c.kind);
                }
                Console.WriteLine($"{place} sent {sent}, latest {latest}, late {late}, valid {valid}, longest {longest * Episode.StepMinutes}, stuck {stuck}, stills {shots}: {string.Join(", ", seen)}");
                Assert.AreEqual(50, valid);
                Assert.AreEqual(0, late + stuck);
            }
        }
    }
}
