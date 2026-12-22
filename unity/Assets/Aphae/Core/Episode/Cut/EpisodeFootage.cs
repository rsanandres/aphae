using System;
using System.Collections.Generic;

namespace Aphae.Core
{
    /// <summary>
    /// Writes down what the player sees and hears while an episode runs, each
    /// with the line as it is said, and picks what there is to cut from at the
    /// end of the day. It only listens: it draws no random numbers and changes
    /// nothing, so a day with it is the day without it.
    ///
    /// What the game knows and does not show is left out. That goes for every
    /// whispered secret but the one on the tape: only those get a line on
    /// screen that says who told whom.
    /// </summary>
    sealed partial class EpisodeFootage
    {
        internal sealed class Spoken
        {
            public AgentSim Who;
            public string Line, Kind;
            public float Minutes;
            /// <summary>It was about a third person, so it says nothing about how these two get on.</summary>
            public bool IsNews;
        }

        readonly Episode _episode;
        readonly CutData _data;
        readonly List<FootageClip> _all = new List<FootageClip>();
        readonly Dictionary<Conversation, List<Spoken>> _talks = new Dictionary<Conversation, List<Spoken>>();

        /// <summary>Everything that was recorded, in the order it happened.</summary>
        public IReadOnlyList<FootageClip> All => _all;

        FootageClip _star;
        WitnessLog Log => _episode.Sim.Witnesses;

        public WitnessBeat Starred => _star != null && (int)(_star.minutes / 1440f) + 1 == _episode.Sim.Clock.Day
            ? Log.Find(_star.beatId) : null;

        // Audible room exchanges and station actions. No tape, private asides, booth,
        // cards or producer moves. Keep the last one until a new one lands.
        FootageClip Latest()
        {
            if (_episode.Card != null || !_episode.IsRunning || _episode.Phase == EpisodePhase.Closing)
                return null;
            if (TimeLeft > 0) return _cue;
            for (int i = _all.Count - 1; i >= 0; i--)
                if ((int)(_all[i].minutes / 1440f) + 1 == _episode.Sim.Clock.Day && Eligible(_all[i]))
                    return _all[i];
            return null;
        }

        static bool Eligible(FootageClip clip) => clip.replyTo >= 0 || CutData.StationFrame(clip.kind) > 0 ||
            clip.kind == "kind" || clip.kind == "joke" || clip.kind == "row" || clip.kind == "cold" ||
            clip.kind == "grumble" || clip.kind == "praise";

        public WitnessBeat Live => Log.Find(Latest()?.beatId ?? -1);

        public bool TryStar(int beatId, bool replace)
        {
            var clip = Latest();
            if (clip == null || clip.beatId != beatId || beatId < 0 || Starred != null && !replace)
                return false;
            _star = clip;
            return true;
        }

        // At the end of the opening, and after loading older footage. Unseen
        // intro cards still have film that can be screened on a quiet day.
        public void EnsureRecorded()
        {
            foreach (var clip in _all)
                if (clip.beatId < 0)
                    clip.beatId = Log.Record(clip, observed: clip.kind != "intro");
        }

        public void SawIntro(string who)
        {
            var clip = _all.Find(c => c.kind == "intro" && c.who == who);
            if (clip != null && clip.beatId < 0)
                clip.beatId = Log.Record(clip);
        }

        public EpisodeFootage(Episode episode, CutData data)
        {
            _episode = episode;
            _data = data;
            var sim = episode.Sim;
            WatchStations(sim);
            sim.Secrets.Admitted += OnAdmitted;
            sim.Conversations.LineSpoken += OnLine;
            sim.Conversations.Ended += OnTalkEnded;
        }

        public void Stop()
        {
            var sim = _episode.Sim;
            LeaveStations(sim);
            sim.Secrets.Admitted -= OnAdmitted;
            sim.Conversations.LineSpoken -= OnLine;
            sim.Conversations.Ended -= OnTalkEnded;
            _talks.Clear();
        }

