using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using static System.Math;

namespace Aphae.Game
{
    // Offline mono PCM for one gesture or reply. All state belongs to the
    // utterance, including both random streams. Never advance the simulation.
    public static class CornerVoice
    {
        public const int Rate = 32000;
        const int Hop = 64, Frames = Rate / Hop;
        const double Tau = 2 * PI;
        public enum Blend { Light, More, Full }
        const Blend DefaultBlend = Blend.More;

        // Same order as CornerTalk.Voice.
        static readonly (string name, double hz, double swing, double speed, double size,
            double breath, double tilt, double wobble, double vibrato)[] Cast =
        {
            ("Boo",196,3,6.6,1.02,.30,1700,.25,5),
            ("Dot",104,1,7.4,.86,.05,2600,.05,5),
            ("Pip",392,6.5,9.4,1.32,.06,5200,.15,7),
            ("Mona",147,2.4,5.3,.97,.22,1900,.10,4),
            ("Peel",277,4,10.2,1.14,.12,3600,.55,9)
        };

        // Reproduce the prototype's NumPy SeedSequence and PCG64 uniforms
        // for melody and timing. The breath and room only need white noise.
        sealed class Melody
        {
            readonly uint[] state = new uint[4], increment = new uint[4], next = new uint[4];
            static readonly uint[] Multiplier = { 0x9fccf645, 0x4385df64, 0x1fc65da4, 0x2360ed05 };

            public Melody(string key)
            {
                uint crc = uint.MaxValue;
                foreach (byte b in Encoding.UTF8.GetBytes(key))
                {
                    crc ^= b;
                    for (int j = 0; j < 8; j++) crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0 : 0xedb88320u);
                }
                uint h = 0x43b0d7e5;
                uint Hash(uint x, uint factor)
                {
                    x ^= h;
                    h *= factor;
                    x *= h;
                    return x ^ (x >> 16);
                }
                uint[] pool = { Hash(~crc,0x931e8875), Hash(0,0x931e8875), Hash(0,0x931e8875), Hash(0,0x931e8875) };
                for (int i = 0; i < 4; i++)
                    for (int j = 0; j < 4; j++)
                        if (j != i)
                        {
                            uint x = 0xca01f9dd * pool[j] - 0x4973f715 * Hash(pool[i],0x931e8875);
                            pool[j] = x ^ (x >> 16);
                        }
                h = 0x8b51f9dd;
                for (int j = 0; j < 8; j++)
                    (j < 4 ? state : increment)[(j & 3) ^ 2] = Hash(pool[j & 3],0x58f38ded);
                uint carry = 1;
                for (int i = 0; i < 4; i++)
                {
                    uint x = increment[i];
                    increment[i] = (x << 1) | carry;
                    carry = x >> 31;
                }
                Advance(false);
                Advance(true);
            }

            // Little-endian 128-bit multiply/add, including initial seed + increment.
            void Advance(bool multiply)
            {
                Array.Copy(increment,next,4);
                for (int i = 0; i < 4; i++)
                {
                    ulong carry = 0;
                    for (int j = 0; i+j < 4; j++)
                    {
                        ulong x = (ulong)state[i] * (multiply ? Multiplier[j] : j == 0 ? 1u : 0u)
                            + next[i+j] + carry;
                        next[i+j] = (uint)x;
                        carry = x >> 32;
                    }
                }
                Array.Copy(next,state,4);
            }

            public double Next()
            {
                Advance(true);
                ulong x = ((ulong)(state[1] ^ state[3]) << 32) | (state[0] ^ state[2]);
                int r = (int)(state[3] >> 26);
                return (((x >> r) | (x << -r)) >> 11) / 9007199254740992.0;
            }
        }

        sealed class Beat
        {
            public char consonant, vowel, pause;
            public bool small, first, end;
            public double from, to, duration;
        }

        static readonly HashSet<string> Short = new HashSet<string>(
            "a an the to of in on at is it i i'm you me my we are was were have what'll did for".Split(' '));
        static readonly Regex Words = new Regex("[a-z']+|[.!?,]");
        static readonly Regex Syllables = new Regex("([^aeiouy']*)([aeiouy]+)([^aeiouy]*$)?");

