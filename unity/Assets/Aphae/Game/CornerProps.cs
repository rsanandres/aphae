using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    // A floating ball, a heart and a handful of drops. Reuse the same pieces
    // for the background action and for clicks, even during a volley.
    internal sealed class CornerProps
    {
        readonly Transform _ball, _heart, _reply, _cloud, _cup, _secondCup, _bottle, _juice, _anger, _retort;
        readonly Transform[] _trail = new Transform[4];
        readonly Transform[] _drops = new Transform[30];
        readonly Transform[] _drips = new Transform[9];
        readonly Vector3 _dropSize, _puddleSize, _dripSize;
        Vector3 _splash, _start;
        double _at = -10;
        public Vector3 Ball => _ball.position;
        public Vector3 Cup => _cup.position;

        public CornerProps(StyleManager styles, Transform parent, Quaternion turn)
        {
            _ball = Build.Group("Beach ball", parent, Vector3.zero);
            void Stripe(float width, float height, Color color) =>
                Build.Sphere(styles, _ball, "Stripe", new Vector3(width, height, width),
                    Vector3.zero, color, SurfaceKind.Glow);
            Stripe(.56f, .62f, Palette.NoirRed);
            Stripe(.61f, .5f, Palette.White);
            Stripe(.63f, .29f, Palette.WarmYellow);
            _heart = Build.Group("Heart", parent, Vector3.zero);
            _heart.rotation = turn;
            for (int i = -1; i <= 1; i += 2)
                Build.Sphere(styles, _heart, "Lobe", Vector3.one * .39f,
                    new Vector3(i * .28f, .2f, 0), Palette.NoirRed, SurfaceKind.Glow);
            Build.Box(styles, _heart, "Point", new Vector3(.79f, .79f, .2f),
                Vector3.down * .11f, Palette.NoirRed, SurfaceKind.Glow).transform.localRotation = Quaternion.Euler(0, 0, 45);
            _reply = Object.Instantiate(_heart, parent);
            for (int i = 0; i < _trail.Length; i++)
                _trail[i] = Object.Instantiate(_heart, parent);
            _cup = Build.Group("Last orange fizz", parent, Vector3.zero);
            Build.Cylinder(styles, _cup, "Orange", .32f, .84f, Vector3.zero, Palette.Orange, .44f, SurfaceKind.Glow);
            Build.Cylinder(styles, _cup, "Rim", .48f, .12f, Vector3.up * .42f, Palette.White, kind: SurfaceKind.Glow);
            Build.Cylinder(styles, _cup, "Straw", .065f, .75f, new Vector3(.11f, .7f, 0),
                Palette.NoirRed, kind: SurfaceKind.Glow).transform.localRotation = Quaternion.Euler(0, 0, -22);
            Build.Sphere(styles, _cup, "Slice", new Vector3(.23f, .23f, .07f),
                new Vector3(-.3f, .5f, -.1f), Palette.WarmYellow, SurfaceKind.Glow);
            _secondCup = Object.Instantiate(_cup, parent);
            _bottle = Build.Group("Mint soda", parent, Vector3.zero);
            Build.Sphere(styles, _bottle, "Belly", new Vector3(.55f, .62f, .55f),
                Vector3.zero, Palette.PixelMint, SurfaceKind.Glow);
            Build.Cylinder(styles, _bottle, "Neck", .23f, .74f, Vector3.up * .64f, Palette.PixelMint, kind: SurfaceKind.Glow);
            Build.Cylinder(styles, _bottle, "Lip", .28f, .14f, Vector3.up, Palette.White, kind: SurfaceKind.Glow);
            Build.Cylinder(styles, _bottle, "Label", .56f, .32f, Vector3.zero, Palette.Purple, kind: SurfaceKind.Glow);
            _juice = Build.Sphere(styles, parent, "Spill", new Vector3(1.2f, .06f, .83f),
                Vector3.zero, Palette.PixelMint, SurfaceKind.Glow).transform;
            for (int i = 0; i < _drips.Length; i++)
                _drips[i] = Build.Sphere(styles, parent, "Drip", new Vector3(.13f, .22f, .13f),
                    Vector3.zero, i % 2 == 0 ? Palette.White : Palette.PixelMint, SurfaceKind.Glow).transform;
            _anger = Build.Group("Temper", parent, Vector3.zero);
            _anger.rotation = turn;
            for (int i = -1; i <= 1; i++)
                Build.Box(styles, _anger, "Flare", new Vector3(.19f, .74f, .12f),
                    Vector3.right * (.46f * i), Palette.NoirRed, SurfaceKind.Glow).transform.localRotation =
                    Quaternion.Euler(0, 0, -33 * i);
            _retort = Object.Instantiate(_anger, parent);

            _cloud = Build.Group("Rain cloud", parent, Vector3.zero);
            _cloud.rotation = turn;
            for (int i = -1; i <= 1; i++)
                Build.Sphere(styles, _cloud, "Puff", new Vector3(.46f, i == 0 ? .49f : .33f, .3f),
                    new Vector3(i * .46f, i == 0 ? .14f : 0, 0), Palette.DarkGray, SurfaceKind.Glow);
            for (int i = 0; i < _drops.Length; i++)
                _drops[i] = Build.Sphere(styles, parent, "Spray", new Vector3(.105f, .18f, .105f),
                    Vector3.zero, i % 3 == 0 ? Palette.White : Palette.Blue, SurfaceKind.Glow).transform;
            _dropSize = _drops[0].localScale;
            _puddleSize = _juice.localScale;
            _dripSize = _drips[0].localScale;
        }

        public void PickUp() => _start = Ball;

        public void Lob(AgentView to, float time, bool refuse)
        {
            float t = time / 2.5f;
            var catchAt = to.FocusPoint + Vector3.up * 1.7f;
            if (refuse) catchAt = Vector3.Lerp(_start, catchAt, .63f);
            _ball.position = Arc(t < .5f ? _start : Ball, catchAt, 1 - Mathf.Abs(t * 2 - 1), refuse ? .8f : 2);
        }

        public void Splash(Vector3 position)
        {
            _splash = position;
            _at = Time.timeAsDouble;
        }

        static Vector3 Arc(Vector3 a, Vector3 b, float t, float height) =>
            Vector3.Lerp(a, b, t) + Vector3.up * (4 * t * (1 - t) * height);

        // Called after Show has put away the previous frame's props.
        public void Drop(DropBeat beat, Vector3 a, Vector3 b, float t)
        {
            if (t < .25f) return;
            bool toast = beat == DropBeat.Toast;
            if (toast || beat == DropBeat.Order)
            {
                float clink = Mathf.PingPong(t * 1.4f, 1);
                var lift = Vector3.up * (.55f + clink * .64f) + Vector3.back * .85f;
                void Raise(Transform cup, Vector3 from, Vector3 to)
                {
                    cup.gameObject.SetActive(true);
                    cup.localScale = Vector3.one * .85f;
                    cup.position = Vector3.Lerp(from, to, .13f + .2f * clink) + lift;
                    cup.rotation = Quaternion.Euler(0, 0, Mathf.Sign(from.x - to.x) * 18 * clink);
                }
                Raise(_cup, a, toast ? b : a + Vector3.right * 2);
                if (toast) Raise(_secondCup, b, a);
            }
            if (beat is DropBeat.Rebuff or DropBeat.Leave or DropBeat.Dry)
            {
                _anger.localScale = Vector3.one;
                _anger.gameObject.SetActive(true);
                _anger.position = (beat == DropBeat.Rebuff ? b : a) + Vector3.up * 2 +
                    Vector3.right * (.15f * Mathf.Sin(14 * t));
            }
            if (beat is DropBeat.Rally or DropBeat.WaterBall)
            {
                float across = Mathf.PingPong((t - .25f) / .75f, 1);
                _ball.position = Arc(a, b, across, 1.45f) + Vector3.up * 1.25f + Vector3.back * .5f;
                _ball.rotation = Quaternion.Euler(0, 0, 220 * t);
            }
            if (beat == DropBeat.Play && t > 1 && t < 3)
                ThrowWater(a, b, t - 1, CornerMoment.Splash);
        }

        void ThrowWater(Vector3 a, Vector3 b, float t, CornerMoment moment)
        {
            for (int i = 0; i < _drops.Length; i++)
            {
                bool second = i % 2 == 1 && moment != CornerMoment.Snub;
                float u = CornerRhythm.ThrowProgress(t, i / (float)(_drops.Length - 1), second);
                var drop = _drops[i];
                drop.localScale = _dropSize;
                drop.gameObject.SetActive(u >= 0 && u < 1);
                if (!drop.gameObject.activeSelf) continue;
                if (second && moment == CornerMoment.Splash) u = 1 - u;
                float height = moment == CornerMoment.Drench ? 1.9f : 1.1f;
                drop.position = Arc(a, b, u, height + i % 3 * .22f) + Vector3.up * .65f;
            }
        }

        public void Show(CornerMoment moment, AgentView first, AgentView second, float t, float elapsed, Camera camera, float result)
        {
            var a = first.FocusPoint;
            var b = second.FocusPoint;
            var home = new Vector3(-6.8f + .48f * Mathf.Sin(elapsed * .5f), 1.36f + .1f * Mathf.Cos(elapsed * 2), -2.6f);
            bool party = moment == CornerMoment.Party;
            bool volley = moment == CornerMoment.Volley || party;
            bool play = moment == CornerMoment.Splash;
            bool sulk = moment == CornerMoment.Snub;
            _ball.localScale = Vector3.one;
            _ball.rotation = Quaternion.Euler(0, 0, volley ? Mathf.Min(t, 6) * 200 : 22 * Mathf.Cos(elapsed));
            _ball.position = home;
            if (volley)
            {
                float phase = Mathf.PingPong(t, 1);
                var flying = Arc(a, b, phase, 1.4f) + Vector3.up * (party ? 2.6f : 1.74f);
                // The volley lands on a head. The party leaves a giant beach ball.
                if (!party && t > 5)
                {
                    float tilt = Mathf.Sin((t - 5) * 4) * Mathf.Clamp01(6 - t);
                    _ball.rotation = Quaternion.Euler(0, 0, 25 * tilt);
                    flying = b + new Vector3(.21f * tilt, 1.84f + .08f * tilt, 0);
                }
                // The high stool puts the top of a toss beyond the camera.
                // Keep the whole ball in view, including its larger party size.
                float flight = Mathf.Min(Mathf.Clamp01(t), party ? Mathf.Clamp01(CornerRhythm.BallSeconds - t) : result);
                if (party) _ball.localScale = Vector3.one * Mathf.Lerp(1, 2.6f, Mathf.Min(t, result));
                var position = Arc(home, flying, flight, 1);
                var local = camera.transform.InverseTransformPoint(position);
                float radius = .63f * _ball.localScale.x + .08f;
                float side = camera.orthographicSize * camera.aspect - radius;
                local.x = Mathf.Clamp(local.x, -side, side);
                local.y = Mathf.Min(local.y, camera.orthographicSize - radius);
                _ball.position = camera.transform.TransformPoint(local);
            }
            bool hearts = moment == CornerMoment.Crush;
            _heart.gameObject.SetActive(hearts);
            _reply.gameObject.SetActive(hearts && t > 1);
            _heart.position = a + Vector3.up * 2.38f;
            _reply.position = b + Vector3.up * 2.38f;
            float pulse = Mathf.Clamp01(4 - t);
            _heart.localScale = _reply.localScale = Vector3.one * result * (.73f + .12f * pulse * Mathf.Sin(t * 6));
            for (int i = 0; i < _trail.Length; i++)
            {
                var link = _trail[i];
                link.gameObject.SetActive(hearts && pulse > 0);
                link.localScale = Vector3.one * (.34f * pulse);
                if (hearts) link.position = Arc(_heart.position, _reply.position,
                    Mathf.Repeat((i + t * 1.5f) / _trail.Length, 1), .57f);
            }

            bool spill = moment == CornerMoment.Spill;
            bool feud = moment == CornerMoment.LastDrink;
            bool wake = moment == CornerMoment.Drench;
            _cloud.gameObject.SetActive((sulk || moment == CornerMoment.TurnAway) && t > 1);
            _cloud.position = b + Vector3.up * 2.7f;
            _cloud.localScale = Vector3.one * result;
            float shake = Mathf.Clamp01(3 - t);
            float marks = feud ? Mathf.Clamp01(4 - t) : shake;
            _anger.localScale = _retort.localScale = Vector3.one * marks;
            _anger.gameObject.SetActive((sulk || feud || wake || spill) && t > 1 && marks > 0);
            _anger.position = b + Vector3.up * (sulk ? 1.9f : 2.45f) + Vector3.right * (.16f * Mathf.Sin(t * 12));
            _retort.gameObject.SetActive(feud && t > 1 && marks > 0);
            _cup.gameObject.SetActive(feud);
            _secondCup.gameObject.SetActive(false);
            _bottle.gameObject.SetActive(spill);
            _juice.gameObject.SetActive(spill && t > 1);
            foreach (var drip in _drips) drip.gameObject.SetActive(spill && t > 1 && shake > 0);
            if (feud)
            {
                _retort.position = a + Vector3.up * 2.45f - Vector3.right * (.16f * Mathf.Sin(t * 12));
                _cup.localScale = Vector3.one * result;
                var tug = Vector3.Lerp(a, b, .5f + .18f * Mathf.Sin(t * 4)) + Vector3.up * .83f + Vector3.back * .79f;
                _cup.position = Vector3.Lerp(tug, b + Vector3.up * .64f + Vector3.back * 1.1f, 1 - marks);
                _cup.rotation = Quaternion.identity;
            }
            if (spill)
            {
                // The bottle catches on their head. Keep the overturned bottle
                // visible even when the puddle runs behind a sunbed.
                float side = b.x > 0 ? -1 : 1;
                _bottle.localScale = Vector3.one * (1.1f * result);
                _juice.localScale = _puddleSize * result;
                _juice.position = new Vector3(b.x + side, Mathf.Max(.12f, b.y - .64f), b.z - .8f);
                var hat = b + new Vector3(side * .56f, 2.5f, -.44f);
                _bottle.position = Arc(a + Vector3.up, hat, Mathf.Clamp01(t / CornerRhythm.BottleLanding), 2);
                float wobble = 8 * Mathf.Sin(t * 5) * Mathf.Clamp01(2 - t);
                _bottle.rotation = Quaternion.Euler(0, 0, side * (510 + wobble) * Mathf.Min(t, 1));
                for (int i = 0; i < _drips.Length; i++)
                {
                    _drips[i].localScale = _dripSize * shake;
                    _drips[i].position = hat + new Vector3(side * (.28f + .2f * (i % 3)),
                        -.4f - Mathf.Repeat(t * 2.5f + i * .81f, 2.3f), -.2f);
                }
            }
            float since = (float)(Time.timeAsDouble - _at);
            bool tap = since < 1.15f;
            if (!tap && (((play || wake) && t < 1.9f) || (sulk && t < 1)))
            {
                ThrowWater(a, b, t, moment);
                return;
            }
            for (int i = 0; i < _drops.Length; i++)
            {
                var drop = _drops[i];
                // Leave beads on the wet guest. Rain and party spray taper out.
                bool wet = (sulk || wake || play) && i < 6;
                float size = tap ? 1 : wet ? 1.15f * result : sulk ? shake :
                    party ? Mathf.Clamp01(CornerRhythm.BallSeconds - t) : 0;
                drop.gameObject.SetActive(size > 0);
                if (!drop.gameObject.activeSelf) continue;
                drop.localScale = _dropSize * size;
                float angle = i * 2.4f;
                var side = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                if (tap)
                    drop.position = Arc(_splash, _splash + side * 1.6f, since / 1.15f, 1 + .6f * (i % 3));
                else if (wet)
                    drop.position = b + new Vector3((i % 2 == 0 ? -1 : 1) * (.43f + .07f * (i / 2)),
                        1.55f - .37f * (i / 2), -.55f);
                else if (sulk)
                    drop.position = _cloud.position + side * .62f - Vector3.up * (.32f + Mathf.Repeat(t * 3 + i * .29f, 1.65f));
                else if (party)
                    drop.position = new Vector3((i - 14.5f) * .63f, 6 - Mathf.Repeat(t * 3 + i * 1.61f, 6), .2f);
            }
        }
    }
}
