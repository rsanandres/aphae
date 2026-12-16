using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// The secret on the tape going round. Someone who has been told may pass
    /// it on at the end of a talk, once each, and how likely that is depends
    /// on who they are, how they feel about the owner and what the producer
    /// did. The owner is not told: it takes someone who heard it second-hand
    /// to say who it was. Its own random numbers decide, so an episode where
    /// nobody passes it on goes as it would without any of this.
    /// </summary>
    sealed class EpisodeSpread
    {
        readonly Episode _episode;
        readonly EpisodeFallout _fallout;
        readonly EpisodeData.Spread _data;
        readonly System.Random _rng;
        // Who the owner has learned passed it on, and who they have learned knows it. Both for one secret each.
        readonly HashSet<(Secret, string)> _foundOut = new HashSet<(Secret, string)>();
        readonly HashSet<(Secret, string)> _heardOf = new HashSet<(Secret, string)>();
        Conversation _lettingOn;

        public EpisodeSpread(Episode episode, EpisodeFallout fallout)
        {
            _episode = episode;
            _fallout = fallout;
            _data = episode.Data.spread;
            _rng = new System.Random(unchecked(episode.Sim.Seed * 40503 + 977));
            _rng.Next(); // the first sample follows the seed too closely
        }

        AgentSim Owner => _episode.Owner;
        Secret Secret => _episode.Tape.Secret;
        float Now => _episode.Now;

        // --- What the owner knows ---

        /// <summary>Whether the owner knows that someone knows: they told them, or have since found out.</summary>
        public bool OwnerKnowsOf(AgentSim agent) => Secret.ToldByOwner(agent.Id) || _heardOf.Contains((Secret, agent.Id));

        /// <summary>Someone has it from a third person, and the owner has no idea.</summary>
        public bool HeardItUnknown(AgentSim agent) => TellerTo(agent) != null && !OwnerKnowsOf(agent);

        /// <summary>Someone passed this on, and the owner does not know who.</summary>
        public bool HasUnknownTeller(Secret secret)
        {
            foreach (var telling in secret.Tellings)
                if (secret.PassedOnBy(telling.From) && telling.From != Secret.Tape && !_foundOut.Contains((secret, telling.From)))
                    return true;
            return false;
        }

        public bool OwnerFoundOut(AgentSim agent) => _foundOut.Contains((Secret, agent.Id));

        /// <summary>Who passed it on to them. Null if it was the owner, or the tape, or nobody.</summary>
        public AgentSim TellerTo(AgentSim agent)
        {
            foreach (var telling in Secret.Tellings)
                if (telling.To == agent.Id && telling.From != Secret.Owner)
                    return _episode.Agent(telling.From);
            return null;
        }

        /// <summary>Who they passed it on to, or null.</summary>
        public AgentSim ToldBy(AgentSim agent)
        {
            foreach (var telling in Secret.Tellings)
                if (telling.From == agent.Id)
                    return _episode.Agent(telling.To);
            return null;
        }

        /// <summary>The owner learns that someone passed it on, and who to.</summary>
        public void FindOut(AgentSim teller, AgentSim heard)
        {
            _heardOf.Add((Secret, heard.Id));
            if (!_foundOut.Add((Secret, teller.Id)))
                return;
            _episode.Record(new EpisodeRecord { Kind = RecordKind.FoundOut, Who = Owner, Other = teller });
            _fallout.Remember(Owner, teller, MemoryKind.LeakedMine, _data.toTeller);
            _fallout.ChangeTrust(Owner, teller, _data.tellerTrust);
            if (!Secret.Exposed || HasUnknownTeller(Secret))
                return;
            // Now it is clear who did not.
            foreach (var other in _fallout.Others())
                if (Secret.ToldByOwner(other.Id) && !Secret.PassedOnBy(other.Id))
                    _fallout.Remember(Owner, other, MemoryKind.KeptMine, Secrets.KeptMine);
        }

        // --- Passing it on ---

        /// <summary>How likely someone who knows is to tell this person, at the end of a talk with them.</summary>
        internal float PassChance(AgentSim agent, AgentSim listener, Predicate<Memory> without = null) => PassChance(agent, listener, Strength(agent), without);

        float PassChance(AgentSim agent, AgentSim listener, float strength, Predicate<Memory> without)
        {
            float trust = agent.Relationships.With(listener.Name).Trust;
            if (trust <= _data.leastTrust)
                return 0f;
            var who = agent.Personality;
            float urge = 1f + (who.Agreeableness - 0.5f) * _data.perAgreeableness + (who.Neuroticism - 0.5f) * _data.perNeuroticism +
                agent.Memories.FeelingAbout(Owner.Id, Now, without) * _data.perFeeling + _fallout.MoveFeeling(agent, Owner, without) * _data.perMove;
            return Mathf.Clamp(_data.chance * Mathf.Clamp(urge, _data.leastUrge, _data.mostUrge) * Mathf.Min(1f, trust / _data.fullTrust) * strength, 0f, _data.most);
        }

        /// <summary>Who would most likely pass it on if it were buried now, or null if that is not worth a mention.</summary>
        public AgentSim WouldPassOn()
        {
            if (Secret.Exposed)
                return null;
            AgentSim likeliest = null;
            float most = 0f;
            foreach (var agent in _fallout.Others())
                foreach (var listener in _fallout.Others())
                {
                    if (agent == listener || !Secret.KnownBy(agent.Id) || Secret.PassedOnBy(agent.Id) || !Secrets.CanHear(Secret, listener))
                        continue;
                    float chance = PassChance(agent, listener, _data.afterBury, null);
                    if (chance >= _data.might && chance > most)
                    {
                        most = chance;
                        likeliest = agent;
                    }
                }
            return likeliest;
        }

        // What has been done about the tape so far, and to them.
        float Strength(AgentSim agent)
        {
            if (_episode.Choice == EpisodeChoice.None)
                return 1f;
            if (_episode.Choice == EpisodeChoice.Bury)
                return _data.afterBury;
            foreach (var record in _episode.Records)
                if (record.Kind == RecordKind.Memory && record.Who == agent && record.Memory.Kind == MemoryKind.BlamedMe)
                    return _data.afterBlame;
            return Owner.KeepsToThemselves ? _data.whileQuiet : _data.afterWarn;
        }

        /// <summary>Before the choice it goes one step at most, and only while one person knows.</summary>
        bool MayPassItOn(AgentSim agent, AgentSim listener) =>
            agent != Owner && Secret.KnownBy(agent.Id) && !Secret.PassedOnBy(agent.Id) && Secrets.CanHear(Secret, listener) &&
            (_episode.Choice != EpisodeChoice.None || Secret.Tellings.Count == 1);

        public void OnTalkStarted(Conversation talk)
        {
            // Someone who has it from a third person may say so when they talk to the owner.
            if (!IsEvening || talk.Script != null || (talk.A != Owner && talk.B != Owner))
                return;
            var other = talk.A == Owner ? talk.B : talk.A;
            if (!HeardItUnknown(other) || _rng.NextDouble() >= _data.letsOn)
                return;
            talk.Script = LetOn(other, "heard_open");
            talk.Scene = "reason_heard";
            _lettingOn = talk;
        }

        bool IsEvening => _episode.Phase == EpisodePhase.Evening && !_episode.WasKnown && (_episode.Choice == EpisodeChoice.Bury || _episode.Choice == EpisodeChoice.Warn);

        /// <summary>They say who told them: to an owner about to tell them, by themselves ("heard_open"), or because they were asked ("confront_heard_reply").</summary>
        public ScriptLine[] LetOn(AgentSim heard, string key = "heard")
        {
            _episode.Words.With("teller", TellerTo(heard));
            return new[]
            {
                new ScriptLine(heard, _episode.Words.Say(heard, key), "neutral"),
                new ScriptLine(Owner, _episode.Words.Say(Owner, "heard_reply"), "neutral"),
            };
        }

        public void OnTalkEnded(Conversation talk, float affinity, bool completed)
        {
            bool lettingOn = talk == _lettingOn;
            if (lettingOn)
                _lettingOn = null;
            if (!completed || _episode.Tape == null || _episode.Phase == EpisodePhase.Closing)
                return;
            if (lettingOn)
            {
                var heard = talk.A == Owner ? talk.B : talk.A;
                Confronts(TellerTo(heard), heard);
                return;
            }
            if (talk.Script != null || Secret.Exposed)
                return;
            MaybePassOn(talk.A, talk.B);
            MaybePassOn(talk.B, talk.A);
        }

        void MaybePassOn(AgentSim agent, AgentSim listener)
        {
            if (!MayPassItOn(agent, listener))
                return;
            double roll = _rng.NextDouble();
            if (roll >= PassChance(agent, listener))
                return;
            var tip = _fallout.Decisive(agent, without => roll >= PassChance(agent, listener, without));
            _episode.Sim.Secrets.Confide(Secret, agent, listener, _episode.Words.Say(agent, "pass_on"));
            _fallout.RecordTip(Tip.Talked, agent, listener, tip);
            _episode.NoteTellings();
            if (!IsEvening)
                return;
            // Whoever heard it goes and says so: soon if it is all over the place, and otherwise later, if at all.
            bool isOut = Secret.Exposed;
            if (isOut || _rng.NextDouble() < _data.ownsUp)
                _fallout.Send(new EpisodeFallout.Errand
                {
                    Who = () => listener,
                    To = () => Owner,
                    Holds = () => HeardItUnknown(listener),
                    NotBefore = Now + (isOut ? _data.heardAfter : _data.ownsUpAfter),
                    Until = float.MaxValue,
                    Tries = _data.tries,
                    Reason = "reason_heard",
                    Script = (who, _) => LetOn(who, "heard_open"),
                    Done = (who, _) => Confronts(TellerTo(who), who),
                });
        }

        bool IsAshamed(AgentSim agent)
        {
            foreach (var record in _episode.Records)
                if (record.Kind == RecordKind.Memory && record.Who == agent && record.Memory.Kind == MemoryKind.MyLeak && record.Memory.Over == Secret)
                    return true;
            return false;
        }

        /// <summary>
        /// The owner finds out, and goes to ask them about it. Someone the owner never told
        /// had it from somebody too, and says who. Then the owner goes to that one.
        /// </summary>
        public void Confronts(AgentSim teller, AgentSim heard)
        {
            bool known = OwnerFoundOut(teller);
            FindOut(teller, heard);
            if (known)
                return;
            _fallout.Send(new EpisodeFallout.Errand
            {
                Who = () => Owner,
                To = () => teller,
                NotBefore = Now + _data.confrontAfter,
                Until = float.MaxValue,
                Tries = _data.tries,
                Reason = "reason_confront",
                Script = (who, to) =>
                {
                    _episode.Words.With("heard", heard);
                    if (!Secret.ToldByOwner(to.Id) && OwnerFoundOut(TellerTo(to)))
                        return new[] // no need to ask who told them: that one has come out already
                        {
                            new ScriptLine(who, _episode.Words.Say(who, "confront_known"), "negative"),
                            new ScriptLine(to, _episode.Words.Say(to, "accused_talked"), "neutral"),
                            new ScriptLine(who, _episode.Words.Say(who, "accuse_close"), "negative"),
                        };
                    if (!Secret.ToldByOwner(to.Id))
                    {
                        var says = LetOn(to, "confront_heard_reply");
                        return new[] { new ScriptLine(who, _episode.Words.Say(who, "confront_heard"), "neutral"), says[0], says[1] };
                    }
                    return new[]
                    {
                        new ScriptLine(who, _episode.Words.Say(who, "confront"), "negative"),
                        new ScriptLine(to, _episode.Words.Say(to, "confronted"), "neutral"),
                        new ScriptLine(who, _episode.Words.Say(who, "accuse_close"), "negative"),
                    };
                },
                Done = (who, to) =>
                {
                    // Once it is out they are ashamed of it already. That memory may have faded by now, so ask the record.
                    if (!IsAshamed(to))
                        _fallout.Remember(to, who, MemoryKind.MyLeak, _data.ashamed);
                    if (!Secret.ToldByOwner(to.Id))
                        Confronts(TellerTo(to), to);
                },
            });
        }
    }
}
