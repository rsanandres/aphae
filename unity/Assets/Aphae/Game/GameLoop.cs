using System;

namespace Aphae.Game
{
    public enum RunState
    {
        Title,
        Playing,
        Paused,
    }

    /// <summary>
    /// The one owner of run state. Aphae is a sandbox: there is no winning
    /// or losing, so a run is simply watched, paused, or started afresh.
    /// Menus, audio and feel subscribe here and never reach into gameplay.
    /// </summary>
    public sealed class GameLoop
    {
        public RunState State { get; private set; }
        /// <summary>Raised with the previous and the new state.</summary>
        public event Action<RunState, RunState> StateChanged;

        public GameLoop(RunState initial = RunState.Title) => State = initial;

        public bool IsPlaying => State == RunState.Playing;

        public void StartRun()
        {
            if (State == RunState.Title)
                Set(RunState.Playing);
        }

        public void Pause()
        {
            if (State == RunState.Playing)
                Set(RunState.Paused);
        }

        public void Resume()
        {
            if (State == RunState.Paused)
                Set(RunState.Playing);
        }

        public void TogglePause()
        {
            if (State == RunState.Playing)
                Pause();
            else if (State == RunState.Paused)
                Resume();
        }

        void Set(RunState state)
        {
            var old = State;
            State = state;
            StateChanged?.Invoke(old, state);
        }
    }
}
