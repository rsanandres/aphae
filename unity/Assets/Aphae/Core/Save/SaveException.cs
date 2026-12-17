using System;

namespace Aphae.Core
{
    /// <summary>Why a save cannot be opened.</summary>
    public enum SaveProblem
    {
        /// <summary>Not a save, or not all of one.</summary>
        Damaged,
        /// <summary>It is whole, but the game has changed too much since: someone or something in it is gone.</summary>
        Older,
        /// <summary>A later version of the game wrote it.</summary>
        Newer,
    }

    /// <summary>The only thing reading a save throws. The message is for a log, not for the player.</summary>
    public sealed class SaveException : Exception
    {
        public SaveProblem Problem { get; }

        public SaveException(SaveProblem problem, string message, Exception inner = null) : base(message, inner) => Problem = problem;
    }

    /// <summary>Another copy of the game has saved in the same folder, and that save is left alone.</summary>
    public sealed class SaveTakenException : Exception
    {
        public SaveTakenException() : base("another copy of the game has written the last save")
        {
        }
    }
}