        static List<Beat> Plan(string line, double swing, double speed, Melody melody)
        {
            var beats = new List<Beat>();
            foreach (Match word in Words.Matches(line.ToLowerInvariant()))
            {
                string w = word.Value;
                if (".!?,".IndexOf(w[0]) >= 0)
                {
                    beats.Add(new Beat { pause = w[0] });
                    continue;
                }
                foreach (Match m in Syllables.Matches(w))
                {
                    string vowel = m.Groups[2].Value;
                    if (vowel == "e" && m.Index + m.Length == w.Length && w.Length > 3 && m.Index > 0) continue;
                    beats.Add(new Beat { small = Short.Contains(w), first = m.Index <= 2,
                        consonant = m.Groups[1].Length == 0 ? '\0' : m.Groups[1].Value[0], vowel = vowel[0] });
                }
            }
            for (int i = 0; i < beats.Count; i++)
            {
                var b = beats[i];
                if (b.pause != 0) continue;
                char end = i+1 < beats.Count ? beats[i+1].pause : '\0';
                b.end = end != 0;
                double p = melody.Next() - .5;
                b.from = swing * (p + (end == '!' ? .9 : end == '.' ? -.2 : 0));
                b.to = swing * (p + (end switch
                {
                    '?' => 1.3, '!' => .2, '.' => -.8, ',' => .3, _ => .5 * melody.Next() - .25
                }));
            }
            foreach (var b in beats)
                b.duration = b.pause != 0 ? b.pause == ',' ? .09 : .2 * Sqrt(6.6 / speed) :
                    (.9 + .22 * melody.Next()) / speed * (b.small && !b.end ? .72 : b.first ? 1.18 : .95)
                    * (b.end ? 1.5 : 1);
            return beats;
        }

        static (double x, double y, double z) Mouth(char c) => c switch
        {
            'a' => (780,1250,2550), 'e' => (520,1850,2550), 'i' => (320,2250,2950),
            'o' => (480,880,2450), 'u' => (340,800,2300), 'y' => (330,2100,2800),
            'm' => (260,1000,2200), 'n' => (280,1500,2500), 'w' => (300,650,2200),
            'l' => (360,1300,2700), 'r' => (380,1150,1600), 'b' or 'p' => (250,800,2200),
            'd' => (280,1700,2700), 't' => (300,1800,2700), 'g' or 'k' => (280,2000,2300),
            _ => (320,1600,2600)
        };

        // Three moving averages approximate a Gaussian at the control rate.
        static void Smooth(double[] a, double sigma, double[] temp)
        {
            int radius = (int)Round(sigma);
            int n = a.Length;
            for (int pass = 0; pass < 3; pass++)
            {
                double sum = a[0] * (radius + 1);
                for (int i = 0; i < radius; i++) sum += a[i];
                for (int i = 0; i < n; i++)
                {
                    sum += a[Min(i+radius,n-1)] - a[Max(i-radius-1,0)];
                    temp[i] = sum / (2*radius+1);
                }
                Array.Copy(temp,a,n);
            }
        }

        struct Pole
        {
            double last, output;
            readonly double k;
            public Pole(double hz) { k = Tan(PI*hz/Rate); last = output = 0; }
            public double Low(double x)
            {
                output = (k * (x + last) + (1-k) * output) / (1+k);
                last = x;
                return output;
            }
        }

        struct Resonator
        {
            double a, b, z1, z2;
            public void Tune(double hz, double width)
            {
                double r = Exp(-PI*width/Rate);
                a = -2*r*Cos(Tau*hz/Rate);
                b = r*r;
            }
            public double Run(double x)
            {
                double y = (1+a+b)*x + z1;
                z1 = z2 - a*y;
                z2 = -b*y;
                return y;
            }
        }

        struct Noise
        {
            public uint seed;
            public double Next()
            {
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                return (int)seed * (1.7320508 / 2147483648);
            }
        }

