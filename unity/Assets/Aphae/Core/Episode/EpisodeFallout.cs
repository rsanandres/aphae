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
        internal sealed class Errand
        {
            public Func<AgentSim> Who, To;
            public Func<AgentSim, AgentSim, ScriptLine[]> Script;
            public Action<AgentSim, AgentSim> Done;
            public float NotBefore, Until;
            public int Tries = 4, Times = 1;
            public string Reason;
            /// <summary>Whether there is still a point to it. Null where there always is.</summary>
            public Func<bool> Holds;
            /// <summary>The move without which it would not be this person, as they set off. Null where that cannot be said.</summary>
            public Func<AgentSim, Memory> TipFor;
            public Tip TipWas;
            public Memory TippedBy;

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
        bool _eveningLookedAt;

        /// <summary>What a warned person decided to do, once that is settled.</summary>
        public WarnAnswer? Answer { get; private set; }

        /// <summary>How the secret goes round, and what its owner knows of that.</summary>
        internal EpisodeSpread Spread { get; }

        public EpisodeFallout(Episode episode)
        {
            _episode = episode;
            _data = episode.Data;
            _sim = episode.Sim;
            Spread = new EpisodeSpread(episode, this);
        }

        AgentSim Owner => _episode.Owner;
        Secret Secret => _episode.Tape.Secret;
        float Now => _episode.Now;
        EpisodeWords Words => _episode.Words;
        double Roll() => _episode.Rng.NextDouble();

        // --- What the producer's moves left behind ---

        // Only moves that are about a person leave a memory of one.
        internal static bool IsFromMove(Memory memory) => Secrets.IsProducerMove(memory.Kind);

        // How someone feels about someone because of the moves alone, at the strength it still has.
        internal float MoveFeeling(AgentSim agent, AgentSim about, Predicate<Memory> without) =>
            agent.Memories.FeelingAbout(about.Id, Now, memory => !IsFromMove(memory) || (without != null && without(memory)));

        // The strongest memory of a move without which the same roll, or the same pick, would have gone another way.
        internal Memory Decisive(AgentSim agent, Func<Predicate<Memory>, bool> goesAnotherWay) =>
            agent.Memories.Strongest(Now, memory => IsFromMove(memory) && goesAnotherWay(other => other == memory));

        internal void RecordTip(Tip tip, AgentSim who, AgentSim other, Memory memory)
        {
            if (memory != null)
                _episode.Record(new EpisodeRecord { Kind = RecordKind.Tipped, Tip = tip, Who = who, Other = other, Memory = memory });
        }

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
        internal float KindChance(AgentSim agent, Predicate<Memory> without = null)
        {
            var n = SidesNow;
            float chance = n.kindBase + (agent.Personality.Agreeableness - 0.5f) * n.kindPerAgreeableness +
                agent.Memories.FeelingAbout(Owner.Id, Now, without) * n.kindPerFeeling + MoveFeeling(agent, Owner, without) * _data.moves.perKind + agent.Relationships.With(Owner.Name).Affinity * n.kindPerAffinity;
            return Mathf.Clamp(chance, n.kindLeast, n.kindMost);
        }

        /// <summary>How likely each answer to a warning is: tell, blame, quiet. They add up to 1.</summary>
        internal float[] WarnChances(Predicate<Memory> without = null)
        {
            bool known = Knowers().Count > 0;
            var weights = new[] { Weigh(_data.warn.tell, known), Weigh(_data.warn.blame, known), Weigh(_data.warn.quiet, known) };
            // Somebody they were put off today is that much easier to blame.
            weights[1] += Mathf.Max(0f, -MoveFeeling(Owner, WouldBlame(without), without)) * _data.moves.perBlame;
            float total = weights[0] + weights[1] + weights[2];
            for (int i = 0; i < 3; i++)
                weights[i] /= total;
            return weights;
        }

        float Weigh(EpisodeData.Weight w, bool someoneKnows) => Mathf.Max(0.01f,
            w.start + (Owner.Personality.Neuroticism - 0.5f) * w.perNeuroticism + (_episode.Desk.TrustOf(Owner) - 50f) / 50f * w.perProducerTrust +
            (someoneKnows ? w.someoneKnows : w.nobodyKnows));

        static WarnAnswer AnswerTo(double roll, float[] chances) =>
            roll < chances[0] ? Aphae.Core.WarnAnswer.Tell : roll < chances[0] + chances[1] ? Aphae.Core.WarnAnswer.Blame : Aphae.Core.WarnAnswer.Quiet;

        internal List<AgentSim> Knowers() => Others().FindAll(agent => Secret.KnownBy(agent.Id));

        /// <summary>Of those, the ones the owner knows about. Who they tell and who they blame comes from this.</summary>
        internal List<AgentSim> KnownToOwner() => Others().FindAll(Spread.OwnerKnowsOf);

        // --- The people it comes down to ---

        static AgentSim Best(List<AgentSim> people, Func<AgentSim, float> by)
        {
            AgentSim best = null;
            foreach (var agent in people) // the first of equals, in cast order
                if (best == null || by(agent) > by(best))
                    best = agent;
            return best;
        }

        float OwnersTrust(AgentSim agent, Predicate<Memory> without = null) =>
            Owner.Relationships.With(agent.Name).Trust + MoveFeeling(Owner, agent, without) * _data.moves.perTrust;
        float OwnersLiking(AgentSim agent, Predicate<Memory> without) => Owner.Relationships.With(agent.Name).Affinity + Owner.Memories.FeelingAbout(agent.Id, Now, without) * 6f;

        /// <summary>The person the owner trusts most who, as far as the owner knows, has not heard it.</summary>
        internal AgentSim NextToTell(Predicate<Memory> without = null) =>
            Best(Others().FindAll(agent => Secrets.CanHear(Secret, agent) || Spread.HeardItUnknown(agent)), agent => OwnersTrust(agent, without));

        /// <summary>Whoever the owner would blame: of those they know to know, the one they trust least. With nobody to blame, the one they like least.</summary>
        internal AgentSim WouldBlame(Predicate<Memory> without = null)
        {
            var knowers = KnownToOwner();
            return knowers.Count > 0 ? Best(knowers, agent => -OwnersTrust(agent, without)) : Best(Others(), agent => -OwnersLiking(agent, without));
        }

        /// <summary>
        /// Who would ask about the gap: of those who do not know what it was and
        /// are not about to be told, the one who trusts the producer least. Being put off the owner by a
        /// move counts like less trust.
        /// </summary>
        internal AgentSim WouldAsk(Predicate<Memory> without = null)
        {
            var next = NextToTell();
            var people = _episode.WasKnown ? Others() : Others().FindAll(agent => agent != next && !Secret.KnownBy(agent.Id));
            return Best(people, agent => -_episode.Desk.TrustOf(agent) - MoveFeeling(agent, Owner, without) * _data.moves.perTrust);
        }

        /// <summary>How likely that person is to ask.</summary>
        internal float AskChance(Predicate<Memory> without = null)
        {
            var asks = WouldAsk(without);
            return asks == null ? 0f : Mathf.Clamp01(_data.bury.askChance + (50f - _episode.Desk.TrustOf(asks)) / 50f * _data.bury.askPerDistrust -
                MoveFeeling(asks, Owner, without) * _data.moves.perAsk);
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
                Heading = Words.Say("you"), // who is speaking first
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
            var kind = new List<bool>();
            var tips = new List<Memory>();
            foreach (var agent in others)
            {
                double roll = Roll();
                bool isKind = roll < KindChance(agent);
                kind.Add(isKind);
                tips.Add(Decisive(agent, without => roll < KindChance(agent, without) != isKind));
            }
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
                RecordTip(kind[i] ? Tip.For : Tip.Against, other, Owner, tips[i]);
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
            var asks = WouldAsk();
            double roll = Roll();
            if (roll < AskChance())
            {
                var tip = Decisive(asks, without => WouldAsk(without) != asks || roll >= AskChance(without));
                _errands.Add(new Errand
                {
                    // Anyone who has been told by then has nothing to ask.
                    Who = () => _episode.WasKnown || !Secret.KnownBy(asks.Id) ? asks : null,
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
                        RecordTip(Tip.Asked, who, to, tip);
                    },
                });
            }
            return Exchange("say_bury", Known("answer_bury"), _episode.WasKnown ? _data.known.buryTrust : n.producerTrust);
        }

        EpisodeCard Warn()
        {
            var n = _data.warn;
            double roll = Roll();
            Answer = AnswerTo(roll, WarnChances());
            switch (Answer)
            {
                case WarnAnswer.Tell:
                    _errands.Add(_episode.WasKnown
                        ? TalkItOver(Now + n.firstTalkAfter, Now + n.talksUntil, _data.known.warnTalks)
                        : ConfideIn(Now + n.firstTalkAfter, Now + n.talksUntil, Secrets.ExposureCount));
                    return Exchange("say_warn", Known("answer_tell"), n.tellTrust);
                case WarnAnswer.Blame:
                    var blamed = WouldBlame();
                    var tip = Decisive(Owner, without => WouldBlame(without) != blamed || AnswerTo(roll, WarnChances(without)) != WarnAnswer.Blame);
                    Words.With("other", blamed);
                    _errands.Add(new Errand
                    {
                        Who = () => Owner,
                        To = () => blamed,
                        NotBefore = Now + n.firstTalkAfter,
                        Until = Now + n.talksUntil,
                        Tries = 12,
                        Reason = "reason_blame",
                        Script = (who, to) =>
                        {
                            Words.With("heard", Spread.ToldBy(to));
                            return new[]
                            {
                                new ScriptLine(who, Words.Say(who, Known("accuse")), "negative"),
                                new ScriptLine(to, Words.Say(to, HasPassedItOn(to) ? "accused_talked" : Secret.KnownBy(to.Id) || _episode.WasKnown ? "accused_knows" : "accused"), "negative"),
                                new ScriptLine(who, Words.Say(who, "accuse_close"), "negative"),
                            };
                        },
                        Done = (who, to) =>
                        {
                            if (HasPassedItOn(to))
                                Spread.FindOut(to, Spread.ToldBy(to)); // they have just said so
                            Remember(who, to, MemoryKind.BlamedThem, n.blameBothWays);
                            Remember(to, who, MemoryKind.BlamedMe, n.blameBothWays);
                            ChangeTrust(who, to, n.blameTrustBetween);
                            ChangeTrust(to, who, n.blameTrustBetween);
                            RecordTip(Tip.Blamed, who, to, tip);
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
            // With several to tell, another order is not another outcome.
            TipFor = to => times > 1 ? null : Decisive(Owner, without => NextToTell(without) != to),
            NotBefore = from,
            Until = until,
            Times = times,
            Tries = _data.warn.tellTries,
            Reason = "reason_confide",
            Script = (who, to) =>
            {
                var confide = new ScriptLine(who, Words.Say(who, "confide"), "positive");
                if (!Spread.HeardItUnknown(to))
                    return new[] { confide, new ScriptLine(to, Words.Say(to, "confide_reply"), "positive") };
                var known = Spread.LetOn(to);
                return new[] { confide, known[0], known[1] };
            },
            Done = (who, to) =>
            {
                if (Spread.HeardItUnknown(to))
                {
                    Spread.Confronts(Spread.TellerTo(to), to);
                    return;
                }
                _sim.Secrets.Confide(Secret, who, to);
                _episode.NoteTellings();
            },
            TipWas = Tip.Told,
        };

        // It is out already, so nobody is told anything. They hear it from the right person this time.
        Errand TalkItOver(float from, float until, int times)
        {
            var seen = new HashSet<string>();
            return new Errand
            {
                Who = () => Owner,
                To = () => Best(Others().FindAll(agent => !seen.Contains(agent.Id)), agent => OwnersTrust(agent)),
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

        internal void Remember(AgentSim agent, AgentSim about, MemoryKind kind, float strength) =>
            SocialMemory.Remember(_sim, agent, about, kind, strength, over: Secret);

        internal void ChangeTrust(AgentSim agent, AgentSim other, float by)
        {
            var relationship = agent.Relationships.With(other.Name);
            float before = relationship.Trust;
            relationship.Trust = Mathf.Clamp(before + by, 0f, 100f);
            if (relationship.Trust != before)
                _episode.Record(new EpisodeRecord { Kind = RecordKind.Trust, Who = agent, Other = other, Amount = relationship.Trust - before });
        }

        // --- Late in the evening ---

        // One more scene about the tape, out of what was recorded. Without anything to go on there is none.
        Errand LateScene()
        {
            EpisodeRecord told = null, asked = null;
            foreach (var record in _episode.Records)
            {
                if (record.Minutes < _episode.ChoiceMinutes)
                    continue;
                if (record.Kind == RecordKind.Telling && record.Who == Owner) told = record;
                if (record.Kind == RecordKind.Memory && record.Memory.Kind == MemoryKind.DodgedMe) asked = record;
            }
            if (Answer == WarnAnswer.Quiet && !Owner.KeepsToThemselves)
                return Scene(Owner, Best(Others(), agent => OwnersTrust(agent)), "late_quiet", "neutral");
            if (_episode.Choice != EpisodeChoice.Bury || _episode.WasKnown)
                return null;
            if (told != null && MayThank(told.Other))
                return Scene(Owner, told.Other, "late_kept", "positive", () => MayThank(told.Other));
            if (asked != null && !Secret.KnownBy(asked.Who.Id))
                return Scene(asked.Who, Owner, "late_asks", "neutral", () => !Secret.KnownBy(asked.Who.Id));
            return null;
        }

        bool HasPassedItOn(AgentSim agent) => Secret.PassedOnBy(agent.Id);

        // As far as the owner knows they kept it, and nobody else has let it out. They may well have passed it on:
        // the owner thanks them all the same, because nobody has told the owner, and they answer with "late_kept_talked".
        bool MayThank(AgentSim agent) => !Spread.OwnerFoundOut(agent) && !(Secret.Exposed && Spread.HasUnknownTeller(Secret));

        Errand Scene(AgentSim who, AgentSim to, string key, string manner, Func<bool> holds = null) => new Errand
        {
            Holds = holds, // it may take until the end of the evening, and people talk
            Who = () => who,
            To = () => to,
            NotBefore = Now,
            Until = _episode.At(_data.evening.until),
            Tries = 12,
            Reason = "reason_" + key,
            Script = (a, b) => new[]
            {
                new ScriptLine(a, Words.Say(a, key), manner),
                new ScriptLine(b, Words.Say(b, key + (key == "late_kept" && HasPassedItOn(b) ? "_talked" : "_reply")), manner),
            },
        };

        // --- Errands ---

        internal void Send(Errand errand) => _errands.Add(errand);

        public void EachMinute()
        {
            if (!_eveningLookedAt && Now >= _episode.At(_data.evening.from))
            {
                _eveningLookedAt = true;
                var scene = LateScene();
                if (scene != null)
                    _errands.Add(scene);
            }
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
            if (errand.Holds?.Invoke() == false)
                return false;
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
            errand.TippedBy = errand.TipFor?.Invoke(to);
            errand.Walker = who;
            Words.With("other", to);
            who.Execute(Decision.TalkTo(to).Because(Words.Say(errand.Reason)));
            return true;
        }

        bool MayLeave(AgentSim agent, float waited) => !agent.KeepsToThemselves && !_sim.Privacy.IsConfessing(agent) &&
            !_errands.Exists(e => e.Walker == agent) &&
            (agent.CanThink || agent.State == AgentState.Walking || (agent.State == AgentState.Interacting && waited >= PullAwayAfter && _sim.Pace?.CannotWait(agent) != true));

        // Walking up to someone busy would only get them turned down.
        bool IsApproachable(AgentSim agent) => !agent.KeepsToThemselves && !_sim.Privacy.IsConfessing(agent) &&
            (agent.CanThink || agent.State == AgentState.Walking);

        public void OnTalkStarted(Conversation talk)
        {
            var errand = _errands.Find(e => e.Walker == talk.A && e.Target == talk.B);
            if (errand == null)
            {
                Spread.OnTalkStarted(talk);
                return;
            }
            if (errand.Holds?.Invoke() == false)
            {
                _errands.Remove(errand); // they just talk
                return;
            }
            errand.Talk = talk;
            Words.With("other", talk.B);
            talk.Script = errand.Script(talk.A, talk.B);
            talk.Scene = errand.Reason;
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
            RecordTip(errand.TipWas, talk.A, talk.B, errand.TippedBy);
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
