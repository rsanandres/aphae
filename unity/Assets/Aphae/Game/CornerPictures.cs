using System;
using System.IO;
using System.Security.Cryptography;
using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    // Only public, completed actions have a caption. Never persist words from the sim.
    public enum PictureKind : byte
    {
        Splash, Snub, Volley, Hearts, Party, Drench, Drink, Spill, Turn, WalkOff, Truce
    }

    public sealed class CornerPicture
    {
        public const int Width = 192, Height = 144, Bytes = Width * Height * 4;
        public readonly PictureKind Kind;
        public readonly int A, B;
        public readonly byte[] Pixels;

        public CornerPicture(PictureKind kind, int a, int b, byte[] pixels)
        {
            Kind = kind;
            A = a;
            B = b;
            Pixels = pixels;
        }

        public bool Includes(int i) => Kind == PictureKind.Party || i == A || i == B;

        public string Line(Simulation sim)
        {
            string a = CastNames.Of(sim.Agents[A]), b = CastNames.Of(sim.Agents[B]);
            return Kind switch
            {
                PictureKind.Splash => $"{a} splashed {b}.",
                PictureKind.Snub => $"{b} hated {a}’s splash.",
                PictureKind.Volley => $"{a} landed one on {b}’s head.",
                PictureKind.Hearts => $"{a} and {b} leaned in.",
                PictureKind.Party => "Everyone joined the party.",
                PictureKind.Drench => $"{a} soaked {b} on the lounger.",
                PictureKind.Drink => $"{a} fought {b} for the last drink.",
                PictureKind.Spill => $"{a} spilled soda on {b}.",
                PictureKind.Turn => $"{b} turned away from {a}.",
                PictureKind.WalkOff => $"{b} walked away from {a}.",
                PictureKind.Truce => $"{a} and {b} got talking again.",
                _ => ""
            };
        }
    }

    // Hang the first good frame right away. Thereafter choose
    // among the whole day's outcomes, even across several short launches.
    public sealed class CornerPictures
    {
        public const float SplashStart = .4f; // first throw is between both swimmers
        const int Kinds = (int)PictureKind.Truce + 1;
        readonly byte[] _recent = new byte[Kinds];
        int _day, _score;
        CornerPicture _best;
        bool _dirty;
        public CornerPicture Front { get; private set; }
        public CornerPicture Back { get; private set; }

        public void StartDay(int day)
        {
            if (day <= _day) return;
            _day = day;
            if (_best == null) return;
            Hang(_best);
            _best = null;
            _score = 0;
        }

        void Hang(CornerPicture shot)
        {
            Back = Front;
            Front = shot;
            for (int i = 0; i < Kinds; i++)
                if (_recent[i] > 0) _recent[i]--;
            _recent[(int)shot.Kind] = 6;
            _dirty = true;
        }

        // The right-hand peg is over the bar. Use the real approach and
        // drinking pose, never a nearest-free point across the blocked pool.
        public const float PegX = 4.81f;
        public static OfficeObject VisitSpot(Simulation sim, AgentSim who)
        {
            foreach (var spot in sim.Office.Objects)
            {
                if (spot.Id != "pool_bar" || !spot.IsAvailable || !spot.Suits(who)) continue;
                foreach (var other in sim.Agents)
                    if (other.TargetObject == spot) return null;
                return spot;
            }
            return null;
        }

        public static bool Ready(PictureKind kind, float age, bool visible, bool held, bool privateScene)
        {
            float landed = kind switch
            {
                PictureKind.Splash => SplashStart,
                PictureKind.Drench or PictureKind.Snub => 1.25f,
                PictureKind.Volley => 5.4f,
                PictureKind.WalkOff => 2.35f,
                PictureKind.Truce => .8f,
                _ => 1.9f
            };
            float end = kind switch
            {
                PictureKind.Splash => .83f, // the first drops of the throw back
                PictureKind.Drench => 1.65f,
                PictureKind.Party => CornerRhythm.BallSeconds,
                _ => landed + .75f
            };
            return visible && !held && !privateScene && age >= landed && age < end;
        }

        public void Consider(PictureKind kind, int a, int b, int framing, Func<byte[]> crop)
        {
            // A returned conversation after a falling-out outweighs a routine
            // volley. Rare refusals and the five-person party get extra weight.
            int weight = kind switch
            {
                PictureKind.Truce => 26,
                PictureKind.Snub or PictureKind.WalkOff => 23,
                PictureKind.Turn => 21,
                PictureKind.Party => 19,
                PictureKind.Drench => 16,
                PictureKind.Hearts => 14,
                _ => 10
            };
            int score = weight + framing - 4 * _recent[(int)kind];
            if (Front != null && Front.Includes(a) && Front.Includes(b)) score -= 3;
            if (Front != null && score <= _score) return;
            var shot = new CornerPicture(kind, a, b, crop());
            if (Front == null) Hang(shot);
            else
            {
                _score = score;
                _best = shot;
                _dirty = true;
            }
        }

        // Independent, bounded sidecar. A truncated or damaged print must
        // never divert the room to its backup. No image decoder or file sizes
        // supplied by the file. At most three 192 x 144 RGBA frames plus 64 bytes.
        public const int Limit = 3 * CornerPicture.Bytes + 64;
        const string Name = "corner.pictures";

        public static CornerPictures Open(string folder, Simulation sim)
        {
            if (folder == null) return new CornerPictures();
            try
            {
                string path = Path.Combine(folder, Name);
                if (!File.Exists(path)) return new CornerPictures();
                using var stream = File.OpenRead(path);
                if (stream.Length < 32 || stream.Length > Limit) throw new InvalidDataException();
                using var file = new BinaryReader(stream);
                byte[] body = file.ReadBytes((int)stream.Length - 32);
                using var sha = SHA256.Create();
                foreach (byte value in sha.ComputeHash(body))
                    if (file.ReadByte() != value) throw new InvalidDataException();
                using var reader = new BinaryReader(new MemoryStream(body));
                if (reader.ReadInt32() != sim.Seed) return new CornerPictures();
                var album = new CornerPictures { _day = reader.ReadInt32(), _score = reader.ReadByte() };
                for (int i = 0; i < Kinds; i++) album._recent[i] = reader.ReadByte();
                CornerPicture Read()
                {
                    int kind = reader.ReadByte();
                    if (kind == 255) return null;
                    int a = reader.ReadByte(), b = reader.ReadByte();
                    var pixels = reader.ReadBytes(CornerPicture.Bytes);
                    if (kind >= Kinds || a >= sim.Agents.Count || b >= sim.Agents.Count || a == b ||
                        pixels.Length != CornerPicture.Bytes) throw new InvalidDataException();
                    return new CornerPicture((PictureKind)kind, a, b, pixels);
                }
                album.Front = Read();
                album.Back = Read();
                album._best = Read();
                return album;
            }
            catch (Exception ex) { Debug.LogWarning("Skipped corner pictures. " + ex.Message); }
            return new CornerPictures();
        }

        public void Save(string folder, Simulation sim)
        {
            if (!_dirty || folder == null) return;
            try
            {
                using var body = new MemoryStream();
                using var writer = new BinaryWriter(body);
                writer.Write(sim.Seed);
                writer.Write(_day);
                writer.Write((byte)_score);
                writer.Write(_recent);
                void Write(CornerPicture shot)
                {
                    if (shot == null) { writer.Write((byte)255); return; }
                    writer.Write((byte)shot.Kind);
                    writer.Write((byte)shot.A);
                    writer.Write((byte)shot.B);
                    writer.Write(shot.Pixels);
                }
                Write(Front);
                Write(Back);
                Write(_best);
                using var sha = SHA256.Create();
                writer.Write(sha.ComputeHash(body.GetBuffer(), 0, (int)body.Length));
                string path = Path.Combine(folder, Name);
                File.WriteAllBytes(path + ".new", body.ToArray());
                if (File.Exists(path)) File.Replace(path + ".new", path, null);
                else File.Move(path + ".new", path);
                _dirty = false;
            }
            catch (Exception ex) { Debug.LogWarning("Could not save corner pictures. " + ex.Message); }
        }
    }
}
