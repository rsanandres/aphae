using System;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// How much the cast already trust each other when a run begins, from
    /// Resources/Data/relationships.json. Only trust: how much they like
    /// each other still starts at nothing and is earned in play.
    /// </summary>
    public sealed class StartingTrust
    {
#pragma warning disable 0649
        [Serializable]
        sealed class Data
        {
            public Person[] starting_trust;
        }

        [Serializable]
        sealed class Person
        {
            public string from;
            public Toward[] toward;
        }

        [Serializable]
        sealed class Toward
        {
            public string id;
            public float trust;
        }
#pragma warning restore 0649

        readonly Person[] _people;

        StartingTrust(Person[] people) => _people = people ?? new Person[0];

        public static StartingTrust Load()
        {
            var asset = Resources.Load<TextAsset>("Data/relationships");
            return new StartingTrust(asset != null ? JsonUtility.FromJson<Data>(asset.text)?.starting_trust : null);
        }

        /// <summary>0 to 100; zero for a pair the file does not mention.</summary>
        public float Between(string from, string to)
        {
            var person = Array.Find(_people, p => p.from == from);
            var toward = person?.toward != null ? Array.Find(person.toward, t => t.id == to) : null;
            return toward != null ? Mathf.Clamp(toward.trust, 0f, 100f) : 0f;
        }

        /// <summary>Set what one agent feels toward another, if the file says anything about them.</summary>
        internal void Apply(AgentSim from, AgentSim to)
        {
            float trust = Between(from.Id, to.Id);
            if (trust > 0f)
                from.Relationships.With(to.Name).Trust = trust;
        }
    }
}
