using Aphae.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Aphae.Game
{
    /// <summary>
    /// Runs an episode on screen: starts it in its set, steps it, puts up its
    /// cards and hands the answers back. The rules are in Core/Episode and
    /// the look is in <see cref="EpisodeCards"/> and <see cref="EpisodeBar"/>.
    /// With no episode running it does nothing at all.
    /// </summary>
    [DefaultExecutionOrder(-60)] // a key that closes a card is not also a key for the game behind it
    public sealed class EpisodeDirector : MonoBehaviour
    {
        GameRoot _root;
        EpisodeCards _cards;
        EpisodeBar _bar;
        EpisodeNote _note;
        const float WhisperSeconds = 3f;
        // How close an introduction looks, and how far below the person: the card is under them.
        const float IntroDistance = 11f, IntroDrop = 0.9f;

        int _minute, _movesLeft, _tookKeyAt = -1;
        bool _introducing;

        public Episode Episode { get; private set; }
        public EpisodeCards Cards => _cards;
        public EpisodeBar Bar => _bar;
        public EpisodeNote Note => _note;
        public bool Running => Episode != null && Episode.IsRunning;
        public bool CardUp => Running && Episode.Card != null;
        /// <summary>The keys are a card's: one is up, or was until this frame's press closed it.</summary>
        public bool HoldsKeys => CardUp || _tookKeyAt == Time.frameCount;

        public static EpisodeDirector Create(GameRoot root)
        {
            var go = new GameObject("Episode", typeof(RectTransform));
            go.transform.SetParent(root.transform, false);
            var director = go.AddComponent<EpisodeDirector>();
            director._root = root;
            director._cards = EpisodeCards.Create(go);
            director._cards.Picked += director.Pick;
            director._cards.SkipPicked += director.Skip;
            director._bar = EpisodeBar.Create(root.Hud.transform);
            director._note = EpisodeNote.Create(root.Hud.transform);
            return director;
        }

        /// <summary>From the title: a fresh simulation of the episode's set, and the first card over it.</summary>
        public void Begin()
        {
            if (_root.Loop.State != RunState.Title)
                return;
            var data = EpisodeData.Load();
            var set = PlayableSetDefinition.Load(data.set);
            if (set == null)
            {
                Debug.LogError($"[episode] no data for the set '{data.set}'");
                _root.Loop.StartRun();
                return;
            }
            var sim = Episode.Stage(set, _root.RunSeed);
            Episode = new Episode(sim, data);
            Episode.CardChanged += ShowCard;
            Episode.Said += OnSaid;
            Episode.Told += OnTold;
            ShowCard(); // first, so that nobody is seen changing places
            _root.Sets.Show(data.set, sim);
            _root.Hud.ShowSetButton(false);
            _root.Loop.StartRun();
            _root.Shell.Refresh(instant: true); // the card is up already, so the title does not fade out over it
            _bar.Show(Episode.Status());
        }

        /// <summary>Step the episode. False when there is none, and the simulation is the game's to step.</summary>
        public bool Advance(float realDelta)
        {
            if (!Running)
                return false;
            Episode.Advance(realDelta);
            int minute = (int)Episode.Sim.Clock.GameMinutes;
            if (minute != _minute)
                _bar.Show(Episode.Status());
            _minute = minute;
            return true;
        }

        void Pick(int option)
        {
            if (!CardUp || !_root.Loop.IsPlaying)
                return;
            if (_root.Audio != null)
                _root.Audio.PlayClick();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null); // or Enter would press it again
            if (Episode.Card.Kind != EpisodeCardKind.Wrap)
                Episode.Answer(option);
            else if (option == 0)
                _root.NewDay(episode: true);
            else
                KeepWatching();
        }

        void Skip()
        {
            if (!_root.Loop.IsPlaying)
                return;
            if (_root.Audio != null)
                _root.Audio.PlayClick();
            Episode.SkipOpening();
        }

        void KeepWatching()
        {
            Episode.KeepWatching();
            _note.Clear();
            _bar.Show("");
            _root.Hud.ShowSetButton(true);
        }

        void ShowCard()
        {
            var card = Running ? Episode.Card : null;
            if (card != null && _root.CloseUp != null)
                _root.CloseUp.Leave();
            _cards.Show(card, card != null && Episode.Phase == EpisodePhase.Opening ? Episode.Words.Say("button_skip") : "");
            _bar.Show(Running ? Episode.Status() : "");
            // The wrap turns the HUD off. Drop the line first, or Keep watching puts it back up.
            if (card != null && card.Kind == EpisodeCardKind.Wrap)
            {
                _root.Producer?.DismissResult();
                _note.Clear();
            }
            HoldInput(card != null);
            _note.Tick(0f, NoteIsReadable()); // gone with this frame, not the next
            Introduce(card);
            if (card != null && card.Kind == EpisodeCardKind.Headline && _root.Audio != null)
                _root.Audio.PlaySting();
        }

        // Look at whoever is being introduced, and go back to the set's own view after the last of them.
        void Introduce(EpisodeCard card)
        {
            var home = _root.CameraRig.HomeBookmark;
            if (home == null || (card?.Kind != EpisodeCardKind.Intro && !_introducing))
                return;
            _introducing = card?.Kind == EpisodeCardKind.Intro;
            var view = _introducing ? _root.ViewOf(card.Who) : null;
            _root.CameraRig.GoTo(view == null ? home.Value : new CameraBookmark("intro", home.Value.Yaw, home.Value.Pitch, IntroDistance,
                view.transform.position - Vector3.up * IntroDrop));
        }

        void HoldInput(bool held)
        {
            // Nothing behind the wrap is worth a look, and it needs the whole screen.
            _root.Hud.Canvas.enabled = !(held && Episode.Card?.Kind == EpisodeCardKind.Wrap);
            bool playing = _root.Loop.IsPlaying && !held;
            if (_root.CameraRig != null)
                _root.CameraRig.InputEnabled = playing;
            if (_root.Selection != null)
                _root.Selection.InputEnabled = playing;
        }

        void OnSaid(AgentSim agent, string line, float seconds)
        {
            var view = _root.ViewOf(agent);
            if (view != null)
                _root.Bubbles.Show(view, line, seconds);
        }

        // Two people lean in, and a line in the corner says who told whom.
        void OnTold(AgentSim who, AgentSim whom, string line)
        {
            _root.ViewOf(who)?.Whisper(whom, WhisperSeconds);
            _root.ViewOf(whom)?.Whisper(who, WhisperSeconds);
            _note.Show(line);
        }

        // Behind a card, a menu or a close-up nobody can read it, and that time does not count.
        bool NoteIsReadable() => !CardUp && _root.Hud.Canvas.enabled && _root.Loop.IsPlaying && (_root.Shell == null || !_root.Shell.MenuUp) &&
            (_root.CloseUp == null || !_root.CloseUp.Active);

        void Update()
        {
            if (Running && Episode.Desk.MovesLeft != _movesLeft)
            {
                // A move can be made while the clock stands still.
                _movesLeft = Episode.Desk.MovesLeft;
                _bar.Show(Episode.Status());
            }
            if (!CardUp)
                return;
            HoldInput(true);
            var keyboard = Keyboard.current;
            if (keyboard != null && _root.Loop.IsPlaying && _cards.Ready && !UiKit.HasModifier(keyboard))
                TakeKeys(keyboard);
        }

        // After everything that can open a menu or cut to the booth this frame.
        void LateUpdate() => _note.Tick(Time.unscaledDeltaTime, NoteIsReadable());

        // The keys written on the buttons. Enter and Space go on from a card with one way on, and never choose.
        void TakeKeys(Keyboard keyboard)
        {
            int option = -1;
            switch (Episode.Card.Kind)
            {
                case EpisodeCardKind.Choice:
                    if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame) option = 0;
                    else if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame) option = 1;
                    else if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame) option = 2;
                    break;
                case EpisodeCardKind.Wrap:
                    if (keyboard.pKey.wasPressedThisFrame) option = 0;
                    else if (keyboard.kKey.wasPressedThisFrame) option = 1;
                    break;
                default:
                    if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame) option = 0;
                    break;
            }
            bool skip = _cards.SkipButton != null && keyboard.xKey.wasPressedThisFrame;
            if (option < 0 && !skip)
                return;
            _tookKeyAt = Time.frameCount;
            if (option >= 0)
                Pick(option);
            else
                Skip();
        }
    }
}
