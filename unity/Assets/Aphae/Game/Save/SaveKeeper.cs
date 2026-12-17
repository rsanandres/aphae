using System;
using System.Threading.Tasks;
using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// Saves the game by itself: every half minute, when a card changes, after
    /// a choice, a change to the cut, a move or a change of set, when the
    /// window loses focus, and on the way out. The bytes are put together
    /// between two frames' steps, and another thread takes them to the disk.
    ///
    /// A new game leaves the old save alone until it is worth keeping: its
    /// first card is closed, or it has run for a minute with no card up. So does
    /// one that goes on from the save before the last one, because the first
    /// time it is saved the last one gets another name. After an
    /// error in the simulation nothing is saved any more, so that a broken game
    /// never takes the place of a good save. Nor is it after another copy of the
    /// game has saved in the same folder.
    /// </summary>
    [DefaultExecutionOrder(1000)] // after everything that can change the game this frame
    public sealed class SaveKeeper : MonoBehaviour
    {
        public const float EverySeconds = 30f, WorthKeepingSeconds = 60f;

        GameRoot _root;
        SaveFile _file;
        Task _writing;
        byte[] _last;        // what is in the file, or on its way there
        float _since, _played;
        bool _worthKeeping, _failing, _looked, _told, _taken;
        (string set, EpisodeCard card, int moves, int waiting) _mark;

        /// <summary>The save that was there when the title came up, or null when nothing is saved.</summary>
        public SaveFile File => _file;
        public SavedGame Game => _file?.Game;
        /// <summary>The simulation threw an error, so what it holds now is not to be trusted.</summary>
        public bool Broken { get; private set; }
        /// <summary>How many saves have got to the disk, for tests.</summary>
        public int Written { get; private set; }
        /// <summary>How long the last one held the frame up.</summary>
        public double LastMilliseconds { get; private set; }

        /// <param name="file">The one the game goes on from, or null to look for one.</param>
        /// <param name="look">False: start as if there were none.</param>
        public static SaveKeeper Create(GameRoot root, SaveFile file, bool look = true)
        {
            var go = new GameObject("Saves");
            go.transform.SetParent(root.transform, false);
            var keeper = go.AddComponent<SaveKeeper>();
            keeper._root = root;
            keeper._file = file;
            if (file != null)
            {
                keeper._worthKeeping = !file.PutsAside;
            }
            else if (SaveFolder.Path != null)
            {
                keeper._file = new SaveFile(SaveFolder.Path);
                if (look)
                    keeper._file.Look();
                else
                    keeper._file.LookPast();
                if (keeper._file.Found != SaveFound.None)
                    Debug.Log($"[save] found: {keeper._file.Found}");
                keeper._worthKeeping = keeper._file.Found == SaveFound.None;
            }
            Application.logMessageReceived += keeper.OnLog;
            return keeper;
        }

        /// <summary>The simulation did not get to the end of something.</summary>
        public void Broke()
        {
            if (Broken)
                return;
            Broken = true;
            Debug.LogWarning("[save] the simulation threw an error, so nothing is saved from here on");
        }

        // An error that came from a button or a key and not from a step.
        void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Exception || stack == null)
                return;
            // Where it was, not what it was about: a line of the trace also names the types a method takes.
            foreach (string line in stack.Split('\n'))
            {
                string at = line.Trim();
                if (at.StartsWith("Aphae.Core.", StringComparison.Ordinal) || at.StartsWith("at Aphae.Core.", StringComparison.Ordinal))
                {
                    Broke();
                    return;
                }
            }
        }

        // Once, and only what is true: a save that could not be read is none to carry on from,
        // and one that is on its way to the disk may be the first.
        void SayItStopped()
        {
            if (_told || !Broken || _writing != null)
                return;
            _told = true;
            _root.Shell.ShowNotice(Written > 0 || Game != null ? SaveLines.Stopped : SaveLines.StoppedWithNone);
        }

        bool MaySave => _file != null && !Broken && !_taken && _worthKeeping && _root.Loop.State != RunState.Title;

        void LateUpdate()
        {
            if (_file == null || _root.Loop.State == RunState.Title)
                return;
            HearFromTheDisk();
            SayItStopped();
            var sim = _root.ActiveSim;
            var episode = _root.Episode.Running ? _root.Episode.Episode : null;
            var mark = (_root.Sets.ActiveSetId, episode?.Card, sim.Producer.Notes.Count, sim.Producer.WaitingCount);
            bool changed = _looked && !mark.Equals(_mark);
            _looked = true;
            if (!_worthKeeping)
            {
                // Another card than the one that was up, or none, means that it was closed or answered.
                if (_mark.card != null && mark.Card != _mark.card)
                    _worthKeeping = true;
                else if (mark.Card == null && _root.Loop.IsPlaying && !sim.Clock.IsPaused)
                    _worthKeeping = (_played += Time.unscaledDeltaTime) >= WorthKeepingSeconds;
            }
            _mark = mark;
            _since += Time.unscaledDeltaTime;
            if (changed || _since >= EverySeconds)
                Save();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && _root != null)
                Save();
        }

        void OnApplicationQuit() => SaveNow();

        /// <summary>Save, and do not wait for the disk. If it is still busy with the last one, this one goes next.</summary>
        public void Save()
        {
            if (!MaySave)
                return;
            HearFromTheDisk();
            if (_writing != null)
            {
                _since = EverySeconds; // with the next frame
                return;
            }
            byte[] bytes = Gather();
            if (bytes == null)
                return;
            _since = 0f;
            var file = _file;
            _writing = Task.Run(() => file.Write(bytes));
        }

        /// <summary>Save before the game goes away, and wait until it is on the disk.</summary>
        public void SaveNow()
        {
            Wait();
            Save();
            Wait();
        }

        void Wait()
        {
            if (_writing == null)
                return;
            try
            {
                _writing.Wait();
            }
            catch (AggregateException)
            {
                // looked at below
            }
            HearFromTheDisk();
        }

        // Null if there is nothing new to save, or if this is no moment for it.
        byte[] Gather()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var places = _root.Sets.Visited();
            var episode = _root.Episode.Running ? _root.Episode.Episode : null;
            if (!SavedGame.MayWrite(places, episode))
                return null;
            byte[] bytes;
            try
            {
                bytes = SavedGame.Write(_root.Sets.ActiveSetId, _root.RunSeed, places, episode);
            }
            catch (Exception error)
            {
                Failed(error);
                return null;
            }
            LastMilliseconds = clock.Elapsed.TotalMilliseconds;
            if (_last != null && bytes.AsSpan().SequenceEqual(_last))
            {
                _since = 0f;
                return null; // nothing has happened, and the one before is worth more than a copy
            }
            _last = bytes;
            return bytes;
        }

        void HearFromTheDisk()
        {
            if (_writing == null || !_writing.IsCompleted)
                return;
            var error = _writing.Exception?.InnerException;
            _writing = null;
            if (error != null)
            {
                Failed(error);
                return;
            }
            Written++;
            _failing = false;
        }

        // The old save is still there. Said once, and tried again in half a minute.
        void Failed(Exception error)
        {
            if (error is SaveTakenException)
            {
                // The other copy has the save now. This one does not try again, and has no more to say about saves.
                _taken = _told = true;
                Debug.LogWarning("[save] another copy of the game has saved here, so nothing is saved from here on");
                if (_root.Shell != null)
                    _root.Shell.ShowNotice(SaveLines.OpenTwice);
                return;
            }
            _last = null;
            _since = 0f;
            if (_failing || Broken) // and then there is nothing to try again
                return;
            _failing = true;
            Debug.LogWarning($"[save] could not save: {error.GetType().Name}");
            if (_root.Shell != null)
                _root.Shell.ShowNotice(SaveLines.CannotWrite);
        }

        void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
            Wait();
        }
    }
}
