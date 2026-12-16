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
        public static List<CutGrade> Grade(CutData data, EpisodeCut cut)
        {
            var clips = new[] { cut.At(0), cut.At(1), cut.At(2) };
            var grades = new List<CutGrade>();
            foreach (var audience in data.audiences)
                grades.Add(Grade(data, audience, clips));
            return grades;
        }

        public static CutGrade Grade(CutData data, CutData.Audience audience, FootageClip[] clips)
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
                // Where they look hardest, it is the place they talk about.
                string what = audience.Place(i) > 1f ? i == 0 ? "opening" : "ending" : kind.tag;
                Add(what, audience.Taste(kind) * audience.Place(i), clips[i]);
            }
            Story(data, audience, clips, Add);
            grade.letter = Letter(data, audience.id, grade.score);
            grade.comments = Comments(data, grade);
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
        /// The biggest reason that agrees with the grade first, then the biggest of the rest,
        /// and a third if it counted. No two about the same moment while there is another.
        /// </summary>
        static List<CutReason> Comments(CutData data, CutGrade grade)
        {
            var comments = new List<CutReason>();
            bool liked = grade.letter == "A" || grade.letter == "B" || (grade.letter == "C" && grade.score >= 0f);
            CutReason Best(Predicate<CutReason> match)
            {
                CutReason best = null;
                foreach (var reason in grade.reasons)
                    if (!comments.Contains(reason) && match(reason) && (best == null || Mathf.Abs(reason.worth) > Mathf.Abs(best.worth)))
                        best = reason;
                return best;
            }
            bool IsNew(CutReason reason) => !comments.Exists(said => said.clip == reason.clip && said.second == reason.second);
            void Say(CutReason reason)
            {
                if (reason != null)
                    comments.Add(reason);
            }
            Say(Best(reason => reason.worth > 0f == liked) ?? Best(_ => true));
            Say(Best(IsNew) ?? Best(_ => true));
            Say(Best(reason => IsNew(reason) && Mathf.Abs(reason.worth) >= data.worth));
            return comments;
        }
    }
}
