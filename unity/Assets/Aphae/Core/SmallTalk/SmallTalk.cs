using System.Collections.Generic;

namespace Aphae.Core
{
    /// <summary>A line to ask a language model for, and what is needed to judge the answer.</summary>
    public sealed class SmallTalkRequest
    {
        public AgentSim Speaker { get; internal set; }
        public AgentSim Listener { get; internal set; }
        /// <summary>Which line of the talk it is for, from 0.</summary>
        public int Turn { get; internal set; }
        /// <summary>How warm the speaker is about to be: "positive", "neutral" or "negative".</summary>
        public string Tone { get; internal set; }
        public string System { get; internal set; }
        public string User { get; internal set; }
        /// <summary>The examples in the prompt. An answer that copies one is a repeat.</summary>
        public IReadOnlyList<string> Voice { get; internal set; }
    }

    /// <summary>
    /// Which lines of small talk a language model may write, one line ahead.
    /// The sim always picks its own line first and never learns what was shown
    /// instead of it. Nothing in the game uses this yet; the test script in
    /// unity/Tools/small-talk does. It reads the sim, and never changes it or
    /// draws from its random numbers.
    /// </summary>
    public sealed class SmallTalk
    {
        static readonly string[] Nothing = new string[0];

        readonly SmallTalkPrompt _prompt;
        readonly SmallTalkCheck _check;
        readonly PlaceLines _lines;
        readonly string[] _jokes;
        readonly string _place;
        readonly bool _episode;

        /// <param name="place">The place as the set's data names it. Empty for the office.</param>
        /// <param name="episode">Whether an episode is being played, from its first minute on. Free play otherwise.</param>
        public SmallTalk(SmallTalkPrompt prompt, SmallTalkCheck check, string place, bool episode)
        {
            _episode = episode;
            _prompt = prompt;
            _check = check;
            _place = place;
            _lines = PlaceLines.Load(place);
            _jokes = CutData.Load()?.jokes ?? Nothing;
        }

        /// <summary>
        /// What to ask for now that a line has just appeared, or null if the
        /// next one stays ours: there is none, the talk was written, or
        /// something was said in it that a prompt may not hold.
        /// </summary>
        /// <param name="shown">What the player has seen of this talk so far, the line that just appeared included.</param>
        public SmallTalkRequest Next(Simulation sim, Conversation talk, IReadOnlyList<(AgentSim who, string line)> shown)
        {
            int turn = talk.Turn + 1;
            if (talk.IsWritten || talk.Finished || turn >= talk.TotalLines || shown.Count == 0)
                return null;
            AgentSim speaker = turn % 2 == 0 ? talk.A : talk.B, listener = turn % 2 == 0 ? talk.B : talk.A;
            string tone = SocialMemory.Tone(SocialMemory.Warmth(speaker, listener, sim.Clock.GameMinutes));
            if (_episode && tone == "negative")
                return null; // a cold line stays ours in an episode, and any other would be too friendly
            foreach (var (who, line) in shown)
                if (sim.Secrets.IsNews(who, line) || _check.IsOffLimits(line))
                    return null;

            var voice = SmallTalkPrompt.VoiceOf(sim, speaker, listener, _lines?.Own(speaker.Id) ?? Nothing, line => !_check.IsOffLimits(line));
            var (system, user) = _prompt.Write(sim, speaker, listener, tone, _place, voice, shown);
            return new SmallTalkRequest { Speaker = speaker, Listener = listener, Turn = turn, Tone = tone, System = system, User = user, Voice = voice };
        }

        /// <summary>Everything that keeps an answer from being shown, and the answer typed as our own lines are.</summary>
        /// <param name="raw">What came back, or null if nothing did before the line was due.</param>
        /// <param name="complete">Whether the model got to the end of what it had to say.</param>
        /// <param name="today">What has been shown in this place today.</param>
        public SmallTalkFault Judge(Simulation sim, SmallTalkRequest request, string raw, bool complete, IEnumerable<string> today, out string line)
        {
            line = "";
            if (raw == null)
                return SmallTalkFault.Late;
            string speaker = CastNames.Of(request.Speaker);
            line = SmallTalkCheck.Tidy(raw, speaker);
            var said = new List<string>(today);
            said.AddRange(request.Voice);
            var secrets = new List<string>();
            foreach (var secret in sim.Secrets.All)
                secrets.Add(sim.Secrets.Say(secret));
            var faults = _check.Check(line, speaker, CastNames.Of(request.Listener), said, secrets);
            return complete || line.Length == 0 ? faults : faults | SmallTalkFault.Rubbish;
        }

        /// <summary>
        /// Whether a line asked for in one tone may stand in for the one the
        /// sim then picked. A cold line is only swapped for a cold one. In an
        /// episode kind and cold lines, jokes and news stay, as the edit desk can quote them.
        /// </summary>
        public bool Fits(Simulation sim, SmallTalkRequest request, string line, string kind)
        {
            if ((request.Tone == "negative") != (kind == "negative"))
                return false;
            if (!_episode)
                return true;
            return kind != "positive" && kind != "negative" && !CutData.StartsLikeOneOf(line, _jokes) && !sim.Secrets.IsNews(request.Speaker, line);
        }
    }
}