        public static short[] Render(int voice, string line, Blend blend = DefaultBlend)
        {
            if (string.IsNullOrWhiteSpace(line)) return Array.Empty<short>();
            // Normalize before seeding as well as before splitting syllables.
            line = Regex.Replace(line.Replace('’', '\'').Normalize(NormalizationForm.FormD), @"\p{Mn}", "");
            var c = Cast[voice];
            var melody = new Melody(c.name + line);
            var beats = Plan(line,c.swing,c.speed,melody);
            if (!beats.Exists(b => b.vowel != 0)) return Array.Empty<short>();
            var (glide,fill,blur,room) = blend switch
            {
                Blend.Light => (.016,.45,.10,.05),
                Blend.Full => (.042,.88,.36,.14),
                _ => (.026,.68,.22,.09)
            };
            double time = 0, phrase = 0;
            foreach (var b in beats) time += b.duration;
            int n = (int)(time*Frames) + 60;
            var pitch = new double[n];
            var level = new double[n];
            var f = new[] { new double[n], new double[n], new double[n] };
            var mid = new double[] { 500,1450,2500 };
            var last = new[] { 500*c.size,1450*c.size,2500*c.size };
            var hiss = new double[n*Hop];
            var noise = new Noise { seed = (uint)(melody.Next()*uint.MaxValue) | 1 };
            time = 0;
            int start = 0;
            foreach (var b in beats)
            {
                int stop = (int)((time+b.duration)*Frames);
                int length = stop-start, onset = Min(21,length/3);
                char con = b.consonant;
                double dip = "mnwlry".IndexOf(con) >= 0 ? .62 : con == 'h' ? .5 :
                    "sfcxzvj".IndexOf(con) >= 0 ? .22 : .1;
                if (start > 0 && level[start-1] > 0) dip += (1-dip)*fill;
                var target = Mouth(b.vowel);
                var loc = Mouth(con);
                for (int j = 0; j < 3; j++)
                {
                    double v = j == 0 ? target.x : j == 1 ? target.y : target.z;
                    double l = j == 0 ? loc.x : j == 1 ? loc.y : loc.z;
                    double vowel = b.pause != 0 ? last[j] : (v*(1-blur)+mid[j]*blur)*c.size;
                    double attack = l*c.size*(1-blur*.6) + (vowel+last[j])*blur*.3;
                    for (int i = start; i < stop; i++)
                        f[j][i] = con != 0 && i-start < onset ? attack : vowel;
                    last[j] = vowel;
                }
                for (int i = start; i < stop; i++)
                {
                    if (b.pause != 0) { pitch[i] = i == 0 ? 0 : pitch[i-1]; continue; }
                    double t = (double)(i-start)/(length-1);
                    pitch[i] = b.from + (b.to-b.from)*t - 1.1*(time-phrase);
                    level[i] = (b.small ? .72 : b.first ? 1 : .85) *
                        (b.end ? Pow(Cos(t*PI/2),.55) : 1) * (con != 0 && i-start < onset ? dip : 1);
                }
                int index = "szcxjfthkpdbgqv".IndexOf(con);
                if (index >= 0)
                {
                    int hz = Friction[index];
                    var band = new Resonator();
                    band.Tune(hz,hz*.75);
                    int count = "szfcxh".IndexOf(con) >= 0 ? 1920 : 640;
                    double prev = 0, gain = (index < 4 || con == 'f' ? .17 : .2)*(1-fill*.55);
                    for (int i = 0; i < count; i++)
                    {
                        double x = band.Run(noise.Next());
                        hiss[start*Hop+i] += (x-prev)*gain*(1-Cos(Tau*i/count))*Rate/(20*hz);
                        prev = x;
                    }
                }
                start = stop;
                time += b.duration;
                if (b.pause != 0) phrase = time;
            }
            for (int i = start; i < n; i++)
            {
                pitch[i] = pitch[start-1];
                for (int j = 0; j < 3; j++) f[j][i] = last[j];
            }
            var temp = new double[n];
            foreach (var a in f) Smooth(a,glide*Frames,temp);
            Smooth(pitch,glide*Frames*1.5,temp);
            Smooth(level,glide*Frames*.55,temp);
            var drift = new double[n];
            for (int i = 0; i < n; i++) drift[i] = noise.Next();
            Smooth(drift,10,temp);
            double offset = melody.Next()*6;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i/Frames;
                pitch[i] += c.wobble*.8*Sin(Tau*c.vibrato*t*(1+.06*Sin(1.7*t))+offset) + drift[i]*.9;
                pitch[i] = c.hz*Pow(2,pitch[i]/12)/Rate;
            }

