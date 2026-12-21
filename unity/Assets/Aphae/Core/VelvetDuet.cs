using System;
using System.Collections.Generic;

namespace Aphae.Core
{
    public enum VelvetReaction { None, Clap, Heckle, Refuse }

    /// <summary>A request waits for two free performers, or a soloist and a guest.
    /// The normal station walks and interaction timers remain authoritative.</summary>
    public sealed class VelvetDuet
    {
        const float RequestMinutes = 60, RefusalMinutes = 6, ApplauseAt = 8, ChorusMinutes = 14;
        readonly Simulation _sim;
        readonly OfficeObject _mic, _harmony;
        readonly Func<AgentSim, Decision> _brain;
        AgentSim _lead, _guest, _declined;
        readonly Dictionary<AgentSim, VelvetReaction> _audience = new Dictionary<AgentSim, VelvetReaction>();
        float _wait, _beat, _rest;
        public int Completed { get; private set; }
        public int Refused { get; private set; }
        public event Action<AgentSim, string, string> Remarked;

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
            sim.Brain = who => Reaction(who) != VelvetReaction.None ? Decision.Idle.Because("Listening to the song") : _brain(who);
        }

        // A save may predate this activity. If present, both roles must be
        // assigned together, even while the singers are still walking.
        internal bool IsSound => (_lead == null) == (_guest == null) &&
            (_lead == null || _lead != _guest) && _beat >= 0 && _beat < ChorusMinutes &&
            _wait <= RequestMinutes && _rest <= RefusalMinutes && Completed >= 0 && Refused >= 0;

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
            !_sim.Privacy.IsOffLimits(who, who.Position);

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
                Refused++;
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
                _rest -= delta;
                if (_rest <= 0)
                {
                    _declined = null;
                    _audience.Clear();
                }
            }
            if (_wait > 0)
            {
                Invite();
                if (_wait > 0) _wait -= delta;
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
            Completed++;
            _lead.Needs.Restore(NeedType.Social, 10);
            _guest.Needs.Restore(NeedType.Social, 10);
            _guest.Needs.Restore(NeedType.Productivity, 15);
            End();
        }

        void End()
        {
            if (AtOrGoing(_guest, _harmony)) _guest.Execute(Decision.Idle);
            _lead = _guest = null;
            _beat = 0;
            _rest = 4;
            _audience.Clear();
        }
    }
}
