using System;
using Aphae.Core;
using UnityEngine;
using static Aphae.Game.PictureKind;

namespace Aphae.Game
{
    public sealed partial class CornerLife
    {
        readonly CornerPictures _pictures;
        CornerPicture _sent;
        float _privateFor, _truceAge = 10, _visitIn = 180, _look;
        int _truceA, _truceB, _visitor = -1, _nextVisitor;
        bool _taken;
        OfficeObject _destination;

        void MadeUp(int a, int b)
        {
            if (Performing || _room.Moment != CornerMoment.None || _talker >= 0) return;
            _truceA = a;
            _truceB = b;
            _truceAge = 0;
            _taken = false;
        }

        bool Uneasy(CornerPicture photo, int i)
        {
            var who = _cast[i].Agent;
            if (photo.Kind == Party)
                return (_cast[i].Visual as VelvetCharacter)?.Mood is VelvetMood.Annoyed or VelvetMood.Sad;
            var other = _cast[photo.A == i ? photo.B : photo.A].Agent;
            return _room.AtOdds(who, other) ||
                who.Memories.FeelingAbout(other.Id, _room.Sim.Clock.GameMinutes) <= -SocialMemory.Threshold ||
                who.Relationships.All.TryGetValue(other.Name, out var tie) && tie.Affinity < -5;
        }

        void LookAtPicture(float delta)
        {
            _privateFor -= delta;
            _truceAge += delta;
            if (Performing || _talker >= 0 || _room.Moment != CornerMoment.None || _pokeAge < 2.5f)
            {
                _truceAge = 10;
                _visitor = -1;
                return;
            }
            if (_truceAge < 3)
            {
                var a = _cast[_truceA];
                var b = _cast[_truceB];
                if (a.Agent.State == AgentState.Walking || b.Agent.State == AgentState.Walking ||
                    a.Agent.TalkingTo != null || b.Agent.TalkingTo != null || _room.AtOdds(a.Agent, b.Agent))
                { _truceAge = 10; return; }
                Act(a, Gesture.Wave, b.FocusPoint, _truceAge);
                Act(b, Gesture.Wave, a.FocusPoint, _truceAge);
                return;
            }
            var photo = _pictures.Front;
            if (photo == null) return;
            if (_visitor < 0)
            {
                _visitIn -= delta;
                if (_visitIn > 0) return;
                for (int j = 0; j < CastCount; j++)
                {
                    int i = (_nextVisitor + j) % CastCount;
                    var who = _cast[i].Agent;
                    if (!photo.Includes(i) || !who.CanThink || who.OffTheFloor ||
                        who.Needs.Get(who.Needs.MostUrgent()) < 45) continue;
                    _destination = CornerPictures.VisitSpot(_room.Sim, who);
                    if (_destination == null) break;
                    who.Execute(Decision.GoTo(_destination));
                    _visitor = i;
                    _nextVisitor = (i + 1) % CastCount;
                    _look = 0;
                    _visitIn = 420 + 73 * i;
                    return;
                }
                _visitIn = 3;
                return;
            }
            var view = _cast[_visitor];
            if (view.Agent.State == AgentState.Walking) return;
            if (view.Agent.UsingObject != _destination ||
                !photo.Includes(_visitor) || (_look += delta) > 3)
            { _visitor = -1; return; }
            var face = new Vector3(CornerPictures.PegX, 3.35f, 5.1f);
            bool wary = Uneasy(photo, _visitor);
            Act(view, _look < 1 ? Gesture.Reach : wary ? Gesture.Refuse : Gesture.Wave,
                wary && _look > 2 ? view.FocusPoint + Vector3.back : face, _look);
        }

        // Read only the renderer's own premultiplied frame, before AppKit adds
        // speech, the hanging print or anything from the desktop.
        internal void Photograph(byte[] frame, bool visible)
        {
            PictureKind kind;
            int a = _room.Time.first, b = _room.Time.second;
            float age = _room.Time.age;
            if (Performing)
            {
                if (_host < 0 || _beat is not (DropBeat.Leave or DropBeat.Rebuff)) return;
                kind = WalkOff;
                age = _age;
                a = _beat == DropBeat.Leave ? _host : _guest;
                b = a == _guest ? _host : _guest;
            }
            else if (_truceAge < 3)
            {
                kind = Truce;
                a = _truceA;
                b = _truceB;
                age = _truceAge;
            }
            else
            {
                switch (_room.Moment)
                {
                    case CornerMoment.Splash: kind = Splash; break;
                    case CornerMoment.Snub: kind = Snub; break;
                    case CornerMoment.Volley: kind = Volley; break;
                    case CornerMoment.Crush: kind = Hearts; break;
                    case CornerMoment.Party: kind = Party; break;
                    case CornerMoment.Drench: kind = Drench; break;
                    case CornerMoment.LastDrink: kind = Drink; break;
                    case CornerMoment.Spill: kind = Spill; break;
                    case CornerMoment.TurnAway: kind = Turn; break;
                    default: _taken = false; return;
                }
            }
            if (age < .7f) _taken = false;
            if (_taken || _talker >= 0 || _pokeAge < 2.5f ||
                !CornerPictures.Ready(kind, age, visible, _held, _privateFor > 0)) return;
            foreach (var view in _cast)
                if (view.Agent.UsingObject?.Type == OfficeObject.ConfessionBooth) return;
            foreach (var reaction in _reactions)
                if (reaction.Active) return;
            _taken = Frame(frame, kind, a, b);
        }

