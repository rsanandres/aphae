using System;
using System.Collections.Generic;

namespace Aphae.Core
{
    /// <summary>
    /// One thing the player saw or heard, with the line as it was said. People
    /// and secrets are kept by id, so it can be written to a file as it is.
    /// </summary>
    [Serializable]
    public sealed class FootageClip
    {
        /// <summary>Its place in the day's footage.</summary>
        public int id;
        /// <summary>In Simulation.Witnesses, or -1 for an introduction still waiting to play.</summary>
        public int beatId = -1;
        /// <summary>Original clip id for a reply requested on the floor.</summary>
        public int replyTo = -1;
        /// <summary>One of the kinds in cut.json.</summary>
        public string kind = "";
        public float minutes;
        /// <summary>Who says the line.</summary>
        public string who = "";
        /// <summary>Who they say it to, or empty.</summary>
        public string other = "";
        /// <summary>Who it is about, if that is somebody else, or empty.</summary>
        public string about = "";
        public string line = "";
        /// <summary>The secret that is in it, if there is one: which, whose, and since when. One person can have had two about the same other person.</summary>
        public string secret = "", owner = "";
        public float since;

        /// <summary>
        /// The other person it is about, for the player and for an audience. Whoever only
        /// listened while somebody else was talked about is not named, and so does not count.
        /// </summary>
        public string Second => about != "" ? about : other;
        public bool Has(string person) => person != "" && (who == person || Second == person);
    }

    /// <summary>Something that moved a grade: a moment, or two, and by how much.</summary>
    [Serializable]
    public sealed class CutReason
    {
        /// <summary>What it was: "opening", "ending", a tag, or one of the story points.</summary>
        public string what = "";
        public int clip = -1, second = -1;
        /// <summary>The person it comes down to, for a story point.</summary>
        public string who = "";
        public float worth;
        /// <summary>They did not mind it. It was only not enough.</summary>
        public bool weak;
    }

    [Serializable]
    public sealed class CutGrade
    {
        public string audience = "";
        public string letter = "";
        public float score;
        /// <summary>Everything that counted, in the order it was added up.</summary>
        public List<CutReason> reasons = new List<CutReason>();
        /// <summary>The ones they speak of, most important first.</summary>
        public List<CutReason> comments = new List<CutReason>();
    }

    /// <summary>What one person takes from watching it.</summary>
    [Serializable]
    public sealed class CutMark
    {
        public string who = "";
        /// <summary>"booth", "worst", "heardBad", "heardGood" or "leaked".</summary>
        public string why = "";
        /// <summary>Who they hold it against, or like for it. Empty for the producer.</summary>
        public string about = "";
        public int clip = -1;
    }

    /// <summary>Which secret it is: the id, whose, and since when. One person can have had two about the same other person.</summary>
    [Serializable]
    public sealed class CutSecret
    {
        public string secret = "", owner = "";
        public float since;
    }

    /// <summary>
    /// The footage of a day, the three moments picked from it in order, the
    /// grades and what the cast makes of it. Ids and values only, so that it
    /// can be saved later.
    /// </summary>
    [Serializable]
    public sealed class EpisodeCut
    {
        public const int Places = 3;

        public int seed;
        public List<FootageClip> footage = new List<FootageClip>();
        /// <summary>The ids of the clips in the opening, the middle and the ending. -1 is an empty place.</summary>
        public int[] picks = { -1, -1, -1 };
        public List<CutGrade> grades = new List<CutGrade>();
        /// <summary>Who will mind, or not, once the cast has watched it.</summary>
        public List<CutMark> marks = new List<CutMark>();
        /// <summary>Which way each thing was said about the last cut that was shown, so that the next one is not told the same.</summary>
        public List<string> spoken = new List<string>();
        /// <summary>
        /// The secrets the player was warned about, from the moment they left it at this cut. Everyone knows
        /// them once the cast has watched it, also if one gets out by itself before that.
        /// </summary>
        public List<CutSecret> letsOut = new List<CutSecret>();
        /// <summary>When the cast watches it, in game minutes. 0 until the player leaves it at that.</summary>
        public float due;
        public bool watched;

        public FootageClip Clip(int id) => footage.Find(clip => clip.id == id);
        public FootageClip At(int place) => Clip(picks[place]);
        /// <summary>Whether what is picked can be picked. A save that says otherwise is damaged.</summary>
        internal bool IsSound => Array.TrueForAll(picks, id => id == -1 || Clip(id) != null);
        public bool IsFull => Array.TrueForAll(picks, id => id >= 0);
        public int PlaceOf(int id) => Array.IndexOf(picks, id);
    }
}
