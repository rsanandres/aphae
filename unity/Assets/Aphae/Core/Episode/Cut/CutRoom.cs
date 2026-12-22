using System;
using System.Collections.Generic;

namespace Aphae.Core
{
    /// <summary>One moment on the edit desk, in words. Key is what to press for it.</summary>
    public sealed class CutMoment
    {
        public int Id { get; internal set; }
        public int Still { get; internal set; }
        public bool Starred { get; internal set; }
        public string Tag { get; internal set; }
        public string TagWord { get; internal set; }
        public string Time { get; internal set; }
        public string Caption { get; internal set; }
        public string Line { get; internal set; }
        public AgentSim Who { get; internal set; }
        /// <summary>0 to 2 if it is in the cut, else -1.</summary>
        public int Place { get; internal set; }
    }

    /// <summary>One audience in words: before the cut what they like, and after it what they made of it.</summary>
    public sealed class CutAudience
    {
        public string Id { get; internal set; }
        public string Name { get; internal set; }
        public string Taste { get; internal set; }
        public string Letter { get; internal set; } = "";
        public string Summary { get; internal set; } = "";
        public IReadOnlyList<string> Comments { get; internal set; } = new string[0];
    }

    /// <summary>
    /// The edit desk: what there is to pick from, the three that were picked,
    /// the grades and what comes of it. The state is in <see cref="Cut"/> and
    /// everything else is worked out from that.
    /// </summary>
    sealed class CutRoom
    {
        readonly Episode _episode;

        public CutData Data { get; }
        public EpisodeCut Cut { get; }

        public CutRoom(Episode episode, CutData data, List<FootageClip> footage)
        {
            _episode = episode;
            Data = data;
            Cut = new EpisodeCut { seed = episode.Sim.Seed, footage = footage };
        }

        EpisodeWords Words => _episode.Words;

        // --- Picking ---

        /// <summary>Put a moment in the first empty place, or take it out again. False if there is no room or no such moment.</summary>
        public bool Toggle(int id)
        {
            int place = Cut.PlaceOf(id);
            if (id < 0 || Cut.Clip(id) == null)
                return false;
            if (place < 0)
            {
                place = Cut.PlaceOf(-1);
                if (place < 0)
                    return false;
                Cut.picks[place] = id;
            }
            else
                Cut.picks[place] = -1;
            Forget();
            return true;
        }

        /// <summary>Let a place and the one after it change over.</summary>
        public bool Swap(int place)
        {
            if (place < 0 || place + 1 >= EpisodeCut.Places || Cut.picks[place] == Cut.picks[place + 1])
                return false;
            (Cut.picks[place], Cut.picks[place + 1]) = (Cut.picks[place + 1], Cut.picks[place]);
            Forget();
            return true;
        }

        // Grades are for the cut they were given to, and so is what the cast will mind.
        public void Forget()
        {
            Cut.grades.Clear();
            Cut.marks.Clear();
        }

        public bool Screen()
        {
            if (!Cut.IsFull)
                return false;
            Forget();
            Cut.grades.AddRange(CutScreening.Grade(Data, Cut, _episode));
            Cut.marks.AddRange(CutMorning.Marks(_episode, Data, Cut));
            return true;
        }

        // --- Cards ---

        public EpisodeCard Desk()
        {
            var audiences = new List<CutAudience>();
            foreach (var audience in Data.audiences)
                audiences.Add(new CutAudience { Id = audience.id, Name = Words.Say("cut_" + audience.id), Taste = Words.Say("cut_" + audience.id + "_taste") });
            var none = new EpisodeRecord[0];
            return new EpisodeCard
            {
                Kind = EpisodeCardKind.Cut,
                Heading = Words.Say("cut_heading"),
                Small = Words.Say("cut_empty"), // for a place with nothing in it
                Lines = new[] { new EpisodeLine(Words.Say("cut_how"), none) },
                Moments = Moments(),
                Audiences = audiences,
                Places = Places(),
                Options = new[] { new EpisodeOption(Words.Say("cut_button_show")), new EpisodeOption(Words.Say("cut_button_back")) },
            };
        }

        public EpisodeCard Grades()
        {
            var audiences = new List<CutAudience>();
            var before = new List<string>(Cut.spoken);
            Cut.spoken.Clear();
            foreach (var grade in Cut.grades)
            {
                var comments = new List<string>();
                foreach (var reason in grade.comments)
                    comments.Add(Comment(grade, reason, before));
                audiences.Add(new CutAudience
                {
                    Id = grade.audience, Name = Words.Say("cut_" + grade.audience), Letter = grade.letter,
                    Summary = Pick($"cut_{grade.audience}_{grade.letter}", before), Comments = comments,
                });
            }
            var none = new EpisodeRecord[0];
            var lines = new List<EpisodeLine>();
            foreach (string line in WhatComesOfIt())
                lines.Add(new EpisodeLine(line, none));
            var warnings = new List<EpisodeLine>();
            foreach (var secret in CutMorning.SecretsItLetsOut(_episode, Cut))
                warnings.Add(new EpisodeLine(Words.With("secret", NameOf(secret)).With("who", Agent(secret.Owner)).Say("cut_gets_out"), none, Agent(secret.Owner)));
            return new EpisodeCard
            {
                Kind = EpisodeCardKind.Grades,
                Heading = Words.Say("cut_grades_heading"),
                Moments = Moments().FindAll(moment => moment.Place >= 0),
                Audiences = audiences,
                Places = Places(),
                Lines = lines,
                Warnings = warnings,
                Options = new[] { new EpisodeOption(Words.Say("cut_button_change")), new EpisodeOption(Words.Say("button_again")), new EpisodeOption(Words.Say("button_watch")) },
            };
        }

