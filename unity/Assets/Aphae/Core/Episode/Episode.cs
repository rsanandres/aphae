using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    public enum EpisodePhase
    {
        /// <summary>The title and the five introductions. The clock is held.</summary>
        Opening,
        /// <summary>No tape yet.</summary>
        Morning,
        /// <summary>There is a tape, and time until the choice.</summary>
        Midday,
        /// <summary>The choice is made, and this is what comes of it.</summary>
        Evening,
        /// <summary>The closing cards. The clock is held.</summary>
        Closing,
        /// <summary>The episode has let go of the simulation.</summary>
        Over,
    }

    /// <summary>
    /// One day with a start, a choice and an ending, played on top of an
    /// ordinary simulation. It waits for someone to admit a secret (and sends
    /// someone if nobody does), asks the player what to do with the tape, lets
    /// that play out and says what happened.
    ///
    /// It owns the stepping while it runs: equal steps of game time at every
    /// speed, none while a card is up. The same seed, with the same choice,
    /// gives the same episode however it was watched. Its own random numbers
    /// decide the reactions, so the simulation's are left alone, and once it
    /// is <see cref="EpisodePhase.Over"/> nothing of it is left behind but
    /// what people remember.
    /// </summary>
    public sealed class Episode
    {
        /// <summary>Game minutes in one step. A power of two, so a day of them adds up exactly.</summary>
        public const float StepMinutes = 1f / 128f;
        // Further behind than this is a hitch, and what is still owed is dropped. No step is ever made longer.
        const int MostStepsAtOnce = 128;

        readonly List<EpisodeRecord> _records = new List<EpisodeRecord>();
        readonly List<Secret> _out = new List<Secret>();
        readonly Dictionary<string, float> _trustAtStart = new Dictionary<string, float>();
        readonly Queue<EpisodeCard> _cards = new Queue<EpisodeCard>();
        readonly Func<AgentSim, Decision> _brain;
        readonly float _dayStart;
        readonly BoothCall _call;
        double _owed;
        bool _outNoted;
        int _minute, _tellingsSeen, _speedBefore = 1;

        public Simulation Sim { get; }
        public EpisodeData Data { get; }
        public EpisodeWords Words { get; }
        public IProducerDesk Desk { get; }
        internal System.Random Rng { get; }
        internal EpisodeFallout Fallout { get; }

        public EpisodePhase Phase { get; private set; } = EpisodePhase.Opening;
        /// <summary>The card that is up, or null. While there is one, no time passes.</summary>
        public EpisodeCard Card { get; private set; }
        /// <summary>Steps taken so far.</summary>
        public int Steps { get; private set; }

        /// <summary>The confession the choice is, or will be, about. Null until there is one.</summary>
        public Confession Tape { get; private set; }
        public AgentSim Owner => Tape?.Agent;
        /// <summary>The choice was about a secret that had already got out.</summary>
        public bool WasKnown { get; private set; }
        public EpisodeChoice Choice { get; private set; }
        public float ChoiceMinutes { get; private set; } = float.MaxValue;
        public EpisodeEnding Ending { get; private set; }
        /// <summary>The tape came from someone who was sent.</summary>
        public bool TapeWasSent { get; private set; }
        /// <summary>Someone was sent because every tape there was had got out.</summary>
        public bool SentAgain { get; private set; }
        /// <summary>What a warned owner decided to do, or null if nobody was warned.</summary>
        public WarnAnswer? WarnAnswer => Fallout.Answer;
        /// <summary>How many times anyone was sent to the booth.</summary>
        public int TimesSent { get; private set; }
        /// <summary>Everything that happened that a closing card may speak of, in order.</summary>
        public IReadOnlyList<EpisodeRecord> Records => _records;

        public event Action CardChanged;
        /// <summary>Someone says something to nobody in particular: who, what, and game seconds to show it.</summary>
        public event Action<AgentSim, string, float> Said;
        /// <summary>The secret on the tape went from one person to another: who, whom, and a line that says so.</summary>
        public event Action<AgentSim, AgentSim, string> Told;

        public Episode(Simulation sim, EpisodeData data = null, IProducerDesk desk = null)
        {
            Sim = sim;
            Data = data ?? EpisodeData.Load();
            Desk = desk ?? new ProducerDesk(sim.Producer);
            Words = EpisodeWords.Load(sim.Seed);
            // Not the stream of Secrets, the producer or the words.
            Rng = new System.Random(unchecked(sim.Seed * 69069 + 362437));
            Rng.Next(); // the first sample follows the seed too closely
            _dayStart = (sim.Clock.Day - 1) * 1440f;
            _minute = (int)sim.Clock.GameMinutes;
            _call = new BoothCall(this);
            Fallout = new EpisodeFallout(this);
            foreach (var agent in sim.Agents)
                _trustAtStart[agent.Id] = Desk.TrustOf(agent);

            _brain = sim.Brain;
            sim.Secrets.NobodyPassesOn = true;
            sim.Secrets.HasUnknownTeller = Fallout.Spread.HasUnknownTeller;
            sim.Secrets.WasTold += OnTold;
            sim.Brain = Think;
            sim.Secrets.Admitted += OnAdmitted;
            sim.Secrets.Exposed += OnExposed;
            sim.Remembered += OnRemembered;
            sim.Conversations.Started += Fallout.OnTalkStarted;
            sim.Conversations.Ended += Fallout.OnTalkEnded;
            sim.Conversations.Ended += Fallout.Spread.OnTalkEnded;

            Words.With("choice", Data.choice).With("end", Data.end);
            _cards.Enqueue(Opening());
            foreach (var agent in sim.Agents)
                _cards.Enqueue(Intro(agent));
            NextCard();
        }

        /// <summary>
        /// The simulation an episode starts from: the set with its cast in a
        /// shuffled order, each starting where another of them might have. Who
        /// is free to go to the booth first varies with the seed that way.
        /// Free play starts from the set as it is written.
        /// </summary>
        public static Simulation Stage(PlayableSetDefinition set, int seed)
        {
            var rng = new System.Random(unchecked(seed * 1566083941 + 6151));
            rng.Next(); // the first sample follows the seed too closely
            int[] Shuffled()
            {
                var order = new int[set.spawns.Length];
                for (int i = 0; i < order.Length; i++)
                {
                    int j = rng.Next(i + 1);
                    order[i] = order[j];
                    order[j] = i;
                }
                return order;
            }
            int[] people = Shuffled(), places = Shuffled();
            var written = set.spawns;
            var shuffled = new SetSpawnPoint[written.Length];
            for (int i = 0; i < shuffled.Length; i++)
                shuffled[i] = new SetSpawnPoint
                {
                    id = written[people[i]].id, displayName = written[people[i]].displayName,
                    col = written[places[i]].col, row = written[places[i]].row,
                };
            set.spawns = shuffled;
            try
            {
                return PlayableSetBuilder.CreateSimulation(set, seed);
            }
            finally
            {
                set.spawns = written; // the definition may be shared with free play
            }
        }

        internal float Now => Sim.Clock.GameMinutes;
        internal float At(string time) => _dayStart + EpisodeData.Minutes(time);
        public float TrustAtStart(AgentSim agent) => _trustAtStart[agent.Id];
        public bool IsRunning => Phase != EpisodePhase.Over;

        // --- Time ---

        /// <summary>
        /// Advance by real seconds at the clock's speed. A faster speed and a
        /// longer frame take more steps, never bigger ones.
        /// </summary>
        public void Advance(float realDelta)
        {
            if (!IsRunning || Card != null || Sim.Clock.IsPaused || realDelta <= 0f)
                return;
            _owed += (double)realDelta * Sim.Clock.CurrentSpeed;
            for (int i = 0; _owed >= StepMinutes && Card == null; i++)
            {
                if (i >= MostStepsAtOnce)
                {
                    _owed %= StepMinutes;
                    break;
                }
                _owed -= StepMinutes;
                Step();
            }
        }

        /// <summary>One step. Does nothing while a card is up.</summary>
        public void Step()
        {
            if (!IsRunning || Card != null)
                return;
            Steps++;
            Sim.Step(StepMinutes);
            int minute = (int)Sim.Clock.GameMinutes;
            if (minute == _minute)
                return;
            _minute = minute;
            EachMinute();
        }

        void EachMinute()
        {
            NoteTellings();
            if (Sim.Pace == null && Now >= At(Data.pace.from))
                Sim.Pace = new EpisodePace(Sim, Data.pace);
            if (Phase == EpisodePhase.Morning || Phase == EpisodePhase.Midday)
                WatchForTape();
            else if (Phase == EpisodePhase.Evening)
                Fallout.EachMinute();
            if (Phase != EpisodePhase.Closing && Now >= At(Data.end))
                Close();
        }

        // --- The tape ---

        void WatchForTape()
        {
            Tape = UsableTape();
            Phase = Tape != null ? EpisodePhase.Midday : EpisodePhase.Morning;
            float choice = At(Data.choice);
            if (Tape != null)
            {
                _call.Stop();
                if (Now >= choice)
                    Ask(known: false);
                return;
            }
            var lastOut = LastOut();
            if (Now >= choice && lastOut != null && !(_call.IsUnderWay && Now < choice + Data.call.grace))
            {
                // Nothing left that is still in. The choice is about the one everybody has heard.
                _call.Stop();
                Tape = lastOut;
                Ask(known: true);
            }
            else if (Now >= At(Data.call.latest) && !(_call.IsUnderWay && Now < At(Data.call.latest) + Data.call.grace))
            {
                _call.Stop();
                Phase = EpisodePhase.Evening;
            }
            else if (Now >= At(lastOut != null ? Data.call.second : Data.call.first))
            {
                _call.EachMinute();
            }
        }

        // The first secret admitted that is still in.
        Confession UsableTape()
        {
            foreach (var confession in Sim.Secrets.Admissions)
                if (confession.Secret != null && !confession.Secret.Exposed)
                    return confession;
            return null;
        }

        Confession LastOut()
        {
            for (int i = _out.Count - 1; i >= 0; i--)
                foreach (var confession in Sim.Secrets.Admissions)
                    if (confession.Secret == _out[i])
                        return confession;
            return null;
        }

        internal void NoteSent(AgentSim agent)
        {
            TimesSent++;
            if (_out.Count > 0)
                SentAgain = true;
            Record(new EpisodeRecord { Kind = RecordKind.Sent, Who = agent });
        }

        void OnAdmitted(Confession confession)
        {
            if (confession.Secret == null)
                return;
            _call.OnAdmitted(confession);
            Record(new EpisodeRecord { Kind = RecordKind.Admission, Who = confession.Agent, Confession = confession });
        }

        void OnTold(Secret secret, AgentSim teller, AgentSim listener)
        {
            if (Tape != null && secret == Tape.Secret && IsRunning)
                Told?.Invoke(teller, listener, Words.With("who", teller).With("other", listener).Say("told_note"));
        }

        void OnExposed(Secret secret) => _out.Add(secret);

        void OnRemembered(AgentSim agent, Memory memory)
        {
            if (Tape != null && memory.Over == Tape.Secret)
                Record(new EpisodeRecord { Kind = RecordKind.Memory, Who = agent, Other = Agent(memory.Who), Amount = memory.Strength, Memory = memory });
        }

        // Every telling of the tape's secret, with its own time, and the one that let it out.
        internal void NoteTellings()
        {
            if (Choice == EpisodeChoice.None)
                return; // which secret it will be is not settled before
            var tellings = Tape.Secret.Tellings;
            for (; _tellingsSeen < tellings.Count; _tellingsSeen++)
            {
                var telling = tellings[_tellingsSeen];
                _records.Add(new EpisodeRecord { Kind = RecordKind.Telling, Minutes = telling.Minutes, Who = Agent(telling.From), Other = Agent(telling.To) });
            }
            if (_outNoted || !Tape.Secret.Exposed || tellings.Count == 0)
                return;
            _outNoted = true;
            var last = tellings[Math.Min(Secrets.ExposureCount, tellings.Count) - 1];
            _records.Add(new EpisodeRecord { Kind = RecordKind.Out, Minutes = last.Minutes, Who = Agent(last.From), Other = Agent(last.To) });
        }

        // --- The choice ---

        void Ask(bool known)
        {
            WasKnown = known;
            TapeWasSent = _call.Brought(Tape);
            Words.With("owner", Owner).With("time", EpisodeData.Time(Tape.Minutes)).With("choice", EpisodeData.Time(Now));
            Show(new EpisodeForecast(this).Card());
        }

        void Choose(EpisodeChoice choice)
        {
            Choice = choice;
            ChoiceMinutes = Now;
            Phase = EpisodePhase.Evening;
            NoteTellings(); // whatever had been told by now comes before the choice
            Record(new EpisodeRecord { Kind = RecordKind.Choice, Who = Owner, Choice = choice });
            _cards.Enqueue(Fallout.Begin(choice));
        }

        // --- What the cast can do meanwhile ---

        // Their own mind, unless they have gone quiet: then no chats and no booth.
        Decision Think(AgentSim agent)
        {
            var decision = _brain(agent);
            if (!agent.KeepsToThemselves)
                return decision;
            bool booth = decision.Object != null && decision.Object.Type == OfficeObject.ConfessionBooth;
            return booth || decision.Action == ActionType.TalkToAgent ? Decision.Wander.Because(Words.Say("reason_quiet")) : decision;
        }

        internal void Say(AgentSim agent, string line) => Said?.Invoke(agent, line, 5f);

        internal EpisodeRecord Record(EpisodeRecord record)
        {
            record.Minutes = Now;
            _records.Add(record);
            return record;
        }

        internal EpisodeRecord ChangeProducerTrust(AgentSim agent, float by)
        {
            float before = Desk.TrustOf(agent);
            Desk.SetTrust(agent, before + by);
            return Record(new EpisodeRecord { Kind = RecordKind.ProducerTrust, Who = agent, Amount = Desk.TrustOf(agent) - before });
        }

        internal AgentSim Agent(string id)
        {
            foreach (var agent in Sim.Agents)
                if (agent.Id == id)
                    return agent;
            return null;
        }

        // --- Cards ---

        EpisodeCard Opening() => new EpisodeCard
        {
            Kind = EpisodeCardKind.Title,
            Heading = Words.Say("title"),
            Lines = new[] { new EpisodeLine(Words.Say("opening"), new EpisodeRecord[0]), new EpisodeLine(Words.Say("opening_how"), new EpisodeRecord[0]), new EpisodeLine(Words.Say("opening_moves"), new EpisodeRecord[0]) },
            Options = new[] { new EpisodeOption(Words.Say("button_next")) },
        };

        EpisodeCard Intro(AgentSim agent) => new EpisodeCard
        {
            Kind = EpisodeCardKind.Intro,
            Heading = agent.Personality.Name,
            Lines = new[] { new EpisodeLine(Words.Say(agent, "intro"), new EpisodeRecord[0], agent) },
            Options = new[] { new EpisodeOption(Words.Say("button_next")) },
            Who = agent,
        };

        void Show(EpisodeCard card)
        {
            // The view stands still too: a card is a pause, whatever speed was picked.
            if (Card == null && !Sim.Clock.IsPaused)
                _speedBefore = Sim.Clock.SpeedIndex;
            Card = card;
            if (card.Kind == EpisodeCardKind.Exchange)
                Fallout.Spoken(); // what the producer says lands now, not when the button was pressed
            Sim.Clock.SetSpeed(0);
            CardChanged?.Invoke();
        }

        void NextCard()
        {
            if (_cards.Count > 0)
            {
                Show(_cards.Dequeue());
                return;
            }
            Card = null;
            _owed = 0;
            if (Phase == EpisodePhase.Opening)
                Phase = EpisodePhase.Morning;
            Sim.Clock.SetSpeed(_speedBefore);
            CardChanged?.Invoke();
        }

        /// <summary>Pick one of the card's options, or go on if it has only the one. The last card does not go away by itself: see <see cref="KeepWatching"/>.</summary>
        public void Answer(int option)
        {
            if (Card == null || option < 0 || option >= Card.Options.Count || Card.Kind == EpisodeCardKind.Wrap)
                return;
            if (Card.Kind == EpisodeCardKind.Choice)
                Choose((EpisodeChoice)(option + 1));
            NextCard();
        }

        /// <summary>Straight to 08:00, past the title and the introductions.</summary>
        public void SkipOpening()
        {
            if (Phase != EpisodePhase.Opening)
                return;
            _cards.Clear();
            NextCard();
        }

        /// <summary>One line for the corner of the screen: what there is to wait for.</summary>
        public string Status()
        {
            if (Card?.Kind == EpisodeCardKind.Choice)
                return ""; // the card says it
            switch (Phase)
            {
                case EpisodePhase.Morning:
                    if (_call.IsThere || _call.IsUnderWay)
                        return Words.Say(_call.IsThere ? "status_booth" : "status_sent");
                    var lastOut = LastOut();
                    return lastOut == null ? Words.Say("status_waiting") : Words.With("names", lastOut.Agent).Say("status_out");
                case EpisodePhase.Midday: return Words.With("owner", Owner).With("moves", Desk.MovesLeft).Say(Desk.MovesLeft > 0 ? "status_tape_moves" : "status_tape");
                case EpisodePhase.Evening: return Words.Say(Tape == null ? "status_nothing" : "status_evening");
                default: return "";
            }
        }

        // --- The end ---

        void Close()
        {
            Phase = EpisodePhase.Closing;
            Fallout.Stop();
            NoteTellings();
            if (Choice == EpisodeChoice.None)
                Tape = null;
            Record(new EpisodeRecord { Kind = RecordKind.End, Amount = Tape?.Secret.Tellings.Count ?? 0 });
            foreach (var agent in Sim.Agents)
                Record(new EpisodeRecord { Kind = RecordKind.Standing, Who = agent, Amount = Desk.TrustOf(agent) });
            foreach (var deed in Desk.Deeds)
                _records.Add(new EpisodeRecord { Kind = RecordKind.Move, Minutes = deed.Minutes, Who = deed.A, Other = deed.B, Deed = deed });
            var closing = new EpisodeClosing(this);
            Ending = closing.Ending;
            foreach (var card in closing.Cards())
                _cards.Enqueue(card);
            NextCard();
        }

        /// <summary>Let go: the same simulation goes on as free play, with nothing of the episode in its way.</summary>
        public void KeepWatching()
        {
            if (!IsRunning)
                return;
            _cards.Clear();
            Card = null;
            Phase = EpisodePhase.Over;
            Fallout.Stop();
            foreach (var agent in Sim.Agents)
                agent.QuietUntil = 0f;
            Sim.Brain = _brain;
            Sim.Pace = null;
            Sim.Secrets.NobodyPassesOn = false;
            Sim.Secrets.HasUnknownTeller = null;
            Sim.Secrets.WasTold -= OnTold;
            Sim.Secrets.Admitted -= OnAdmitted;
            Sim.Secrets.Exposed -= OnExposed;
            Sim.Remembered -= OnRemembered;
            Sim.Conversations.Started -= Fallout.OnTalkStarted;
            Sim.Conversations.Ended -= Fallout.OnTalkEnded;
            Sim.Conversations.Ended -= Fallout.Spread.OnTalkEnded;
            Sim.Clock.SetSpeed(_speedBefore);
            CardChanged?.Invoke();
        }
    }
}
