using System.Collections.Generic;

namespace Aphae.Core
{
    /// <summary>All an episode needs to know about the producer: how far each person trusts them, and the moves they made.</summary>
    public interface IProducerDesk
    {
        /// <summary>0 to 100.</summary>
        float TrustOf(AgentSim agent);
        void SetTrust(AgentSim agent, float value);
        int MovesLeft { get; }
        /// <summary>
        /// The moves that were made, oldest first, each with the last thing
        /// that is known of it. One that is still Waiting has come to nothing
        /// yet. A move that was taken back is not one.
        /// </summary>
        IReadOnlyList<ProducerNote> Deeds { get; }
    }

    /// <summary>The producer of a simulation (Core/Producer.cs), as an episode sees them.</summary>
    public sealed class ProducerDesk : IProducerDesk
    {
        readonly Producer _producer;

        public ProducerDesk(Producer producer) => _producer = producer;

        public float TrustOf(AgentSim agent) => _producer.TrustOf(agent);
        public void SetTrust(AgentSim agent, float value) => _producer.SetTrust(agent, value);
        public int MovesLeft => _producer.MovesLeft;

        public IReadOnlyList<ProducerNote> Deeds
        {
            get
            {
                var deeds = new List<ProducerNote>();
                foreach (var note in _producer.Notes)
                {
                    if (note.A == null)
                        continue; // not about a move: nobody picked, or none left
                    // Whatever was waiting for this is now this.
                    int waiting = deeds.FindLastIndex(d => d.Outcome == ProducerOutcome.Waiting && d.Move == note.Move && d.A == note.A && d.B == note.B);
                    if (waiting >= 0)
                        deeds.RemoveAt(waiting);
                    if (note.Outcome != ProducerOutcome.Returned)
                        deeds.Add(note);
                }
                return deeds;
            }
        }
    }
}
