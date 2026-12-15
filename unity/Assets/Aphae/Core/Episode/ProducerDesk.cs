using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>Something the producer did to the cast, in words the player has already been shown.</summary>
    public readonly struct ProducerDeed
    {
        public readonly string Text;
        public readonly float Minutes;
        public readonly AgentSim Who;

        public ProducerDeed(string text, float minutes, AgentSim who)
        {
            Text = text;
            Minutes = minutes;
            Who = who;
        }
    }

    /// <summary>All an episode needs to know about the producer: how far each person trusts them, and the moves they made.</summary>
    public interface IProducerDesk
    {
        /// <summary>0 to 100.</summary>
        float TrustOf(AgentSim agent);
        void SetTrust(AgentSim agent, float value);
        int MovesLeft { get; }
        /// <summary>Moves that came to something, oldest first.</summary>
        IReadOnlyList<ProducerDeed> Deeds { get; }
    }

    /// <summary>Until the producer's moves are in the game: trust kept here, and no moves.</summary>
    public sealed class StandInProducerDesk : IProducerDesk
    {
        const float Unlisted = 55f;

        readonly Dictionary<string, float> _trust = new Dictionary<string, float>();

        public StandInProducerDesk(EpisodeData data)
        {
            foreach (var row in data.standInTrust)
                _trust[row.id] = row.trust;
        }

        public float TrustOf(AgentSim agent) => _trust.TryGetValue(agent.Id, out float trust) ? trust : Unlisted;
        public void SetTrust(AgentSim agent, float value) => _trust[agent.Id] = Mathf.Clamp(value, 0f, 100f);
        public int MovesLeft => 0;
        public IReadOnlyList<ProducerDeed> Deeds { get; } = new List<ProducerDeed>();
    }
}
