using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// Two audiences watch the same three moments. What each makes of it is
    /// added up from what is in the moments, the place they have in the cut and
    /// how one follows from another. Nothing is rolled: the same cut always
    /// gets the same grades, for reasons that can be listed.
    /// </summary>
    public static class CutScreening
    {
        // Choose from the actual offer. Disjoint tastes leave room for both requests.
        public static string Request(CutData data, EpisodeCut cut, string audience)
        {
            string pick = "";
            uint best = 0;
            foreach (var clip in cut.footage)
            {
                string tag = data.Of(clip.kind).tag;
                bool light = tag == "kind" || tag == "laugh" || tag == "show";
                if (light != (audience == "blankets")) continue;
                uint rank = CutData.Hash(cut.seed, tag);
                if (pick == "" || rank > best) (pick, best) = (tag, rank);
            }
            return pick;
        }

        public static List<CutGrade> Grade(CutData data, EpisodeCut cut, Episode episode)
        {
            var clips = new[] { cut.At(0), cut.At(1), cut.At(2) };
            var grades = new List<CutGrade>();
            var scoop = Array.Find(clips, episode.PrivateClip);
            foreach (var audience in data.audiences)
                grades.Add(Grade(data, audience, clips, Request(data, cut, audience.id), scoop));
            return grades;
        }

        public static CutGrade Grade(CutData data, CutData.Audience audience, FootageClip[] clips,
            string request = "", FootageClip scoop = null)
        {
            var grade = new CutGrade { audience = audience.id };
            void Add(string what, float worth, FootageClip clip = null, FootageClip second = null, string who = "")
            {
                if (worth != 0f)
                    grade.reasons.Add(new CutReason { what = what, worth = worth, clip = clip?.id ?? -1, second = second?.id ?? -1, who = who });
                grade.score += worth;
            }
            for (int i = 0; i < clips.Length; i++)
            {
                var kind = data.Of(clips[i].kind);
                Add(WhatFor(data, audience, clips[i], i), audience.Taste(kind) * audience.Place(i), clips[i]);
            }
            Story(data, audience, clips, Add);
            var focus = clips[audience.id == "blankets" ? 2 : 0];
            if (data.Of(focus.kind).tag == request)
                Add("request", audience.request, focus);
            if (scoop != null)
                Add("scoop", audience.scoop, scoop);
            grade.letter = Letter(data, audience.id, grade.score);
            grade.comments = Comments(data, audience, clips, grade);
            return grade;
        }

        static void Story(CutData data, CutData.Audience audience, FootageClip[] clips, Action<string, float, FootageClip, FootageClip, string> add)
        {
            string all = InAll(clips);
            if (all != "")
                add("thread", audience.thread, clips[0], null, all);
            else if (Common(clips[0], clips[1]) == "" && Common(clips[1], clips[2]) == "")
                add("jumps", audience.jumps, clips[0], null, "");

            for (int i = 0; i < clips.Length; i++)
                for (int j = i + 1; j < clips.Length; j++)
                    if (clips[i].kind == clips[j].kind)
                    {
                        add("repeat", audience.repeat, clips[i], clips[j], "");
                        i = j = clips.Length; // once is enough
                    }
            Follow("after_row", audience.afterRow, IsTrouble, IsComfort);
            Follow("payoff", audience.payoff, IsSecret, IsConsequence);

            // The first moment that has the other after it, for the same person.
            void Follow(string what, float worth, Func<CutData.Kind, bool> first, Func<CutData.Kind, bool> then)
            {
                for (int i = 0; i < clips.Length; i++)
                    for (int j = i + 1; j < clips.Length; j++)
                    {
                        if (!first(data.Of(clips[i].kind)) || !then(data.Of(clips[j].kind)))
                            continue;
                        string who = what == "after_row" ? Comforted(clips[i], clips[j]) : Common(clips[i], clips[j]);
                        if (who == "")
                            continue;
                        add(what, worth, clips[i], clips[j], who);
                        return;
                    }
            }
        }

        static bool IsTrouble(CutData.Kind kind) => kind.trouble >= 2f;
        static bool IsComfort(CutData.Kind kind) => kind.warm >= 2f;
        static bool IsSecret(CutData.Kind kind) => kind.secret >= 2f;
        static bool IsConsequence(CutData.Kind kind) => kind.trouble >= 2f;

        /// <summary>Somebody who had trouble in the first, and whom the second is kind to.</summary>
        static string Comforted(FootageClip trouble, FootageClip kind)
        {
            return trouble.Has(kind.Second) ? kind.Second : "";
        }

        static string Common(FootageClip a, FootageClip b)
        {
            foreach (string person in new[] { a.who, a.Second })
                if (b.Has(person))
                    return person;
            return "";
        }

        static string InAll(FootageClip[] clips)
        {
            foreach (string person in new[] { clips[0].who, clips[0].Second })
                if (Array.TrueForAll(clips, clip => clip.Has(person)))
                    return person;
            return "";
        }

        static string Letter(CutData data, string audience, float score)
        {
            foreach (var letter in data.letters)
                if (score >= letter.From(audience))
                    return letter.letter;
            return data.letters[data.letters.Length - 1].letter;
        }

        /// <summary>
        /// Two or three of them, and they explain the grade: the biggest first,
        /// nothing but praise for an A, something that cost it for a C or worse,
        /// and more complaints than praise for an F. No two of the same sort.
        /// </summary>
        static List<CutReason> Comments(CutData data, CutData.Audience audience, FootageClip[] clips, CutGrade grade)
        {
            var praise = grade.reasons.FindAll(reason => reason.worth > 0f);
            var complaints = grade.reasons.FindAll(reason => reason.worth < 0f);
            for (int i = 0; i < clips.Length; i++)
            {
                // Not disliked, and it still held the grade down: a weak opening where they look hardest, say.
                float worth = audience.Taste(data.Of(clips[i].kind));
                if (worth >= 0f && worth < data.good)
                    complaints.Add(new CutReason { what = WhatFor(data, audience, clips[i], i), clip = clips[i].id, worth = (worth - data.good) * audience.Place(i), weak = true });
            }
            Comparison<CutReason> bySize = (a, b) => Mathf.Abs(a.worth) != Mathf.Abs(b.worth) ? Mathf.Abs(b.worth).CompareTo(Mathf.Abs(a.worth)) : a.clip.CompareTo(b.clip);
            praise.Sort(bySize);
            complaints.Sort(bySize);

            var comments = new List<CutReason>();
            // Not twice about one moment by itself, and not twice in the same words.
            bool Fits(CutReason reason) => !comments.Exists(said => Sort(said) == Sort(reason) || (!IsStory(said) && !IsStory(reason) && said.clip == reason.clip));
            void Take(List<CutReason> from, int count, bool onlyIfItCounts = false)
            {
                foreach (var reason in from)
                    if (count > 0 && comments.Count < 3 && Fits(reason) && (!onlyIfItCounts || Mathf.Abs(reason.worth) >= data.worth))
                    {
                        comments.Add(reason);
                        count--;
                    }
            }
            switch (grade.letter)
            {
                case "A":
                    Take(praise, 2);
                    Take(praise, 1, onlyIfItCounts: true);
                    break;
                case "B":
                    Take(praise, 2);
                    Take(complaints.FindAll(reason => !reason.weak), 1, onlyIfItCounts: true);
                    Take(praise, 1, onlyIfItCounts: true);
                    break;
                case "F":
                    Take(complaints, 2);
                    Take(praise, 1, onlyIfItCounts: true);
                    Take(complaints, 1, onlyIfItCounts: true);
                    break;
                default:
                    Take(complaints, 1);
                    Take(praise, 1);
                    Take(complaints, 1, onlyIfItCounts: true);
                    Take(praise, 1, onlyIfItCounts: true);
                    break;
            }
            Take(grade.letter == "A" || grade.letter == "B" ? praise : complaints, 2 - comments.Count); // two at the very least
            comments.Sort(bySize);
            return comments;
        }

        internal static bool IsStory(CutReason reason) => reason.what == "request" || reason.what == "scoop" || reason.what == "thread" || reason.what == "jumps" || reason.what == "repeat" || reason.what == "after_row" || reason.what == "payoff";

        // The words there are for it: see CutRoom.KeyOf.
        static string Sort(CutReason reason) => IsStory(reason) ? reason.what : reason.weak ? (reason.what == "opening" || reason.what == "ending" ? reason.what : "") + "weak" : reason.what + (reason.worth > 0f);

        // Where they look hardest, it is the place they talk about.
        static string WhatFor(CutData data, CutData.Audience audience, FootageClip clip, int place) =>
            audience.Place(place) > 1f ? place == 0 ? "opening" : "ending" : data.Of(clip.kind).tag;
    }
}
