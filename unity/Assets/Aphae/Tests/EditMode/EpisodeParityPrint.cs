using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    /// <summary>
    /// Prints one hash for each episode, up to and with its ending: every seed with every
    /// choice, with and without the producer's moves, and with nobody listening as well,
    /// because some lines are only drawn for a listener. Run it on main and on a branch
    /// and compare the two. It uses only what main has.
    /// </summary>
    public class EpisodeParityPrint
    {
        static string Hash(string text)
        {
            using (var sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Take(12).Select(b => b.ToString("x2")));
        }

        static string Play(Episode episode, EpisodeChoice choice)
        {
            var log = new StringBuilder();
            var sim = episode.Sim;
            episode.Said += (who, line, _) => log.Append($"{episode.Steps} {who.Id}: {line}\n");
            sim.Conversations.LineSpoken += (_, who, to, line, kind, __) => log.Append($"{episode.Steps} {who.Id} to {to.Id}: {kind} {line}\n");
            sim.ActionStarted += (a, d) => log.Append($"{episode.Steps} {a.Id} {d.Action} {d.Object?.Id} {d.Agent?.Id} {d.Reason}\n");
            sim.Remembered += (a, m) => log.Append($"{episode.Steps} {a.Id} {m.Kind} {m.Who} {m.Strength:R}\n");
            EpisodeStage.Play(episode, choice);
            log.Append($"{episode.Ending} {episode.Steps}\n{episode.Card.Heading}\n");
            foreach (var line in episode.Card.Lines.Concat(episode.Card.People))
                log.Append(line.Text).Append('\n');
            foreach (var r in episode.Records)
                log.Append(FormattableString.Invariant($"{r.Minutes:R} {r.Kind} {r.Who?.Id} {r.Other?.Id} {r.Amount:R} {r.Memory?.Kind} {r.Deed?.Text}\n"));
            foreach (var a in sim.Agents)
                log.Append(FormattableString.Invariant($"{a.Id} {a.Position.x:R} {a.Position.y:R} {a.State} {episode.Desk.TrustOf(a):R} ")).Append(string.Join(" ", a.Memories.All.Select(m => $"{m.Kind}/{m.Who}"))).Append('\n');
            log.Append(sim.Value().ToString("R", CultureInfo.InvariantCulture));
            // The secrets' own numbers as well: an hour on from here is another hour if one of them was drawn.
            episode.KeepWatching();
            for (int i = 0; i < 3600; i++)
                sim.Tick(1f / 60f);
            return Hash(log.ToString());
        }

        [Test, Explicit("Prints hashes to compare with main. Run it by name.")]
        public void PrintEpisodes()
        {
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("APHAE_PARITY_SEEDS"), out int n) ? n : 40;
            for (int seed = 1; seed <= seeds; seed++)
                foreach (var choice in new[] { EpisodeChoice.Air, EpisodeChoice.Bury, EpisodeChoice.Warn })
                {
                    string plain = Play(EpisodeStage.New(seed), choice);
                    string moves = Play(EpisodePacing.WithMoves(seed), choice);
                    Console.WriteLine($"EPISODE {seed} {choice} nobody listening {plain} with moves {moves}");
                }
        }
    }
}
