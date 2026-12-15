using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// What keeps the rest of the day from going quiet: people do not stand
    /// about once they have finished something, they talk about what has
    /// happened before they make small talk, and whoever has to eat, rest or
    /// work is left to do it. A simulation has one only while an episode runs
    /// and its time has come. Free play never does, and is as it was.
    /// </summary>
    public sealed class EpisodePace
    {
        const int Rerolls = 4;

        readonly Simulation _sim;
        readonly EpisodeData.Pace _data;
        readonly HashSet<string> _said = new HashSet<string>();
        readonly HashSet<(string who, MemoryKind kind)> _told = new HashSet<(string, MemoryKind)>();
        readonly Dictionary<MemoryKind, int> _times = new Dictionary<MemoryKind, int>();

        internal EpisodePace(Simulation sim, EpisodeData.Pace data)
        {
            _sim = sim;
            _data = data;
        }

        /// <summary>Someone idle this long decides what is next without waiting for their turn.</summary>
        internal float IdleMinutes => _data.idleMinutes;

        /// <summary>Nobody sets off on a stroll again this soon after the last, or they would pace up and down while what they need is taken. Anything else they still do at once.</summary>
        internal float StrollMinutes => _data.strollMinutes;

        /// <summary>They have to eat, rest or work first, so nobody stops them for a chat. Not if it is company they are short of.</summary>
        internal bool CannotWait(AgentSim agent)
        {
            var urgent = agent.Needs.MostUrgent();
            return urgent != NeedType.Social && agent.Needs.Get(urgent) < _data.leaveBelow;
        }

        /// <summary>Whether to look for another line, because this one has been heard today.</summary>
        internal bool IsStale(string line, int tries) => tries < Rerolls && _said.Contains(line);

        /// <summary>
        /// What is said: something that happened, if it is the speaker's first
        /// line and there is something to tell this listener, else the small
        /// talk that was picked. Draws nothing, and only the words change.
        /// </summary>
        internal string Say(AgentSim speaker, AgentSim listener, bool first, string smallTalk, string kind)
        {
            // Someone being cold to the listener has no news for them.
            var news = first && kind != "negative" ? News(speaker, listener) : null;
            string line = news != null ? _sim.Secrets.Retell(news) : smallTalk;
            if (news != null)
            {
                _told.Add((speaker.Id, news.Kind));
                _times[news.Kind] = Times(news.Kind) + 1;
            }
            // Picked is as good as said, or a story told would change what is picked later.
            _said.Add(smallTalk);
            _said.Add(line);
            return line;
        }

        int Times(MemoryKind kind) => _times.TryGetValue(kind, out int n) ? n : 0;

        // The tape and whatever else came out first, then the producer's moves, then how somebody treated them; the strongest of those.
        Memory News(AgentSim speaker, AgentSim listener)
        {
            float now = _sim.Clock.GameMinutes;
            Memory best = null;
            foreach (var memory in speaker.Memories.All)
            {
                if (memory.Who == listener.Id || Mathf.Abs(memory.StrengthAt(now)) < _data.newsStrength || !MayBeToldTo(memory) ||
                    _told.Contains((speaker.Id, memory.Kind)) || Times(memory.Kind) >= _data.newsTimes || _sim.Secrets.Retell(memory) == null ||
                    _said.Contains(_sim.Secrets.Retell(memory)))
                    continue;
                int rank = Rank(memory), bestRank = best == null ? -1 : Rank(best);
                if (rank > bestRank || (rank == bestRank && Mathf.Abs(memory.StrengthAt(now)) > Mathf.Abs(best.StrengthAt(now))))
                    best = memory;
            }
            return best;
        }

        static int Rank(Memory memory) => memory.Over != null ? 2 : Secrets.IsProducerMove(memory.Kind) ? 1 : 0;

        /// <summary>A secret that is still in is not talked about, nor that there is one. That they asked or were accused gives nothing away.</summary>
        static bool MayBeToldTo(Memory memory) => memory.Over == null || memory.Over.Exposed ||
            memory.Kind == MemoryKind.DodgedMe || memory.Kind == MemoryKind.BlamedMe || memory.Kind == MemoryKind.BlamedThem;
    }
}
