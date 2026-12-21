using System.Collections.Generic;
using System.Linq;
using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    // Operate only on the playable room instance. The gallery keeps its full-size display furniture.
    internal sealed class ArcadeProps
    {
        sealed class Cabinet
        {
            public readonly Transform Stick, Button;
            readonly Transform _shaft;
            readonly Vector3 _stick, _button, _shaftCentre;
            readonly Quaternion _upright;

            public Cabinet(Transform group)
            {
                // Lower the deck to the cast's elbows, keeping the buttons and ball round.
                foreach (Transform part in group)
                {
                    string name = part.name.Split('.')[0];
                    if (name == "Shell") Shorten(part, .8f);
                    else if (name == "Coin slot") Shorten(part, .5f);
                    else part.position += Vector3.down * (name switch
                    {
                        "Insert" => .45f, "Header" => .65f,
                        "Screen" or "Sound wave" => .77f, _ => .89f
                    });
                }
                var parts = group.Cast<Transform>();
                Stick = parts.First(t => t.name.StartsWith("Globe"));
                _shaft = parts.First(t => t.name.StartsWith("Tube"));
                Button = parts.First(t => t.name.StartsWith("Button"));
                _stick = Stick.position;
                _button = Button.position;
                _shaftCentre = _shaft.position;
                _upright = _shaft.rotation;
            }

            public void Play(float time)
            {
                var tilt = Quaternion.AngleAxis(22 * Mathf.Sin(time * 7), Vector3.forward);
                Vector3 pivot = _stick - Vector3.up * .29f;
                Stick.position = pivot + tilt * (_stick - pivot);
                _shaft.SetPositionAndRotation(pivot + tilt * (_shaftCentre - pivot), tilt * _upright);
                Button.position = _button - Vector3.up * (.045f * Mathf.Max(0, Mathf.Sin(time * 12)));
            }
        }

        static void Shorten(Transform part, float fraction)
        {
            Vector3 scale = part.localScale;
            scale.y *= fraction;
            part.localScale = scale;
            Vector3 at = part.position;
            at.y *= fraction;
            part.position = at;
        }

        readonly List<Cabinet> _cabinets = new();
        readonly Transform _table, _puck;
        readonly Transform[] _grips, _paddles;
        int _frame = -1;
        public Vector3 Puck => _puck.position;

        public ArcadeProps(Transform room)
        {
            var parts = room.GetComponentsInChildren<Transform>();
            foreach (var part in parts)
                if (part.name.StartsWith("Joystick panel"))
                    _cabinets.Add(new Cabinet(part.parent));
            _table = parts.First(t => t.name == "Air hockey");
            foreach (Transform part in _table)
            {
                if (part.name.StartsWith("Base")) Shorten(part, .55f / 1.42f);
                else part.position += Vector3.down * .87f;
                // Leave space between Boo's sheet and the end rail, without narrowing the paddles.
                if (part.name == "Ice" || part.name.StartsWith("Rail"))
                    part.localScale = Vector3.Scale(part.localScale, new Vector3(.94f, 1, 1));
                if (part.name.StartsWith("Bumper"))
                    part.localPosition = Vector3.Scale(part.localPosition, new Vector3(.94f, 1, 1));
            }
            _puck = _table.Find("Puck");
            _grips = new[] { _table.Find("Grip"), _table.Find("Grip.001") };
            _paddles = new[] { _table.Find("Paddle"), _table.Find("Paddle.001") };
            Rally(0, false);
        }

        Cabinet Nearest(float x)
        {
            Cabinet nearest = _cabinets[0];
            foreach (var c in _cabinets)
                if (Mathf.Abs(c.Stick.parent.position.x - x) < Mathf.Abs(nearest.Stick.parent.position.x - x))
                    nearest = c;
            return nearest;
        }

        // Sample both ends together, even if one view updates before the other.
        public void Sample(Simulation sim)
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;
            foreach (var c in _cabinets) c.Play(0);
            AgentSim left = null, right = null;
            foreach (var agent in sim.Agents)
            {
                var station = agent.UsingObject;
                if (station == null) continue;
                if (station.Id == "air_hockey_left") left = agent;
                if (station.Id == "air_hockey_right") right = agent;
            }
            bool playing = left != null && right != null && !sim.Activities.IsWaiting(left) && !sim.Activities.IsWaiting(right);
            Rally(playing ? Mathf.Min(left.InteractTimer, right.InteractTimer) : 0, playing);
        }

        public void Controls(float x, float time, out Vector3 stick, out Vector3 button)
        {
            var c = Nearest(x);
            c.Play(time);
            stick = c.Stick.position;
            button = c.Button.position;
        }

        public Vector3 Grip(float x) => _grips[x < _table.position.x ? 0 : 1].position;

        void Rally(float time, bool playing)
        {
            // A straight shot, then a bank off alternate rails. One flight lasts .8 game minutes.
            const float contact = 1.86f, radii = .275f + .19f, rail = 1.18f;
            float flight = time / .8f;
            int shot = Mathf.FloorToInt(flight);
            float u = flight - shot;
            float sign = shot % 2 == 0 ? -1 : 1;
            float lane = .43f * Mathf.Cos(flight * Mathf.PI);
            float x = sign * (contact - radii) * (1 - 2 * u);
            float z = shot % 2 == 0 ? Mathf.Lerp(.43f, -.43f, u)
                : Mathf.Lerp(-.43f, .43f, u) + (shot % 4 == 1 ? rail : -rail) * (1 - Mathf.Abs(2 * u - 1));
            Vector3 centre = _table.position;
            _puck.position = centre + new Vector3(playing ? x : 0, .70f, playing ? z : 0);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                float hit = playing ? Mathf.Max(0, 1 - Mathf.Abs((side == sign ? u : 1 - u) * 4)) : 0;
                float track = playing ? Mathf.Lerp(-side * .43f, lane, .56f) : -side * .43f;
                Vector3 at = centre + new Vector3(side * (2.025f - .165f * hit), .73f, track);
                _paddles[i].position = at;
                _grips[i].position = at + Vector3.up * .17f;
            }
        }
    }
}
