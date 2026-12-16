using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    /// <summary>Lines and secrets marked by place: what stays in the office, and what a bar adds.</summary>
    public class PlaceLinesTests
    {
        // What gives an office away. Goals and quirks count too: they come from the characters' working lives.
        static readonly Regex OfficeTalk = new Regex(
            @"\b(office|desks?|microwave|whiteboard|meetings?|spreadsheet|break room|coffee machine|screen|couch|deadlines?|promotion|budget|projects?|contracts|fridge|code files|printers?|e-?mails?|bugs?|any other business|stairs|stairwell|corridor|car park|columns?|agenda|calendar|group chat|vending machine|intern|a message about)\b|\{goal\}|\{quirk\}|\{l_quirk\}",
            RegexOptions.IgnoreCase);

        static readonly string[] Own = PersonalityProfile.CastIds;

        static string[] Pool(DialogueLines lines, string name) => lines.Pools().Single(p => p.Key == name).Value;

        [Test]
        public void NothingSayableInTheBarBelongsInAnOffice()
        {
            var bar = PlaceLines.Load("bar");
            foreach (var pool in DialogueLines.Load().At(bar).Pools())
                foreach (string line in pool.Value)
                    Assert.IsFalse(OfficeTalk.IsMatch(line), $"{pool.Key}: {line}");
            var secrets = SecretPool.Load().At(bar);
            foreach (string id in Own)
            {
                foreach (string line in bar.Own(id))
                    Assert.IsFalse(OfficeTalk.IsMatch(line), $"{id}: {line}");
                foreach (var secret in secrets.For(id))
                    Assert.IsFalse(OfficeTalk.IsMatch(secret.text), $"{id}: {secret.text}");
            }
        }

        // Only an episode makes these memories, and an episode stays in the set it started in.
        static readonly MemoryKind[] FromAnEpisode =
        {
            MemoryKind.StoodByMe, MemoryKind.StoodByThem, MemoryKind.TurnedOnMe, MemoryKind.WentOffThem,
            MemoryKind.DodgedMe, MemoryKind.BlamedMe, MemoryKind.BlamedThem, MemoryKind.ToldMeStraight,
        };

        [Test]
        public void WhatTheBoothAndTheWhispersShareFitsTheBarToo()
        {
            var secrets = SecretPool.Load().At(PlaceLines.Load("bar"));
            foreach (string line in secrets.WhisperOwn.Concat(secrets.WhisperOther).Concat(secrets.BoothOpeners))
                Assert.IsFalse(OfficeTalk.IsMatch(line), line);
            foreach (var memory in secrets.FromMemories)
                if (!FromAnEpisode.Any(kind => kind.ToString() == memory.memory))
                    Assert.IsFalse(OfficeTalk.IsMatch(memory.text), memory.text);
        }

        // Episodes open in the Studio, but an episode runs in any set with a booth.
        [Test]
        public void NothingNewInAnEpisodeNeedsAnOffice()
        {
            bool IsNew(string key) => key.StartsWith("late_") || key.StartsWith("reason_late_") || key.StartsWith("air_move_") || key.StartsWith("warn_blame_plain_") ||
                key.StartsWith("tipped_") || (key.StartsWith("cut_") && !key.StartsWith("cut_secret_")) || key == "headline_late" || key == "wrap_late";
            var words = EpisodeWords.Load(1);
            var lines = words.Shared.Concat(words.People.SelectMany(v => v.lines)).Where(e => IsNew(e.key)).ToList();
            Assert.Greater(lines.Count, 40);
            foreach (var entry in lines)
                foreach (string line in entry.say)
                    Assert.IsFalse(OfficeTalk.IsMatch(line), $"{entry.key}: {line}");
        }

        static readonly string[] Answers =
        {
            "seatWorks", "seatRefuses", "seatBackfire", "rumourWorks", "rumourRefuses", "rumourBackfire", "rumourPass",
            "starWorks", "starRefuses", "starBackfire", "starLeftOut",
        };

        [Test]
        public void TheProducerIsToldNothingThatNeedsAnOffice()
        {
            // The producer's own words and reasons are the same in every set.
            string text = UnityEngine.Resources.Load<UnityEngine.TextAsset>("Data/producer").text;
            foreach (Match quoted in Regex.Matches(text.Substring(0, text.IndexOf("\"voices\"")), "\"[^\"]+\""))
                Assert.IsFalse(OfficeTalk.IsMatch(quoted.Value), quoted.Value);

            var velvet = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("velvet"), 1).Producer;
            var studio = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("studio"), 1).Producer;
            foreach (string id in Own)
            {
                foreach (string key in Answers)
                {
                    string here = velvet.Answer(id, key), usual = ProducerData.Load().Line(id, key);
                    Assert.IsFalse(OfficeTalk.IsMatch(here), $"{id} {key}: {here}");
                    Assert.AreNotEqual("...", here, $"{id} has no {key} for the bar");
                    Assert.AreEqual(usual, studio.Answer(id, key), "the Studio says what it always said");
                    if (!OfficeTalk.IsMatch(usual))
                        Assert.AreEqual(usual, here, $"{id} {key} fits anywhere");
                }
            }
        }

        [Test]
        public void EnoughIsLeftToSayInEveryPool()
        {
            var bar = PlaceLines.Load("bar");
            var office = DialogueLines.Load();
            foreach (var pool in office.At(bar).Pools())
            {
                int least = pool.Key == "neutral_late" ? 2 : pool.Key.StartsWith("trait_") ? 5 : 12;
                Assert.GreaterOrEqual(pool.Value.Length, least, pool.Key);
                Assert.AreEqual(pool.Value.Length, pool.Value.Distinct().Count(), pool.Key + " says something twice");
            }
            foreach (string id in Own)
            {
                Assert.GreaterOrEqual(bar.Own(id).Count, 5, id);
                Assert.GreaterOrEqual(SecretPool.Load().At(bar).For(id).Count, 3, id);
            }
        }

        [Test]
        public void EveryMarkIsOfSomethingThatIsStillThere()
        {
            var bar = PlaceLines.Load("bar");
            var lines = new HashSet<string>(DialogueLines.Load().Pools().SelectMany(p => p.Value));
            lines.UnionWith(Own.SelectMany(id => Answers.Select(key => ProducerData.Load().Line(id, key))));
            foreach (string marked in bar.OfficeOnly)
                Assert.IsTrue(lines.Contains(marked), "not in dialogue.json or producer.json any more: " + marked);
            var secrets = new HashSet<string>(SecretPool.Load().Characters.SelectMany(c => c.secrets).Select(s => s.id));
            foreach (string marked in bar.OfficeOnlySecrets)
                Assert.IsTrue(secrets.Contains(marked), "not in secrets.json any more: " + marked);
        }

        [Test]
        public void WithoutAPlaceNothingChanges()
        {
            Assert.IsNull(PlaceLines.Load(""));
            Assert.IsNull(PlaceLines.Load("submarine"));
            var lines = DialogueLines.Load();
            Assert.AreSame(lines, lines.At(null));
            var secrets = SecretPool.Load();
            Assert.AreSame(secrets, secrets.At(null));
            Assert.AreEqual("", PlayableSetDefinition.Load("studio").place, "the Studio says what it always said");
        }

        [Test]
        public void APlaceDropsItsMarksAndAddsItsOwn()
        {
            var place = PlaceLines.FromJson(
                @"{""office_only"":[""My desk.""],""places"":[{""id"":""pond"",""lines"":{""neutral"":[""Nice pond.""]},""characters"":[{""id"":""bob"",""lines"":[""Splash.""]}]}]}", "pond");
            var lines = DialogueLines.FromJson(@"{""neutral"":[""Hello."",""My desk.""],""tired"":[""My desk.""]}").At(place);
            CollectionAssert.AreEqual(new[] { "Hello.", "Nice pond." }, Pool(lines, "neutral"));
            CollectionAssert.AreEqual(new[] { "Hello.", "Nice pond." }, Pool(lines, "tired"), "an emptied pool borrows the neutral lines");
            CollectionAssert.AreEqual(new[] { "Splash." }, place.Own("bob"));
            Assert.AreEqual(0, place.Own("alice").Count);
        }

        [Test]
        public void ANightInVelvetIsAllBarTalkAndEverybodyHasTheirOwn()
        {
            var bar = PlaceLines.Load("bar");
            var own = new HashSet<string>();
            int added = 0;
            var fromPlace = new HashSet<string>(DialogueLines.Load().At(bar).Pools().SelectMany(p => p.Value).Except(DialogueLines.Load().Pools().SelectMany(p => p.Value)));
            for (int seed = 1; seed <= 6; seed++)
            {
                var sim = PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load("velvet"), seed);
                void Check(string line) => Assert.IsFalse(OfficeTalk.IsMatch(line), line);
                sim.Conversations.LineSpoken += (_, speaker, listener, line, __, ___) =>
                {
                    Check(line);
                    // Spoken lines use the cast name. The pools still say {listener}.
                    string Heard(string template) => template.Replace("{listener}", CastNames.Of(listener));
                    if (bar.Own(speaker.Id).Any(l => Heard(l) == line))
                        own.Add(speaker.Id);
                    foreach (var other in sim.Agents)
                        if (other != speaker)
                            Assert.IsFalse(bar.Own(other.Id).Any(l => Heard(l) == line), $"{speaker.Name} said {other.Name}'s line");
                    if (fromPlace.Any(l => Heard(l) == line))
                        added++;
                };
                sim.Secrets.BoothLine += (_, line, __) => Check(line);
                sim.Secrets.Whispered += (_, __, line) => Check(line);
                for (int i = 0; i < 60 * 1440 * 4; i++)
                {
                    sim.Tick(1f / 60f);
                    if (i % 3600 == 0)
                        Assert.IsFalse(sim.Agents.Any(a => a.Memories.All.Any(m => FromAnEpisode.Contains(m.Kind))), "a memory only an episode makes");
                }
            }
            CollectionAssert.AreEquivalent(Own, own);
            Assert.Greater(added, 10);
        }
    }
}