        public EpisodeCard Night() => new EpisodeCard
        {
            Kind = EpisodeCardKind.Night,
            Heading = Words.Say("cut_night"),
            Lines = new[] { new EpisodeLine(Words.With("when", Data.morning).Say("cut_night_body"), new EpisodeRecord[0]) },
            Options = new EpisodeOption[0],
        };

        string[] Places() => new[] { Words.Say("cut_opening"), Words.Say("cut_middle"), Words.Say("cut_ending") };

        List<CutMoment> Moments() => Cut.footage.ConvertAll(clip =>
        {
            var beat = _episode.Sim.Witnesses.Find(clip.beatId);
            var tag = Data.Of(clip.kind).tag;
            return new CutMoment
            {
                Id = clip.id, Tag = tag, TagWord = Words.Say("cut_tag_" + tag), Time = EpisodeData.Time(clip.minutes),
                Starred = _episode.Starred?.Id == clip.beatId, Still = beat?.Still ?? 0,
                Caption = Capital(Noun(clip)), Who = Agent(clip.who), Place = Cut.PlaceOf(clip.id),
                // A still describes a visible action, with no transcript. Skipped intros
                // still have their original film even if the words went unheard.
                Line = beat?.Still > 0 ? Words.Say("still_" + beat.Kind, 0) :
                    beat != null && beat.Observed ? beat.ObservedLine : clip.line,
            };
        });

        // --- Words ---

        AgentSim Agent(string id) => _episode.Agent(id);

        // Which of the ways to say it depends on the cut, and on what was said about the one before: never the same
        // line again straight away. Only the wording looks back. The grades and the reasons are settled by now.
        string Pick(string key, List<string> before)
        {
            int ways = Words.Ways(key), way = (int)(CutData.Hash(Cut.seed, key + string.Join(",", Cut.picks)) % (uint)ways);
            for (int i = 1; i < ways && before.Contains(key + "/" + way); i++)
                way = (way + 1) % ways;
            Cut.spoken.Add(key + "/" + way);
            return Words.Say(key, way);
        }

        /// <summary>What a moment is called in the middle of a sentence.</summary>
        string Noun(FootageClip clip) => Words.With("who", Agent(clip.who)).With("other", Agent(clip.other)).With("about", Agent(clip.about)).Say("cut_clip_" + clip.kind);

        string NameOf(Secret secret)
        {
            var about = Agent(secret.About);
            string key = "cut_secret_" + secret.Id;
            return Words.With("about", about).Say(Words.Knows(key) ? key : about != null ? "cut_secret_about" : "cut_secret_other");
        }

        string Comment(CutGrade grade, CutReason reason, List<string> before)
        {
            string first = Noun(Cut.Clip(reason.clip)), second = reason.second >= 0 ? Noun(Cut.Clip(reason.second)) : "";
            Words.With("clip", first).With("Clip", Capital(first)).With("second", second).With("Second", Capital(second)).With("who", Agent(reason.who));
            return Pick(KeyOf(grade, reason), before);
        }

        internal static string KeyOf(CutGrade grade, CutReason reason)
        {
            if (CutScreening.IsStory(reason))
                return $"cut_{grade.audience}_{reason.what}";
            if (reason.weak)
                return $"cut_{grade.audience}_" + (reason.what == "opening" || reason.what == "ending" ? reason.what + "_" : "") + "weak";
            return $"cut_{grade.audience}_{reason.what}_{(reason.worth > 0f ? "good" : "bad")}";
        }

        static string Capital(string text) => text == "" ? "" : char.ToUpperInvariant(text[0]) + text.Substring(1);

        // Who will mind, and that they will be talked about. What gets out has a line of its own.
        IEnumerable<string> WhatComesOfIt()
        {
            var mind = new List<AgentSim>();
            foreach (var mark in Cut.marks)
                if (mark.about == "" && !mind.Contains(Agent(mark.who)))
                    mind.Add(Agent(mark.who));
            Words.With("when", Data.morning).With("names", EpisodeWords.Names(mind));
            yield return Words.Say(mind.Count == 0 ? "cut_nobody_minds" : mind.Count == 1 ? "cut_one_minds" : "cut_some_mind");
        }
    }
}
