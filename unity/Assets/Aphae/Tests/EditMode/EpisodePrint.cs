using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    public class EpisodePrint
    {
        /// <summary>A few whole episodes in words, to read through.</summary>
        [Test, Explicit("prints episodes to read; run it by name")]
        public void Read()
        {
            for (int seed = 1; seed <= 4; seed++)
                foreach (var choice in new[] { EpisodeChoice.Air, EpisodeChoice.Bury, EpisodeChoice.Warn })
                {
                    var episode = EpisodeStage.New(seed);
                    void Log(string text) => TestContext.WriteLine(text);
                    Log($"\n=== seed {seed}, {choice}");
                    episode.Said += (who, line, _) => Log($"  {episode.Sim.Clock.TimeString} {who.Name}: {line}");
                    episode.Sim.Conversations.LineSpoken += (talk, who, to, line, kind, __) => { if (talk.TotalLines < 8) Log($"  {episode.Sim.Clock.TimeString} {who.Name} to {to.Name}: {line}"); };
                    episode.CardChanged += () =>
                    {
                        var card = episode.Card;
                        if (card == null || (card.Kind <= EpisodeCardKind.Choice && choice != EpisodeChoice.Air))
                            return;
                        Log($"[{card.Kind}] {card.Small} {card.Heading}");
                        foreach (var line in card.Lines) Log("    " + line.Text);
                        foreach (var line in card.People) Log("    " + line.Text.Replace("\n", " "));
                        foreach (var option in card.Options) if (option.Body != "") Log($"    > {option.Label}: {option.Body}");
                    };
                    EpisodeStage.Play(episode, choice);
                    Log("  ending: " + episode.Ending);
                }
        }
    }
}
