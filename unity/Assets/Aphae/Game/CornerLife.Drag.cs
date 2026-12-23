using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    public sealed partial class CornerLife
    {
        readonly PlayableSetDefinition _set;
        readonly DropBeat[,] _lastAnswer;
        int _pressed = -1, _guest = -1, _host = -1;
        bool _held;
        Vector3 _cursor, _landing, _beside;
        float _age, _side;
        DropBeat _beat;
        bool Performing => _guest >= 0;
        const float Hold = 5f;

        Vector3 Centre(int i) => _cast[i].transform.position + Vector3.up;

        internal const float HitRadius = 1.24f;
        internal int CastCount => Mathf.Min(5, _cast.Length);
        internal Vector2 HitCentre(int i) => _camera.WorldToViewportPoint(Centre(i) + _reactions[i].Offset);

        int Person(Vector2 point, float radius, int except)
        {
            int found = -1;
            for (int i = 0; i < _cast.Length; i++)
            {
                if (i == except) continue;
                float d = Distance(point, Centre(i) + _reactions[i].Offset);
                if (d >= radius) continue;
                radius = d;
                found = i;
            }
            return found;
        }

        internal void Input(char action, Vector2 point, byte person)
        {
            // A menu or Space switch may have consumed the last release.
            if (_held && action is 'p' or 'x' or 'c')
            {
                _held = false;
                _guest = -1;
            }
            if (action is 'p' or 'x' or 'm' or 'd') CloseTalk();
            switch (action)
            {
                case 't':
                    if (!_held && _pressed >= 0) Ask();
                    break;
                case 'u':
                    _pressed = -1;
                    break;
                case 'q':
                    // A click can arrive just after the five-second timeout
                    // while the last offer frame is still on screen.
                    if (person != 0 && person == _offerId && (_choosing || _talker < 0))
                    {
                        _talker = _offer.Person;
                        _typing = true;
                        _choosing = false;
                        _caption = "";
                    }
                    break;
                case 'r':
                    if (_typing && person == _offerId)
                        SendQuestion((CornerTalk.Question)Mathf.RoundToInt(point.y * 255));
                    break;
                case 'a':
                    if (_choosing && person == ChoiceId) Answer(point.y > 0);
                    break;
                case 'p':
                    _pressed = person < _cast.Length ? person : -1;
                    break;
                case 'x':
                    _pressed = -1;
                    break;
                case 'c':
                    _pressed = -1;
                    Poke(point);
                    break;
                case 'm':
                case 'd':
                    if (_pressed < 0) return;
                    if (!_held)
                    {
                        _guest = _pressed;
                        _host = -1;
                        _held = true;
                        _age = 0;
                        _pokeAge = 10;
                        _reactions[_guest].Stop();
                        Exclaim(_guest, true);
                    }
                    // Leave space for the raised, turning guest as the pointer
                    // crosses the clear margins. Drop still uses the real point.
                    _cursor = _camera.ViewportToWorldPoint(new Vector3(
                        Mathf.Clamp(point.x, .135f, .865f), Mathf.Clamp(point.y, .10f, .77f), 14));
                    if (action == 'd') Drop(point);
                    break;
            }
        }

        void Drop(Vector2 point)
        {
            _pressed = -1;
            _held = false;
            _age = 0;
            var ray = _camera.ViewportPointToRay(point);
            new Plane(Vector3.up, Vector3.up).Raycast(ray, out float enter);
            _landing = ray.GetPoint(enter);
            var guest = _cast[_guest].Agent;
            _beat = CornerDrop.Place(_landing.x, _landing.z, guest.Id);
            _host = Person(point, 1.92f, _guest);
            // The lights above the wall and the strip below the deck
            // are in the window but outside the room. A person at the
            // back can still be targeted by their head.
            if (_host < 0 && (Mathf.Abs(_landing.x) > 9.4f || _landing.z > 5.55f || _landing.z < -6.1f))
            {
                _guest = -1;
                return;
            }
            _side = 0;
            string station = null;
            if (_host >= 0)
            {
                var host = _cast[_host].Agent;
                _reactions[_host].Stop();
                _beside = Centre(_host) + _reactions[_host].Offset;
                _side = _landing.x < _beside.x ? -1 : 1;
                if (_beside.x < -5.7f || _beside.x > 7.7f) _side = -Mathf.Sign(_beside.x);
                _landing = _beside + Vector3.right * (2.15f * _side);
                bool wet = CornerDrop.Water(_landing.x, _landing.z);
                _beat = CornerDrop.Answer(guest, host, _room.Sim.Clock.GameMinutes,
                    _lastAnswer[_guest, _host], wet);
                if (_beat == DropBeat.Dry)
                {
                    _host = -1;
                    _landing = new Vector3(1.65f, 1, Mathf.Clamp(_beside.z, -3, 1.8f));
                }
                else
                {
                    _lastAnswer[_guest, _host] = _lastAnswer[_host, _guest] = _beat;
                    if (_beat is DropBeat.Play or DropBeat.WaterBall)
                    {
                        _landing.x = Mathf.Clamp(_landing.x, -7.2f, .2f);
                        _landing.y = 1.1f;
                        _landing.z = Mathf.Clamp(_landing.z, -3.35f, 1.8f);
                        station = host.UsingObject?.Id == "ring_front" ? "ring_back" : "ring_front";
                    }
                }
            }
            else if (_beat == DropBeat.Rest)
            {
                station = _landing.x < 6 ? "lounger_left" : "lounger_right";
                _landing = new Vector3(station == "lounger_left" ? 4.25f : 7.72f, 1.45f, -1.35f);
                for (int i = 0; i < _cast.Length; i++)
                {
                    if (i == _guest || _cast[i].Agent.UsingObject?.Id != station) continue;
                    _host = i;
                    _beside = Centre(i);
                    _landing.z -= 1.9f;
                }
            }
            else if (_beat == DropBeat.Order)
            {
                station = "pool_bar";
                // The counter is solid. Serve on its near side.
                _landing = new Vector3(Mathf.Clamp(_landing.x, 3.1f, 6.2f), 1, 2.08f);
            }
            else if (_beat == DropBeat.Swim) station = _landing.x < -4.5f ? "ring_back" : "ring_front";
            else if (_beat == DropBeat.Dry) _landing.x = 1.42f;

            _room.Talk.Drop(_guest, _host, _beat);
            Vector2 Floor(Vector3 at) => _set.WorldXZToSim(-at.x, at.z);
            if (_beat == DropBeat.Rebuff)
                CornerDrop.SetDown(_room.Sim, _cast[_host].Agent, Floor(_beside - Vector3.right * (3 * _side)));
            var end = _beat == DropBeat.Leave ? _landing + Vector3.right * (3 * _side) : _landing;
            CornerDrop.SetDown(_room.Sim, guest, Floor(end), station);
            if (_beat is DropBeat.Swim or DropBeat.Play or DropBeat.WaterBall or DropBeat.Dry) _props.Splash(ray.GetPoint(enter));
        }

        void DirectDrop()
        {
            if (!Performing) return;
            var guest = _cast[_guest];
            if (_held)
            {
                var reaction = guest.Agent.Id switch
                {
                    "dave" => Gesture.Refuse, "emma" => Gesture.Reach, "alice" => Gesture.Wave,
                    "bob" => Gesture.Flinch, _ => Gesture.Bounce
                };
                Act(guest, reaction, guest.FocusPoint + Vector3.back, _age);
                return;
            }
            if (_age >= Hold) return;
            bool refuse = _beat is DropBeat.Rebuff or DropBeat.Leave;
            if (_host >= 0)
            {
                var host = _cast[_host];
                float face = refuse && _age > .8f ? -1 : 1;
                var toward = Vector3.right * (_side * face);
                bool reply = Mathf.Repeat(_age, 1.5f) > .75f;
                Gesture Answer(bool speaking) => _beat switch
                {
                    DropBeat.Chat => speaking ? Gesture.Wave : Gesture.Lean,
                    DropBeat.Dance => Gesture.Bounce,
                    DropBeat.Rally or DropBeat.WaterBall => speaking ? Gesture.Reach : Gesture.Bounce,
                    DropBeat.Rebuff or DropBeat.Leave => Gesture.Refuse,
                    _ => Gesture.Reach
                };
                Act(host, _beat == DropBeat.Rest ? Gesture.Flinch : Answer(reply),
                    host.FocusPoint + toward + Vector3.back * .6f, _age);
                Act(guest, Answer(!reply), guest.FocusPoint - toward + Vector3.back * .6f, _age);
            }
            else if (_beat != DropBeat.Rest || _age < .6f)
                Act(guest, _beat == DropBeat.Dry ? Gesture.Refuse :
                    _beat == DropBeat.Order ? Gesture.Reach : Gesture.Bounce, guest.FocusPoint + Vector3.back, _age);
        }

        void AnimateDrop(float delta)
        {
            if (!Performing) return;
            float t = _age;
            _age += delta;
            if (_held)
            {
                float wave = Mathf.Sin(6 * t);
                float roll = _cast[_guest].Agent.Id switch
                {
                    "emma" => 140 + 30 * wave, "dave" => 23 * Mathf.Sin(17 * t),
                    "bob" => -32 + 8 * wave, "alice" => 12 * wave, _ => 44 * wave
                };
                _reactions[_guest].Carry(_cursor + _camera.transform.up * (.76f + .14f * wave), roll, 1.18f);
                return;
            }
            float settle = Mathf.SmoothStep(0, 1, (t - Hold) / .85f);
            float escape = Mathf.SmoothStep(0, 1, (t - .68f) / 1.45f);
            Vector3 Walk(Vector3 start, float sign, string id, out float roll)
            {
                float step = escape * Mathf.PI;
                float hop = .32f * Mathf.Abs(Mathf.Sin(5 * step));
                roll = 0;
                switch (id)
                {
                    case "dave": roll = sign * 18 * Mathf.Sin(5 * step); break; // stomp
                    case "bob": roll = sign * 36 * Mathf.Sin(step); hop *= .35f; break; // skid
                    case "alice": hop = 1.2f * Mathf.Sin(step); break; // drift
                    case "emma": roll = sign * 360 * escape; hop += Mathf.Sin(step); break;
                    default: hop = .84f * Mathf.Abs(Mathf.Sin(3 * step)); break;
                }
                // At a side wall turn along it instead of leaving the frame.
                float x = Mathf.Clamp(start.x + sign * 2.8f, -7.2f, 9f);
                if (id == "dave" && CornerDrop.Water(x, start.z)) x = 1.55f;
                float turn = Mathf.Max(0, 2.8f - Mathf.Abs(x - start.x));
                return start + new Vector3((x - start.x) * escape, hop, (start.z > 0 ? -1 : 1) * turn * escape);
            }
            float guestRoll = 0, hostRoll = 0;
            var a = _beat == DropBeat.Leave ? Walk(_landing, _side, _cast[_guest].Agent.Id, out guestRoll) : _landing;
            var b = _beat == DropBeat.Rebuff ? Walk(_beside, -_side, _cast[_host].Agent.Id, out hostRoll) : _beside;
            if (_beat is DropBeat.Play or DropBeat.WaterBall or DropBeat.Swim)
                a.y += .16f * Mathf.Sin(5 * t);
            if (_beat == DropBeat.Dance)
            {
                guestRoll = 32 * Mathf.Sin(7 * t) * (1 - settle);
                hostRoll = -guestRoll;
                a.y += .75f * Mathf.Max(0, Mathf.Sin(7 * t)) * (1 - settle);
                b.y += .75f * Mathf.Max(0, -Mathf.Sin(7 * t)) * (1 - settle);
            }
            float fall = Mathf.Clamp01(t / .27f);
            a = Vector3.Lerp(_cursor + _camera.transform.up * .76f, a, fall * fall);
            // A staged landing can be across the water from the nearest
            // walkable tile. Mona hops the gap instead of skimming the pool.
            Vector3 ReturnToDeck(int i, Vector3 start)
            {
                var end = Centre(i);
                var at = Vector3.Lerp(start, end, settle);
                if (settle > 0 && settle < 1 && _cast[i].Agent.Id == "dave")
                {
                    float distance = Vector3.ProjectOnPlane(end - start, Vector3.up).magnitude;
                    at.y += Mathf.Min(2.5f, distance * .55f) * Mathf.Sin(Mathf.PI * settle);
                }
                return at;
            }
            a = ReturnToDeck(_guest, a);
            _reactions[_guest].Carry(a, guestRoll, 1 + .18f * (1 - fall) - .14f * Mathf.Max(0, 1 - Mathf.Abs(t - .31f) * 7));
            if (_host >= 0)
            {
                b = ReturnToDeck(_host, b);
                _reactions[_host].Carry(b, hostRoll, 1);
            }
            if (t < Hold) _props.Drop(_beat, a, b, t);
            if (settle >= 1) _guest = -1;
        }
    }
}
