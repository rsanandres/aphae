using System.Collections.Generic;

namespace Aphae.Core
{
    /// <summary>One person letting another in on a secret.</summary>
    public readonly struct Telling
    {
        public readonly string From;
        public readonly string To;
        public readonly float Minutes;

        public Telling(string from, string to, float minutes)
        {
            From = from;
            To = to;
            Minutes = minutes;
        }
    }

    /// <summary>
    /// Something one agent hides from the others, and who has been told.
    /// Port of scripts/data/secret_state.gd. People are kept by id; what it
    /// says is put together by <see cref="Secrets.Say"/>, for the booth only.
    /// </summary>
    public sealed class Secret
    {
        /// <summary>Who a telling is from when it was the producer's tape and not a person.</summary>
        public const string Tape = "tape";

        readonly List<Telling> _tellings = new List<Telling>();

        public string Id { get; }
        public string Owner { get; }
        /// <summary>The memory it grew out of, or null for one they arrived with.</summary>
        public Memory Source { get; }
        /// <summary>The person it is about, or empty.</summary>
        public string About => Source != null ? Source.Who : "";
        /// <summary>The words, with {who} and {object} still to fill in.</summary>
        internal string Template { get; }
        /// <summary>Whether the person it is about would be glad to hear it.</summary>
        public bool Warm { get; }
        public float Minutes { get; }

        /// <summary>Everyone who has been told, by whom and when, in order. Never the owner or the person it is about.</summary>
        public IReadOnlyList<Telling> Tellings => _tellings;
        /// <summary>Out in the open: enough people know that it is not a secret any more.</summary>
        public bool Exposed { get; internal set; }
        /// <summary>The owner has said it in the booth, so the player knows. The others still do not.</summary>
        public bool Admitted { get; internal set; }

        internal Secret(string id, string owner, string template, float minutes, Memory source = null, bool warm = false)
        {
            Id = id;
            Owner = owner;
            Template = template;
            Minutes = minutes;
            Source = source;
            Warm = warm;
        }

        public bool KnownBy(string who) => _tellings.Exists(telling => telling.To == who);
        /// <summary>Whether someone other than the owner told it to anyone.</summary>
        public bool PassedOnBy(string who) => who != Owner && _tellings.Exists(telling => telling.From == who);
        public bool ToldByOwner(string who) => _tellings.Exists(telling => telling.To == who && telling.From == Owner);

        internal void Told(string from, string to, float minutes) => _tellings.Add(new Telling(from, to, minutes));
    }
}
