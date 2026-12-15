using System.Collections.Generic;
using Aphae.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Aphae.Game
{
    /// <summary>
    /// Scene entry point. Owns the simulation, steps it every frame, and
    /// builds the views that show it. The scene itself holds only the
    /// camera, the key light, the global volume and this object; the rest
    /// is built here.
    /// </summary>
    public sealed class GameRoot : MonoBehaviour
    {
        [Tooltip("Shaders, materials and renderer features the looks are built from.")]
        [SerializeField] StyleAssets assets;
        [Tooltip("Optional model overrides; anything not listed is built from primitives.")]
        [SerializeField] VisualLibrary visuals;
        [Tooltip("Run seed. 0 picks a new one each run; the chosen seed is logged.")]
        [SerializeField] int seed;
        [Tooltip("Step the sim sixty times a second whatever the frame rate, so a seed replays exactly. Also: --fixed-step.")]
        [SerializeField] bool fixedStep;

        public Simulation Sim { get; private set; }
        public StyleManager Styles { get; private set; }
        public OfficeView Office { get; private set; }
        public Hud Hud { get; private set; }
        public ObserverCameraRig CameraRig { get; private set; }
        public WallCutaway Cutaway { get; private set; }
        public IReadOnlyList<AgentView> AgentViews => _agentViews;
        public AgentSelection Selection { get; private set; }
        public AgentInspector Inspector { get; private set; }
        public WorldLabels Labels { get; private set; }
        public SpeechBubbleLayer Bubbles { get; private set; }
        public FloatingText Floating { get; private set; }
        public FurnitureDrag Drag { get; private set; }
        public GameLoop Loop { get; private set; }
        public Vfx Vfx { get; private set; }
        public AudioDirector Audio { get; private set; }
        public FeelDirector Feel { get; private set; }
        public ShellUi Shell { get; private set; }
        public int RunSeed { get; private set; }

        // Carried across a scene reload so "New day" goes straight back into play.
        // Reset at startup because the Editor does not reload the domain between runs.
        static bool s_skipTitle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_skipTitle = false;

        readonly List<AgentView> _agentViews = new List<AgentView>();
        bool _fixedStep;

        void Awake()
        {
            // --seed=N replays a run. A new day always takes a fresh seed.
            int requested = s_skipTitle ? 0 : SeedArgument();
            RunSeed = requested != 0 ? requested : seed != 0 ? seed : System.Environment.TickCount;
            _fixedStep = fixedStep || HasArgument("--fixed-step");
            Sim = new Simulation(RunSeed);
            Debug.Log($"[seed] {RunSeed}");
            Loop = new GameLoop(RunState.Title);

            var keyLight = RenderSettings.sun != null ? RenderSettings.sun : FindFirstObjectByType<Light>();
            Styles = StyleManager.Create(transform, assets, keyLight, FindFirstObjectByType<Volume>(), Camera.main);
            Styles.Apply(StyleManager.SavedLook(Styles.Presets.Count));

            Office = OfficeView.Create(transform, Sim, Styles);
            CameraRig = ObserverCameraRig.Create(transform, Camera.main, Office.Room, Styles);
            Cutaway = WallCutaway.Create(Office.Room, Camera.main.transform);
            Camera.main.transform.SetPositionAndRotation(CameraRig.Model.Position, CameraRig.Model.Rotation);
            Cutaway.Apply(snap: true);

            var agents = new GameObject("Agents").transform;
            agents.SetParent(transform, false);
            foreach (var agent in Sim.Agents)
                _agentViews.Add(AgentView.Create(agents, Styles, Sim, Office, agent, visuals));
            Sim.InteractionStarted += (_, obj) => Office.ViewOf(obj)?.SetInUse(true);
            Sim.InteractionFinished += (_, obj) => Office.ViewOf(obj)?.SetInUse(false);
            // Left early for something else: the screen goes dark too, with none of the effects of finishing.
            Sim.InteractionCancelled += (_, obj) => Office.ViewOf(obj)?.SetInUse(false);
            Selection = AgentSelection.Create(transform, Camera.main, CameraRig, _agentViews);

            Hud = Hud.Create(transform, Sim);
            Inspector = AgentInspector.Create(Hud.transform, Sim);
            Labels = WorldLabels.Create(Hud.transform, Camera.main, _agentViews, Selection);
            Bubbles = SpeechBubbleLayer.Create(Hud.transform, Sim, Camera.main);
            Floating = FloatingText.Create(Hud.transform, Camera.main);
            Selection.Changed += view => Inspector.Show(view != null ? view.Agent : null);
            WireConversations();

            Drag = FurnitureDrag.Create(transform, Sim, Office, Styles, Camera.main, Selection);
            Drag.Refused += view => Floating.Spawn(view.transform.position + Vector3.up * 1.2f, "In use", Palette.WarmYellow);

            Vfx = Vfx.Create(transform, assets.particle, Office.Room);
            Audio = AudioDirector.Create(transform);
            Feel = FeelDirector.Create(this, Vfx, Audio);
            Loop.StateChanged += (_, state) => Audio.SetDucked(state == RunState.Paused);
            if (s_skipTitle)
            {
                // A new day has just begun.
                Audio.PlaySting();
                Vfx.Confetti(Office.Room.transform.position);
            }

            Shell = ShellUi.Create(this);
            new GameObject("Set Gallery").AddComponent<SetGallery>().Init(this, assets, keyLight);
            CameraRig.Model.Snap();

            // A new day, a smoke test or --skip-title goes straight into the run.
            string smokeFolder = SmokeTest.RequestedFolder();
            if (s_skipTitle || smokeFolder != null || HasArgument("--skip-title"))
                Loop.StartRun();
            s_skipTitle = false;
            if (smokeFolder != null)
                SmokeTest.Begin(this, smokeFolder);
            Styles.StyleChanged += look => Hud.ShowLook(look.Name, Styles.CurrentIndex, Styles.Presets.Count);

        }

        public AgentView ViewOf(AgentSim agent) => _agentViews.Find(view => view.Agent == agent);

        // Conversations on screen: a bubble per line, the speaker gestures, and the result floats up at the end.
        void WireConversations()
        {
            Sim.Conversations.LineSpoken += (conversation, speaker, listener, line, kind, tone) =>
            {
                ViewOf(speaker)?.SetSpeaking(true);
                ViewOf(listener)?.SetSpeaking(false);
                var view = ViewOf(speaker);
                if (view != null)
                    Bubbles.Show(view, line, Config.ConversationLineDuration, tone);
            };
            Sim.Conversations.Ended += (conversation, affinityDelta, completed) =>
            {
                var a = ViewOf(conversation.A);
                var b = ViewOf(conversation.B);
                a?.SetSpeaking(false);
                b?.SetSpeaking(false);
                if (!completed || a == null || b == null || Mathf.Abs(affinityDelta) < 1f)
                    return;
                Vector3 between = (a.Visual.BubbleAnchor.position + b.Visual.BubbleAnchor.position) * 0.5f;
                if (affinityDelta > 0f)
                    Floating.Spawn(between, $"<3 +{Mathf.RoundToInt(affinityDelta)}", Palette.Affection);
                else
                    Floating.Spawn(between, $"x {Mathf.RoundToInt(affinityDelta)}", Palette.Friction);
            };
            // A whisper shows only its harmless first words. In the booth, what is said is for the player.
            Sim.Secrets.Whispered += (speaker, _, line) => Bubbles.Show(ViewOf(speaker), line, Config.ConversationLineDuration);
            Sim.Secrets.BoothLine += (confession, line, seconds) =>
            {
                ViewOf(confession.Agent).SetSpeaking(true);
                Bubbles.Show(ViewOf(confession.Agent), line, seconds);
            };
            Sim.Secrets.ConfessionEnded += confession =>
            {
                ViewOf(confession.Agent).SetSpeaking(false);
                Bubbles.Hide(ViewOf(confession.Agent)); // pulled away: the rest stays unsaid
            };
        }

        /// <summary>Start the office over: a fresh seed, 08:00 on day one, everyone rested.</summary>
        public void NewDay()
        {
            s_skipTitle = true;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void Update()
        {
            HandleKeys();
            // Frame times differ from machine to machine, and the sim's decisions with them. Fixed
            // stepping gives the same steps everywhere, at the cost of motion that is not smoothed
            // between steps, so it is opt-in: for replaying a seed, not for ordinary play.
            if (_fixedStep)
                Sim.Advance(Time.deltaTime);
            else
                Sim.Tick(Time.deltaTime);
        }

        static bool HasArgument(string flag) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), flag) >= 0;

        // The N of --seed=N on the command line, or 0 when there is none.
        static int SeedArgument()
        {
            const string prefix = "--seed=";
            foreach (string arg in System.Environment.GetCommandLineArgs())
            {
                if (arg.StartsWith(prefix) && int.TryParse(arg.Substring(prefix.Length), out int value))
                    return value;
            }
            return 0;
        }

        void HandleKeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !Loop.IsPlaying)
                return;

            // Same time keys as the Godot build: space pauses, comma and period step the speed.
            if (keyboard.spaceKey.wasPressedThisFrame)
                Sim.Clock.TogglePause();
            if (keyboard.periodKey.wasPressedThisFrame)
                Sim.Clock.IncreaseSpeed();
            if (keyboard.commaKey.wasPressedThisFrame)
                Sim.Clock.DecreaseSpeed();

            // Looks: 1-4 pick one, Tab cycles.
            if (keyboard.digit1Key.wasPressedThisFrame) Styles.Apply(0);
            if (keyboard.digit2Key.wasPressedThisFrame) Styles.Apply(1);
            if (keyboard.digit3Key.wasPressedThisFrame) Styles.Apply(2);
            if (keyboard.digit4Key.wasPressedThisFrame) Styles.Apply(3);
            if (keyboard.tabKey.wasPressedThisFrame) Styles.Next();
        }
    }
}