            // Band-limited sawtooth, breath, then three moving formants.
            var y = new double[n*Hop+3200];
            var energy = new double[n];
            var tilt = new Pole(c.tilt);
            var air = new Pole(5000);
            Resonator one = default, two = default, three = default;
            double phase = melody.Next(), previous = 0;
            for (int i = 0; i < n; i++)
            {
                one.Tune(f[0][i],95);
                two.Tune(f[1][i],125);
                three.Tune(f[2][i],190);
                double step = pitch[i], delta = (pitch[Min(i+1,n-1)]-step)/Hop;
                for (int j = 0; j < Hop; j++, step += delta)
                {
                    phase += step;
                    if (phase >= 1) phase--;
                    double x = 2*phase-1;
                    if (phase < step) { double u = phase/step-1; x += u*u; }
                    if (phase > 1-step) { double u = (phase-1)/step+1; x -= u*u; }
                    double buzz = tilt.Low(x);
                    x = ((buzz-previous)*4.5+buzz*.6)*(1-c.breath)
                        + air.Low(noise.Next())*c.breath*.55*(1-.4*phase);
                    previous = buzz;
                    double sample = three.Run(two.Run(one.Run(x)));
                    y[i*Hop+j] = sample;
                    energy[i] += sample*sample;
                }
            }
            Smooth(energy,15,temp);
            double peak = 1e-9;
            for (int i = 0; i < n; i++)
            {
                double gain = Pow(Max(energy[i],1e-12),-.3);
                double amp = level[i]*gain, delta = (level[Min(i+1,n-1)]*gain-amp)/Hop;
                for (int j = 0; j < Hop; j++, amp += delta)
                    peak = Max(peak,Abs(y[i*Hop+j] *= amp));
            }
            for (int i = 0; i < hiss.Length; i++) y[i] = y[i]/peak + hiss[i];
            return Finish(y,room);
        }

        static readonly int[] Friction = {4300,3900,3000,4000,2700,3200,3300,1500,2100,1100,2300,600,1600,1900,1400};

        static short[] Finish(double[] y, double room)
        {
            // Sparse early reflections instead of a full impulse convolution.
            var high = new Pole(110);
            var low = new Pole(9000);
            var wall = new Pole(2600);
            var echo = new double[y.Length];
            var energy = new double[(y.Length+320)/640+1];
            double peak = 0;
            for (int i = 0; i < y.Length; i++)
            {
                echo[i] = wall.Low(y[i]);
                double x = y[i];
                if (i >= 301) x += room*1.7*echo[i-301];
                if (i >= 553) x -= room*1.3*echo[i-553];
                if (i >= 947) x += room*echo[i-947];
                if (i >= 1291) x += room*.7*echo[i-1291];
                if (i >= 2039) x -= room*.5*echo[i-2039];
                x = low.Low(x-high.Low(x));
                y[i] = x;
                peak = Max(peak,energy[(i+320)/640] += x*x);
            }
            double sum = 0;
            int count = 0;
            foreach (double e in energy)
                if (e > peak*.01) { sum += e; count++; }
            double scale = .13*Sqrt(640*count/Max(sum,1e-12));
            var pcm = new short[y.Length+4800];
            for (int i = 0; i < y.Length; i++)
                pcm[i+960] = (short)(32111*Tanh(y[i]*scale)*Min(1,i/160.0));
            return pcm;
        }
    }
}