        void Add(string kind, float minutes, AgentSim who, AgentSim other, string line, string about = "", Secret secret = null, int sameBeat = -1)
        {
            if (string.IsNullOrEmpty(line) || who == null)
                return;
            var clip = new FootageClip { id = _all.Count, kind = kind, minutes = minutes, who = who.Id, other = other?.Id ?? "", about = about, line = line };
            secret ??= _episode.Tape?.Secret; // the only one that is told, kept or talked about where the player can see it
            if (secret != null && _data.Of(kind).carries)
            {
                clip.secret = secret.Id;
                clip.owner = secret.Owner;
                clip.since = secret.Minutes;
            }
            if (kind != "intro") // intros are made in advance and can be skipped
                clip.beatId = sameBeat >= 0 ? sameBeat : Log.Record(clip);
            _all.Add(clip);
            OfferCall(clip);
        }

        // --- What is heard ---

        void OnAdmitted(Confession confession)
        {
            if (confession.Secret != null)
                Add("confession", confession.Minutes, confession.Agent, null, confession.Text, confession.Secret.About ?? "", confession.Secret);
            else
                Add(_episode.Sim.Secrets.IsFond(confession.Memory) ? "booth_warm" : "booth_sore", confession.Minutes, confession.Agent, null, confession.Text, confession.Memory.Who);
        }

        /// <summary>The tape's secret went from one person to another, and the line by the clock says so.</summary>
        public void OnTold(Secret secret, AgentSim teller, AgentSim listener, string line)
        {
            if (secret.Exposed)
                Add(teller.Id == secret.Owner ? "out_own" : "out", _episode.Now, teller, listener, line, teller.Id == secret.Owner ? "" : secret.Owner, secret);
            else if (teller.Id == secret.Owner)
            {
                if (!string.IsNullOrEmpty(line))
                    Add("confide", _episode.Now, teller, listener, line,
                        sameBeat: Log.OwnerHandoff(_episode.Now, teller.Id, listener.Id, line));
            }
            else
                Add("told", _episode.Now, teller, listener, line, secret.Owner, secret);
        }

        /// <summary>What somebody says to the room about a tape that has just been played.</summary>
        public void OnRemark(AgentSim who, string line)
        {
            foreach (var record in _episode.Records)
                if (record.Kind == RecordKind.Memory && record.Who == who && (record.Memory.Kind == MemoryKind.StoodByThem || record.Memory.Kind == MemoryKind.WentOffThem))
                {
                    Add(record.Memory.Kind == MemoryKind.StoodByThem ? "side_kind" : "side_unkind", _episode.Now, who, _episode.Owner, line);
                    return;
                }
        }

        /// <summary>The owner answers what the producer has just told them.</summary>
        public void OnAnswer(EpisodeChoice choice, string line) => Add("answer_" + choice.ToString().ToLowerInvariant(), _episode.Now, _episode.Owner, null, line);

        public void OnIntro(AgentSim who, string line) => Add("intro", _episode.Now, who, null, line);

        /// <summary>Their last word about the producer, on the wrap.</summary>
        public void OnLastWord(AgentSim who, string how, string line) => Add("last_word_" + how, _episode.Now, who, null, line);

        /// <summary>One of the producer's moves, with what was said about it on the panel.</summary>
        public void OnMove(ProducerNote deed)
        {
            if (deed.Move == ProducerMove.Booth)
                return; // Interviews stay in the booth.
            string kind;
            AgentSim other = deed.B == null ? null : deed.Who == deed.B ? deed.A : deed.B;
            switch (deed.Outcome)
            {
                case ProducerOutcome.Refused:
                    Add("refusal", deed.Minutes, deed.Who, null, deed.Said);
                    return;
                case ProducerOutcome.Backfired:
                    kind = deed.Move == ProducerMove.PickStar ? "left_out" : "made_up";
                    break;
                case ProducerOutcome.Worked:
                    if (deed.Move == ProducerMove.PlantRumour)
                    {
                        Add("rumour", deed.Minutes, deed.Who, null, deed.Said, deed.B.Id, sameBeat: deed.Rumour?.Id ?? -1);
                        return;
                    }
                    kind = deed.Move == ProducerMove.PickStar ? "star" : "sat_cold";
                    break;
                default:
                    return; // nothing came of it, so there is nothing to show
            }
            Add(kind, deed.Minutes, deed.Who, other, deed.Said);
        }

        // --- Talks ---

        void OnLine(Conversation talk, AgentSim speaker, AgentSim listener, string line, string kind, string tone)
        {
            if (!_talks.TryGetValue(talk, out var said))
                _talks[talk] = said = new List<Spoken>();
            bool isNews = talk.Script == null && IsAboutSomebody(speaker, listener, line);
            said.Add(new Spoken { Who = speaker, Line = line, Kind = kind, Minutes = _episode.Now, IsNews = isNews });
        }