        bool Frame(byte[] frame, PictureKind kind, int a, int b)
        {
            var area = new Vector2(640, 400);
            Vector2 Point(int i) => Vector2.Scale(HitCentre(i), area);
            var lo = Vector2.Min(Point(a), Point(b));
            var hi = Vector2.Max(Point(a), Point(b));
            if (kind == Party)
            {
                // The ball has a 50-pixel radius at full size. Wait for
                // it to clear every head and for the guests to face us.
                var ball = Vector2.Scale(_camera.WorldToViewportPoint(_props.Ball), area);
                for (int i = 0; i < CastCount; i++)
                {
                    var head = Point(i) + Vector2.up * 18;
                    if (_cast[i].transform.forward.z > 0 || Vector2.Distance(head, ball) < 83) return false;
                    for (int j = 0; j < i; j++)
                        if (Vector2.Distance(Point(i), Point(j)) < 62) return false;
                    lo = Vector2.Min(lo, Point(i));
                    hi = Vector2.Max(hi, Point(i));
                }
            }
            float span = Mathf.Max(hi.x - lo.x + 96, (hi.y - lo.y + 132) * 4 / 3);
            span = Mathf.Min(span, 640);
            float height = span * .75f;
            float left = Mathf.Clamp((lo.x + hi.x - span) / 2, 0, 640 - span);
            float bottom = height >= 400 ? (400 - height) / 2 :
                Mathf.Clamp((lo.y + hi.y - height) / 2 + 23, 0, 400 - height);
            // Keep faces separate. A bystander's head can hide the whole
            // exchange at thumbnail size. The party needs the wide shot.
            int quality = Mathf.RoundToInt(6 - span / 60);
            if (kind != Party)
            {
                // A throw from the far ring to the right lounger can span
                // almost the whole pool. Keep both ends of the water arc.
                if ((span > 405 && kind != Drench) || (hi - lo).magnitude < 42) return false;
                for (int i = 0; i < CastCount; i++)
                {
                    if (i == a || i == b) continue;
                    float gap = Mathf.Min(Vector2.Distance(Point(i), Point(a)), Vector2.Distance(Point(i), Point(b)));
                    var other = Point(i);
                    // Reject a foreground guest between the pair, but
                    // allow distant onlookers behind a long throw.
                    if (gap < 55 || other.x >= lo.x - 30 && other.x <= hi.x + 30 &&
                        other.y >= bottom - 18 && other.y <= lo.y + 18) return false;
                    if (gap < 72) quality -= 4;
                }
            }
            _pictures.Consider(kind, a, b, quality, () =>
            {
                var rgba = new byte[CornerPicture.Bytes];
                for (int y = 0, dst = 0; y < CornerPicture.Height; y++)
                for (int x = 0; x < CornerPicture.Width; x++, dst += 4)
                {
                    int row = Mathf.FloorToInt(bottom + (y + .5f) * height / CornerPicture.Height);
                    int col = Mathf.FloorToInt(left + (x + .5f) * span / CornerPicture.Width);
                    int src = (row * 640 + col) * 4;
                    if (row >= 0 && row < 400) Buffer.BlockCopy(frame, src, rgba, dst, 4);
                }
                return rgba;
            });
            return true;
        }

        // Send each pair once, on load or replacement. Each record starts
        // with a zero-padded UTF-8 caption, followed by bottom-up pixels.
        internal byte[] NewPrints()
        {
            if (_sent == _pictures.Front) return null;
            _sent = _pictures.Front;
            int stride = CornerPicture.Bytes + 64;
            var bytes = new byte[stride * (_pictures.Back == null ? 1 : 2)];
            void Copy(CornerPicture photo, int at)
            {
                var line = photo.Line(_room.Sim);
                System.Text.Encoding.UTF8.GetBytes(line, 0, line.Length, bytes, at);
                Buffer.BlockCopy(photo.Pixels, 0, bytes, at + 64, CornerPicture.Bytes);
            }
            Copy(_sent, 0);
            if (_pictures.Back != null) Copy(_pictures.Back, stride);
            return bytes;
        }
    }
}
