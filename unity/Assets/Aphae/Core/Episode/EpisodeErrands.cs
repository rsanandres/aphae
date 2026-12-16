using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>What an errand is for. A save keeps the name, so a kind is never renamed or given another meaning.</summary>
    enum ErrandKind
    {
        /// <summary>After the tape played: they say to the owner's face what they think of it.</summary>
        Visit,
        /// <summary>Someone asks the owner about the gap in the episode.</summary>
        Ask,
        /// <summary>A warned owner blames somebody.</summary>
        Blame,
        /// <summary>The owner tells people, the most trusted first.</summary>
        Confide,
        /// <summary>It is out already, and the owner talks it over with people.</summary>
        TalkItOver,
        /// <summary>One more scene about the tape, late in the evening.</summary>
        LateScene,
        /// <summary>Someone who has it from a third person goes and says so.</summary>
        OwnUp,
        /// <summary>The owner asks someone why they passed it on.</summary>
        Confront,
    }

    /// <summary>
    /// Someone has something to say to someone, and walks over to do it. All of
    /// it is plain values, so that it can be saved: what it means is in
    /// <see cref="EpisodeFallout"/>, by its kind.
    /// </summary>
    sealed class Errand
    {
        public ErrandKind Kind;
        /// <summary>Who goes and who to. Null where that is settled as they set off.</summary>
        public AgentSim Who, To;
        public float NotBefore, Until;
        public int Tries = 4, Times = 1;
        public string Reason;

        /// <summary>A visit: whether it is a kind one.</summary>
        public bool IsKind;
        /// <summary>Confiding: in one person only, so who it is can come down to a move.</summary>
        public bool IsOnlyOne;
        /// <summary>A late scene: the key of its lines.</summary>
        public string Scene;
        /// <summary>Confronting: who they passed it on to.</summary>
        public AgentSim Heard;
        /// <summary>Asking and blaming: the move without which it would not have come to this, or null.</summary>
        public Memory Tip;
        /// <summary>Talking it over: who has been talked to.</summary>
        public readonly List<string> Seen = new List<string>();

        /// <summary>The move without which it would not be this person, as they set off. Null where that cannot be said.</summary>
        public Memory TippedBy;
        public AgentSim Walker, Target;
        public Conversation Talk;
    }

    // What each kind of errand is about: who, to whom, what they say and what comes of it.
    sealed partial class EpisodeFallout
    {
        AgentSim WhoGoes(Errand errand)
        {
            // Anyone who has been told by then has nothing to ask.
            if (errand.Kind == ErrandKind.Ask && !_episode.WasKnown && Secret.KnownBy(errand.Who.Id))
                return null;
            return errand.Who;
        }

        AgentSim WhoTo(Errand errand)
        {
            switch (errand.Kind)
            {
                case ErrandKind.Confide: return Secret.Exposed ? null : NextToTell();
                case ErrandKind.TalkItOver: return Best(Others().FindAll(agent => !errand.Seen.Contains(agent.Id)), agent => OwnersTrust(agent));
                default: return errand.To;
            }
        }

        /// <summary>Whether there is still a point to it. It may take until the end of the evening, and people talk.</summary>
        bool Holds(Errand errand)
        {
            switch (errand.Kind)
            {
                case ErrandKind.LateScene when errand.Scene == LateKept: return MayThank(errand.To);
                case ErrandKind.LateScene when errand.Scene == LateAsks: return !Secret.KnownBy(errand.Who.Id);
                case ErrandKind.OwnUp: return Spread.HeardItUnknown(errand.Who);
                default: return true;
            }
        }

        // With several to tell, another order is not another outcome.
        Memory TipFor(Errand errand, AgentSim to) =>
            errand.Kind == ErrandKind.Confide && errand.IsOnlyOne ? Decisive(Owner, without => NextToTell(without) != to) : null;

        ScriptLine[] Script(Errand errand, AgentSim who, AgentSim to)
        {
            switch (errand.Kind)
            {
                case ErrandKind.Visit:
                    return new[]
                    {
                        new ScriptLine(who, Words.Say(who, errand.IsKind ? "visit_kind" : "visit_unkind"), errand.IsKind ? "positive" : "negative"),
                        new ScriptLine(to, Words.Say(to, errand.IsKind ? "visit_kind_reply" : "visit_unkind_reply"), errand.IsKind ? "positive" : "neutral"),
                    };
                case ErrandKind.Ask:
                    return new[]
                    {
                        new ScriptLine(who, Words.Say(who, Known("ask")), "neutral"),
                        new ScriptLine(to, Words.Say(to, Known("ask_reply")), "neutral"),
                        new ScriptLine(who, Words.Say(who, "ask_close"), "neutral"),
                    };
                case ErrandKind.Blame:
                    Words.With("heard", Spread.ToldBy(to));
                    return new[]
                    {
                        new ScriptLine(who, Words.Say(who, Known("accuse")), "negative"),
                        new ScriptLine(to, Words.Say(to, HasPassedItOn(to) ? "accused_talked" : Secret.KnownBy(to.Id) || _episode.WasKnown ? "accused_knows" : "accused"), "negative"),
                        new ScriptLine(who, Words.Say(who, "accuse_close"), "negative"),
                    };
                case ErrandKind.Confide:
                    var confide = new ScriptLine(who, Words.Say(who, "confide"), "positive");
                    if (!Spread.HeardItUnknown(to))
                        return new[] { confide, new ScriptLine(to, Words.Say(to, "confide_reply"), "positive") };
                    var known = Spread.LetOn(to);
                    return new[] { confide, known[0], known[1] };
                case ErrandKind.TalkItOver:
                    return new[]
                    {
                        new ScriptLine(who, Words.Say(who, "talk"), "positive"),
                        new ScriptLine(to, Words.Say(to, "talk_reply"), "positive"),
                    };
                case ErrandKind.LateScene:
                    string manner = errand.Scene == LateKept ? "positive" : "neutral";
                    return new[]
                    {
                        new ScriptLine(who, Words.Say(who, errand.Scene), manner),
                        new ScriptLine(to, Words.Say(to, errand.Scene + (errand.Scene == LateKept && HasPassedItOn(to) ? "_talked" : "_reply")), manner),
                    };
                case ErrandKind.OwnUp: return Spread.LetOn(who, "heard_open");
                case ErrandKind.Confront: return Spread.ConfrontLines(who, to, errand.Heard);
                default: throw new ArgumentOutOfRangeException(nameof(errand), errand.Kind, "no lines for this errand");
            }
        }

        void Done(Errand errand, AgentSim who, AgentSim to)
        {
            switch (errand.Kind)
            {
                case ErrandKind.Ask:
                    // With it out already there is nothing to dodge: it is the producer who left it out.
                    if (!_episode.WasKnown)
                        Remember(who, to, MemoryKind.DodgedMe, _data.bury.askToOwner);
                    _episode.ChangeProducerTrust(who, _data.bury.askProducerTrust);
                    RecordTip(Tip.Asked, who, to, errand.Tip);
                    break;
                case ErrandKind.Blame:
                    if (HasPassedItOn(to))
                        Spread.FindOut(to, Spread.ToldBy(to)); // they have just said so
                    Remember(who, to, MemoryKind.BlamedThem, _data.warn.blameBothWays);
                    Remember(to, who, MemoryKind.BlamedMe, _data.warn.blameBothWays);
                    ChangeTrust(who, to, _data.warn.blameTrustBetween);
                    ChangeTrust(to, who, _data.warn.blameTrustBetween);
                    RecordTip(Tip.Blamed, who, to, errand.Tip);
                    break;
                case ErrandKind.Confide:
                    if (Spread.HeardItUnknown(to))
                    {
                        Spread.Confronts(Spread.TellerTo(to), to);
                    }
                    else
                    {
                        _sim.Secrets.Confide(Secret, who, to);
                        _episode.NoteTellings();
                    }
                    RecordTip(Tip.Told, who, to, errand.TippedBy);
                    break;
                case ErrandKind.TalkItOver:
                    errand.Seen.Add(to.Id);
                    Remember(to, who, MemoryKind.ToldMeStraight, _data.known.talkStrength);
                    break;
                case ErrandKind.OwnUp:
                    Spread.Confronts(Spread.TellerTo(who), who);
                    break;
                case ErrandKind.Confront:
                    Spread.Confronted(who, to);
                    break;
            }
        }
    }
}
