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
        int _minute;

        public Episode Episode { get; private set; }
        public EpisodeCards Cards => _cards;
        public EpisodeBar Bar => _bar;
        public bool Running => Episode != null && Episode.IsRunning;
        public bool CardUp => Running && Episode.Card != null;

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
            ShowCard(); // first, so that nobody is seen changing places
            _root.Sets.Show(data.set, sim);
            _root.Hud.ShowSetButton(false);
            _root.Loop.StartRun();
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
            HoldInput(card != null);
            if (card != null && card.Kind == EpisodeCardKind.Headline && _root.Audio != null)
                _root.Audio.PlaySting();
        }

        void HoldInput(bool held)
        {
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

        void Update()
        {
            if (!CardUp)
                return;
            HoldInput(true); // the menus give it back when they close
            var keyboard = Keyboard.current;
            // Only a card with one way on takes a key. A choice is never made by a stray one.
            if (keyboard != null && _root.Loop.IsPlaying && _cards.Ready && !Episode.Card.MustChoose &&
                (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
                Pick(0);
        }
    }
}
