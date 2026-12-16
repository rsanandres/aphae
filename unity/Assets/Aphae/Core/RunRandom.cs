using System;

namespace Aphae.Core
{
    /// <summary>
    /// The random numbers of a run. They are the ones System.Random(seed)
    /// gives, number for number, for every seed and the three calls the game
    /// uses. It is here because the state of System.Random cannot be written
    /// to a save, and so that a seed still gives the same days if a later
    /// runtime makes its numbers another way.
    /// </summary>
    public sealed class RunRandom
    {
        const int Top = int.MaxValue;

        // Knuth's subtractive generator: 55 numbers from place 1 on, and two places that go round.
        readonly int[] _numbers = new int[56];
        int _at, _behind = 21;

        public RunRandom(int seed)
        {
            unchecked // the seeds next to int.MinValue run over here, as they do in System.Random
            {
                int last = 161803398 - (seed == int.MinValue ? Top : Math.Abs(seed)), next = 1, place = 0;
                _numbers[55] = last;
                for (int i = 1; i < 55; i++)
                {
                    if ((place += 21) >= 55)
                        place -= 55;
                    _numbers[place] = next;
                    next = last - next;
                    if (next < 0)
                        next += Top;
                    last = _numbers[place];
                }
                for (int round = 0; round < 4; round++)
                    for (int i = 1; i < 56; i++)
                    {
                        int other = i + 30;
                        if (other >= 55)
                            other -= 55;
                        _numbers[i] -= _numbers[1 + other];
                        if (_numbers[i] < 0)
                            _numbers[i] += Top;
                    }
            }
        }

        /// <summary>From 0 up to, and never, int.MaxValue.</summary>
        public int Next()
        {
            if (++_at >= 56)
                _at = 1;
            if (++_behind >= 56)
                _behind = 1;
            int number = _numbers[_at] - _numbers[_behind];
            if (number == Top)
                number--;
            if (number < 0)
                number += Top;
            return _numbers[_at] = number;
        }

        /// <summary>From 0 up to, and never, this many. Always 0 for 0.</summary>
        public int Next(int count)
        {
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count), count, "must not be below 0");
            return (int)(NextDouble() * count);
        }

        /// <summary>From 0 up to, and never, 1.</summary>
        public double NextDouble() => Next() * (1.0 / Top);

        /// <summary>Whether this could have come out of the constructor and some draws. A save that says otherwise is damaged.</summary>
        internal bool IsSound => _at >= 0 && _at < 56 && _behind >= 0 && _behind < 56;
    }
}
