using System.Collections.Generic;

namespace Aphae.Core
{
    /// <summary>
    /// An observation in one place. Id is stable within that simulation, including
    /// across saves. Minutes and PublicAt are absolute game minutes. Witnesses
    /// are the original participants, never the subject of gossip by default.
    /// </summary>
    public sealed class WitnessBeat
    {
        public int Id { get; internal set; }
        public float Minutes { get; internal set; }
        public string Kind { get; internal set; }
        public string Who { get; internal set; }
        public string Other { get; internal set; }
        /// <summary>A third person named by the observation. This does not make them a witness.</summary>
        public string About { get; internal set; } = "";
        /// <summary>Visible station action. Its caption is not a line anyone said.</summary>
        public int Still => CutData.StationFrame(Kind);
        public string ObservedLine { get; internal set; }
        /// <summary>True only if the player heard words that this beat can quote.</summary>
        public bool Observed => !string.IsNullOrEmpty(ObservedLine);
        /// <summary>When it was public, independent of the time the player heard it.</summary>
        public float? PublicAt { get; internal set; }
        public IReadOnlyList<string> Witnesses => _witnesses.AsReadOnly();

        internal readonly List<string> _witnesses = new List<string>();
        // Identity only. Never resolve a line from a secret, even after disclosure.
        internal Secret Subject;
    }

    /// <summary>
    /// Read through Beats or Find. A whisper records the two participants only.
    /// A reveal is a separate event, once per secret, even if a tape plays again.
    /// </summary>
    public sealed class WitnessLog
    {
        readonly List<Broadcast> _broadcasts = new List<Broadcast>();
        public IReadOnlyList<Broadcast> Broadcasts => _broadcasts.AsReadOnly();

        internal void Watched(string venue, EpisodeCut cut)
        {
            _broadcasts.Add(new Broadcast
            {
                Venue = venue,
                Frames = new[] { cut.At(0).beatId, cut.At(1).beatId, cut.At(2).beatId },
                Blankets = cut.grades.Find(g => g.audience == "blankets").letter,
                Keyholes = cut.grades.Find(g => g.audience == "keyholes").letter,
            });
        }

        readonly List<WitnessBeat> _beats = new List<WitnessBeat>();
        public IReadOnlyList<WitnessBeat> Beats => _beats.AsReadOnly();
        public WitnessBeat Find(int id) => id >= 0 && id < _beats.Count && _beats[id].Id == id ? _beats[id] : null;

        WitnessBeat Add(string kind, float minutes, string who, string other, string line, Secret subject = null)
        {
            var beat = new WitnessBeat { Id = _beats.Count, Kind = kind, Minutes = minutes,
                Who = who, Other = other, ObservedLine = line, Subject = subject };
            if (who != "" && who != Secret.Tape)
                beat._witnesses.Add(who);
            if (other != "" && other != who)
                beat._witnesses.Add(other);
            _beats.Add(beat);
            return beat;
        }

        // The cast can see an intro the player skipped. This never changes what
        // the player heard and never makes a whisper into a quote.
        internal void Screen(int id, float minutes)
        {
            var beat = Find(id);
            if (beat != null && (beat.Observed || beat.Kind == "intro" || beat.Still > 0))
                beat.PublicAt ??= minutes;
        }

        internal void Whisper(Secret secret, Telling telling) =>
            Add("whisper", telling.Minutes, telling.From, telling.To, "", secret);

        // Only the real handoff has a "who told whom" notification.
        // The cut still uses the original audible lead-in as its confide clip.
        internal int OwnerHandoff(float minutes, string who, string other, string aloud) =>
            Add("confide_told", minutes, who, other, aloud).Id;

        // A move can be believed or even passed on before the player knows
        // who heard it. Preserve only the named handoff in the displayed recap.
        internal void SawWrap(EpisodeCard wrap, float minutes)
        {
            foreach (var line in wrap.Lines)
            {
                var move = line.From.Count > 0 ? line.From[0].Deed : null;
                if (move?.Move != ProducerMove.PlantRumour || move.Outcome != ProducerOutcome.Worked ||
                    move.PassedTo == null || !line.Text.Contains(CastNames.Of(move.A)) ||
                    !line.Text.Contains(CastNames.Of(move.PassedTo)))
                    continue;
                var beat = Add("rumour_pass", minutes, move.A.Id, move.PassedTo.Id, line.Text);
                if (line.Text.Contains(CastNames.Of(move.B)))
                    beat.About = move.B.Id;
            }
        }

        internal bool WasTold(Secret secret, string from, string to, float minutes) =>
            _beats.Exists(b => b.Kind == "whisper" && b.Subject == secret &&
                b.Who == from && b.Other == to && b.Minutes == minutes);

        internal WitnessBeat Revelation(Secret secret) =>
            _beats.FindLast(b => b.Kind == "reveal" && b.Subject == secret);

        internal void Reveal(Secret secret, float minutes)
        {
            if (Revelation(secret) != null)
                return;
            var beat = Add("reveal", minutes, secret.Owner, "", "", secret);
            foreach (var telling in secret.Tellings)
                beat._witnesses.Add(telling.To);
            beat.PublicAt = minutes;
        }

        // Only playing this recording publishes its words. News of the same
        // secret getting out does not publish the booth or related conversations.
        internal void PlayTape(Secret secret, float minutes)
        {
            var admission = _beats.FindLast(b => b.Kind == "confession" && b.Subject == secret);
            if (admission != null)
                admission.PublicAt ??= minutes;
        }

        internal void Admission(Confession confession, bool warm)
        {
            var secret = confession.Secret;
            var beat = Add(secret != null ? "confession" : warm ? "booth_warm" : "booth_sore",
                confession.Minutes, confession.Agent.Id, "", confession.Text, secret);
            beat.About = secret?.About ?? confession.Memory?.Who ?? "";
        }

        // An admission already has its identity by the time the footage listener runs.
        internal int Record(FootageClip clip, bool observed = true)
        {
            if (clip.kind == "confession" || clip.kind == "booth_warm" || clip.kind == "booth_sore")
            {
                var admission = _beats.FindLast(b => b.Kind == clip.kind && b.Who == clip.who && b.Minutes == clip.minutes);
                if (admission != null)
                    return admission.Id;
            }
            if (CutData.StationFrame(clip.kind) > 0)
                observed = false;
            var beat = Add(clip.kind, clip.minutes, clip.who, clip.other, observed ? clip.line : "");
            if (observed)
                beat.About = clip.about;
            // Only these reactions are said to the whole room. The player can
            // hear two-person exchanges and camera lines before the cast does.
            if (clip.kind == "side_kind" || clip.kind == "side_unkind")
                beat.PublicAt = clip.minutes;
            return beat.Id;
        }

        // Only facts already in a legacy save. No attempt to recover unheard words.
        internal void Restore(Secrets secrets)
        {
            if (_beats.Count != 0)
                return;
            foreach (var confession in secrets.Admissions)
                Admission(confession, confession.Secret == null && secrets.IsFond(confession.Memory));
            foreach (var secret in secrets.All)
            {
                foreach (var telling in secret.Tellings)
                    if (telling.From != Secret.Tape)
                        Whisper(secret, telling);
                if (secret.Exposed && secret.Tellings.Count > 0)
                    Reveal(secret, secret.Tellings[System.Math.Min(Secrets.ExposureCount, secret.Tellings.Count) - 1].Minutes);
            }
        }
    }
}
