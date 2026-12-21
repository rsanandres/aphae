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
        /// <summary>The closing cards, and the edit desk. The clock is held.</summary>
        Closing,
        /// <summary>There was a cut, and the night goes by behind a card until the cast has watched it.</summary>
        Night,
        /// <summary>The episode has let go of the simulation.</summary>
        Over,
        Screening,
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
    public sealed partial class Episode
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
        internal RunRandom Rng { get; }
        internal EpisodeFallout Fallout { get; }
        internal EpisodeFootage Recorder { get; }
        /// <summary>Everything that happened so far that the player saw or heard, in order. The edit desk offers some of it.</summary>
        public IReadOnlyList<FootageClip> Footage => Recorder.All;
        /// <summary>Most recent star-eligible exchange or station action while the room is live.</summary>
        public WitnessBeat LiveExchange => Recorder.Live;
        public WitnessBeat Starred => Recorder.Starred;
        /// <summary>Reject stale clicks, and require explicit consent to replace today's one star.</summary>
        public bool TryStar(int beatId, bool replace = false) => Recorder.TryStar(beatId, replace);

        readonly CutData _cutData = CutData.Load();
        CutRoom _cutRoom;
        EpisodeCard _wrap;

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
        /// <summary>The cast has watched the cut, and time goes on: who has something to say about it and what, and lines that say what came of it.</summary>
        public event Action<IReadOnlyList<(AgentSim who, string line)>, IReadOnlyList<string>> Morning;

        public Episode(Simulation sim, EpisodeData data = null, IProducerDesk desk = null)
        {
            Sim = sim;
            Data = data ?? EpisodeData.ForSet(sim.SetId);
            Desk = desk ?? new ProducerDesk(sim.Producer);
            Words = EpisodeWords.Load(sim.Seed);
            // Not the stream of Secrets, the producer or the words.
            Rng = new RunRandom(unchecked(sim.Seed * 69069 + 362437));
            Rng.Next(); // the first sample follows the seed too closely
            _dayStart = (sim.Clock.Day - 1) * 1440f;
            _minute = (int)sim.Clock.GameMinutes;
            _call = new BoothCall(this);
            Fallout = new EpisodeFallout(this);
            Recorder = new EpisodeFootage(this, _cutData);
            foreach (var agent in sim.Agents)
                _trustAtStart[agent.Id] = Desk.TrustOf(agent);

            _brain = sim.Brain;
            sim.Secrets.NobodyPassesOn = true;
            sim.Secrets.HasUnknownTeller = Fallout.Spread.HasUnknownTeller;
            if (sim.Producer != null)
                sim.Producer.InterviewDeadline = InterviewDeadline;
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
            var rng = new RunRandom(unchecked(seed * 1566083941 + 6151));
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
            IsStepping = true;
            try
            {
                Steps++;
                Sim.Step(StepMinutes);
                int minute = (int)Sim.Clock.GameMinutes;
                if (minute == _minute)
                    return;
                _minute = minute;
                EachMinute();
            }
            finally
            {
                IsStepping = false;
            }
        }

        /// <summary>A step is under way, so half of it has happened and half has not. No time to save.</summary>
        internal bool IsStepping { get; private set; }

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

        // The next time the episode needs an empty booth. A tape that got out
        // leaves us waiting for the second call, even between two minute ticks.
        float InterviewDeadline()
        {
            if (Card != null || Phase == EpisodePhase.Closing)
                return Now;
            if (Phase == EpisodePhase.Evening)
                return At(Data.end);
            if (UsableTape() != null)
                return At(Data.choice);
            return At(LastOut() != null ? Data.call.second : Data.call.first);
        }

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

        void OnTold(Secret secret, AgentSim teller, AgentSim listener, string aloud)
        {
            if (Tape == null || secret != Tape.Secret || !IsRunning)
                return;
            Recorder.OnTold(secret, teller, listener, aloud);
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
            if (_outNoted || tellings.Count == 0 || !Tape.Secret.Exposed)
                return;
            var reveal = Sim.Witnesses.Revelation(Tape.Secret);
            if (reveal == null)
                return;
            _outNoted = true;
            var last = tellings[Math.Min(Secrets.ExposureCount, tellings.Count) - 1];
            _records.Add(new EpisodeRecord { Kind = RecordKind.Out, Minutes = reveal.Minutes, Who = Agent(last.From), Other = Agent(last.To) });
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
            var exchange = Fallout.Begin(choice);
            Recorder.OnAnswer(choice, exchange.Lines[1].Text);
            _cards.Enqueue(exchange);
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

        internal void Say(AgentSim agent, string line)
        {
            Recorder.OnRemark(agent, line);
            Said?.Invoke(agent, line, 5f);
        }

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
            Lines = new[] { new EpisodeLine(Words.Say(Words.Knows("opening_" + Sim.SetId) ? "opening_" + Sim.SetId : "opening"), new EpisodeRecord[0]), new EpisodeLine(Words.Say("opening_how"), new EpisodeRecord[0]), new EpisodeLine(Words.Say("opening_moves"), new EpisodeRecord[0]) },
            Options = new[] { new EpisodeOption(Words.Say("button_next")) },
        };

        EpisodeCard Intro(AgentSim agent)
        {
            string key = "intro_" + Sim.SetId;
            string line = Words.Say(agent, Words.Has(agent.Id, key) ? key : "intro");
            Recorder.OnIntro(agent, line);
            return new EpisodeCard
            {
                Kind = EpisodeCardKind.Intro,
                Heading = CastNames.Of(agent),
                Lines = new[] { new EpisodeLine(line, new EpisodeRecord[0], agent) },
                Options = new[] { new EpisodeOption(Words.Say("button_next")) },
                Who = agent,
            };
        }

        void Show(EpisodeCard card)
        {
            // The view stands still too: a card is a pause, whatever speed was picked.
            if (Card == null && !Sim.Clock.IsPaused)
                _speedBefore = Sim.Clock.SpeedIndex;
            Card = card;
            if (card.Kind == EpisodeCardKind.Intro)
                Recorder.SawIntro(card.Who.Id);
            if (card.Kind == EpisodeCardKind.Exchange)
                Fallout.Spoken(); // what the producer says lands now, not when the button was pressed
            Sim.Clock.SetSpeed(0);
            CardChanged?.Invoke();
        }

        void NextCard()
        {
            if (_cards.Count > 0)
            {
                var next = _cards.Dequeue();
                // Only the wrap names the recipient of a planted rumour.
                // Leaving the desk re-shows the same card without dequeuing it.
                if (next.Kind == EpisodeCardKind.Wrap)
                    Sim.Witnesses.SawWrap(next, Now);
                Show(next);
                return;
            }
            Card = null;
            _owed = 0;
            if (Phase == EpisodePhase.Opening)
            {
                Recorder.EnsureRecorded();
                Phase = EpisodePhase.Morning;
            }
            Sim.Clock.SetSpeed(_speedBefore);
            CardChanged?.Invoke();
        }

        /// <summary>Pick one of the card's options, or go on if it has only the one. The last cards do not go away by themselves: see <see cref="StartCut"/> and <see cref="KeepWatching"/>.</summary>
        public void Answer(int option)
        {
            if (Card == null || option < 0 || option >= Card.Options.Count || Card.Kind == EpisodeCardKind.Wrap || Card.Kind >= EpisodeCardKind.Cut)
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
            {
                _records.Add(new EpisodeRecord { Kind = RecordKind.Move, Minutes = deed.Minutes, Who = deed.A, Other = deed.B, Deed = deed });
                Recorder.OnMove(deed);
            }
            var closing = new EpisodeClosing(this);
            Ending = closing.Ending;
            foreach (var card in closing.Cards())
                _cards.Enqueue(card);
            NextCard();
        }

        // --- Cutting it ---

        /// <summary>The footage, the cut and its grades. Null until the player has sat down at the edit desk.</summary>
        public EpisodeCut Cut => _cutRoom?.Cut;

        /// <summary>From the wrap, or back from the grades, to the edit desk. What was picked is still there.</summary>
        public void StartCut()
        {
            if (Card?.Kind != EpisodeCardKind.Wrap && Card?.Kind != EpisodeCardKind.Grades)
                return;
            if (Card.Kind == EpisodeCardKind.Wrap)
                _wrap = Card;
            _cutRoom ??= new CutRoom(this, _cutData, Recorder.Offer());
            _cutRoom.Forget();
            Show(_cutRoom.Desk());
        }

        /// <summary>Put a moment in the first empty place of the cut, or take it out.</summary>
        public void PickMoment(int id)
        {
            if (Card?.Kind == EpisodeCardKind.Cut && _cutRoom.Toggle(id))
                Show(_cutRoom.Desk());
        }

        /// <summary>The moment in a place and the one after it change over.</summary>
        public void SwapMoments(int place)
        {
            if (Card?.Kind == EpisodeCardKind.Cut && _cutRoom.Swap(place))
                Show(_cutRoom.Desk());
        }

        /// <summary>Show the cut to both audiences. Nothing happens until three are picked.</summary>
        public void ShowCut()
        {
            if (Card?.Kind == EpisodeCardKind.Cut && _cutRoom.Screen())
                Show(_cutRoom.Grades());
        }

        /// <summary>From the desk back to the wrap, with nothing cut.</summary>
        public void LeaveCut()
        {
            if (Card?.Kind == EpisodeCardKind.Cut)
                Show(_wrap);
        }

        internal bool OwnerKnowsWhoTold(string teller) => Tape != null && Fallout.Spread.OwnerFoundOut(Agent(teller));

        /// <summary>
        /// The night behind the card, so many steps of it at a time. They are the
        /// steps the day is made of, so the morning is the same however it is
        /// split up. False once the cast has watched the cut and the card is gone.
        /// </summary>
        public bool RunNight(int steps)
        {
            if (Phase != EpisodePhase.Night)
                return false;
            for (; steps > 0 && Now < Cut.due; steps--)
            {
                Steps++;
                Sim.Step(StepMinutes);
            }
            if (Now < Cut.due)
                return true;
            var said = CutMorning.Watch(this, _cutData, Cut);
            Sim.Witnesses.Watched(Sim.SetId, Cut);
            if (_broadcasting)
            {
                Screening();
                return false;
            }
            var notes = new List<string> { Words.Say("cut_watched") };
            foreach (var secret in Cut.letsOut)
                notes.Add(Words.With("who", Agent(secret.owner)).Say("cut_is_out"));
            Phase = EpisodePhase.Over;
            Card = null;
            Sim.Clock.SetSpeed(_speedBefore);
            CardChanged?.Invoke();
            Morning?.Invoke(said, notes);
            return false;
        }

        /// <summary>
        /// Let go: the same simulation goes on as free play, with nothing of the
        /// episode in its way. After a cut that is from the next morning on, and
        /// <see cref="RunNight"/> gets it there.
        /// </summary>
        public void KeepWatching()
        {
            if (!IsRunning || Phase == EpisodePhase.Night)
                return;
            bool cut = Card?.Kind == EpisodeCardKind.Grades;
            _cards.Clear();
            Card = null;
            Phase = EpisodePhase.Over;
            Fallout.Stop();
            Recorder.Stop();
            foreach (var agent in Sim.Agents)
                agent.QuietUntil = 0f;
            Sim.Pace = null;
            Sim.Secrets.NobodyPassesOn = false;
            StopListening();
            if (cut)
            {
                Phase = EpisodePhase.Night;
                CutMorning.Settle(this, Cut);
                Cut.due = _dayStart + 1440f + EpisodeData.Minutes(_cutData.morning);
                Card = _cutRoom.Night(); // the clock stays held: only these steps move it
            }
            else
                Sim.Clock.SetSpeed(_speedBefore);
            CardChanged?.Invoke();
        }

        void StopListening()
        {
            Sim.Brain = _brain;
            Sim.Secrets.HasUnknownTeller = null;
            if (Sim.Producer != null)
                Sim.Producer.InterviewDeadline = null;
            Sim.Secrets.WasTold -= OnTold;
            Sim.Secrets.Admitted -= OnAdmitted;
            Sim.Secrets.Exposed -= OnExposed;
            Sim.Remembered -= OnRemembered;
            Sim.Conversations.Started -= Fallout.OnTalkStarted;
            Sim.Conversations.Ended -= Fallout.OnTalkEnded;
            Sim.Conversations.Ended -= Fallout.Spread.OnTalkEnded;
        }

        /// <summary>Everything in here has just been filled in from a save. The constructor has it listening, which by the night is over.</summary>
        internal void Loaded()
        {
            if (Phase != EpisodePhase.Opening)
                Recorder.EnsureRecorded();
            else if (Card?.Kind == EpisodeCardKind.Intro)
                Recorder.SawIntro(Card.Who.Id);
            if (Choice == EpisodeChoice.Air && Tape != null)
                Sim.Witnesses.PlayTape(Tape.Secret, ChoiceMinutes);
            if (Phase != EpisodePhase.Night && Phase != EpisodePhase.Screening)
                return;
            Recorder.Stop();
            StopListening();
        }
    }
}