        // Somebody brings up what a third person did. The words are the ones the memory has, so they say which one it was.
        bool IsAboutSomebody(AgentSim speaker, AgentSim listener, string line)
        {
            var secrets = _episode.Sim.Secrets;
            foreach (var memory in speaker.Memories.All)
                if (memory.Who != listener.Id && secrets.Retell(memory) == line)
                {
                    Add(secrets.IsFond(memory) ? "praise" : "grumble", _episode.Now, speaker, listener, line, memory.Who);
                    return true;
                }
            return false;
        }

        void OnTalkEnded(Conversation talk, float affinity, bool completed)
        {
            if (!_talks.TryGetValue(talk, out var said))
                return;
            _talks.Remove(talk);
            if (!completed)
                return;
            if (talk.Script != null)
                Scene(talk, said[0]);
            else
                Chat(talk, said);
        }

        // A talk with a point to it. The first line says what it is about.
        void Scene(Conversation talk, Spoken first)
        {
            float now = _episode.Now; // as on the wrap, where it has happened once it is over
            switch (talk.Scene)
            {
                case "reason_visit_kind": Add("visit_kind", now, talk.A, talk.B, first.Line); break;
                case "reason_visit_unkind": Add("visit_unkind", now, talk.A, talk.B, first.Line); break;
                case "reason_late_asks":
                case "reason_ask": Add("ask", now, talk.A, talk.B, first.Line); break;
                case "reason_blame": Add("accuse", now, talk.A, talk.B, first.Line); break;
                case "reason_confront": Add("confront", now, talk.A, talk.B, first.Line); break;
                case "reason_talk": Add("talk", now, talk.A, talk.B, first.Line); break; // it is out already, so nobody is trusted with it
                case "reason_confide": Add("confide", now, talk.A, talk.B, first.Line); break;
                case "reason_heard": Add("owns_up", now, first.Who, first.Who == talk.A ? talk.B : talk.A, first.Line); break;
                case "reason_late_quiet": Add("comes_back", now, talk.A, talk.B, first.Line); break;
                case "reason_late_kept":
                    // The player was shown who had talked, whatever the owner thinks.
                    Add(_all.Exists(clip => clip.who == talk.B.Id && (clip.kind == "told" || clip.kind == "out")) ? "thanks_false" : "thanks", now, talk.A, talk.B, first.Line);
                    break;
            }
        }

        void Chat(Conversation talk, List<Spoken> said)
        {
            int coldA = said.FindAll(s => s.Kind == "negative" && s.Who == talk.A).Count, coldB = said.FindAll(s => s.Kind == "negative" && s.Who == talk.B).Count;
            if (coldA + coldB >= 2)
            {
                var worst = Longest(said, "negative");
                if (worst != null)
                    Add(coldA > 0 && coldB > 0 ? "row" : "cold", worst.Minutes, worst.Who, worst.Who == talk.A ? talk.B : talk.A, worst.Line);
                return;
            }
            if (coldA + coldB > 0)
                return;
            Spoken best = null;
            if (said.FindAll(s => s.Kind == "positive").Count >= 2)
            {
                best = Longest(said, "positive");
                if (best != null)
                    Add("kind", best.Minutes, best.Who, best.Who == talk.A ? talk.B : talk.A, best.Line);
            }
            // A joke has landed if there was an answer to it, and nobody was short with anybody.
            for (int i = 0; i + 1 < said.Count; i++)
                if (CutData.StartsLikeOneOf(said[i].Line, _data.jokes))
                {
                    // Two tags for the same utterance share one identity. A repeated quote does not.
                    int same = said[i] == best ? _all[_all.Count - 1].beatId : -1;
                    Add("joke", said[i].Minutes, said[i].Who, said[i + 1].Who, said[i].Line, sameBeat: same);
                    return;
                }
        }

        // The one that says most, as "Hmm." says nothing a day later. The first of equals.
        Spoken Longest(List<Spoken> said, string kind)
        {
            Spoken longest = null;
            foreach (var line in said)
                if (line.Kind == kind && !line.IsNews && !CutData.StartsLikeOneOf(line.Line, _data.unquotable) && (longest == null || line.Line.Length > longest.Line.Length))
                    longest = line;
            return longest;
        }

