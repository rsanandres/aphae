using System;
using System.Collections.Generic;
using System.Linq;

namespace Aphae.Core
{
    public enum VelvetReaction { None, Clap, Heckle, Refuse }

    /// <summary>A request waits for two free performers, or a soloist and a guest.
    /// The normal station walks and interaction timers remain authoritative.</summary>
    public sealed class VelvetDuet
    {
        const float RequestMinutes = 60, RefusalMinutes = 6, IntermissionMinutes = 4, ApplauseAt = 8, ChorusMinutes = 14;
        readonly Simulation _sim;
        readonly OfficeObject _mic, _harmony;
        readonly Func<AgentSim, Decision> _brain;
        AgentSim _lead, _guest, _declined;
        readonly Dictionary<AgentSim, VelvetReaction> _audience = new Dictionary<AgentSim, VelvetReaction>();
        float _wait, _beat, _rest;
        public int Completed { get; private set; }
        public int Refused { get; private set; }
        public event Action<AgentSim, string, string> Remarked;
        public event Action<AgentSim, AgentSim> Sung;

        internal static void Attach(Simulation sim)
        {
            OfficeObject mic = null, harmony = null;
            foreach (var obj in sim.Office.Objects)
            {
                if (obj.Id == "microphone") mic = obj;
                if (obj.Id == "harmony") harmony = obj;
            }
            if (mic != null && harmony != null)
                sim.Duet = new VelvetDuet(sim, mic, harmony);
        }

        VelvetDuet(Simulation sim, OfficeObject mic, OfficeObject harmony)
        {
            _sim = sim;
            _mic = mic;
            _harmony = harmony;
            _brain = sim.Brain;
            sim.Brain = who => Reaction(who) is VelvetReaction.Clap or VelvetReaction.Heckle
                ? Decision.Idle.Because("Listening to the song") : _brain(who);
            // Producer orders can interrupt a walk or a song while paused, just
            // before a save. During a step Tick already handles interruptions.
            sim.AgentStateChanged += (who, from, to) => CheckInterruption(who);
            sim.ActionStarted += (who, decision) => CheckInterruption(who);
        }

        void CheckInterruption(AgentSim who)
        {
            if (_sim.IsStepping || (who != _lead && who != _guest)) return;
            if (!AtOrGoing(_lead, _mic) || !AtOrGoing(_guest, _harmony) || (_beat > 0 && !Singing))
                End();
        }

        // The reader checks this after restoring the entire cast and their stations.
        internal bool IsSound
        {
            get
            {
                if (!(_wait >= 0 && _wait <= RequestMinutes && _rest >= 0 && _rest <= RefusalMinutes &&
                    _beat >= 0 && _beat < ChorusMinutes) || Completed < 0 || Refused < 0)
                    return false;

                // The second mic is invitation-only, including the walk to it.
                if (_sim.Agents.Any(a => a != _guest && AtOrGoing(a, _harmony)) ||
                    _harmony.OccupantCount != (_guest?.UsingObject == _harmony ? 1 : 0))
                    return false;

                if (_lead == null)
                {
                    if (_guest != null || _beat != 0 || _audience.Count != 0 || (_wait > 0 && _rest > 0))
                        return false;
                    return _declined == null ? _rest <= IntermissionMinutes :
                        _rest > 0 && Refused > 0 && _sim.Agents.Contains(_declined);
                }

                if (_wait != 0 || _rest != 0 || _declined != null || _lead == _guest ||
                    !Performer(_lead, _mic) || !Performer(_guest, _harmony) || (_beat > 0 && !Singing))
                    return false;

                // Eligibility is a snapshot. A listener may have moved since the applause.
                foreach (var pair in _audience)
                    if (_beat < ApplauseAt || pair.Key == _lead || pair.Key == _guest ||
                        !_sim.Agents.Contains(pair.Key) || !(pair.Value is VelvetReaction.Clap or VelvetReaction.Heckle))
                        return false;
                return true;
            }
        }

        bool Performer(AgentSim who, OfficeObject station) =>
            who != null && _sim.Agents.Contains(who) && AtOrGoing(who, station) &&
            (who.UsingObject == null || station.IsOccupiedBy(who));

        public float Beat => _declined != null ? RefusalMinutes - _rest : _beat;
        public bool Singing => _lead?.UsingObject == _mic && _guest?.UsingObject == _harmony;
        public bool CanAsk => _wait <= 0 && _lead == null && _rest <= 0;
        public string Status => _wait > 0 ? "Waiting for two" : _lead != null ? (Singing ? "Duet" : "Taking the stage")
            : _declined != null ? "Duet declined" : _rest > 0 ? "Intermission" : "Ask for duet";

