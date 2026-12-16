using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Aphae.Core;

namespace Aphae.Tests
{
    /// <summary>
    /// Everything a run does, as one hash: every action and its reason, use,
    /// line, whisper, booth line and memory, with where people stand, what they
    /// need and how they feel along the way. Two builds that play a seed the
    /// same way give the same hash. It uses only what the sim had before the
    /// Arcade, so the same file compiles against an older main to take a baseline.
    /// </summary>
    public static class ParityTrace
    {
        const float Frame = 1f / 60f;
        const int Day = 60 * 1440;

        static string F(float value) => value.ToString("0.000", CultureInfo.InvariantCulture);

        static string Hash(StringBuilder text)
        {
            using (var sha = SHA256.Create())
            {
                var hex = new StringBuilder();
                foreach (byte b in sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString())))
                    hex.Append(b.ToString("x2"));
                return hex.ToString();
            }
        }

        static void Listen(Simulation sim, StringBuilder log)
        {
            sim.ActionStarted += (a, d) => log.Append("A:").Append(a.Id).Append(':').Append(d.Action).Append(':').Append(d.Object?.Id ?? d.Agent?.Id).Append(':').Append(d.Reason).Append('\n');
            sim.InteractionStarted += (a, o) => log.Append("S:").Append(a.Id).Append(':').Append(o.Id ?? o.Type).Append('\n');
            sim.InteractionFinished += (a, o) => log.Append("F:").Append(a.Id).Append(':').Append(o.Id ?? o.Type).Append('\n');
            sim.InteractionCancelled += (a, o) => log.Append("C:").Append(a.Id).Append(':').Append(o.Id ?? o.Type).Append('\n');
            sim.Conversations.LineSpoken += (_, s, l, line, kind, tone) => log.Append("L:").Append(s.Id).Append('>').Append(l.Id).Append(':').Append(kind).Append(':').Append(tone).Append(':').Append(line).Append('\n');
            sim.Secrets.BoothLine += (c, line, _) => log.Append("B:").Append(c.Agent.Id).Append(':').Append(line).Append('\n');
            sim.Secrets.Whispered += (s, l, line) => log.Append("W:").Append(s.Id).Append('>').Append(l.Id).Append(':').Append(line).Append('\n');
            sim.Secrets.Exposed += secret => log.Append("X:").Append(secret.Owner).Append(':').Append(secret.Id).Append('\n');
            sim.Remembered += (a, m) => log.Append("M:").Append(a.Id).Append(':').Append(m.Kind).Append(':').Append(m.Who).Append(':').Append(F(m.Strength)).Append('\n');
        }

        static void Note(ProducerNote note, StringBuilder log) => log.Append("P:").Append(note.Outcome).Append(':').Append(note.Text).Append('\n');

        static void Snapshot(Simulation sim, StringBuilder log)
        {
            foreach (var a in sim.Agents)
            {
                log.Append(a.Id).Append('@').Append(F(a.Position.x)).Append(',').Append(F(a.Position.y)).Append(',').Append(a.State).Append(',').Append(a.Reasons.Latest?.Text);
                foreach (var need in NeedTypes.Core)
                    log.Append(',').Append(F(a.Needs.Get(need)));
                foreach (var b in sim.Agents)
                    if (b != a)
                        log.Append(',').Append(F(a.Relationships.With(b.Name).Affinity)).Append('/').Append(F(a.Relationships.With(b.Name).Trust));
                log.Append('\n');
            }
        }

        /// <summary>So many days of free play, with the producer's three moves tried along the way.</summary>
        public static string OfDays(Simulation sim, int days)
        {
            var log = new StringBuilder();
            Listen(sim, log);
            for (int step = 0; step < Day * days; step++)
            {
                sim.Tick(Frame);
                if (step % Day == Day / 4)
                    Note(sim.Producer.Issue(ProducerMove.SeatRivals, sim.Agents[0], sim.Agents[1]), log);
                if (step % Day == Day / 2)
                    Note(sim.Producer.Issue(step / Day % 2 == 0 ? ProducerMove.PlantRumour : ProducerMove.PickStar, sim.Agents[2], sim.Agents[0]), log);
                if (step % 600 == 0)
                    Snapshot(sim, log);
            }
            log.Append("RNG:").Append(sim.Value().ToString("R", CultureInfo.InvariantCulture));
            return Hash(log);
        }

        public static string OfEpisode(int seed, EpisodeChoice choice)
        {
            var episode = EpisodeStage.New(seed);
            var log = new StringBuilder();
            Listen(episode.Sim, log);
            episode.Said += (who, line, _) => log.Append("E:").Append(who?.Id).Append(':').Append(line).Append('\n');
            EpisodeStage.Play(episode, choice);
            log.Append(episode.Ending).Append('|').Append(episode.Tape?.Agent.Id).Append('|').Append(episode.Steps).Append('|').Append(episode.Card.Heading).Append('\n');
            foreach (var line in episode.Card.Lines)
                log.Append(line.Text).Append('\n');
            foreach (var record in episode.Records)
                log.Append(record.Kind).Append(':').Append(record.Who).Append(':').Append(record.Other).Append(':').Append(F(record.Minutes)).Append('\n');
            Snapshot(episode.Sim, log);
            log.Append("RNG:").Append(episode.Sim.Value().ToString("R", CultureInfo.InvariantCulture));
            return Hash(log);
        }
    }
}
