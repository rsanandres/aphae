using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>The things one agent can remember another doing to them.</summary>
    public enum MemoryKind
    {
        /// <summary>A conversation that ran to the end without a cold word.</summary>
        GoodTalk,
        /// <summary>A conversation in which the other person was short with them.</summary>
        ColdTalk,
        /// <summary>They walked over, and the other person was already talking to someone else.</summary>
        Ignored,
        /// <summary>They walked over, and the other person would not leave what they were using.</summary>
        TurnedDown,
        /// <summary>They walked to an object, and the other person had got there first.</summary>
        SeatTaken,

        // Written by secrets (Core/Secrets.cs).

        /// <summary>They told a secret of their own.</summary>
        TrustedMe,
        /// <summary>My secret came out, and they had passed it on.</summary>
        LeakedMine,
        /// <summary>My secret came out, and they had known and told nobody.</summary>
        KeptMine,
        /// <summary>Their secret came out, and I had passed it on.</summary>
        MyLeak,
        /// <summary>The secret they had trusted me with came out, and not through me.</summary>
        SecretOut,
        /// <summary>I heard their secret from someone else.</summary>
        HidFromMe,
        /// <summary>It came out that they had a secret about me.</summary>
        AboutMe,

        // Written by an episode (Core/Episode), about its tape.

        /// <summary>They were kind about my tape.</summary>
        StoodByMe,
        /// <summary>I was kind about their tape.</summary>
        StoodByThem,
        /// <summary>They were unkind about my tape.</summary>
        TurnedOnMe,
        /// <summary>I was unkind about their tape.</summary>
        WentOffThem,
        /// <summary>I asked what had been cut, and they would not say.</summary>
        DodgedMe,
        /// <summary>They accused me of talking.</summary>
        BlamedMe,
        /// <summary>I accused them of talking.</summary>
        BlamedThem,
        /// <summary>It was out already, and they came and talked to me about it themselves.</summary>
        ToldMeStraight,

        // Written by the producer (Core/Producer.cs). A rumour here is made up:
        // it is never a secret, and it never changes who knows one.

        /// <summary>The producer sat us together and it went cold.</summary>
        ProducerTension,
        /// <summary>We saw through a producer move and ended up closer.</summary>
        ProducerMadeUp,
        /// <summary>I believed a rumour the producer made up about them.</summary>
        ProducerRumour,
        /// <summary>Someone passed me that made-up rumour.</summary>
        ProducerPassed,
        /// <summary>They were given the day's star.</summary>
        ProducerStar,
        /// <summary>They got the star and the rest of us were shut out.</summary>
        ProducerLeftOut,
        /// <summary>We closed ranks after the star was handed out.</summary>
        ProducerBonded,
        /// <summary>I turned down something the producer asked.</summary>
        ProducerRefused,

        // Written by two-player matches (Core/RoomActivities.cs).

        /// <summary>I beat them in a two-player match.</summary>
        WonMatch,
        /// <summary>They beat me in a two-player match.</summary>
        LostMatch,
        /// <summary>They splashed me in the pool. Above zero it was funny.</summary>
        Splashed,

        // Written at the round table and the card wall (Core/RoomActivities.StoryRoom.cs).

        /// <summary>They built on an idea I pitched.</summary>
        BuiltOnMine,
        /// <summary>I built on an idea they pitched.</summary>
        BuiltOnTheirs,
        /// <summary>They shot down an idea I pitched.</summary>
        ShotMineDown,
        /// <summary>I shot down an idea they pitched.</summary>
        ShotTheirsDown,
        /// <summary>They moved a card I had pinned on the wall.</summary>
        MovedMyCard,

        // Written when the cast watches what the producer cut (Core/Episode/Cut).

        /// <summary>The producer put my worst moment, or what I said in the booth, in the episode.</summary>
        ProducerCut,
        /// <summary>They talked about me in the episode. Above zero it was kind.</summary>
        HeardOnScreen,
    }

    /// <summary>Who did what, how it felt and when.</summary>
    public sealed class Memory
    {
        /// <summary>Game minutes a memory takes to lose half its strength, per point it started with.</summary>
        public const float HalfLifePerPoint = 60f;

        public MemoryKind Kind { get; }
        /// <summary>The id of the person it is about. What they are called is looked up when it is put into words.</summary>
        public string Who { get; }
        /// <summary>How it felt at the time: below zero hurt, above zero was good.</summary>
        public float Strength { get; }
        /// <summary>When it happened, in game minutes.</summary>
        public float Minutes { get; }
        /// <summary>The object involved, or empty.</summary>
        public string Object { get; }
        /// <summary>The secret this came out of, or null.</summary>
        public Secret Over { get; }

        internal float CornerFrom;

        public Memory(MemoryKind kind, string who, float strength, float minutes, string obj = "", Secret over = null)
        {
            Kind = kind;
            Who = who;
            Strength = strength;
            Minutes = minutes;
            Object = obj;
            Over = over;
        }

        /// <summary>
        /// How it feels now. A strong memory starts higher and also halves
        /// more slowly, so it outlasts a weak one twice over.
        /// </summary>
        public float StrengthAt(float now)
        {
            float halfLife = Mathf.Abs(Strength) * HalfLifePerPoint;
            float age = Mathf.Max(0f, now - Minutes);
            if (CornerFrom > 0)
            {
                // Time already spent in an older save decayed at the old rate.
                float prior = Mathf.Clamp(CornerFrom - Minutes, 0f, age);
                age = prior + (age - prior) / CornerPacing.LeakLifetime;
            }
            return halfLife <= 0f ? 0f : Strength * Mathf.Pow(0.5f, age / halfLife);
        }
    }

    /// <summary>
    /// What one agent remembers about the others: a short list that fades
    /// with game time. A smaller take on scenes/agents/agent_memory.gd, whose
    /// 300 entries are there to feed a language model. Reading it never
    /// changes it and never touches the sim's random numbers.
    /// </summary>
    public sealed class Memories
    {
        public const int Cap = 12;
        /// <summary>A memory fainter than this is gone.</summary>
        public const float Faintest = 0.5f;
        /// <summary>However much has happened, feelings about one person stay within this.</summary>
        public const float FeelingLimit = 10f;

        readonly List<Memory> _all = new List<Memory>();

        /// <summary>Oldest first.</summary>
        public IReadOnlyList<Memory> All => _all;

        /// <summary>
        /// Remember something. Past the cap the faintest memory goes, which
        /// can be the new one; between equals, the one remembered first.
        /// </summary>
        public void Add(Memory memory)
        {
            if (memory == null)
                throw new ArgumentNullException(nameof(memory));
            _all.Add(memory);
            if (_all.Count <= Cap)
                return;
            int weakest = 0;
            for (int i = 1; i < _all.Count; i++)
            {
                if (Mathf.Abs(_all[i].StrengthAt(memory.Minutes)) < Mathf.Abs(_all[weakest].StrengthAt(memory.Minutes)))
                    weakest = i;
            }
            _all.RemoveAt(weakest);
        }

        /// <summary>
        /// Remember the score of a match, a splash in the pool or the answer to
        /// a pitch, in place of the last one with the same person. With no room left it takes the
        /// place of the faintest memory that did not come out of a secret, and
        /// only if that one is fainter. Otherwise it is not kept: false.
        /// </summary>
        public bool KeepScore(Memory score)
        {
            if (score == null)
                throw new ArgumentNullException(nameof(score));
            _all.RemoveAll(memory => memory.Who == score.Who && (memory.Kind == score.Kind || (IsMatch(memory) && IsMatch(score)) || (IsPitch(memory) && IsPitch(score))));
            return AddIfRoom(score);
        }

        /// <summary>
        /// Remember something without losing anything that came out of a secret.
        /// With no room left it takes the place of the faintest of the others,
        /// and only if that one is fainter. Otherwise it is not kept: false.
        /// </summary>
        public bool AddIfRoom(Memory memory)
        {
            if (memory == null)
                throw new ArgumentNullException(nameof(memory));
            if (_all.Count >= Cap)
            {
                int weakest = -1;
                float least = Mathf.Abs(memory.Strength);
                for (int i = 0; i < _all.Count; i++)
                {
                    float strength = Mathf.Abs(_all[i].StrengthAt(memory.Minutes));
                    if (_all[i].Over != null || strength >= least)
                        continue;
                    weakest = i;
                    least = strength;
                }
                if (weakest < 0)
                    return false;
                _all.RemoveAt(weakest);
            }
            _all.Add(memory);
            return true;
        }

        static bool IsMatch(Memory memory) => memory.Kind == MemoryKind.WonMatch || memory.Kind == MemoryKind.LostMatch;
        static bool IsPitch(Memory memory) => memory.Kind >= MemoryKind.BuiltOnMine && memory.Kind <= MemoryKind.ShotTheirsDown;

        /// <summary>What it was about has been put right, so it is let go of at once.</summary>
        internal void Forget(Memory memory) => _all.Remove(memory);

        /// <summary>Let go of everything that has faded away.</summary>
        public void Fade(float now) => _all.RemoveAll(memory => Mathf.Abs(memory.StrengthAt(now)) < Faintest);

        /// <summary>
        /// All that is remembered about someone added up, within the limit.
        /// <paramref name="without"/> leaves memories out, to ask what they would feel without those.
        /// </summary>
        public float FeelingAbout(string who, float now, Predicate<Memory> without = null)
        {
            float sum = 0f;
            foreach (var memory in _all)
                if (memory.Who == who && (without == null || !without(memory)))
                    sum += memory.StrengthAt(now);
            return Mathf.Clamp(sum, -FeelingLimit, FeelingLimit);
        }

        /// <summary>The memory that weighs most now among those that match; the latest of equals, or null.</summary>
        public Memory Strongest(float now, Predicate<Memory> match)
        {
            Memory best = null;
            float most = 0f;
            foreach (var memory in _all)
            {
                float strength = Mathf.Abs(memory.StrengthAt(now));
                if (strength < most || !match(memory))
                    continue;
                most = strength;
                best = memory;
            }
            return best;
        }
    }
}