        // --- What there is to cut from ---

        /// <summary>
        /// Between the least and the most of them, in the order they happened. The
        /// best first, and each one that is like those already there is worth less.
        /// </summary>
        public List<FootageClip> Offer()
        {
            var left = _all.FindAll(MayBeUsed);
            var offer = new List<FootageClip>();
            while (offer.Count < _data.most && left.Count > 0)
            {
                FootageClip best = null;
                float most = float.MinValue;
                foreach (var clip in left)
                {
                    float worth = Worth(clip, offer);
                    if (worth > most)
                    {
                        most = worth;
                        best = clip;
                    }
                }
                if (offer.Count >= _data.least && most < _data.enough)
                    break;
                offer.Add(best);
                left.Remove(best);
            }
            // Preserve the ranked offer exactly unless a star needs a seat.
            // If one line qualified twice, keep the actual frame the player saw.
            var partner = Partner;
            if (Starred != null)
            {
                bool Reserved(FootageClip c) => c.beatId == _star.beatId || c.beatId == partner?.beatId;
                offer.RemoveAll(Reserved);
                left.RemoveAll(Reserved);
                int seats = partner == null ? 1 : 2;
                while (offer.Count + seats > _data.most && offer.Count > 0)
                {
                    left.Add(offer[offer.Count - 1]);
                    offer.RemoveAt(offer.Count - 1);
                }
                if (partner != null) offer.Add(partner);
                offer.Add(_star);
                if (offer.Count < _data.least && left.Count > 0)
                {
                    offer.Add(left[0]);
                    left.RemoveAt(0);
                }
            }
            // Both audiences have to be able to get something out of it, if the day had it.
            MakeRoomFor(offer, left, kind => kind.warm >= 2f, _data.leastWarm);
            MakeRoomFor(offer, left, kind => kind.trouble >= 2f || kind.secret >= 2f, _data.leastRough);
            offer.Sort((a, b) => a.minutes != b.minutes ? a.minutes.CompareTo(b.minutes) : a.id.CompareTo(b.id));
            return offer;
        }

        // Once it was buried the producer had wiped it. And of one thing that was written down twice, the better one is used.
        bool MayBeUsed(FootageClip clip)
        {
            if (clip.kind == "confession" && _episode.Choice == EpisodeChoice.Bury && _episode.Tape != null && clip.who == _episode.Tape.Agent.Id && clip.secret == _episode.Tape.Secret.Id)
                return false;
            return clip.kind != "confide" || !_all.Exists(o => o != clip && o.who == clip.who && o.other == clip.other && Math.Abs(o.minutes - clip.minutes) < 12f &&
                (o.kind == "out_own" || (o.kind == "confide" && o.id < clip.id)));
        }

        float Worth(FootageClip clip, List<FootageClip> offer)
        {
            var kind = _data.Of(clip.kind);
            float worth = kind.interest + _data.jitter * (CutData.Hash(_episode.Sim.Seed, clip.id + clip.kind + clip.line) % 1000u) / 1000f;
            foreach (var other in offer)
            {
                if (other.kind == clip.kind) worth -= _data.againKind;
                if (_data.Of(other.kind).tag == kind.tag) worth -= _data.againTag;
                if (other.who == clip.who) worth -= _data.againPerson;
                if (other.line == clip.line) worth -= _data.againLine;
            }
            return worth;
        }

        void MakeRoomFor(List<FootageClip> offer, List<FootageClip> left, Predicate<CutData.Kind> wanted, int least)
        {
            bool Is(FootageClip clip) => wanted(_data.Of(clip.kind));
            while (offer.FindAll(Is).Count < least)
            {
                FootageClip best = null;
                foreach (var clip in left)
                    if (Is(clip) && (best == null || Worth(clip, offer) > Worth(best, offer)))
                        best = clip;
                if (best == null)
                    return;
                if (offer.Count >= _data.most)
                {
                    int last = offer.FindLastIndex(clip => clip != _star && clip != Partner && !Is(clip));
                    if (last < 0)
                        return;
                    left.Add(offer[last]);
                    offer.RemoveAt(last);
                }
                left.Remove(best);
                offer.Add(best);
            }
        }
    }
}
