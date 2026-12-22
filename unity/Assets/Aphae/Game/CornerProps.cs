using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    // A floating ball, a heart and a handful of drops. Reuse the same pieces
    // for the background action and for clicks, even during a volley.
    internal sealed class CornerProps
    {
        readonly Transform _ball, _heart, _reply, _cloud;
        readonly Transform[] _drops = new Transform[18];
        Vector3 _splash, _start;
        float _at = -10;
        public Vector3 Ball => _ball.position;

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
            _cloud = Build.Group("Rain cloud", parent, Vector3.zero);
            _cloud.rotation = turn;
            for (int i = -1; i <= 1; i++)
                Build.Sphere(styles, _cloud, "Puff", new Vector3(.46f, i == 0 ? .49f : .33f, .3f),
                    new Vector3(i * .46f, i == 0 ? .14f : 0, 0), Palette.DarkGray, SurfaceKind.Glow);
            for (int i = 0; i < _drops.Length; i++)
                _drops[i] = Build.Sphere(styles, parent, "Spray", new Vector3(.105f, .18f, .105f),
                    Vector3.zero, i % 3 == 0 ? Palette.White : Palette.Blue, SurfaceKind.Glow).transform;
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
            _at = Time.time;
        }

        static Vector3 Arc(Vector3 a, Vector3 b, float t, float height) =>
            Vector3.Lerp(a, b, t) + Vector3.up * (4 * t * (1 - t) * height);

        public void Show(CornerMoment moment, AgentView first, AgentView second, float t, float elapsed)
        {
            var a = first.FocusPoint;
            var b = second.FocusPoint;
            var home = new Vector3(-6.8f + .48f * Mathf.Sin(elapsed * .5f), 1.36f + .1f * Mathf.Cos(elapsed * 2), -2.6f);
            bool party = moment == CornerMoment.Party;
            bool volley = moment == CornerMoment.Volley || party;
            bool play = moment == CornerMoment.Splash;
            bool sulk = moment == CornerMoment.Snub;
            _ball.localScale = Vector3.one * (party ? 2.6f : 1);
            _ball.rotation = Quaternion.Euler(0, 0, volley ? t * 200 : 22 * Mathf.Cos(elapsed));
            _ball.position = home;
            if (volley)
            {
                float phase = Mathf.PingPong(t, 1);
                var flying = Arc(a, b, phase, 1.4f) + Vector3.up * (party ? 2.6f : 1.74f);
                // After two returns it lands on somebody's head. Hold the
                // balancing act for late glances before it rolls back in.
                if (!party && t > 5)
                {
                    float tilt = Mathf.Sin((t - 5) * 4);
                    _ball.rotation = Quaternion.Euler(0, 0, 25 * tilt);
                    flying = b + new Vector3(.21f * tilt, 1.84f + .08f * tilt, 0);
                }
                _ball.position = Arc(home, flying, Mathf.Clamp01(Mathf.Min(t, CornerRhythm.Hold - t)), 1);
            }
            _heart.gameObject.SetActive(moment == CornerMoment.Crush);
            _reply.gameObject.SetActive(moment == CornerMoment.Crush && t > 1);
            _heart.position = a + Vector3.up * 2.28f;
            _reply.position = b + Vector3.up * 2.28f;
            _heart.localScale = Vector3.one * (.85f + .12f * Mathf.Sin(t * 6));
            _reply.localScale = Vector3.one * (.72f + .12f * Mathf.Sin(t * 6 - 1));
            _cloud.gameObject.SetActive(sulk && t > 1);
            _cloud.position = b + Vector3.up * 2.5f;
            float since = Time.time - _at;
            bool tap = since < 1.15f;
            for (int i = 0; i < _drops.Length; i++)
            {
                var drop = _drops[i];
                drop.gameObject.SetActive(play || sulk || tap || party);
                if (!drop.gameObject.activeSelf) continue;
                float angle = i * 2.4f;
                var side = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                if (tap)
                    drop.position = Arc(_splash, _splash + side * 1.6f, since / 1.15f, 1 + .6f * (i % 3));
                else if (sulk && t > 1)
                    drop.position = _cloud.position + side * .62f - Vector3.up * (.32f + Mathf.Repeat(t * 3 + i * .29f, 1.65f));
                else if (party)
                    drop.position = new Vector3(i - 8.5f, 6 - Mathf.Repeat(t * 3 + i * 1.61f, 6), .2f);
                else
                {
                    // Keep the spray connected to both swimmers. A tight
                    // cluster overhead reads as another rain cloud at 320px.
                    float u = Mathf.Repeat(i / (float)_drops.Length + Mathf.PingPong(t, 1), 1);
                    drop.position = Arc(a, b, u, 1.1f + i % 3 * .22f) + side * .21f + Vector3.up * .7f;
                }
            }
        }
    }
}
