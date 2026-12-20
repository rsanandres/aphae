using System;
using System.Linq;
using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    /// <summary>The game's own random numbers are the ones System.Random always gave, so that every seed keeps its days.</summary>
    public class RunRandomTests
    {
        sealed class Known
        {
            public readonly int Seed, Later;
            public readonly int[] First, Capped;
            public readonly long[] Bits;

            public Known(int seed, int[] first, int[] capped, long[] bits, int later)
            {
                Seed = seed;
                First = first;
                Capped = capped;
                Bits = bits;
                Later = later;
            }
        }

        // Written down from System.Random of .NET 10 on 2026-12-16: four Next(), one Next(n) for each of the caps, two
        // NextDouble() as bits, and the Next() after 100,000 more. They stay as they are, whatever a later runtime does.
        static readonly int[] Caps = { 1, 2, 5, 1000, int.MaxValue };
        static readonly Known[] WrittenDown =
        {
            new Known(0, new[] { 1559595546, 1755192844, 1649316166, 1198642031 }, new[] { 0, 1, 4, 442, 2099272109 }, new[] { 4598602241092552895L, 4598930136059174191L }, 231608677),
            new Known(1, new[] { 534011718, 237820880, 1002897798, 1657007234 }, new[] { 0, 0, 1, 943, 217468053 }, new[] { 4603961944744467966L, 4583911220708025840L }, 1280713607),
            new Known(-1, new[] { 534011718, 237820880, 1002897798, 1657007234 }, new[] { 0, 0, 1, 943, 217468053 }, new[] { 4603961944744467966L, 4583911220708025840L }, 1280713607),
            new Known(2, new[] { 1655911537, 867932563, 356479430, 2115372437 }, new[] { 0, 0, 4, 445, 483147644 }, new[] { 4577613817385445127L, 4605069035685608391L }, 182334890),
            new Known(42, new[] { 1434747710, 302596119, 269548474, 1122627734 }, new[] { 0, 0, 3, 512, 372913049 }, new[] { 4605031955009943636L, 4597619960238050813L }, 1344342797),
            new Known(20261216, new[] { 1848762566, 1732458726, 911595921, 1886405268 }, new[] { 0, 1, 2, 491, 1648078568 }, new[] { 4606401232267539208L, 4604050819185754023L }, 794646743),
            new Known(161803398, new[] { 1639093931, 386245568, 1693263304, 12808401 }, new[] { 0, 0, 0, 541, 1060627726 }, new[] { 4606177646583798868L, 4593539850124070992L }, 238881371),
            new Known(161803399, new[] { 613510103, 1016357251, 1046844936, 471173604 }, new[] { 0, 0, 2, 42, 1326307317 }, new[] { 4598304904709204965L, 4605920526890109090L }, 1287986301),
            new Known(-161803399, new[] { 613510103, 1016357251, 1046844936, 471173604 }, new[] { 0, 0, 2, 42, 1326307317 }, new[] { 4598304904709204965L, 4605920526890109090L }, 1287986301),
            new Known(2147483647, new[] { 1559595546, 1755192844, 1649316172, 1198642031 }, new[] { 0, 1, 4, 442, 2099272109 }, new[] { 4598602240991889599L, 4598930136059174191L }, 1215655566),
            new Known(int.MinValue, new[] { 1559595546, 1755192844, 1649316172, 1198642031 }, new[] { 0, 1, 4, 442, 2099272109 }, new[] { 4598602240991889599L, 4598930136059174191L }, 1215655566),
            new Known(-2147483647, new[] { 1559595546, 1755192844, 1649316172, 1198642031 }, new[] { 0, 1, 4, 442, 2099272109 }, new[] { 4598602240991889599L, 4598930136059174191L }, 1215655566),
        };

        [Test]
        public void ItGivesTheNumbersWrittenDown()
        {
            foreach (var known in WrittenDown)
            {
                var random = new RunRandom(known.Seed);
                CollectionAssert.AreEqual(known.First, known.First.Select(_ => random.Next()).ToArray(), $"seed {known.Seed}");
                CollectionAssert.AreEqual(known.Capped, Caps.Select(random.Next).ToArray(), $"seed {known.Seed}");
                CollectionAssert.AreEqual(known.Bits, known.Bits.Select(_ => BitConverter.DoubleToInt64Bits(random.NextDouble())).ToArray(), $"seed {known.Seed}");
                for (int i = 0; i < 100000; i++)
                    random.Next();
                Assert.AreEqual(known.Later, random.Next(), $"seed {known.Seed}, much later");
            }
        }

        // The seeds each part of the game makes from a run's seed.
        static readonly Func<int, int>[] Seeds =
        {
            s => s, s => unchecked(s * 1664525 + 1013904223), s => unchecked(s * 486187739 + 5), s => unchecked(s * 73856093 + 19349663),
            s => unchecked(s * 69069 + 362437), s => unchecked(s * 22695477 + 919), s => unchecked(s * 40503 + 977), s => unchecked(s * 1566083941 + 6151),
        };

        [Test]
        public void ItGivesTheNumbersOfThisRuntimeToo()
        {
            // If only this one ever fails, the runtime has changed and the game has not: then it can go.
            foreach (var of in Seeds)
                for (int run = -200; run <= 800; run++)
                    Compare(of(run), 120);
            Compare(20261216, 200000);
        }

        static void Compare(int seed, int draws)
        {
            var ours = new RunRandom(seed);
            var theirs = new System.Random(seed);
            for (int i = 0; i < draws; i++)
            {
                int cap = (i * 7) % 50;
                if (ours.Next() != theirs.Next() || ours.Next(cap) != theirs.Next(cap) || ours.NextDouble() != theirs.NextDouble())
                    Assert.Fail($"seed {seed} differs after {i} rounds");
            }
        }

        [Test]
        public void ItTakesNoNumberBelowZero()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new RunRandom(1).Next(-1));
            Assert.AreEqual(0, new RunRandom(1).Next(0));
        }
    }
}
