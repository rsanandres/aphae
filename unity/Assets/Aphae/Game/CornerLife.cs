using System;
using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>The room inside the corner window. All click coordinates are
    /// fractions of the picture, measured from its bottom left.</summary>
    public sealed partial class CornerLife
    {
        const string StartingRoom = PlayableSetController.PoolSetId;
        readonly CornerSave _save = new CornerSave(SaveFolder.Path);
        readonly CornerRhythm _room;
        readonly AgentView[] _cast;
        readonly Camera _camera;
        readonly Light _key, _warm, _cool;
        readonly SetLookConfig _day, _night;
        readonly CornerProps _props;
        float _elapsed, _sinceSave, _pokeAge = 10;
        AgentView _tapped;
        Gesture _answer;
        readonly CornerReaction[] _reactions;
        bool _waterAgain, _ballAgain;
        int _glancer;
        float _glanceIn = 12;
        bool _ball;
        Vector3 _target;
        int _minute = -1;

        internal readonly CornerSpeech Speech = new CornerSpeech();
        int _reacting = -1;
        string _exclamation;
        float _reactionLeft;
        public string Line => _talker >= 0 ? _caption : _reacting >= 0 ? _exclamation : Performing ? "" : _room.Line;

        // Pokes and lifts had gestures but no words. Keep these captions
        // separate from replies, their timers and the saved conversation.
        void Exclaim(int person, bool lift)
        {
            if (!Speech.Enabled) return;
            byte voice = _room.Talk.Voice(person);
            _reacting = person;
            _reactionLeft = 2.3f;
            _exclamation = (lift ? Lift : PokeLines)[voice];
            Speech.Start(voice,_exclamation);
        }
        static readonly string[] PokeLines = { "Oh, hello!", "Oh, hi.", "Hello!", "Hey!", "Me?" };
        static readonly string[] Lift = { "Oh my!", "Up we go.", "Whee!", "Easy!", "Wait, wait!" };

        // The wet or interrupted guest answers. The one who dropped the
        // drink, offered a heart or started the party speaks first.
        int MomentSpeaker => _room.Moment is CornerMoment.Splash or CornerMoment.Snub or CornerMoment.TurnAway or
            CornerMoment.Drench or CornerMoment.LastDrink ? _room.Time.second : _room.Time.first;

        bool Speaking(int i)
        {
            if (_reacting >= 0) return i == _reacting;
            if (_held) return false;
            if (i == _talker) return !_choosing && !string.IsNullOrEmpty(_caption);
            if (Performing && (i == _guest || i == _host))
                return !_held && _beat == DropBeat.Chat && _age < Hold &&
                    i == (Mathf.Repeat(_age, 1.5f) > .75f ? _host : _guest);
            if (_talker < 0 && !Performing && i == MomentSpeaker && !string.IsNullOrEmpty(_room.Line)) return true;
            return _room.Speaking(i);
        }

        public Vector2 Speaker
        {
            get
            {
                if (_talker >= 0) return _choosing ? _anchor : HitCentre(_talker);
                if (_reacting >= 0) return HitCentre(_reacting);
                int i = MomentSpeaker;
                return _camera.WorldToViewportPoint(_cast[i].transform.position + Vector3.up + _reactions[i].Offset);
            }
        }

        public CornerLife(GameRoot root, StyleAssets assets, VisualLibrary visuals, Camera camera)
        {
            _camera = camera;
            var def = PlayableSetDefinition.Load(StartingRoom);
            _set = def;
            _room = _save.Open(def, root.RunSeed);
            _pictures = _save.Pictures;
            _room.Talk.MadeUp += MadeUp;
            var stage = PlayableSetStage.Create(root.transform, def, camera, assets);
            _cast = new AgentView[_room.Sim.Agents.Count];
            _reactions = new CornerReaction[_cast.Length];
            _lastAnswer = new DropBeat[_cast.Length, _cast.Length];
            var turn = Quaternion.Euler(40, 0, 0);
            for (int i = 0; i < _cast.Length; i++)
            {
                var view = AgentView.Create(root.transform, root.Styles, _room.Sim, null, _room.Sim.Agents[i], visuals);
                view.ApplySetPlacement(stage, def.primitiveCharacterScale * 1.34f);
                view.enabled = false; // step after clicks and before the same frame renders
                _reactions[i] = new CornerReaction(view, root.Styles, root.transform, turn, camera);
                _cast[i] = view;
            }
            stage.SetLook(def.defaultLook, _cast);
            foreach (var shade in stage.GetComponentsInChildren<ParasolCutaway>())
                shade.gameObject.SetActive(false); // the usual cutaway relies on name tags
            // Cream bulbs disappear against a white document. Keep the cable
            // and give just its globes the same gold as the beach ball.
            var bulb = root.Styles.MaterialFor(Palette.LampGlow, SurfaceKind.Glow);
            foreach (var part in stage.GetComponentsInChildren<MeshRenderer>())
                if (part.name == "Globe" || part.name.StartsWith("Globe.", StringComparison.Ordinal))
                    part.sharedMaterial = bulb;
            _day = def.paperLook;
            _night = def.nightLook;
            _key = stage.transform.Find("Key").GetComponent<Light>();
            _warm = stage.transform.Find("Warm").GetComponent<Light>();
            _cool = stage.transform.Find("Cool").GetComponent<Light>();
            camera.orthographic = true;
            // Fit both ends of the light string and the left return of the deck.
            camera.orthographicSize = 6.55f;
            camera.transform.SetPositionAndRotation(new Vector3(0, 1.5f, 0) - turn * Vector3.forward * 25, turn);
            _props = new CornerProps(root.Styles, root.transform, turn);
            _room.Whisper += (speaker, other) =>
            {
                _privateFor = 4;
                foreach (var view in _cast)
                    if (view.Agent == speaker) view.Whisper(other, 3);
            };
        }

        public void Save() => _save.Write(_room);

        void LightRoom(int minute)
        {
            if (_minute == minute) return;
            _minute = minute;
            float day = Mathf.SmoothStep(0, 1, (420 - Mathf.Abs(minute - 780)) / 90f);
            _key.intensity = Mathf.Lerp(_night.keyIntensity, _day.keyIntensity, day);
            _warm.intensity = Mathf.Lerp(_night.warmIntensity, _day.warmIntensity, day);
            _cool.intensity = Mathf.Lerp(_night.coolIntensity, _day.coolIntensity, day);
            Color Blend(float[] night, float[] paper) =>
                Color.Lerp(SetLookConfig.ToColor(night, Palette.SkyNight), SetLookConfig.ToColor(paper, Palette.Cream), day);
            RenderSettings.ambientSkyColor = Blend(_night.ambientSky, _day.ambientSky);
            RenderSettings.ambientEquatorColor = Blend(_night.ambientEquator, _day.ambientEquator);
            // Shift the light on the set. The desktop shows through everywhere else.
            _key.color = Color.Lerp(new Color(.68f, .76f, 1), SetLookConfig.ToColor(_day.keyColor, Color.white), day);
        }

        public void Tick(float delta)
        {
            var now = DateTime.Now;
            _pictures.StartDay((int)(now.Ticks / TimeSpan.TicksPerDay));
            LightRoom(now.Hour * 60 + now.Minute);
            _elapsed = Mathf.Repeat(_elapsed + delta, 4 * Mathf.PI);
            _pokeAge += delta;
            if (_reacting >= 0 && (!Speech.Enabled || _talker >= 0 || (_reactionLeft -= delta) <= 0)) _reacting = -1;
            _sinceSave += delta;
            bool quiet = now.Hour < 7 || now.Hour >= 22;
            // Hold the sim at the pickup instant. Poses still animate, but
            // nobody starts a conversation or claims a seat mid-air.
            if (!_held) _room.Tick(delta, quiet);
            if (_sinceSave >= 60) { Save(); _sinceSave = 0; }

            for (int i = 0; i < _cast.Length; i++)
                if (_cast[i].Visual is VelvetCharacter actor) actor.BeginCornerFrame(Speaking(i));
            var a = _cast[_room.Time.first];
            var b = _cast[_room.Time.second];
            float t = _room.Time.age;
            var moment = Performing ? CornerMoment.None : _room.Moment;
            _props.Show(moment, a, b, t, _elapsed, _camera, _room.ResultScale);
            // Keep the consequence, without repeating the gesture. A fixed
            // beat lets the actor blink and breathe in the settled pose.
            if (moment != CornerMoment.None && _room.Acting == CornerMoment.None)
            {
                if (moment is CornerMoment.TurnAway or CornerMoment.Snub or CornerMoment.Drench)
                    Act(b, Gesture.Refuse, 2 * b.FocusPoint - a.FocusPoint, 0);
                if (moment == CornerMoment.LastDrink) Act(b, Gesture.Tug, _props.Cup, 0);
            }
            else switch (moment)
            {
                case CornerMoment.None:
                    // An occasional wave across the deck breaks long spells
                    // when all five have found a seat or a conversation.
                    _glanceIn -= delta;
                    if (_glanceIn <= 0)
                    {
                        _glancer = (_glancer + 1) % _cast.Length;
                        _glanceIn = (quiet ? 30 : 14) + _glancer * 3;
                    }
                    else if (_glanceIn < 2)
                    {
                        var who = _cast[_glancer];
                        if (who.Agent.State != AgentState.Walking && who.Agent.UsingObject == null &&
                            !_room.AtOdds(who.Agent, _cast[(_glancer + 2) % _cast.Length].Agent))
                            Act(who, Gesture.Wave, _cast[(_glancer + 2) % _cast.Length].FocusPoint, 2 - _glanceIn);
                    }
                    break;
                case CornerMoment.Splash:
                case CornerMoment.Snub:
                    bool funny = moment == CornerMoment.Splash;
                    if (t < delta)
                    {
                        if (a.Visual is VelvetCharacter dry) dry.Splash(b.transform.position, true, funny);
                        if (b.Visual is VelvetCharacter wet) wet.Splash(a.transform.position, false, funny);
                    }
                    if (t < 1) break;
                    float side = Mathf.Sign(b.FocusPoint.x - a.FocusPoint.x);
                    Act(a, funny ? Gesture.Reach : Gesture.Flinch, a.FocusPoint + Vector3.back + Vector3.right * side, t);
                    Act(b, funny ? Gesture.Bounce : Gesture.Refuse,
                        b.FocusPoint + Vector3.back + Vector3.right * (funny ? -side : side), t);
                    break;
                case CornerMoment.TurnAway:
                    Act(a, t < 1.5f ? Gesture.Wave : Gesture.Flinch, b.FocusPoint, t);
                    Act(b, Gesture.Refuse, t < 1 ? a.FocusPoint : 2 * b.FocusPoint - a.FocusPoint, t);
                    break;
                case CornerMoment.Drench:
                    if (t < 2) Act(a, Gesture.Reach, b.FocusPoint, t);
                    if (t > .7f) Act(b, Gesture.Refuse, a.FocusPoint, t);
                    break;
                case CornerMoment.Spill:
                    Act(a, Gesture.Flinch, b.FocusPoint, t);
                    Act(b, Gesture.Refuse, a.FocusPoint, t);
                    break;
                case CornerMoment.LastDrink:
                    Act(a, Gesture.Tug, _props.Cup, t + Mathf.PI / 4);
                    Act(b, Gesture.Tug, _props.Cup, t);
                    break;
                case CornerMoment.Crush:
                    Act(a, Gesture.Lean, b.FocusPoint, t);
                    Act(b, t < 1 ? Gesture.Flinch : Gesture.Lean, a.FocusPoint, t);
                    break;
                case CornerMoment.Party:
                    foreach (var view in _cast) Act(view, Gesture.Bounce, _props.Ball, t);
                    break;
                case CornerMoment.Volley:
                    Act(a, t < 5 ? Gesture.Reach : Gesture.Bounce, b.FocusPoint, t);
                    Act(b, t < 5 ? Gesture.Reach : Gesture.Flinch, t < 5 ? a.FocusPoint : b.FocusPoint + Vector3.back, t);
                    break;
            }
            if (_tapped != null && _pokeAge < 2.5f)
            {
                Act(_tapped, _answer, _target, _pokeAge);
                if (_ball) _props.Lob(_tapped, _pokeAge, _answer == Gesture.Refuse);
            }
            LookAtPicture(delta);
            DirectDrop();
            DirectTalk(delta);
            foreach (var reaction in _reactions) reaction.Step(delta, _room.WalkRate);
            AnimateDrop(delta);
        }

        static void Act(AgentView view, Gesture gesture, Vector3 face, float age)
        {
            if (!(view.Visual is VelvetCharacter actor)) return;
            actor.GestureNow = gesture;
            actor.Beat = age;
            actor.Face = face;
        }

        float Distance(Vector2 point, Vector3 world)
        {
            Vector2 delta = point - (Vector2)_camera.WorldToViewportPoint(world);
            delta.x *= _camera.aspect;
            return delta.magnitude * 2 * _camera.orthographicSize;
        }

        public void Poke(Vector2 point)
        {
            int nearest = 0;
            float best = float.PositiveInfinity;
            for (int i = 0; i < _cast.Length; i++)
            {
                // Repeated clicks can follow a jump or stay where it started.
                var center = _cast[i].transform.position + Vector3.up * .98f;
                float d = Mathf.Min(Distance(point, center), Distance(point, center + _reactions[i].Offset));
                if (d >= best) continue;
                best = d;
                nearest = i;
            }
            var who = _cast[nearest];
            bool ball = Distance(point, _props.Ball) < .82f;
            if (!ball && best < HitRadius)
            {
                _room.Talk.Poke(nearest);
                Exclaim(nearest, false);
                if (_reactions[nearest].Hit())
                    _props.Splash(who.FocusPoint);
                return;
            }
            var ray = _camera.ViewportPointToRay(point);
            new Plane(Vector3.up, Vector3.up).Raycast(ray, out float enter);
            var hit = ray.GetPoint(enter);
            bool water = !ball && CornerDrop.Water(hit.x, hit.z);
            if (!ball && !water) return;
            _target = hit;
            _ball = ball;
            bool again = ball ? _ballAgain : _waterAgain;
            if (ball) _ballAgain = !again;
            else _waterAgain = !again;
            _tapped = who;
            _pokeAge = 0;
            if (_ball) { _target = _props.Ball; _props.PickUp(); }
            if (water) _props.Splash(_target);

            var mood = (who.Visual as VelvetCharacter)?.Mood;
            bool cross = mood == VelvetMood.Annoyed || mood == VelvetMood.Sad;
            bool mona = who.Agent.Id == "dave";
            bool shy = mood == VelvetMood.Nervous;
            _answer = (cross || (mona && water)) ? (again ? Gesture.Flinch : Gesture.Refuse)
                : shy && !again ? Gesture.Flinch
                : _ball ? (again ? Gesture.Reach : Gesture.Bounce)
                : again ? Gesture.Wave : Gesture.Bounce;
        }
    }
}
