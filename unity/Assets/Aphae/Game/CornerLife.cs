using System;
using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>The room inside the corner window. All click coordinates are
    /// fractions of the picture, measured from its bottom left.</summary>
    public sealed class CornerLife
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
        int _taps;
        bool _ball;
        Vector3 _target;
        int _minute = -1;

        public string Line => _room.Line;

        public CornerLife(GameRoot root, StyleAssets assets, VisualLibrary visuals, Camera camera)
        {
            _camera = camera;
            var def = PlayableSetDefinition.Load(StartingRoom);
            _room = _save.Open(def, root.RunSeed);
            var stage = PlayableSetStage.Create(root.transform, def, camera, assets);
            _cast = new AgentView[_room.Sim.Agents.Count];
            for (int i = 0; i < _cast.Length; i++)
            {
                var view = AgentView.Create(root.transform, root.Styles, _room.Sim, null, _room.Sim.Agents[i], visuals);
                view.ApplySetPlacement(stage, def.primitiveCharacterScale);
                _cast[i] = view;
            }
            stage.SetLook(def.defaultLook, _cast);
            foreach (var shade in stage.GetComponentsInChildren<ParasolCutaway>())
                shade.gameObject.SetActive(false); // the usual cutaway relies on name tags
            _day = def.paperLook;
            _night = def.nightLook;
            _key = stage.transform.Find("Key").GetComponent<Light>();
            _warm = stage.transform.Find("Warm").GetComponent<Light>();
            _cool = stage.transform.Find("Cool").GetComponent<Light>();
            camera.orthographic = true;
            camera.orthographicSize = 6.05f;
            var turn = Quaternion.Euler(38, 0, 0);
            camera.transform.SetPositionAndRotation(Vector3.up * 1.35f - turn * Vector3.forward * 25, turn);
            _props = new CornerProps(root.Styles, root.transform, turn);
            _room.Whisper += (speaker, other) =>
            {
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
            _camera.backgroundColor = Blend(_night.backgroundColor, _day.backgroundColor);
        }

        public void Tick(float delta)
        {
            var now = DateTime.Now;
            LightRoom(now.Hour * 60 + now.Minute);
            _elapsed += delta;
            _pokeAge += delta;
            _sinceSave += delta;
            _room.Tick(delta, now.Hour < 7 || now.Hour >= 22);
            if (_sinceSave >= 60) { Save(); _sinceSave = 0; }

            foreach (var view in _cast)
                if (view.Visual is VelvetCharacter actor) actor.GestureNow = Gesture.None;
            var a = _cast[_room.Time.first];
            var b = _cast[_room.Time.second];
            float t = _room.Time.age;
            _props.Show(_room.Moment, a, b, t, _elapsed);
            switch (_room.Moment)
            {
                case CornerMoment.Splash:
                case CornerMoment.Snub:
                    bool funny = _room.Moment == CornerMoment.Splash;
                    if (t < delta)
                    {
                        if (a.Visual is VelvetCharacter dry) dry.Splash(b.transform.position, true, funny);
                        if (b.Visual is VelvetCharacter wet) wet.Splash(a.transform.position, false, funny);
                    }
                    if (t < 1) break;
                    Act(a, funny ? Gesture.Reach : Gesture.Flinch, b.FocusPoint, t);
                    Act(b, funny ? Gesture.Bounce : Gesture.Refuse,
                        funny ? a.FocusPoint : 2 * b.FocusPoint - a.FocusPoint, t);
                    break;
                case CornerMoment.Crush:
                    Act(a, Gesture.Lean, b.FocusPoint, t);
                    Act(b, t < 1 ? Gesture.Flinch : Gesture.Wave, a.FocusPoint, t);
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
            AgentView who = null;
            float best = float.PositiveInfinity;
            foreach (var view in _cast)
            {
                float d = Distance(point, view.transform.position + Vector3.up * .98f);
                if (d >= best) continue;
                best = d;
                who = view;
            }
            _ball = Distance(point, _props.Ball) < .82f;
            bool person = !_ball && best < 1.03f;
            var ray = _camera.ViewportPointToRay(point);
            new Plane(Vector3.up, Vector3.up).Raycast(ray, out float enter);
            _target = ray.GetPoint(enter);
            bool water = !person && !_ball && _target.x < 0 && _target.z < 2.6f;
            if (!person && !_ball && !water) return;
            _taps++;
            _tapped = who;
            _pokeAge = 0;
            if (_ball) { _target = _props.Ball; _props.PickUp(); }
            if (person) _target = who.FocusPoint + Vector3.back;
            if (water) _props.Splash(_target);

            var mood = (who.Visual as VelvetCharacter)?.Mood;
            bool cross = mood == VelvetMood.Annoyed || mood == VelvetMood.Sad;
            bool mona = who.Agent.Id == "dave";
            bool shy = mood == VelvetMood.Nervous;
            bool again = _taps % 2 == 0;
            _answer = (cross || (mona && water)) ? (again ? Gesture.Flinch : Gesture.Refuse)
                : shy && !again ? Gesture.Flinch
                : _ball ? (again ? Gesture.Reach : Gesture.Bounce)
                : water ? (again ? Gesture.Wave : Gesture.Bounce)
                : who.Agent.Id switch
                {
                    "dave" => again ? Gesture.Refuse : Gesture.Lean,
                    "emma" => again ? Gesture.Bounce : Gesture.Reach,
                    "alice" => again ? Gesture.Lean : Gesture.Bounce,
                    "bob" => again ? Gesture.Wave : Gesture.Lean,
                    _ => again ? Gesture.Bounce : Gesture.Wave
                };
        }
    }
}
