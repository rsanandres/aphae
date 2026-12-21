using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aphae.Tests
{
    /// <summary>For tests of the episode in the real game: the scene, a keyboard, a pointer, and whether a card fits its window.</summary>
    public abstract class EpisodeInPlay
    {
        protected InputTestFixture _fixture;
        protected GalleryKeyboard _keys;
        protected GameRoot _root;
        protected int _vsync;

        protected Episode Episode => _root.Episode.Episode;
        protected EpisodeCards Cards => _root.Episode.Cards;

        [UnitySetUp]
        public IEnumerator Load()
        {
            _vsync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            yield return Scene();
        }

        // The scene loads with the real input and the keyboard is put in after, or the input system loses track of it.
        protected IEnumerator Scene()
        {
            DropKeyboard();
            yield return SceneManager.LoadSceneAsync("Office");
            PutKeyboard();
            _root = Object.FindFirstObjectByType<GameRoot>();
            Assert.AreEqual(RunState.Title, _root.Loop.State);
        }

        protected void PutKeyboard()
        {
            _fixture = new InputTestFixture();
            _fixture.Setup();
            _keys = new GameObject("Test Keyboard").AddComponent<GalleryKeyboard>();
            _keys.Device = InputSystem.AddDevice<Keyboard>();
        }

        protected void DropKeyboard()
        {
            if (_fixture == null)
                return;
            _fixture.TearDown();
            _fixture = null;
            if (_keys != null)
                Object.DestroyImmediate(_keys.gameObject);
        }

        [TearDown]
        public void Reset()
        {
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            QualitySettings.vSyncCount = _vsync;
            DropKeyboard();
        }

        protected IEnumerator Tap(Key key)
        {
            _keys.State = new KeyboardState(key);
            yield return null;
            _keys.State = new KeyboardState();
            yield return null;
        }

        protected IEnumerator Ready()
        {
            float until = Time.realtimeSinceStartup + 5f;
            while (!Cards.Ready)
            {
                Assert.Less(Time.realtimeSinceStartup, until, "the card never took a press");
                yield return null;
            }
        }

        protected static void Press(UnityEngine.UI.Button button)
        {
            // The way a pointer would: whatever is on top at its middle gets the click.
            var rect = (RectTransform)button.transform;
            var at = new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)) };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(at, hits);
            Assert.IsNotEmpty(hits, button.name);
            Assert.AreSame(button.gameObject, ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject), $"something is over {button.name}");
            ExecuteEvents.Execute(button.gameObject, at, ExecuteEvents.pointerClickHandler);
        }

        // Steps without waiting for real time, so a day takes seconds.
        protected void RunTo(Func<bool> done)
        {
            for (int i = 0; !done(); i++)
            {
                Assert.Less(i, 200000, "stuck");
                if (Episode.Card == null)
                    Episode.Step();
                else
                    Episode.Answer(0);
            }
        }

        // The canvas as a window of that shape makes it: 1280x720, then 1024x768 and 800x600, which are the same to it.
        protected static readonly Vector2[] Shapes = { new Vector2(640f, 360f), new Vector2(554.3f, 415.7f) };

        protected IEnumerator CheckLayout()
        {
            foreach (var shape in Shapes)
            {
                // Free of the Game view's own size, whatever that is in this run.
                var canvas = (RectTransform)Cards.Canvas.transform;
                var scaler = Cards.Canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                scaler.enabled = false;
                Cards.Canvas.renderMode = RenderMode.WorldSpace;
                canvas.sizeDelta = shape;
                yield return null;
                yield return null;
                CheckFits($"{Cards.Shown.Kind} at {shape.x:0}x{shape.y:0}");
                Cards.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                scaler.enabled = true;
                yield return null;
                yield return null;
            }
        }

        protected void CheckFits(string where)
        {
            Canvas.ForceUpdateCanvases();
            var canvas = (RectTransform)Cards.Canvas.transform;
            Rect In(RectTransform rect)
            {
                var corners = new Vector3[4];
                rect.GetWorldCorners(corners);
                Vector2 low = canvas.InverseTransformPoint(corners[0]), high = canvas.InverseTransformPoint(corners[2]);
                return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
            }
            Rect screen = canvas.rect, card = In(Cards.Panel);
            void Inside(Rect inner, Rect outer, float margin, string what)
            {
                Assert.GreaterOrEqual(inner.xMin, outer.xMin + margin, $"{where}: {what} runs off the left");
                Assert.LessOrEqual(inner.xMax, outer.xMax - margin, $"{where}: {what} runs off the right");
                Assert.GreaterOrEqual(inner.yMin, outer.yMin + margin, $"{where}: {what} runs off the bottom");
                Assert.LessOrEqual(inner.yMax, outer.yMax - margin, $"{where}: {what} runs off the top");
            }
            Inside(card, screen, 4f, "the card");
            Assert.AreEqual(1f, Cards.Panel.localScale.x, $"{where}: it only fits because it was shrunk");
            foreach (var button in Cards.GetComponentsInChildren<UnityEngine.UI.Button>())
                Inside(In((RectTransform)button.transform), card, 0f, button.name);
            if (Cards.Shown.Kind == EpisodeCardKind.Intro)
            {
                // The Producer button is 78 wide, 6 from the corner.
                Assert.LessOrEqual(card.xMax, screen.xMax - 84f, $"{where}: the card touches the Producer button");
            }
            foreach (var art in Cards.GetComponentsInChildren<RawImage>())
            {
                Assert.IsNotNull(art.texture, $"{where}: missing art for {art.name}");
                Assert.IsFalse(art.raycastTarget, $"{where}: {art.name} blocks the mouse");
            }
            var labels = Cards.GetComponentsInChildren<TMP_Text>();
            foreach (var label in labels)
            {
                label.ForceMeshUpdate();
                Assert.IsFalse(label.isTextOverflowing, $"{where} cuts off: {label.text}");
                Assert.GreaterOrEqual(label.fontSize * Cards.Panel.localScale.x, 9f, $"{where} is too small to read: {label.text}"); // 18 pixels at 1280x720
                Assert.LessOrEqual(label.textBounds.size.y, label.rectTransform.rect.height + 2f, $"{where} runs on: {label.text}");
                Inside(In(label.rectTransform), card, 0f, label.text);
                if (label.transform.parent.TryGetComponent<Button>(out var button))
                    Inside(In(label.rectTransform), In((RectTransform)button.transform), -0.01f, label.text);
                foreach (var other in labels)
                    Assert.IsTrue(other == label || !In(other.rectTransform).Overlaps(In(label.rectTransform)), $"{where}: \"{label.text}\" is over \"{other.text}\"");
            }
        }

        // The room and every canvas over it, as a window of that size shows them.
        protected IEnumerator Take(string path, Vector2Int size)
        {
            var camera = _root.CameraRig.Camera;
            var target = new RenderTexture(size.x, size.y, 24);
            var before = camera.targetTexture;
            var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToList();
            try
            {
                camera.targetTexture = target;
                foreach (var canvas in canvases)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = 2f;
                }
                for (int i = 0; i < 4; i++)
                    yield return null;
                Canvas.ForceUpdateCanvases();
                if (!target.IsCreated())
                    target.Create();
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                var active = RenderTexture.active;
                RenderTexture.active = target;
                var picture = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                picture.Apply();
                RenderTexture.active = active;
                File.WriteAllBytes(path, picture.EncodeToPNG());
                UnityEngine.Object.Destroy(picture);
            }
            finally
            {
                foreach (var canvas in canvases.Where(c => c != null))
                {
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.worldCamera = null;
                }
                camera.targetTexture = before;
                target.Release();
            }
            yield return null;
            yield return null; // the cards are laid out for the window again
        }

        // --- The most a card could ever have to hold ---

        protected static EpisodeCard MakeCard(params (string name, object value)[] fields)
        {
            var card = new EpisodeCard();
            foreach (var (name, value) in fields)
                typeof(EpisodeCard).GetProperty(name).SetValue(card, value);
            return card;
        }

        protected static EpisodeLine Line(string text, AgentSim who = null) => new EpisodeLine(text, new EpisodeRecord[0], who);
    }
}
