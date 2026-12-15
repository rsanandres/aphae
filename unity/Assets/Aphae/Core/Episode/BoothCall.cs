using System.Collections.Generic;

namespace Aphae.Core
{
    /// <summary>
    /// Sends people to the confession booth, one at a time, until somebody has
    /// admitted something. Whoever cannot get there is tried again later,
    /// after the others. Anyone talking or using something in front of the
    /// booth is left to finish (Core/BoothPrivacy.cs); that is a wait and not
    /// a failed try. So are two people who agreed to sit together for the
    /// producer, unless the choice is close and there is nobody else.
    /// </summary>
    sealed class BoothCall
    {
        readonly Episode _episode;
        readonly List<AgentSim> _order = new List<AgentSim>();
        readonly Dictionary<AgentSim, int> _tries = new Dictionary<AgentSim, int>();
        readonly HashSet<Confession> _brought = new HashSet<Confession>();
        AgentSim _sent;
        float _next;

        public BoothCall(Episode episode)
        {
            _episode = episode;
            foreach (var agent in episode.Sim.Agents)
            {
                _order.Insert(episode.Rng.Next(_order.Count + 1), agent);
                _tries[agent] = 0;
            }
        }

        public void OnAdmitted(Confession confession)
        {
            if (confession.Agent == _sent)
                _brought.Add(confession);
        }

        /// <summary>Somebody is in a booth or on the way to one.</summary>
        public bool IsUnderWay => _order.Exists(_episode.Sim.Privacy.IsConfessing);

        /// <summary>Somebody has sat down in one.</summary>
        public bool IsThere => _order.Exists(agent => agent.UsingObject != null && agent.UsingObject.Type == OfficeObject.ConfessionBooth);

        /// <summary>It was admitted by someone who had been sent to do it.</summary>
        public bool Brought(Confession confession) => _brought.Contains(confession);

        public void Stop() => _sent = null;

        public void EachMinute()
        {
            float now = _episode.Now;
            if (IsUnderWay)
                return; // sent, or gone by themselves: either may be it
            if (_sent != null)
            {
                // They never made it, or came out with it unsaid.
                _sent = null;
                _next = now + _episode.Data.call.retryMinutes;
            }
            if (now < _next)
                return;
            AgentSim next = null;
            foreach (var agent in _order)
                if (IsFree(agent) && Hides(agent) && !IsExpected(agent) && (next == null || _tries[agent] < _tries[next]))
                    next = agent;
            if (next == null)
                return;
            var decision = _episode.Sim.Secrets.SendToBooth(next);
            if (decision == null)
                return; // someone is busy right in front of it
            next.Execute(decision.Value.Because(_episode.Words.Say("reason_sent")));
            if (!_episode.Sim.Privacy.IsConfessing(next))
            {
                _tries[next]++; // no way there from here
                return;
            }
            _tries[next]++;
            _sent = next;
            _episode.NoteSent(next);
        }

        bool Hides(AgentSim agent)
        {
            var secret = _episode.Sim.Secrets.HiddenBy(agent);
            return secret != null && !secret.Admitted;
        }

        // On the way to a seat they agreed to. Somebody else is asked meanwhile.
        bool IsExpected(AgentSim agent) =>
            _episode.Now < _episode.At(_episode.Data.call.leaveSeated) && _episode.Sim.Producer != null && _episode.Sim.Producer.IsOnTheWayToSit(agent);

        static bool IsFree(AgentSim agent) => agent.CanThink || agent.State == AgentState.Walking;
    }
}
