using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// What the choice does. Some of it happens at once; the rest is errands:
    /// someone walks over to someone and has a real talk, and only what that
    /// talk got to counts. Every effect is written as a memory, a telling or
    /// a change of trust, and recorded.
    /// </summary>
    sealed class EpisodeFallout
    {
        sealed class Errand
        {
            public Func<AgentSim> Who, To;
            public Func<AgentSim, AgentSim, ScriptLine[]> Script;
            public Action<AgentSim, AgentSim> Done;
            public float NotBefore, Until;
            public int Tries = 4, Times = 1;
            public string Reason;

            public AgentSim Walker, Target;
            public Conversation Talk;
        }

        const float PullAwayAfter = 10f; // minutes someone busy with an object is waited for
        const float TryAgainAfter = 4f;

        readonly Episode _episode;
        readonly EpisodeData _data;
        readonly Simulation _sim;
        readonly List<Errand> _errands = new List<Errand>();
        readonly List<(float at, AgentSim who, string line)> _remarks = new List<(float, AgentSim, string)>();
        Action _spoken;

        /// <summary>What a warned person decided to do, once that is settled.</summary>
        public WarnAnswer? Answer { get; private set; }

        public EpisodeFallout(Episode episode)
        {
            _episode = episode;
            _data = episode.Data;
            _sim = episode.Sim;
        }

        AgentSim Owner => _episode.Owner;
        Secret Secret => _episode.Tape.Secret;
        float Now => _episode.Now;
        EpisodeWords Words => _episode.Words;
        bool Roll(float chance) => _episode.Rng.NextDouble() < chance;

        internal List<AgentSim> Others()
        {
            var others = new List<AgentSim>();
            foreach (var agent in _sim.Agents)
                if (agent != Owner)
                    others.Add(agent);
            return others;
        }

        // --- The chances, which the card's words are read from too ---

        internal EpisodeData.Sides SidesNow => _episode.WasKnown ? _data.known.air : _data.air;

        /// <summary>How likely someone is to be kind if the tape is played.</summary>
        internal float KindChance(AgentSim agent)
        {
            var n = SidesNow;
            float chance = n.kindBase + (agent.Personality.Agreeableness - 0.5f) * n.kindPerAgreeableness +
                agent.Memories.FeelingAbout(Owner.Id, Now) * n.kindPerFeeling + agent.Relationships.With(Owner.Name).Affinity * n.kindPerAffinity;
            return Mathf.Clamp(chance, n.kindLeast, n.kindMost);
        }

        /// <summary>How likely each answer to a warning is: tell, blame, quiet. They add up to 1.</summary>
        internal float[] WarnChances()
        {
            bool known = Knowers().Count > 0;
            var weights = new[] { Weigh(_data.warn.tell, known), Weigh(_data.warn.blame, known), Weigh(_data.warn.quiet, known) };
            float total = weights[0] + weights[1] + weights[2];
            for (int i = 0; i < 3; i++)
                weights[i] /= total;
            return weights;
        }

        float Weigh(EpisodeData.Weight w, bool someoneKnows) => Mathf.Max(0.01f,
            w.start + (Owner.Personality.Neuroticism - 0.5f) * w.perNeuroticism + (_episode.Desk.TrustOf(Owner) - 50f) / 50f * w.perProducerTrust +
            (someoneKnows ? w.someoneKnows : w.nobodyKnows));

        internal List<AgentSim> Knowers() => Others().FindAll(agent => Secret.KnownBy(agent.Id));

        // --- The people it comes down to ---

        static AgentSim Best(List<AgentSim> people, Func<AgentSim, float> by)
        {
            AgentSim best = null;
            foreach (var agent in people) // the first of equals, in cast order
                if (best == null || by(agent) > by(best))
                    best = agent;
            return best;
        }

        float OwnersTrust(AgentSim agent) => Owner.Relationships.With(agent.Name).Trust;
        float OwnersLiking(AgentSim agent) => Owner.Relationships.With(agent.Name).Affinity + Owner.Memories.FeelingAbout(agent.Id, Now) * 6f;

        /// <summary>The person the owner trusts most who could still be told.</summary>
        internal AgentSim NextToTell() => Best(Others().FindAll(agent => Secrets.CanHear(Secret, agent)), OwnersTrust);

        /// <summary>Whoever the owner would blame: of those who know, the one they trust least. With nobody to blame, the one they like least.</summary>
        internal AgentSim WouldBlame()
        {
            if (_episode.WasKnown && LetOutBy() is AgentSim leak && leak != Owner)
                return leak;
            var knowers = Knowers();
            return knowers.Count > 0 ? Best(knowers, agent => -OwnersTrust(agent)) : Best(Others(), agent => -OwnersLiking(agent));
        }

        /// <summary>Who would ask about the gap: of those who do not know what it was, the one who trusts the producer least.</summary>
        internal AgentSim WouldAsk()
        {
            var people = _episode.WasKnown ? Others() : Others().FindAll(agent => !Secret.KnownBy(agent.Id));
            return Best(people, agent => -_episode.Desk.TrustOf(agent));
        }

        /// <summary>How likely that person is to ask.</summary>
        internal float AskChance()
        {
            var asks = WouldAsk();
            return asks == null ? 0f : Mathf.Clamp01(_data.bury.askChance + (50f - _episode.Desk.TrustOf(asks)) / 50f * _data.bury.askPerDistrust);
        }

        /// <summary>Who told the person that made it public. Null when it was the tape, or it is not out.</summary>
        internal AgentSim LetOutBy()
        {
            if (!Secret.Exposed || Secret.Tellings.Count < Secrets.ExposureCount)
                return null;
            return _episode.Agent(Secret.Tellings[Secrets.ExposureCount - 1].From);
        }

        // --- The choice ---

        /// <summary>Set it off, and give the card on which the producer speaks to the owner.</summary>
        public EpisodeCard Begin(EpisodeChoice choice)
        {
            switch (choice)
            {
                case EpisodeChoice.Air: return Air();
                case EpisodeChoice.Bury: return Bury();
                default: return Warn();
            }
        }

        /// <summary>The producer has said it. This is when it changes what the owner thinks of them.</summary>
        public void Spoken()
        {
            _spoken?.Invoke();
            _spoken = null;
        }

        string Known(string key) => _episode.WasKnown ? "known_" + key : key;

        EpisodeCard Exchange(string key, string answer, float trust)
        {
            _spoken = () => _episode.ChangeProducerTrust(Owner, trust);
            var none = new EpisodeRecord[0];
            return new EpisodeCard
            {
                Kind = EpisodeCardKind.Exchange,
                Who = Owner,
                Heading = Owner.Personality.Name,
                Small = EpisodeData.Time(Now),
                Lines = new[] { new EpisodeLine(Words.Say(Known(key)), none), new EpisodeLine(Words.Say(Owner, answer), none, Owner) },
                Options = new[] { new EpisodeOption(Words.Say("button_next")) },
            };
        }

        EpisodeCard Air()
        {
            var n = SidesNow;
            var others = Others();
            // Everyone makes up their mind from how things stood before it played.
            var kind = others.ConvertAll(agent => Roll(KindChance(agent)));
            _sim.Secrets.Air(Secret);
            _episode.NoteTellings();
            int visits = 0;
            for (int i = 0; i < others.Count; i++)
            {
                var other = others[i];
                if (kind[i])
                {
                    Remember(other, Owner, MemoryKind.StoodByThem, n.kindBothWays);
                    Remember(Owner, other, MemoryKind.StoodByMe, n.kindBothWays);
                    ChangeTrust(Owner, other, n.kindTrust);
                }
                else
                {
                    Remember(other, Owner, MemoryKind.WentOffThem, n.unkindToOwner);
                    Remember(Owner, other, MemoryKind.TurnedOnMe, n.unkindToThem);
                    ChangeTrust(Owner, other, n.unkindTrust);
                }
                _remarks.Add((Now + 3f + i * 6f, other, Words.Say(other, kind[i] ? "kind" : "unkind")));
                // And then they say it to their face.
                bool isKind = kind[i];
                string manner = isKind ? "positive" : "negative";
                _errands.Add(new Errand
                {
                    Who = () => other,
                    To = () => Owner,
                    NotBefore = Now + 35f + visits++ * 75f,
                    Until = Now + 35f + visits * 75f + 60f,
                    Reason = isKind ? "reason_visit_kind" : "reason_visit_unkind",
                    Script = (who, to) => new[]
                    {
                        new ScriptLine(who, Words.Say(who, isKind ? "visit_kind" : "visit_unkind"), manner),
                        new ScriptLine(to, Words.Say(to, isKind ? "visit_kind_reply" : "visit_unkind_reply"), isKind ? "positive" : "neutral"),
                    },
                });
            }
            return Exchange("say_air", Known("answer_air"), n.producerTrust);
        }

        EpisodeCard Bury()
        {
            var n = _data.bury;
            float end = Now + n.until;
            if (_episode.WasKnown)
                _errands.Add(TalkItOver(Now + n.tellAfter, end, 1));
            else
                _errands.Add(ConfideIn(Now + n.tellAfter, end, 1));
            if (Roll(AskChance()))
                _errands.Add(new Errand
                {
                    Who = WouldAsk,
                    To = () => Owner,
                    NotBefore = Now + n.askAfter,
                    Until = end,
                    Reason = "reason_ask",
                    Script = (who, to) => new[]
                    {
                        new ScriptLine(who, Words.Say(who, Known("ask")), "neutral"),
                        new ScriptLine(to, Words.Say(to, Known("ask_reply")), "neutral"),
                        new ScriptLine(who, Words.Say(who, "ask_close"), "neutral"),
                    },
                    Done = (who, to) =>
                    {
                        // With it out already there is nothing to dodge: it is the producer who left it out.
                        if (!_episode.WasKnown)
                            Remember(who, to, MemoryKind.DodgedMe, n.askToOwner);
                        _episode.ChangeProducerTrust(who, n.askProducerTrust);
                    },
                });
            return Exchange("say_bury", Known("answer_bury"), _episode.WasKnown ? _data.known.buryTrust : n.producerTrust);
        }

        EpisodeCard Warn()
        {
            var n = _data.warn;
            var chances = WarnChances();
            double roll = _episode.Rng.NextDouble();
            Answer = roll < chances[0] ? WarnAnswer.Tell : roll < chances[0] + chances[1] ? WarnAnswer.Blame : WarnAnswer.Quiet;
            switch (Answer)
            {
                case WarnAnswer.Tell:
                    _errands.Add(_episode.WasKnown
                        ? TalkItOver(Now + n.firstTalkAfter, Now + n.talksUntil, _data.known.warnTalks)
                        : ConfideIn(Now + n.firstTalkAfter, Now + n.talksUntil, Secrets.ExposureCount));
                    return Exchange("say_warn", Known("answer_tell"), n.tellTrust);
                case WarnAnswer.Blame:
                    var blamed = WouldBlame();
                    Words.With("other", blamed);
                    _errands.Add(new Errand
                    {
                        Who = () => Owner,
                        To = () => blamed,
                        NotBefore = Now + n.firstTalkAfter,
                        Until = Now + n.talksUntil,
                        Tries = 12,
                        Reason = "reason_blame",
                        Script = (who, to) => new[]
                        {
                            new ScriptLine(who, Words.Say(who, Known("accuse")), "negative"),
                            new ScriptLine(to, Words.Say(to, Secret.KnownBy(to.Id) || _episode.WasKnown ? "accused_knows" : "accused"), "negative"),
                            new ScriptLine(who, Words.Say(who, "accuse_close"), "negative"),
                        },
                        Done = (who, to) =>
                        {
                            Remember(who, to, MemoryKind.BlamedThem, n.blameBothWays);
                            Remember(to, who, MemoryKind.BlamedMe, n.blameBothWays);
                            ChangeTrust(who, to, n.blameTrustBetween);
                            ChangeTrust(to, who, n.blameTrustBetween);
                        },
                    });
                    return Exchange("say_warn", "answer_blame", n.blameTrust);
                default:
                    Owner.QuietUntil = Now + n.quietMinutes;
                    _episode.Record(new EpisodeRecord { Kind = RecordKind.Quiet, Who = Owner, Amount = n.quietMinutes });
                    return Exchange("say_warn", "answer_quiet", n.quietTrust);
            }
        }

        // The owner tells people, the most trusted first, a talk each, until it is out or enough have heard.
        Errand ConfideIn(float from, float until, int times) => new Errand
        {
            Who = () => Owner,
            To = () => Secret.Exposed ? null : NextToTell(),
            NotBefore = from,
            Until = until,
            Times = times,
            Tries = _data.warn.tellTries,
            Reason = "reason_confide",
            Script = (who, to) => new[]
            {
                new ScriptLine(who, Words.Say(who, "confide"), "positive"),
                new ScriptLine(to, Words.Say(to, "confide_reply"), "positive"),
            },
            Done = (who, to) =>
            {
                _sim.Secrets.Confide(Secret, who, to);
                _episode.NoteTellings();
            },
        };

        // It is out already, so nobody is told anything. They hear it from the right person this time.
        Errand TalkItOver(float from, float until, int times)
        {
            var seen = new HashSet<string>();
            return new Errand
            {
                Who = () => Owner,
                To = () => Best(Others().FindAll(agent => !seen.Contains(agent.Id)), OwnersTrust),
                NotBefore = from,
                Until = until,
                Times = times,
                Tries = _data.warn.tellTries,
                Reason = "reason_talk",
                Script = (who, to) => new[]
                {
                    new ScriptLine(who, Words.Say(who, "talk"), "positive"),
                    new ScriptLine(to, Words.Say(to, "talk_reply"), "positive"),
                },
                Done = (who, to) =>
                {
                    seen.Add(to.Id);
                    Remember(to, who, MemoryKind.ToldMeStraight, _data.known.talkStrength);
                },
            };
        }

        void Remember(AgentSim agent, AgentSim about, MemoryKind kind, float strength) =>
            SocialMemory.Remember(_sim, agent, about, kind, strength, over: Secret);

        void ChangeTrust(AgentSim agent, AgentSim other, float by)
        {
            var relationship = agent.Relationships.With(other.Name);
            float before = relationship.Trust;
            relationship.Trust = Mathf.Clamp(before + by, 0f, 100f);
            if (relationship.Trust != before)
                _episode.Record(new EpisodeRecord { Kind = RecordKind.Trust, Who = agent, Other = other, Amount = relationship.Trust - before });
        }

        // --- Errands ---

        public void EachMinute()
        {
            for (int i = _remarks.Count - 1; i >= 0; i--)
            {
                if (Now < _remarks[i].at || _remarks[i].who.State == AgentState.Talking)
                    continue;
                _episode.Say(_remarks[i].who, _remarks[i].line);
                _remarks.RemoveAt(i);
            }
            for (int i = _errands.Count - 1; i >= 0; i--)
                if (!Attend(_errands[i]))
                    _errands.RemoveAt(i);
        }

        // False when it is over, done or not.
        bool Attend(Errand errand)
        {
            if (errand.Talk != null)
                return true;
            if (errand.Walker != null)
            {
                if (errand.Walker.State == AgentState.Walking && errand.Walker.Action == ActionType.TalkToAgent && errand.Walker.TargetAgent == errand.Target)
                    return true;
                errand.Walker = null; // something came up on the way
                errand.Tries--;
                errand.NotBefore = Now + TryAgainAfter;
            }
            if (errand.Tries <= 0 || Now > errand.Until)
                return false;
            if (Now < errand.NotBefore)
                return true;
            AgentSim who = errand.Who(), to = errand.To();
            if (who == null || to == null)
                return false;
            if (!MayLeave(who, Now - errand.NotBefore) || !IsApproachable(to))
                return true;
            errand.Target = to;
            errand.Walker = who;
            Words.With("other", to);
            who.Execute(Decision.TalkTo(to).Because(Words.Say(errand.Reason)));
            return true;
        }

        bool MayLeave(AgentSim agent, float waited) => !agent.KeepsToThemselves && !_sim.Privacy.IsConfessing(agent) &&
            !_errands.Exists(e => e.Walker == agent) &&
            (agent.CanThink || agent.State == AgentState.Walking || (agent.State == AgentState.Interacting && waited >= PullAwayAfter));

        // Walking up to someone busy would only get them turned down.
        bool IsApproachable(AgentSim agent) => !agent.KeepsToThemselves && !_sim.Privacy.IsConfessing(agent) &&
            (agent.CanThink || agent.State == AgentState.Walking);

        public void OnTalkStarted(Conversation talk)
        {
            var errand = _errands.Find(e => e.Walker == talk.A && e.Target == talk.B);
            if (errand == null)
                return;
            errand.Talk = talk;
            Words.With("other", talk.B);
            talk.Script = errand.Script(talk.A, talk.B);
        }

        public void OnTalkEnded(Conversation talk, float affinity, bool completed)
        {
            var errand = _errands.Find(e => e.Talk == talk);
            if (errand == null)
                return;
            errand.Talk = null;
            errand.Walker = null;
            if (!completed)
            {
                errand.Tries--;
                errand.NotBefore = Now + TryAgainAfter;
                return;
            }
            errand.Done?.Invoke(talk.A, talk.B);
            errand.NotBefore = Now + _data.warn.talkGap;
            if (--errand.Times <= 0)
                _errands.Remove(errand);
        }

        /// <summary>Whatever has not happened by now will not.</summary>
        public void Stop()
        {
            _errands.Clear();
            _remarks.Clear();
        }
    }
}