        public void Request()
        {
            if (CanAsk) _wait = RequestMinutes;
        }

        bool Free(AgentSim who) => who.CanThink && !who.KeepsToThemselves &&
            _sim.Producer?.IsOnTheWayToSit(who) != true && !_sim.Privacy.IsOffLimits(who, who.Position);

        bool CanWatch(AgentSim who) => Free(who) || who.UsingObject?.Type == "couch" ||
            who.UsingObject?.Type == "coffee_machine";

        public VelvetReaction Reaction(AgentSim who)
        {
            if (who == _declined && Free(who)) return VelvetReaction.Refuse;
            return _audience.TryGetValue(who, out var reaction) && CanWatch(who) ? reaction : VelvetReaction.None;
        }

        static bool AtOrGoing(AgentSim who, OfficeObject obj) =>
            who.TargetObject == obj && (who.State == AgentState.Walking || who.State == AgentState.Interacting);

        void Invite()
        {
            if (!_harmony.IsAvailable) return;
            AgentSim lead = null, guest = null;
            foreach (var who in _sim.Agents)
                if (AtOrGoing(who, _mic))
                {
                    if (who.UsingObject != _mic || who.InteractDuration - who.InteractTimer < ChorusMinutes + 10) return;
                    lead = who;
                }
            if (lead == null)
            {
                if (!_mic.IsAvailable) return;
                foreach (var who in _sim.Agents)
                    if (Free(who) && (lead == null || who.Personality.Extraversion > lead.Personality.Extraversion))
                        lead = who;
            }
            if (lead == null) return;
            foreach (var who in _sim.Agents)
                if (who != lead && Free(who) && (guest == null ||
                    (who.Position - lead.Position).sqrMagnitude < (guest.Position - lead.Position).sqrMagnitude))
                    guest = who;
            if (guest == null) return;

            _wait = 0;
            var feelings = guest.Relationships.With(lead.Name);
            bool tired = guest.Needs.Get(NeedType.Energy) < 25;
            bool shy = guest.Personality.Extraversion < .4f && feelings.Affinity < 5;
            if (lead.UsingObject == null)
                lead.Execute(Decision.GoTo(_mic).Because("Taking the lead at the microphone"));
            if (tired || shy || feelings.Affinity < -5 || feelings.Trust < 25)
            {
                if (Refused < int.MaxValue) Refused++;
                _declined = guest;
                _rest = RefusalMinutes;
                Remarked?.Invoke(guest, tired ? "Too tired. Sing without me." : shy ? "I'll sit this one out." : "With you? No thanks.", "");
                return;
            }
            _lead = lead;
            _guest = guest;
            guest.Execute(Decision.GoTo(_harmony).Because($"Singing harmony with {CastNames.Of(lead)}"));
            Remarked?.Invoke(guest, "I'll take the high part!", "");
        }

        internal void Tick(float delta)
        {
            if (_rest > 0)
            {
                _rest = Math.Max(0, _rest - delta);
                if (_rest <= 0)
                {
                    _declined = null;
                    _audience.Clear();
                }
            }
            if (_wait > 0)
            {
                Invite();
                if (_wait > 0) _wait = Math.Max(0, _wait - delta);
            }
            if (_lead == null) return;
            if (!AtOrGoing(_lead, _mic) || !AtOrGoing(_guest, _harmony))
            {
                End();
                return;
            }
            if (!Singing) return;
            float before = _beat;
            _beat += delta;
            if (_beat >= ApplauseAt && before < ApplauseAt)
            {
                foreach (var who in _sim.Agents)
                {
                    if (!CanWatch(who)) continue;
                    var reaction = who.Relationships.With(_lead.Name).Affinity < -5 || who.Relationships.With(_guest.Name).Affinity < -5
                        ? VelvetReaction.Heckle : VelvetReaction.Clap;
                    _audience.Add(who, reaction);
                    if (Free(who)) who.FaceToward(_mic.Position);
                    Remarked?.Invoke(who, reaction == VelvetReaction.Heckle ? "Find the key!" : "Encore!", reaction == VelvetReaction.Heckle ? "hostile" : "");
                }
            }
            if (_beat < ChorusMinutes) return;
            if (Completed < int.MaxValue) Completed++;
            Sung?.Invoke(_lead, _guest);
            _lead.Needs.Restore(NeedType.Social, 10);
            _guest.Needs.Restore(NeedType.Social, 10);
            _guest.Needs.Restore(NeedType.Productivity, 15);
            End();
        }

        void End()
        {
            var guest = _guest;
            _lead = _guest = null;
            _beat = 0;
            _rest = IntermissionMinutes;
            _audience.Clear();
            if (AtOrGoing(guest, _harmony)) guest.Execute(Decision.Idle);
        }
    }
}
