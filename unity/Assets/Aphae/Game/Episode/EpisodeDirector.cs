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
        LiveStarTab _star;
        const float WhisperSeconds = 3f;
        // How close an introduction looks, and how far below the person: the card is under them.
        const float IntroDistance = 11f, IntroDrop = 0.9f;
        const float StudioDeskEdge = -2.5f, AisleYaw = -32f;

        int _minute, _movesLeft, _tookKeyAt = -1;
        bool _introducing;
        bool _auto = true;
        float _listenUntil;

        // A night is ten hours of the room, in pieces that leave a frame its time. It is never shorter than it takes to read the card.
        const int NightSteps = 64;
        const double NightMilliseconds = 8.0;
        const float NightSeconds = 2.5f, MorningSeconds = 8f;
        readonly System.Diagnostics.Stopwatch _clock = new System.Diagnostics.Stopwatch();
        float _nightFrom, _nightAt;

        public Episode Episode { get; private set; }
        public EpisodeCards Cards => _cards;
        public EpisodeBar Bar => _bar;
        public EpisodeNote Note => _note;
        public bool Running => Episode != null && Episode.IsRunning;
        public bool CardUp => Running && Episode.Card != null;
        /// <summary>The keys are a card's: one is up, or was until this frame's press closed it.</summary>
        public bool HoldsKeys => CardUp || _star.Asking || _tookKeyAt == Time.frameCount;

        public static EpisodeDirector Create(GameRoot root)
        {
            var go = new GameObject("Episode", typeof(RectTransform));
            go.transform.SetParent(root.transform, false);
            var director = go.AddComponent<EpisodeDirector>();
            director._root = root;
            director._cards = EpisodeCards.Create(go);
            director._cards.Picked += director.Pick;
            director._cards.SkipPicked += director.Skip;
            director._cards.MomentPicked += director.PickMoment;
            director._cards.SwapPicked += director.Swap;
            director._bar = EpisodeBar.Create(root.Hud.transform);
            director._note = EpisodeNote.Create(root.Hud.transform);
            director._star = new LiveStarTab(root);
            return director;
        }

        /// <summary>From the title: a fresh simulation of the episode's set, and the first card over it.</summary>
        public void Begin(string venue = null)
        {
            if (_root.Loop.State != RunState.Title)
                return;
            venue ??= PlayableSetController.DefaultSetId;
            var set = PlayableSetDefinition.Load(venue);
            if (set == null)
            {
                Debug.LogError($"[episode] no data for the set '{venue}'");
                _root.Loop.StartRun();
                return;
            }
            var sim = Episode.Stage(set, _root.RunSeed);
            Follow(new Episode(sim));
            ShowCard(); // first, so that nobody is seen changing places
            _root.Sets.Show(venue, sim);
            _root.Hud.ShowSetButton(false);
            _root.Loop.StartRun();
            _root.Shell.Refresh(instant: true); // the card is up already, so the title does not fade out over it
            _bar.Show(Episode.Status());
        }

        void Follow(Episode episode)
        {
            if (Episode != null)
            {
                Episode.CardChanged -= ShowCard;
                Episode.Said -= OnSaid;
                Episode.Told -= OnTold;
                Episode.Morning -= OnMorning;
            }
            _root.Hud.SetPace(1);
            Episode = episode;
            _minute = _movesLeft = -1;
            Episode.CardChanged += ShowCard;
            Episode.Said += OnSaid;
            Episode.Told += OnTold;
            Episode.Morning += OnMorning;
        }

        /// <summary>Go on with an episode from a save. Its set is on screen already, and the title is gone.</summary>
        public void GoOn(Episode episode)
        {
            Follow(episode);
            ShowCard();
            _root.Hud.ShowSetButton(false);
            if (Episode.Phase == EpisodePhase.Night)
                FallAsleep();
        }

        /// <summary>Step the episode. False when there is none, and the simulation is the game's to step.</summary>
        public bool Advance(float realDelta)
        {
            if (!Running)
                return false;
            if (Episode.Phase == EpisodePhase.Night)
            {
                RunNight();
                return true;
            }
            if (_star.Asking)
                return true; // hold the exchange until the player answers
            // A manual 2x or 3x selects that exact speed. Do not multiply
            // it again or jump back to fast forward when they return to 1x.
            if (Episode.Sim.Clock.SpeedIndex > 1)
                _auto = false;
            int pace = _auto && !_root.Producer.Open && !_root.Inspector.Visible && !_root.CloseUp.Active &&
                Time.time >= _listenUntil && !CardUp ? Episode.DayPace : 1;
            _root.Hud.SetPace(pace);
            Episode.Advance(realDelta * pace);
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
            switch (Episode.Card.Kind)
            {
                case EpisodeCardKind.Cut:
                    if (option == 0) Episode.ShowCut();
                    else Episode.LeaveCut();
                    break;
                case EpisodeCardKind.Wrap:
                case EpisodeCardKind.Grades:
                    if (option == 0) Episode.StartCut();
                    else if (option == 1) _root.NewDay(episode: true);
                    else KeepWatching(option == 3);
                    break;
                case EpisodeCardKind.LastTime:
                case EpisodeCardKind.Verdict:
                    if (option == 0) Episode.ShowWeek();
                    else if (option == 1) _root.NewDay(episode: true);
                    else KeepWatching();
                    break;
                case EpisodeCardKind.Week:
                    if (option == 0) Episode.ReviewScreening();
                    else BeginDay(option - 1);
                    break;
                default:
                    Episode.Answer(option);
                    break;
            }
        }

        void PickMoment(int id) => OnTheDesk(() => Episode.PickMoment(id));
        void Swap(int place) => OnTheDesk(() => Episode.SwapMoments(place));

        void OnTheDesk(System.Action what)
        {
            if (!CardUp || Episode.Card.Kind != EpisodeCardKind.Cut || !_root.Loop.IsPlaying)
                return;
            if (_root.Audio != null)
                _root.Audio.PlayClick();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            what();
        }

        void Skip()
        {
            if (!_root.Loop.IsPlaying)
                return;
            if (_root.Audio != null)
                _root.Audio.PlayClick();
            Episode.SkipOpening();
        }

        void BeginDay(int index)
        {
            var venues = EpisodeCallSheet.Sets;
            if (index < 0 || index >= venues.Count) return;
            var next = Episode.NextDay(PlayableSetDefinition.Load(venues[index]));
            if (next == null) return;
            Follow(next);
            _root.Sets.Show(next.Sim.SetId, next.Sim);
            _root.Hud.ShowSetButton(false);
            ShowCard();
            _root.Audio?.PlaySting();
        }

        void KeepWatching(bool broadcast = false)
        {
            if (broadcast) Episode.BroadcastCut();
            else Episode.KeepWatching();
            _note.Clear();
            _bar.Show("");
            if (!Running)
            {
                _root.Hud.ShowSetButton(true);
                return;
            }
            FallAsleep(); // there was a cut
        }

        void FallAsleep()
        {
            _nightFrom = Episode.Sim.Clock.GameMinutes;
            _nightAt = Time.unscaledTime;
            _root.Hush(true);
        }

        // As much of the night as fits next to a frame. The room behind the card is not to be seen or heard,
        // and the card stays long enough to read.
        void RunNight()
        {
            if (!_root.Loop.IsPlaying)
                return;
            _clock.Restart();
            while (_clock.Elapsed.TotalMilliseconds < NightMilliseconds)
            {
                float left = Episode.Cut.due - Episode.Sim.Clock.GameMinutes;
                if (left <= 1f && Time.unscaledTime - _nightAt < NightSeconds)
                    break;
                if (!Episode.RunNight(NightSteps))
                    return;
            }
            float ran = Mathf.InverseLerp(_nightFrom, Episode.Cut.due, Episode.Sim.Clock.GameMinutes);
            _cards.SetNight(Mathf.Min(ran, (Time.unscaledTime - _nightAt) / NightSeconds));
        }

        // 08:00. They have all seen it, and the game goes on as free play.
        void OnMorning(System.Collections.Generic.IReadOnlyList<(AgentSim who, string line)> said, System.Collections.Generic.IReadOnlyList<string> notes)
        {
            _root.Hush(false);
            _root.Hud.ShowSetButton(true);
            foreach (string note in notes)
                _note.Show(note);
            foreach (var (who, line) in said)
                OnSaid(who, line, MorningSeconds);
        }

        void ShowCard()
        {
            var card = Running ? Episode.Card : null;
            if (Episode?.Phase == EpisodePhase.Screening && _root.Hushed)
                _root.Hush(false);
            _cards.Screening = Episode;
            if (card != null) _root.Hud.SetPace(1);
            if (card != null && _root.CloseUp != null)
                _root.CloseUp.Leave();
            _cards.Show(card, card != null && Episode.Phase == EpisodePhase.Opening ? Episode.Words.Say("button_skip") : "", Episode?.Sim.SetId);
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
            // The cast swaps places each episode. Look past the Studio monitor
            // from the aisle for whoever drew the spot behind it.
            bool behindDesk = view != null && _root.Sets.ActiveSetId == PlayableSetController.DefaultSetId
                && view.transform.position.x < StudioDeskEdge;
            _root.CameraRig.GoTo(view == null ? home.Value : new CameraBookmark("intro", behindDesk ? AisleYaw : home.Value.Yaw, home.Value.Pitch, IntroDistance,
                view.transform.position - Vector3.up * IntroDrop));
        }

        void HoldInput(bool held)
        {
            // Nothing behind the wrap and what follows it is worth a look, and they need the whole screen.
            _root.Hud.Canvas.enabled = !(held && Episode.Card?.Kind >= EpisodeCardKind.Wrap);
            bool playing = _root.Loop.IsPlaying && !held;
            if (_root.CameraRig != null)
                _root.CameraRig.InputEnabled = playing;
            if (_root.Selection != null)
                _root.Selection.InputEnabled = playing;
        }

        // A live reply, the tape, or the cut.
        void OnSaid(AgentSim agent, string line, float seconds)
        {
            _listenUntil = Time.time + seconds;
            var view = _root.ViewOf(agent);
            if (view != null)
            {
                if (Episode.ShowingReply && Episode.LiveExchange?.ObservedLine == line)
                    _root.Bubbles.ShowReply(view, line, seconds, Episode.LiveExchange.Kind == "kind");
                else
                    _root.Bubbles.ShowInFull(view, line, seconds);
            }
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
            {
                if (Running && NoteIsReadable())
                {
                    var keys = Keyboard.current;
                    if (keys != null && keys.tKey.wasPressedThisFrame && !UiKit.HasModifier(keys))
                    {
                        _auto = !_auto;
                        if (_auto && Episode.Sim.Clock.SpeedIndex > 1)
                            Episode.Sim.Clock.SetSpeed(1);
                        _root.Hud.ShowBanner(_auto ? "Auto pace" : "Manual pace");
                    }
                    _star.Keys(keys);
                }
                return;
            }
            HoldInput(true);
            var keyboard = Keyboard.current;
            if (keyboard != null && _root.Loop.IsPlaying && _cards.Ready && !UiKit.HasModifier(keyboard))
                TakeKeys(keyboard);
        }

        // After everything that can open a menu or cut to the booth this frame.
        void LateUpdate()
        {
            bool readable = NoteIsReadable();
            _note.Tick(Time.unscaledDeltaTime, readable);
            _star.Refresh(readable && Running ? Episode : null);
        }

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
                    if (GoesOn(keyboard)) option = 0;
                    else if (keyboard.pKey.wasPressedThisFrame) option = 1;
                    else if (keyboard.kKey.wasPressedThisFrame) option = 2;
                    break;
                case EpisodeCardKind.Cut:
                    if (TakeDeskKeys(keyboard))
                        return;
                    if (GoesOn(keyboard)) option = 0;
                    else if (keyboard.bKey.wasPressedThisFrame) option = 1;
                    break;
                case EpisodeCardKind.Week:
                    if (keyboard.bKey.wasPressedThisFrame) option = 0;
                    else if (Episode.Week.Count < Episode.Days)
                        for (int i = 0; i < EpisodeCallSheet.Sets.Count; i++)
                            if (keyboard[Key.Digit1 + i].wasPressedThisFrame || keyboard[Key.Numpad1 + i].wasPressedThisFrame)
                                option = i + 1;
                    break;
                case EpisodeCardKind.LastTime:
                case EpisodeCardKind.Verdict:
                    if (GoesOn(keyboard)) option = 0;
                    else if (keyboard.kKey.wasPressedThisFrame) option = 2;
                    else if (Episode.Card.Kind == EpisodeCardKind.Verdict && keyboard.pKey.wasPressedThisFrame) option = 1;
                    break;
                case EpisodeCardKind.Grades: // Enter does not leave it at this cut by mistake
                    if (keyboard.nKey.wasPressedThisFrame) option = 3;
                    else if (keyboard.cKey.wasPressedThisFrame) option = 0;
                    else if (keyboard.pKey.wasPressedThisFrame) option = 1;
                    else if (keyboard.kKey.wasPressedThisFrame) option = 2;
                    break;
                case EpisodeCardKind.Night:
                    break;
                default:
                    if (GoesOn(keyboard)) option = 0;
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

        static bool GoesOn(Keyboard keyboard) => keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame;

        // 1 to 9 put a moment in or take it out, N and M let two neighbours change over, and Backspace takes the last one out.
        bool TakeDeskKeys(Keyboard keyboard)
        {
            var moments = Episode.Card.Moments;
            int id = -1;
            for (int i = 0; i < moments.Count && i < 9; i++)
                if (keyboard[Key.Digit1 + i].wasPressedThisFrame || keyboard[Key.Numpad1 + i].wasPressedThisFrame)
                    id = moments[i].Id;
            if (keyboard.backspaceKey.wasPressedThisFrame)
                for (int place = EpisodeCut.Places - 1; place >= 0 && id < 0; place--)
                    id = Episode.Cut.picks[place];
            int swap = keyboard.nKey.wasPressedThisFrame ? 0 : keyboard.mKey.wasPressedThisFrame ? 1 : -1;
            if (id < 0 && swap < 0)
                return false;
            _tookKeyAt = Time.frameCount;
            if (id >= 0) PickMoment(id);
            else Swap(swap);
            return true;
        }
    }
}
