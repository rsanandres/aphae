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
        /// <summary>The simulation currently on screen. The office sim stays on <see cref="Sim"/>.</summary>
        public Simulation ActiveSim { get; private set; }
        public PlayableSetController Sets { get; private set; }
        public ConfessionCloseUp CloseUp { get; private set; }
        public EpisodeDirector Episode { get; private set; }
        public ProducerPanel Producer { get; private set; }
        public SaveKeeper Saves { get; private set; }
        public Transform AgentsRoot { get; private set; }
        public bool AllowFurnitureDrag => Sets == null || Sets.AllowFurnitureDrag;

        // Carried across a scene reload so "New day" goes straight back into play.
        // Reset at startup because the Editor does not reload the domain between runs.
        static bool s_skipTitle;
        static string s_replaySet; // only Play again and New day during an episode
        static bool s_restarted; // the command line had its say when the game started
        static SaveFile s_continue; // the save that the next scene goes on from

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_skipTitle = s_restarted = false;
            s_replaySet = null;
            s_continue = null;
        }

        readonly List<AgentView> _agentViews = new List<AgentView>();
        bool _fixedStep;
        int _titleDismissedFrame = -1;

        void Awake()
        {
            // --seed=N replays a run. A new day always takes a fresh seed.
            int requested = s_restarted ? 0 : SeedArgument();
            RunSeed = requested != 0 ? requested : seed != 0 ? seed : System.Environment.TickCount;
            // A saved game is whole before anything here is built, so that every view finds it as it was left.
            var file = s_continue;
            var saved = file?.Game;
            s_continue = null;
            if (saved != null)
                RunSeed = saved.RunSeed;
            _fixedStep = fixedStep || HasArgument("--fixed-step");
            Sim = OfficeOf(saved) ?? new Simulation(RunSeed);
            ActiveSim = Sim;
            Debug.Log($"[seed] {RunSeed}");
            Loop = new GameLoop(RunState.Title);

            var keyLight = RenderSettings.sun != null ? RenderSettings.sun : FindFirstObjectByType<Light>();
            Styles = StyleManager.Create(transform, assets, keyLight, FindFirstObjectByType<Volume>(), Camera.main);
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            // Windows runs both modes from one executable and PlayerPrefs key.
            if (Application.isBatchMode && HasArgument("--corner")) Styles.Apply(0, persist: false);
            else
#endif
                Styles.Apply(StyleManager.SavedLook(Styles.Presets.Count));
#if (UNITY_STANDALONE_OSX || UNITY_STANDALONE_WIN) && !UNITY_EDITOR
            if (Application.isBatchMode && HasArgument("--corner"))
            {
                enabled = false;
                gameObject.AddComponent<CornerRoom>().Open(this, assets, visuals, keyLight);
                return;
            }
#endif

            Office = OfficeView.Create(transform, Sim, Styles);
            CameraRig = ObserverCameraRig.Create(transform, Camera.main, Office.Room, Styles);
            Cutaway = WallCutaway.Create(Office.Room, Camera.main.transform);
            Camera.main.transform.SetPositionAndRotation(CameraRig.Model.Position, CameraRig.Model.Rotation);
            Cutaway.Apply(snap: true);

            AgentsRoot = new GameObject("Agents").transform;
            AgentsRoot.SetParent(transform, false);
            Sim.InteractionStarted += (_, obj) => Office.ViewOf(obj)?.SetInUse(true);
            Sim.InteractionFinished += (_, obj) => Office.ViewOf(obj)?.SetInUse(false);
            // Left early for something else: the screen goes dark too, with none of the effects of finishing.
            Sim.InteractionCancelled += (_, obj) => Office.ViewOf(obj)?.SetInUse(false);
            foreach (var agent in Sim.Agents)
                if (agent.State == AgentState.Interacting && agent.TargetObject != null)
                    Office.ViewOf(agent.TargetObject)?.SetInUse(true);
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
            Loop.StateChanged += (from, _) =>
            {
                if (from == RunState.Title)
                    _titleDismissedFrame = Time.frameCount;
            };
            if (s_skipTitle && s_replaySet == null && saved == null)
            {
                // A new day has just begun.
                Audio.PlaySting();
                Vfx.Confetti(Office.Room.transform.position);
            }

            Producer = ProducerPanel.Create(Hud.transform, Sim);
            Saves = SaveKeeper.Create(this, file, look: s_restarted || !SaveFolder.IsCheck);
            Shell = ShellUi.Create(this);
            new GameObject("Set Gallery").AddComponent<SetGallery>().Init(this, assets, keyLight);
            CameraRig.Model.Snap();
            Sets = PlayableSetController.Create(this, assets, visuals, keyLight, FindFirstObjectByType<Volume>(), saved);
            CloseUp = ConfessionCloseUp.Create(this);
            Episode = EpisodeDirector.Create(this);
            // Create refreshes while this property is still empty, so the title still thinks it is the office.
            Shell.Refresh(instant: true);

            if (s_replaySet != null || (!s_restarted && HasArgument("--episode")))
                Episode.Begin(s_replaySet);
            s_replaySet = null;
            // A new day, a smoke test or --skip-title goes straight into the run.
            string smokeFolder = SmokeTest.RequestedFolder();
            string checkFolder = SmokeTest.RequestedBuildCheckFolder();
            if (s_skipTitle || smokeFolder != null || (!s_restarted && HasArgument("--skip-title")))
                Loop.StartRun();
            s_skipTitle = false;
            if (saved != null)
            {
                if (saved.Episode != null)
                    Episode.GoOn(saved.Episode);
                Shell.Refresh(instant: true);
                ShowWhatIsBeingSaid();
            }
            if (smokeFolder != null)
                SmokeTest.Begin(this, smokeFolder);
            else if (checkFolder != null)
                SmokeTest.BeginBuildCheck(this, checkFolder);
            EpisodeSelfPlay.BeginIfAsked(this);
            SaveSelfCheck.BeginIfAsked(this);
            Styles.StyleChanged += look => Hud.ShowLook(look.Name, Styles.CurrentIndex, Styles.Presets.Count);
        }

        // At Velvet the microphone and piano fill the same need as a desk.
        public string NeedLabel(NeedType need) =>
            need == NeedType.Productivity && Sets?.ActiveSetId == PlayableSetController.VelvetSetId ? "stage presence" : NeedTypes.Name(need);

        public AgentView ViewOf(AgentSim agent) => _agentViews.Find(view => view.Agent == agent);

        /// <summary>Point bubbles, labels and the clock at the simulation now on screen.</summary>
        public void RebindPlayableWorld(Simulation sim, IReadOnlyList<AgentView> views, string setId)
        {
            _agentViews.Clear();
            if (views != null)
                _agentViews.AddRange(views);
            ActiveSim = sim ?? Sim;
            if (Selection != null)
                Selection.Deselect();
            Labels?.Rebuild(_agentViews, setId == PlayableSetController.PoolSetId);
            Labels?.SetNoir(setId != PlayableSetController.OfficeSetId && Sets?.CurrentLookName == "Noir");
            Bubbles?.Rebind(ActiveSim);
            Hud?.Rebind(ActiveSim);
            Producer?.Rebind(ActiveSim);
            Feel?.Rebind(ActiveSim);
            Audio?.SetPlace(setId);
            if (Audio != null && ActiveSim != null)
                Audio.SetMurmur(!Hushed && ActiveSim.Conversations.Active.Count > 0);
            WireConversations();
            CloseUp?.Rebind(ActiveSim);
        }

        /// <summary>Lights and post after the gallery. Does not move the camera.</summary>
        public void RestorePresentation()
        {
            if (Sets != null)
                Sets.RestorePresentation();
            else
                Styles.Apply(Styles.CurrentIndex);
        }

        /// <summary>Nothing that happens in the room is shown or heard: no bubbles, no sounds, no effects.</summary>
        public bool Hushed { get; private set; }

        /// <summary>For a night that goes by behind a card. After it, everything picks up the room as it is then.</summary>
        public void Hush(bool hushed)
        {
            Hushed = hushed;
            if (Audio != null)
                Audio.SetMurmur(false);
            var views = new List<AgentView>(_agentViews);
            foreach (var view in views)
                view.SetSpeaking(false);
            RebindPlayableWorld(ActiveSim, views, Sets?.ActiveSetId); // clears the bubbles, and what the booth was showing
        }

        Simulation _conversationSim;

        // Conversations and secrets on screen follow whichever simulation is showing.
        void WireConversations()
        {
            if (_conversationSim != null)
            {
                _conversationSim.Conversations.LineSpoken -= OnConversationLine;
                _conversationSim.Conversations.Ended -= OnConversationEnded;
                _conversationSim.Secrets.Whispered -= OnWhisper;
                _conversationSim.Secrets.BoothLine -= OnBoothLine;
                _conversationSim.Secrets.ConfessionEnded -= OnConfessionEnded;
            }
            _conversationSim = ActiveSim;
            if (_conversationSim == null)
                return;
            _conversationSim.Conversations.LineSpoken += OnConversationLine;
            _conversationSim.Conversations.Ended += OnConversationEnded;
            _conversationSim.Secrets.Whispered += OnWhisper;
            _conversationSim.Secrets.BoothLine += OnBoothLine;
            _conversationSim.Secrets.ConfessionEnded += OnConfessionEnded;
        }

        void OnConversationLine(Conversation conversation, AgentSim speaker, AgentSim listener, string line, string kind, string tone)
        {
            if (Hushed)
                return;
            ViewOf(speaker)?.SetSpeaking(true);
            ViewOf(listener)?.SetSpeaking(false);
            var view = ViewOf(speaker);
            if (view == null)
                return;
            // A talk written for them, or something that has happened. The rest is small talk.
            if (conversation.IsWritten)
                Bubbles.ShowInFull(view, line, Config.ConversationLineDuration, tone, conversation);
            else if (ActiveSim.Secrets.IsNews(speaker, line))
                Bubbles.ShowInFull(view, line, Config.ConversationLineDuration, tone);
            else
                Bubbles.Show(view, line, Config.ConversationLineDuration, tone);
        }

        void OnConversationEnded(Conversation conversation, float affinityDelta, bool completed)
        {
            if (Hushed)
                return;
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
        }

        // A whisper shows only its harmless first words.
        void OnWhisper(AgentSim speaker, AgentSim listener, string line)
        {
            if (Hushed)
                return;
            var view = ViewOf(speaker);
            if (view != null)
                Bubbles.ShowInFull(view, line, Config.ConversationLineDuration);
        }

        // In the booth, what is said is for the player, over whoever is speaking.
        void OnBoothLine(Confession confession, string line, float seconds)
        {
            if (Hushed)
                return;
            var view = ViewOf(confession.Agent);
            if (view == null)
                return;
            view.SetSpeaking(true);
            Bubbles.ShowInFull(view, line, seconds, part: confession);
        }

        void OnConfessionEnded(Confession confession)
        {
            if (Hushed)
                return;
            var view = ViewOf(confession.Agent);
            if (view == null)
                return;
            view.SetSpeaking(false);
            Bubbles.End(confession, confession.Said); // pulled away: the rest stays unsaid
        }

        static Simulation OfficeOf(SavedGame saved)
        {
            if (saved != null)
                foreach (var place in saved.Places)
                    if (place.Id == SavedGame.TestOffice)
                        return place.Sim;
            return null;
        }

        // A talk or a visit to the booth that was under way: the last line of it once more.
        void ShowWhatIsBeingSaid()
        {
            if (Hushed)
                return;
            foreach (var talk in ActiveSim.Conversations.Active)
            {
                var view = talk.CurrentSpeaker != null && talk.History.Count > 0 ? ViewOf(talk.CurrentSpeaker) : null;
                if (view == null)
                    continue;
                view.SetSpeaking(true);
                // It comes up again for all of its time, and the next one of the talk is not to wait for that.
                string line = talk.History[talk.History.Count - 1].line;
                if (talk.IsWritten || ActiveSim.Secrets.IsNews(talk.CurrentSpeaker, line))
                    Bubbles.ShowInFull(view, line, Config.ConversationLineDuration);
                else
                    Bubbles.Show(view, line, Config.ConversationLineDuration);
            }
            foreach (var confession in ActiveSim.Secrets.InBooth)
                if (confession.Speaking && !confession.Said)
                    OnBoothLine(confession, confession.Text, Confession.AdmissionSeconds);
        }

        /// <summary>Go on from the save that the title found.</summary>
        public void Continue()
        {
            if (Loop.State != RunState.Title || Saves.Game == null)
                return;
            s_continue = Saves.File;
            Restart(skipTitle: true, episode: false);
        }

        /// <summary>Start the office over: a fresh seed, 08:00 on day one, everyone rested. Free play, or another episode.</summary>
        public void NewDay(bool episode = false)
        {
            Saves.SaveNow();
            Restart(skipTitle: true, episode);
        }

        /// <summary>Back to the title, with a fresh seed.</summary>
        public void ToTitle()
        {
            Saves.SaveNow();
            Restart(skipTitle: false, episode: false);
        }

        void Restart(bool skipTitle, bool episode)
        {
            s_restarted = true;
            s_skipTitle = skipTitle;
            s_replaySet = episode ? Episode.Episode?.Sim.SetId ?? PlayableSetController.DefaultSetId : null;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void Update()
        {
            HandleKeys();
            try
            {
                Step();
            }
            catch
            {
                Saves.Broke(); // half of the step has happened and half has not
                throw;
            }
        }

        void Step()
        {
            if (Episode.Advance(Time.deltaTime))
                return;
            // Frame times differ from machine to machine, and the sim's decisions with them. Fixed
            // stepping gives the same steps everywhere, at the cost of motion that is not smoothed
            // between steps, so it is opt-in: for replaying a seed, not for ordinary play.
            var sim = ActiveSim ?? Sim;
            if (_fixedStep)
                sim.Advance(Time.deltaTime);
            else
                sim.Tick(Time.deltaTime);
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
            if (keyboard == null || !Loop.IsPlaying || Episode.HoldsKeys || Time.frameCount == _titleDismissedFrame) // the key that left the title did its work
                return;

            var clock = (ActiveSim ?? Sim).Clock;
            // Same time keys as the Godot build: space pauses, comma and period step the speed.
            if (keyboard.spaceKey.wasPressedThisFrame)
                clock.TogglePause();
            if (keyboard.periodKey.wasPressedThisFrame)
                clock.IncreaseSpeed();
            if (keyboard.commaKey.wasPressedThisFrame)
                clock.DecreaseSpeed();

            if (keyboard.oKey.wasPressedThisFrame && Sets != null)
                Sets.Toggle();

            // The office and the playable rooms have separate looks.
            if (Sets != null && !Sets.IsOffice)
            {
                Sets.HandleLookKeys(keyboard);
                return;
            }

            if (keyboard.digit1Key.wasPressedThisFrame) Styles.Apply(0);
            if (keyboard.digit2Key.wasPressedThisFrame) Styles.Apply(1);
            if (keyboard.digit3Key.wasPressedThisFrame) Styles.Apply(2);
            if (keyboard.digit4Key.wasPressedThisFrame) Styles.Apply(3);
            if (keyboard.tabKey.wasPressedThisFrame) Styles.Next();
        }
    }
}
