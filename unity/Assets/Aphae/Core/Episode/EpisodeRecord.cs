using System.Collections.Generic;

namespace Aphae.Core
{
    public enum RecordKind
    {
        /// <summary>Who was admitting what in the booth, to the end.</summary>
        Admission,
        /// <summary>Someone was sent to the booth.</summary>
        Sent,
        /// <summary>The tape's secret reached one more person.</summary>
        Telling,
        /// <summary>It reached enough of them to be out.</summary>
        Out,
        /// <summary>What the player chose.</summary>
        Choice,
        /// <summary>Someone has a memory because of the tape.</summary>
        Memory,
        /// <summary>One person's trust in another moved because of the tape.</summary>
        Trust,
        /// <summary>Someone's trust in the producer moved because of the choice.</summary>
        ProducerTrust,
        /// <summary>Someone stopped talking to anybody. Amount is for how many minutes.</summary>
        Quiet,
        /// <summary>One of the producer's moves.</summary>
        Move,
        /// <summary>What Who did with Other would have gone the other way without Memory, which one of the producer's moves left them with.</summary>
        Tipped,
        /// <summary>The owner learned that Other had passed it on.</summary>
        FoundOut,
        /// <summary>How someone's trust in the producer stood. Amount is the trust.</summary>
        Standing,
        /// <summary>The episode was over. Amount is how many knew.</summary>
        End,
    }

    /// <summary>One thing that happened, with whatever the simulation wrote down for it. The closing cards are made of these and nothing else.</summary>
    public sealed class EpisodeRecord
    {
        public RecordKind Kind { get; internal set; }
        public float Minutes { get; internal set; }
        public AgentSim Who { get; internal set; }
        public AgentSim Other { get; internal set; }
        public float Amount { get; internal set; }
        public Memory Memory { get; internal set; }
        public Confession Confession { get; internal set; }
        public EpisodeChoice Choice { get; internal set; }
        /// <summary>For a tip: what it was that went this way.</summary>
        public Tip Tip { get; internal set; }
        /// <summary>For a move: what was asked and what came of it.</summary>
        public ProducerNote Deed { get; internal set; }
    }

    /// <summary>A line on a closing card, and the records it states.</summary>
    public sealed class EpisodeLine
    {
        public string Text { get; }
        public IReadOnlyList<EpisodeRecord> From { get; }
        public AgentSim Who { get; }

        public EpisodeLine(string text, IReadOnlyList<EpisodeRecord> from, AgentSim who = null)
        {
            Text = text;
            From = from;
            Who = who;
        }
    }

    public enum EpisodeChoice { None, Air, Bury, Warn }

    /// <summary>What a warned person does about it.</summary>
    public enum WarnAnswer { Tell, Blame, Quiet }

    /// <summary>What a memory of a producer's move can turn. The words are under "tipped_" and the name.</summary>
    public enum Tip { For, Against, Asked, Blamed, Told, Talked }

    public enum EpisodeEnding
    {
        /// <summary>Nobody ever admitted anything.</summary>
        NoTape,
        OutAndStoodBy,
        OutAndAlone,
        InAndFine,
        InAndFellOut,
    }

    public enum EpisodeCardKind { Title, Intro, Choice, Exchange, Moment, Headline, Wrap, Cut, Grades, Night, LastTime, Week, Verdict }

    public sealed class EpisodeOption
    {
        public string Label { get; }
        /// <summary>What is likely if it is picked. Empty for a plain button.</summary>
        public string Body { get; }

        public EpisodeOption(string label, string body = "")
        {
            Label = label;
            Body = body;
        }
    }

    /// <summary>What a full-screen card says. How it looks is up to the view.</summary>
    public sealed class EpisodeCard
    {
        public EpisodeCardKind Kind { get; internal set; }
        public string Heading { get; internal set; } = "";
        public string Small { get; internal set; } = "";
        public IReadOnlyList<EpisodeLine> Lines { get; internal set; } = new EpisodeLine[0];
        /// <summary>On the wrap: how each of them feels about the producer.</summary>
        public IReadOnlyList<EpisodeLine> People { get; internal set; } = new EpisodeLine[0];
        /// <summary>At the edit desk: the moments there are. On the grades: the three that were picked.</summary>
        public IReadOnlyList<CutMoment> Moments { get; internal set; } = new CutMoment[0];
        public IReadOnlyList<CutAudience> Audiences { get; internal set; } = new CutAudience[0];
        /// <summary>What the three places of a cut are called.</summary>
        public IReadOnlyList<string> Places { get; internal set; } = new string[0];
        /// <summary>On the grades: each secret that gets out if the player leaves it at this cut.</summary>
        public IReadOnlyList<EpisodeLine> Warnings { get; internal set; } = new EpisodeLine[0];
        public IReadOnlyList<EpisodeOption> Options { get; internal set; }
        /// <summary>Whose card it is, or null.</summary>
        public AgentSim Who { get; internal set; }
        public AgentSim Other { get; internal set; }
        /// <summary>The options must be picked from; Escape or a stray key must not do it.</summary>
        public bool MustChoose => Options.Count > 1;
    }
}
