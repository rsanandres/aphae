using UnityEngine;

namespace Aphae.Core
{
    public sealed partial class Episode
    {
        // Only the view requests this pace. Advancing still uses the same
        // fixed steps and the player's speed control, including pause.
        public int DayPace => ReplyTime > 0 ? 1 : Sim.Secrets.InBooth.Count > 0 ? 3 : 12;
        public const float ReplyWindow = 7f;
        public float ReplyTime => Recorder.TimeLeft;
        public bool ShowingReply => Recorder.ShowingReply;
        public bool CanCall => Respondent != null;
        public bool LivePairKept => ShowingReply && LiveExchange != null && (Starred == LiveExchange || Recorder.Partner?.beatId == LiveExchange.Id);

        AgentSim Respondent
        {
            get
            {
                if (Card != null || !IsRunning || ReplyTime <= 0 || ShowingReply)
                    return null;
                var agent = Agent(LiveExchange?.Other);
                return agent == null || agent.KeepsToThemselves || Sim.Privacy.IsConfessing(agent) ? null : agent;
            }
        }

        public int RefusalChance(bool push)
        {
            var who = Respondent;
            if (who == null) return 100;
            return Mathf.Clamp(Mathf.RoundToInt(65 - Desk.TrustOf(who) + (push ? 25 : 10)), 5, 95);
        }

        // No draw on a pass. The same call on the same exchange has the same
        // roll even if the player paused or waited until the last second.
        public bool CallForReply(int beatId, bool push)
        {
            var who = Respondent;
            var beat = LiveExchange;
            if (who == null || beat == null || beat.Id != beatId)
                return false;
            var other = Agent(beat.Who);
            var random = new RunRandom((int)CutData.Hash(Sim.Seed, "reply" + beatId));
            bool refused = random.Next(100) < RefusalChance(push);
            string kind = refused ? "refusal" : push ? "cold" : "kind";
            string topic = beat.Still > 0 ? "play" : beat.Kind == "joke" ? "joke" :
                beat.Kind == "grumble" || beat.Kind == "praise" ? "gossip" : "talk";
            string key = refused ? "reply_no" : "reply_" + topic + "_" + kind;
            string line = Words.Say(key, random.Next());
            if (refused)
                ChangeProducerTrust(who, -5);
            else
                other.Relationships.UpdateAfterInteraction(other, who, Now, positive: !push);
            Recorder.Reply(kind, who, other, line);
            Said?.Invoke(who, line, 4f);
            return true;
        }
    }

    sealed partial class EpisodeFootage
    {
        // A joke only qualifies once the talk ends, often long after its
        // timestamp. Time the call from when we actually got the shot.
        FootageClip _cue;
        int _cueStep;
        float Age => (_episode.Steps - _cueStep) * Episode.StepMinutes;
        internal float TimeLeft => _cue == null ? 0 : Mathf.Max(0, (_cue.replyTo < 0 ? Episode.ReplyWindow : 4f) - Age);
        internal bool ShowingReply => TimeLeft > 0 && _cue.replyTo >= 0;

        void OfferCall(FootageClip clip)
        {
            if (clip.other == "" || (_cue != null && Age < 40f) || !Eligible(clip) || _episode.Sim.Secrets.InBooth.Count > 0)
                return;
            float now = _episode.Now;
            if (now + 12 >= _episode.At(_episode.Data.end) ||
                now < _episode.At(_episode.Data.choice) && now + 12 >= _episode.At(_episode.Data.choice))
                return;
            _cue = clip;
            _cueStep = _episode.Steps;
        }

        internal void Reply(string kind, AgentSim who, AgentSim other, string line)
        {
            int source = _cue.id;
            Add(kind, _episode.Now, who, other, line);
            _cue = _all[_all.Count - 1];
            _cue.replyTo = source;
            _cueStep = _episode.Steps;
        }

        internal FootageClip Partner => Starred == null ? null :
            _star.replyTo >= 0 ? _all.Find(c => c.id == _star.replyTo) : _all.Find(c => c.replyTo == _star.id);
    }
}
