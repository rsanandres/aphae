using System.Collections.Generic;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;

namespace Aphae.Tests
{
    public class CastNameTests
    {
        [Test]
        public void TheFiveIdsReadAsTheCast()
        {
            Assert.AreEqual("Boo", CastNames.Of("alice"));
            Assert.AreEqual("Dot", CastNames.Of("bob"));
            Assert.AreEqual("Pip", CastNames.Of("clara"));
            Assert.AreEqual("Mona", CastNames.Of("dave"));
            Assert.AreEqual("Peel", CastNames.Of("emma"));
            Assert.AreEqual("Boo told Dot.", CastNames.Read("Alice told Bob."));
            Assert.AreEqual("I'm Dot.", CastNames.Read("I'm Bob."));
            Assert.IsFalse(CastNames.HasOldName("Zebedee kept the bobble hat."));
            var sim = new Simulation(1);
            foreach (var agent in sim.Agents)
            {
                Assert.AreEqual(CastNames.Of(agent), VelvetCharacter.DisplayName(agent));
                Assert.IsFalse(CastNames.HasOldName(VelvetCharacter.DisplayName(agent)), agent.Id);
            }
        }

        [Test]
        public void NoCardLabelOrLineShowsAnOldName()
        {
            var episode = EpisodeStage.New(1);
            var cards = EpisodeTests.Watch(episode);
            var lines = new List<string>();
            episode.Said += (_, line, __) => lines.Add(line);
            episode.Told += (_, __, line) => lines.Add(line);
            episode.Sim.Conversations.LineSpoken += (_, __, ___, line, ____, _____) => lines.Add(line);
            EpisodeStage.Play(episode, EpisodeChoice.Bury);
            Assert.IsNotEmpty(cards);
            Assert.IsNotEmpty(lines);
            foreach (var card in cards)
                foreach (string text in Shown(card))
                    Assert.IsFalse(CastNames.HasOldName(text), text);
            foreach (string line in lines)
                Assert.IsFalse(CastNames.HasOldName(line), line);
            foreach (var agent in episode.Sim.Agents)
            {
                Assert.IsFalse(CastNames.HasOldName(VelvetCharacter.DisplayName(agent)));
                if (agent.Reasons.Latest != null)
                    Assert.IsFalse(CastNames.HasOldName(agent.Reasons.Latest.Text), agent.Reasons.Latest.Text);
            }
        }

        static IEnumerable<string> Shown(EpisodeCard card)
        {
            yield return card.Heading;
            yield return card.Small;
            foreach (var line in card.Lines)
            {
                yield return line.Text;
                if (line.Who != null)
                    yield return CastNames.Of(line.Who);
            }
            foreach (var line in card.People)
            {
                yield return line.Text;
                if (line.Who != null)
                    yield return CastNames.Of(line.Who);
            }
            if (card.Options == null)
                yield break;
            foreach (var option in card.Options)
            {
                yield return option.Label;
                yield return option.Body;
            }
        }
    }
}
