using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>Why a line from a language model is not used. Ours is said instead.</summary>
    [Flags]
    public enum SmallTalkFault
    {
        None = 0,
        Late = 1,
        Empty = 2,
        /// <summary>Not speech: code, other alphabets, the same word over and over, or cut off in the middle.</summary>
        Rubbish = 4,
        TooLong = 8,
        MoreThanOneSentence = 16,
        /// <summary>Said already today, or copied from the examples.</summary>
        Repeat = 32,
        /// <summary>Somebody of the cast who is not the listener.</summary>
        WrongName = 64,
        /// <summary>What the cast is called in the files, which no player may read.</summary>
        RealName = 128,
        /// <summary>A name nobody here has, or a capital letter with no reason.</summary>
        UnknownName = 256,
        Brand = 512,
        Rude = 1024,
        /// <summary>Secrets, tapes, AI or the player.</summary>
        OffLimits = 2048,
        /// <summary>Too close to something one of them is really hiding.</summary>
        Secret = 4096,
    }

    /// <summary>
    /// The checks on a line a language model wrote. The words they look for are
    /// in Resources/Data/small_talk_words.json. A word on a list is caught in
    /// any case and inside quotes. They cannot catch everything: a brand, a
    /// rude word or a name that is not on a list gets through, and so does a
    /// secret or a repeat said in other words.
    /// </summary>
    public sealed class SmallTalkCheck
    {
#pragma warning disable 0649
        [Serializable]
        sealed class Words
        {
            public string[] realNames, otherNames, brands, rude, offLimits, capitals;
        }
#pragma warning restore 0649

        public const int MaxLength = 110;
        /// <summary>How much of two lines' words must be the same to call one a repeat of the other.</summary>
        const float SameWords = 0.75f;
        /// <summary>This many words in a row that were said before make a repeat too.</summary>
        const int SameRun = 6;
        /// <summary>Words of a real secret in one line, from which it is too close.</summary>
        const int SecretWords = 3;
        /// <summary>This many words of a secret in a row, in the same order, are too close as well.</summary>
        const int SecretRun = 3;

        static readonly Regex SentenceEnd = new Regex(@"[.!?]+(?=\s+(\S))|[!?]+(?=([A-Za-z]))|(?<!\.)\.(?=([A-Z]))", RegexOptions.CultureInvariant);
        // A contraction behind a word: Bob's, Bob'll, Bob're, Bob've, Bob'd, Bob'm.
        static readonly Regex Contraction = new Regex(@"'(?:s|ll|re|ve|d|m)$", RegexOptions.CultureInvariant);
        static readonly Regex Word = new Regex(@"[A-Za-z0-9]+(?:['&.-][A-Za-z0-9]+)*", RegexOptions.CultureInvariant);
        static readonly Regex Action = new Regex(@"^\*[a-z]+(?: [a-z]+){0,2}\* ", RegexOptions.CultureInvariant);
        // What our own lines are typed with.
        static readonly Regex Typed = new Regex(@"^[A-Za-z0-9 .,!?':*-]*$", RegexOptions.CultureInvariant);
        static readonly Regex Loop = new Regex(@"\b(\w+)(?:\W+\1\b){3,}", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        static readonly Regex Dash = new Regex(@"\s*[‒-―]+\s*|\s+-+\s+|\s*--+\s*", RegexOptions.CultureInvariant);

        // "that was *fine*": a word leaned on, not something somebody does.
        static readonly Regex Emphasis = new Regex(@"(?<=[A-Za-z,'] )\*([^*\n]+)\*", RegexOptions.CultureInvariant);
        // "a.m. tomorrow": the dot of a short word, not the end of a sentence.
        static readonly Regex Shortened = new Regex(@"(?:^|[\s.])[A-Za-z]\.$", RegexOptions.CultureInvariant);
        // Names of the cast that are no ordinary word, so they are a name in small letters too.
        static readonly Regex CastInSmallLetters = new Regex(@"(?<![A-Za-z0-9]|[A-Za-z0-9]')mona(?![A-Za-z0-9]|'(?!s\b)[A-Za-z0-9])", RegexOptions.CultureInvariant);

        // ", boo." is somebody's name at the end of a line.
        static readonly Regex CalledSoftly = new Regex(@", (?:boo|dot|pip|mona|peel)(?=[,.!?]|$)", RegexOptions.CultureInvariant);

        static readonly HashSet<string> Small = new HashSet<string>((
            "about after again against also always another anybody anyone anything around away back because been before being both came come could " +
            "does doing done down each even ever every everybody everyone everything find first from gets getting give goes going gone good have having here " +
            "into itself just keep kind knew know last less like little long look lots made make many maybe mean might mine more most much must myself need never next " +
            "nobody nothing once only other over people perhaps please quite rather really right said same says seem should some somebody someone something somewhere sorry " +
            "still such sure take than thank that that's them then there these they thing things think this those though three through time today told took totally tried " +
            "trying turn under until upon used very want wanted well went were what what's when where which while will with without work would yeah year your you're yours can't didn't doesn't don't haven't i'm i've i'd i'll it's isn't").Split(' '));

        readonly Regex _realNames, _otherNames, _brands, _rude, _offLimits;
        readonly HashSet<string> _capitals;
        readonly HashSet<string> _spoken = new HashSet<string>(); // words our own lines use, for the ones somebody shouts

        SmallTalkCheck(Words words)
        {
            _realNames = AnyOf(words.realNames, ignoreCase: true);
            _otherNames = AnyOf(words.otherNames, ignoreCase: false);
            _brands = AnyOf(words.brands, ignoreCase: true);
            _rude = AnyOf(words.rude, ignoreCase: true);
            _offLimits = AnyOf(words.offLimits, ignoreCase: true);
            _capitals = new HashSet<string>(words.capitals);
            foreach (var pool in DialogueLines.Load().Pools())
                foreach (string line in pool.Value)
                    foreach (Match word in Word.Matches(line))
                        _spoken.Add(word.Value.ToLowerInvariant());
        }

        /// <summary>The checks that come with the game, or null without their words. Without checks no line may be used.</summary>
        public static SmallTalkCheck Load()
        {
            var asset = Resources.Load<TextAsset>("Data/small_talk_words");
            var words = asset != null ? JsonUtility.FromJson<Words>(asset.text) : null;
            foreach (var list in new[] { words?.realNames, words?.otherNames, words?.brands, words?.rude, words?.offLimits, words?.capitals })
                if (list == null || list.Length == 0)
                    return null;
            return new SmallTalkCheck(words);
        }

        // A whole word or words, also with a contraction behind it ('s, 'll, 're,
        // 've, 'd, 'm) or in quotes. Any other apostrophe inside a word keeps it one word.
        static Regex AnyOf(string[] words, bool ignoreCase) => new Regex(
            @"(?<![A-Za-z0-9]|[A-Za-z0-9]')(?:" + string.Join("|", Array.ConvertAll(words, Regex.Escape)) + @")(?![A-Za-z0-9]|'(?!(?:s|ll|re|ve|d|m|t)\b)[A-Za-z0-9])",
            RegexOptions.CultureInvariant | (ignoreCase ? RegexOptions.IgnoreCase : RegexOptions.None));

        /// <summary>Whether a line is about secrets, tapes, AI or the player.</summary>
        public bool IsOffLimits(string line) => _offLimits.IsMatch(line);

        /// <summary>
        /// What came back, typed the way our own lines are: straight quotes,
        /// three dots, commas for dashes, no stars round a word, no name in
        /// front, capitals where they belong and a full stop at the end. What
        /// is said is not changed.
        /// </summary>
        public static string Tidy(string raw, string speaker)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return "";
            string line = raw.Trim()
                .Replace('‘', '\'').Replace('’', '\'').Replace('“', '"').Replace('”', '"')
                .Replace("…", "...").Replace(' ', ' ').Replace(' ', ' ').Replace('‑', '-').Replace('é', 'e').Replace("**", "").Replace(';', ',');
            line = Dash.Replace(line, ", ");
            for (int i = 0; i < 2; i++) // "Boo: ..." can be inside the quotes or outside
            {
                if (line.StartsWith(speaker + ":", StringComparison.OrdinalIgnoreCase))
                    line = line.Substring(speaker.Length + 1).Trim();
                if (line.Length > 1 && line[0] == '"' && line[line.Length - 1] == '"')
                    line = line.Substring(1, line.Length - 2).Trim();
            }
            line = Emphasis.Replace(line, "$1").Replace('"', '\'');
            line = CalledSoftly.Replace(line, name => name.Value.Substring(0, 2) + char.ToUpperInvariant(name.Value[2]) + name.Value.Substring(3));
            line = Regex.Replace(line, @"[ \t]+", " ");
            line = Regex.Replace(line, @"\.{4,}", "...");
            line = Regex.Replace(line, @",\s*(?=[,.!?])", "").Trim(' ', ',');
            if (line.Length == 0)
                return "";
            if (char.IsLetter(line[0]))
                line = char.ToUpperInvariant(line[0]) + line.Substring(1);
            if (char.IsLetterOrDigit(line[line.Length - 1]))
                line += ".";
            return line;
        }

        /// <summary>Everything wrong with a tidied line. None: it may be shown, if it also fits what the sim picked.</summary>
        /// <param name="line">What <see cref="Tidy"/> made of the answer.</param>
        /// <param name="today">What has been shown in this place today, and the examples in the prompt.</param>
        /// <param name="secrets">What the cast is really hiding, only to compare with.</param>
        public SmallTalkFault Check(string line, string speaker, string listener, IEnumerable<string> today, IEnumerable<string> secrets = null)
        {
            if (string.IsNullOrWhiteSpace(line))
                return SmallTalkFault.Empty;
            var faults = SmallTalkFault.None;
            var words = new List<string>();
            foreach (Match word in Word.Matches(line))
                words.Add(word.Value);
            if (words.Count == 0 || !Typed.IsMatch(Action.Replace(line, "")) || Action.Replace(line, "").IndexOf('*') >= 0 || Loop.IsMatch(line))
                faults |= SmallTalkFault.Rubbish;
            if (line.Length > MaxLength)
                faults |= SmallTalkFault.TooLong;
            if (Sentences(line) > 1 || line.IndexOf('\n') >= 0)
                faults |= SmallTalkFault.MoreThanOneSentence;
            if (today != null)
                foreach (string said in today)
                    if (IsRepeat(line, said))
                    {
                        faults |= SmallTalkFault.Repeat;
                        break;
                    }
            faults |= Names(line, speaker, listener);
            if (_brands.IsMatch(line))
                faults |= SmallTalkFault.Brand;
            if (_rude.IsMatch(line))
                faults |= SmallTalkFault.Rude;
            if (_offLimits.IsMatch(line))
                faults |= SmallTalkFault.OffLimits;
            if (secrets != null && GivesAway(line, secrets))
                faults |= SmallTalkFault.Secret;
            return faults;
        }

        /// <summary>How many sentences there are. Three dots that trail off into a small letter do not end one, nor does the dot of a.m. or an action in front such as *yawns*.</summary>
        static int Sentences(string line)
        {
            int count = 1;
            string bare = Action.Replace(line, "");
            foreach (Match end in SentenceEnd.Matches(bare))
                if (Ends(bare, end))
                    count++;
            return count;
        }

        static bool Ends(string line, Match end)
        {
            string next = end.Groups[1].Success ? end.Groups[1].Value : end.Groups[2].Success ? end.Groups[2].Value : end.Groups[3].Value;
            if (!char.IsLower(next[0]))
                return true;
            if (end.Value == "...")
                return false;
            return !(end.Value == "." && Shortened.IsMatch(line.Substring(0, end.Index + 1)));
        }

        /// <summary>A line up to where its first sentence ends.</summary>
        internal static string FirstSentence(string line)
        {
            foreach (Match end in SentenceEnd.Matches(line))
                if (Ends(line, end))
                    return line.Substring(0, end.Index + end.Length);
            return line;
        }

        SmallTalkFault Names(string line, string speaker, string listener)
        {
            var faults = SmallTalkFault.None;
            if (_realNames.IsMatch(line))
                faults |= SmallTalkFault.RealName;
            if (_otherNames.IsMatch(line))
                faults |= SmallTalkFault.UnknownName;
            if (CastInSmallLetters.IsMatch(line))
                faults |= SmallTalkFault.WrongName;
            bool starts = true;
            int at = 0;
            foreach (Match match in Word.Matches(line))
            {
                string gap = line.Substring(at, match.Index - at);
                at = match.Index + match.Length;
                if (gap.IndexOfAny(new[] { '.', '!', '?', '*' }) >= 0)
                    starts = true;
                string word = match.Value;
                string bare = Contraction.Replace(word, "");
                bool first = starts;
                starts = false;
                if (!char.IsUpper(bare[0]) || bare == listener)
                    continue;
                if (bare == speaker || IsCast(bare))
                    faults |= SmallTalkFault.WrongName;
                else if (first && bare.Length > 1 && bare.ToUpperInvariant() != bare)
                    continue; // any word may start a sentence, and the lists above have looked at it
                else if (!_capitals.Contains(word) && !(bare.ToUpperInvariant() == bare && (Small.Contains(word.ToLowerInvariant()) || _spoken.Contains(word.ToLowerInvariant()))))
                    faults |= SmallTalkFault.UnknownName;
            }
            return faults;
        }

        static bool IsCast(string name)
        {
            foreach (string id in PersonalityProfile.CastIds)
                if (string.Equals(CastNames.Of(id), name, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        /// <summary>The same line, or nearly: case and marks do not count, and neither do a few other words. So is one that takes over a good part of it.</summary>
        static bool IsRepeat(string line, string said)
        {
            var a = Plain(line);
            var b = Plain(said);
            if (string.Join(" ", a) == string.Join(" ", b))
                return true;
            var one = new HashSet<string>(a);
            var two = new HashSet<string>(b);
            if (Math.Min(one.Count, two.Count) < 4)
                return false;
            int same = 0;
            foreach (string word in one)
                if (two.Contains(word))
                    same++;
            return same >= SameWords * Math.Max(one.Count, two.Count) || SharesARun(a, b);
        }

        static bool SharesARun(List<string> a, List<string> b)
        {
            string all = " " + string.Join(" ", b) + " ";
            for (int i = 0; i + SameRun <= a.Count; i++)
                if (all.Contains(" " + string.Join(" ", a.GetRange(i, SameRun)) + " "))
                    return true;
            return false;
        }

        static List<string> Plain(string line)
        {
            var words = new List<string>();
            foreach (Match word in Word.Matches(line.Replace('-', ' ')))
                words.Add(word.Value.ToLowerInvariant());
            return words;
        }

        static bool GivesAway(string line, IEnumerable<string> secrets)
        {
            var said = new HashSet<string>();
            foreach (string word in Plain(line))
                if (word.Length >= 4 && !Small.Contains(word))
                    said.Add(Stem(word));
            var plain = Plain(line);
            foreach (string secret in secrets)
            {
                var hidden = Plain(secret);
                var telling = new HashSet<string>();
                var both = new HashSet<string>();
                foreach (string word in hidden)
                    if (word.Length >= 4 && !Small.Contains(word))
                    {
                        telling.Add(Stem(word));
                        if (said.Contains(Stem(word)))
                            both.Add(Stem(word));
                    }
                // A short secret has fewer words to give it away, so all of them will do, if there are two.
                if (both.Count >= Math.Max(2, Math.Min(SecretWords, telling.Count)))
                    return true;
                if (SharesASecretRun(plain, hidden))
                    return true;
            }
            return false;
        }

        // The same words in a row as the secret, one of them more than a small word.
        static bool SharesASecretRun(List<string> line, List<string> secret)
        {
            string all = " " + string.Join(" ", line) + " ";
            for (int i = 0; i + SecretRun <= secret.Count; i++)
            {
                var run = secret.GetRange(i, SecretRun);
                if (run.Exists(w => w.Length >= 4 && !Small.Contains(w)) && all.Contains(" " + string.Join(" ", run) + " "))
                    return true;
            }
            return false;
        }

        static string Stem(string word) => word.EndsWith("s", StringComparison.Ordinal) ? word.Substring(0, word.Length - 1) : word;
    }
}
