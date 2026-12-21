using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    public enum ProducerMove
    {
        SeatRivals,
        PlantRumour,
        PickStar,
        Booth,
    }

    public enum ProducerOutcome
    {
        Worked,
        Refused,
        Backfired,
        Waiting,
        Limited,
        Unavailable,
        Returned,
        Expired,
        Dodged,
    }

    /// <summary>What the player is told about one attempt, and the memory that decided it, if a single one did.</summary>
    public sealed class ProducerNote
    {
        public ProducerOutcome Outcome { get; }
        /// <summary>A cancelled move's waiting prompts stay in history but must leave the result strip.</summary>
        public bool CancelledWait { get; internal set; }
        public string Text { get; }
        public float Minutes { get; }
        /// <summary>The memory without which this attempt would have landed differently, or null.</summary>
        public Memory Memory { get; }
        public AgentSim Who { get; }
        /// <summary>What was asked, of whom and about whom. A is null on a note about no move in particular.</summary>
        public ProducerMove Move { get; internal set; }
        public AgentSim A { get; internal set; }
        public AgentSim B { get; internal set; }
        /// <summary>Whoever a believed rumour was passed on to, or null.</summary>
        public AgentSim PassedTo { get; internal set; }
        /// <summary>What Who said about it, as it stands in the text. Empty if nobody said anything.</summary>
        public string Said { get; internal set; } = "";

        internal WitnessBeat Rumour;

        public ProducerNote(ProducerOutcome outcome, string text, float minutes, Memory memory, AgentSim who)
        {
            Outcome = outcome;
            Text = text;
            Minutes = minutes;
            Memory = memory;
            Who = who;
        }
    }

    /// <summary>
    /// The player's moves. Anyone can refuse, and any move can backfire.
    /// Trust in the producer is separate from trust between people. Rolls come
    /// from this object's own random numbers, so a seed with no moves plays out
    /// as it does without a producer at all.
    /// A rumour is invented. It never copies a secret and never changes who knows one.
    /// </summary>
    public sealed partial class Producer
    {
        internal sealed class Standing
        {
            public float Trust;
            public float Baseline;
        }

        internal sealed class Queued
        {
            public ProducerMove Move;
            public string A;
            public string B;
            public int Day;
            /// <summary>The roll already said yes. Memories and the sat-together line wait until both are in the seats.</summary>
            public bool ToSit;
            /// <summary>The roll already said yes, then one of them sat and left before the other arrived. Send them again, do not roll again.</summary>
            public bool Agreed;
            public string SeatA;
            public string SeatB;
            public string FocusId;
            public Memory Decisive;
            /// <summary>Seen in the seat for this attempt. A later chat does not walk them back there.</summary>
            public bool SeenA;
            public bool SeenB;
            /// <summary>Every free pair was inside an active booth. Not sent, and the day ending does not spend the charge.</summary>
            public bool BoothBlocked;
            // Runtime links only. Two identical requests can be pending at once.
            public List<ProducerNote> Waits;
        }

        internal struct Picture
        {
            public AgentSim Who;
            public float Refuse;
            public float Backfire;
            public string BandId;
            public string BandWords;
        }

        // A different stream from Secrets, which uses sim.Seed * 486187739 + 5.
        const int RngFactor = 1664525;
        const int RngOffset = 1013904223;

        readonly Simulation _sim;
        readonly ProducerData _data;
        readonly RunRandom _rng;
        readonly Dictionary<string, Standing> _trust = new Dictionary<string, Standing>();
        readonly List<Queued> _queued = new List<Queued>();
        readonly List<ProducerNote> _notes = new List<ProducerNote>();
        readonly HashSet<string> _sceneSeats = new HashSet<string>();
        int _used;
        string _quoted = ""; // by whoever the next note is about

        // HeuristicBrain heads off to eat or rest while a need is at or below this, which is above needFirst.
        const float BrainHeadsOffAt = 70f;

        /// <summary>Where this is played, if the set names a place: office answers stay out of it.</summary>
        internal PlaceLines Place;

        /// <summary>What someone says about a move, in words that fit the place.</summary>
        public string Answer(string id, string key)
        {
            string line = _data.Line(id, key);
            return Place != null ? Place.FitAnswer(id, key, line) : line;
        }

        public Producer(Simulation sim)
        {
            _sim = sim;
            _data = ProducerData.Load();
            // System.Random's first sample is almost the seed itself, so nearby seeds
            // would all roll the same way. One unused draw leaves a stream that
            // actually varies, and it stays this object's stream alone.
            _rng = new RunRandom(unchecked(sim.Seed * RngFactor + RngOffset));
            _rng.Next();
            sim.Clock.TimeTick += _ => Recover();
            sim.Clock.DayChanged += OnDay;
            // A chat drops the walk and leaves the seat reserved. When it ends, send them on again.
            sim.Conversations.Ended += (conversation, _, _) => ResumeSeatWalks(conversation);
        }

        public int MovesPerDay => _data.movesPerDay;
        public int MovesLeft => Mathf.Max(0, _data.movesPerDay - _used);
        public int WaitingCount => _queued.Count;
        public IReadOnlyList<ProducerNote> Notes => _notes;
        public string NoMovesLeft => _data.noMovesLeft;
        public string NoNeighbouringSeats => _data.noNeighbouringSeats;
        public string PickOne => _data.pickOne;
        public string PickTwo => _data.pickTwo;

        float Now => _sim.Clock.GameMinutes;

        public void Join(AgentSim agent)
        {
            if (agent == null || _trust.ContainsKey(agent.Id))
                return;
            float trust = _data.TrustFor(agent.Id);
            _trust[agent.Id] = new Standing { Trust = trust, Baseline = trust };
        }

        public float TrustOf(AgentSim agent)
        {
            if (agent == null)
                return _data.defaultTrust;
            Join(agent);
            return _trust[agent.Id].Trust;
        }

        /// <summary>Set standing with the producer. Recovery still climbs back toward the value they started with.</summary>
        public void SetTrust(AgentSim agent, float value)
        {
            Join(agent);
            _trust[agent.Id].Trust = Mathf.Clamp(value, 0f, 100f);
        }

        public bool SeatRivalsAvailable
        {
            get
            {
                foreach (var pair in _sim.Office.SeatNeighbours)
                {
                    if (ById(pair.A) != null && ById(pair.B) != null)
                        return true;
                }
                return false;
            }
        }

        /// <summary>
        /// How likely a refusal is, in words, from the same trust and memories the roll will use.
        /// A memory is named only when leaving it out would change that sentence's person or band.
        /// </summary>
        public string Forecast(ProducerMove move, AgentSim a, AgentSim b)
        {
            if (move == ProducerMove.Booth)
                return BoothBlock(a) ?? "Choose a question.";
            if (move == ProducerMove.SeatRivals && !SeatRivalsAvailable)
                return _data.noNeighbouringSeats;
            if (a == null || (NeedsTwo(move) && b == null))
                return NeedsTwo(move) ? _data.pickTwo : _data.pickOne;
            if (NeedsTwo(move) && a == b)
                return _data.pickDifferent;
            var picture = PictureOf(move, a, b, null);
            var memory = MemoryThatChangesBand(move, a, b, picture);
            return CastNames.Of(picture.Who) + " " + picture.BandWords + ". " + Because(move, a, b, picture, memory);
        }

        /// <summary>
        /// Take back the latest move that is still waiting, including one on the way to its seats.
        /// The charge returns today. A move the day ended on is not waiting, and is not returned.
        /// </summary>
        public bool Cancel()
        {
            if (_queued.Count == 0)
                return false;
            var queued = _queued[_queued.Count - 1];
            _queued.RemoveAt(_queued.Count - 1);
            ReleaseReserved(queued);
            RefundOne();
            About(Note(ProducerOutcome.Returned, _data.cancelled, null, null), queued);
            return true;
        }

        // Trust is the reason only when trust alone, with every producer memory left out, still lands on this person and band.
        // One memory is named only when leaving that one out changes the person or the band.
        // Two that matter only together are "more than one thing", the same shape as SocialMemory's several sore points.
        string Because(ProducerMove move, AgentSim a, AgentSim b, Picture picture, Memory memory)
        {
            if (memory != null)
                return Clause(picture.Who, memory, picture.BandId);
            var trustOnly = PictureOf(move, a, b, item => Sours(item.Kind) || BlowsUp(item.Kind));
            if (trustOnly.Who == picture.Who && trustOnly.BandId == picture.BandId)
                return Clause(picture.Who, null, picture.BandId);
            return string.IsNullOrEmpty(_data.severalThings) ? "More than one thing is behind it." : _data.severalThings;
        }

        public ProducerNote Issue(ProducerMove move, AgentSim a, AgentSim b)
        {
            if (move == ProducerMove.Booth)
                return Note(ProducerOutcome.Unavailable, "Choose a question.", null, null);
            if (a == null || (NeedsTwo(move) && b == null))
                return Note(ProducerOutcome.Unavailable, NeedsTwo(move) ? _data.pickTwo : _data.pickOne, null, null);
            if (NeedsTwo(move) && a == b)
                return Note(ProducerOutcome.Unavailable, _data.pickDifferent, null, null);
            if (move == ProducerMove.SeatRivals && !SeatRivalsAvailable)
                return Note(ProducerOutcome.Unavailable, _data.noNeighbouringSeats, null, null);
            if (_used >= _data.movesPerDay)
            {
                if (_notes.Count > 0 && _notes[_notes.Count - 1].Outcome == ProducerOutcome.Limited)
                    return _notes[_notes.Count - 1];
                return Note(ProducerOutcome.Limited, _data.noMovesLeft, null, null);
            }

            _used++;
            if (Held(a) || (b != null && NeedsTwo(move) && Held(b)))
            {
                var request = new Queued { Move = move, A = a.Id, B = b != null ? b.Id : null, Day = _sim.Clock.Day };
                _queued.Add(request);
                return Waiting(request, _data.waiting, a);
            }
            if (move == ProducerMove.SeatRivals && !TryFreePair(a, b, out _, out _, out bool booth))
            {
                var request = new Queued { Move = move, A = a.Id, B = b.Id, Day = _sim.Clock.Day, BoothBlocked = booth };
                _queued.Add(request);
                return Waiting(request, _data.waitingSeats, a);
            }
            return Resolve(move, a, b);
        }

        /// <summary>Whether Issue would wait, without spending a charge or changing anyone.</summary>
        public bool WouldWait(ProducerMove move, AgentSim a, AgentSim b)
        {
            if (a == null || (NeedsTwo(move) && (b == null || a == b)))
                return false;
            if (move == ProducerMove.SeatRivals && !SeatRivalsAvailable)
                return false;
            if (Held(a) || (b != null && NeedsTwo(move) && Held(b)))
                return true;
            return move == ProducerMove.SeatRivals && !TryFreePair(a, b, out _, out _, out _);
        }

        /// <summary>They agreed to sit with somebody, and the two are not both in their seats yet. Sending them elsewhere loses the move.</summary>
        public bool IsOnTheWayToSit(AgentSim agent) =>
            agent != null && _queued.Exists(queued => (queued.ToSit || queued.Agreed) && (queued.A == agent.Id || queued.B == agent.Id));

        /// <summary>Try anything that was waiting. Hunger, tiredness and a confession still come first.</summary>
        public void Tick(float simDelta)
        {
            if (simDelta < 0f)
                return;
            CheckInterview();
            for (int i = 0; i < _queued.Count;)
            {
                var queued = _queued[i];
                var a = Find(queued.A);
                var b = Find(queued.B);
                if (a == null || (NeedsTwo(queued.Move) && b == null))
                {
                    _queued.RemoveAt(i);
                    ReleaseReserved(queued);
                    RefundOne();
                    About(Note(ProducerOutcome.Returned, _data.cancelled, null, null), queued);
                    continue;
                }
                if (queued.ToSit)
                {
                    NoteSeen(a, queued.SeatA, queued, true);
                    NoteSeen(b, queued.SeatB, queued, false);
                    if (BothSeated(a, b, queued))
                    {
                        _queued.RemoveAt(i);
                        CompleteSeat(a, b, queued);
                    }
                    else if (LeftBeforeTheOtherArrived(a, b, queued))
                    {
                        PutAgreedBack(queued);
                        i++;
                    }
                    else
                        i++;
                    continue;
                }
                if (queued.Agreed && queued.Move == ProducerMove.SeatRivals)
                {
                    SendAgreedSeat(queued, a, b);
                    i++;
                    continue;
                }
                if (Held(a) || (b != null && NeedsTwo(queued.Move) && Held(b)))
                {
                    i++;
                    continue;
                }
                if (queued.Move == ProducerMove.SeatRivals && !TryFreePair(a, b, out _, out _, out bool booth))
                {
                    queued.BoothBlocked = booth;
                    i++;
                    continue;
                }
                _queued.RemoveAt(i);
                Resolve(queued.Move, a, b, queued.Waits);
            }
        }

        // --- Chances ---
        // The reluctant person is the one the sentence names, and the roll uses their chances.
        // Low trust raises both refusal and backfire. A producer memory raises them only
        // while it is still felt, and only if it is one of theirs.

        Picture PictureOf(ProducerMove move, AgentSim a, AgentSim b, Predicate<Memory> without)
        {
            AgentSim who = null;
            float worst = 0f;
            foreach (var agent in Candidates(move, a, b))
            {
                float refuse = Refuse(agent, without);
                bool worse = who == null || refuse > worst + 0.0001f || (Mathf.Abs(refuse - worst) <= 0.0001f && TrustOf(agent) < TrustOf(who));
                if (!worse)
                    continue;
                who = agent;
                worst = refuse;
            }
            float backfire = Backfire(who, without);
            float refuseClamped = Mathf.Clamp(worst, 0f, 1f);
            float backfireClamped = Mathf.Clamp(backfire, 0f, 1f - refuseClamped);
            var band = _data.BandFor(refuseClamped);
            return new Picture
            {
                Who = who,
                Refuse = refuseClamped,
                Backfire = backfireClamped,
                BandId = band.id,
                BandWords = band.words,
            };
        }

        float Refuse(AgentSim agent, Predicate<Memory> without) =>
            Chance(agent, without, _data.refuseAtEven, _data.refusePerTrustPoint, true);

        float Backfire(AgentSim agent, Predicate<Memory> without) =>
            Chance(agent, without, _data.backfireAtEven, _data.backfirePerTrustPoint, false);

        float Chance(AgentSim agent, Predicate<Memory> without, float atEven, float perPoint, bool refusal)
        {
            float value = atEven + (_data.evenTrust - TrustOf(agent)) * perPoint;
            float now = Now;
            foreach (var memory in agent.Memories.All)
            {
                if (refusal ? !Sours(memory.Kind) : !BlowsUp(memory.Kind))
                    continue;
                if (without != null && without(memory))
                    continue;
                value += Mathf.Abs(memory.StrengthAt(now)) * (refusal ? _data.memoryRefusePerPoint : _data.memoryBackfirePerPoint);
            }
            return value;
        }

        static bool Sours(MemoryKind kind)
        {
            switch (kind)
            {
                case MemoryKind.ProducerRumour:
                case MemoryKind.ProducerPassed:
                case MemoryKind.ProducerRefused:
                case MemoryKind.ProducerMadeUp:
                case MemoryKind.ProducerLeftOut:
                case MemoryKind.ProducerTension:
                case MemoryKind.ProducerCut:
                    return true;
                default:
                    return false;
            }
        }

        static bool BlowsUp(MemoryKind kind)
        {
            switch (kind)
            {
                case MemoryKind.ProducerRumour:
                case MemoryKind.ProducerMadeUp:
                case MemoryKind.ProducerLeftOut:
                    return true;
                default:
                    return false;
            }
        }

        static ProducerOutcome Classify(Picture picture, double roll)
        {
            if (roll < picture.Refuse)
                return ProducerOutcome.Refused;
            if (roll < picture.Refuse + picture.Backfire)
                return ProducerOutcome.Backfired;
            return ProducerOutcome.Worked;
        }

        Memory MemoryThatChangesBand(ProducerMove move, AgentSim a, AgentSim b, Picture picture)
        {
            return Strongest(picture.Who, memory =>
            {
                var other = PictureOf(move, a, b, item => item == memory);
                return other.Who != picture.Who || other.BandId != picture.BandId;
            });
        }

        Memory MemoryThatChangesRoll(ProducerMove move, AgentSim a, AgentSim b, double roll, ProducerOutcome outcome, AgentSim who)
        {
            return Strongest(who, memory => Classify(PictureOf(move, a, b, item => item == memory), roll) != outcome);
        }

        Memory Strongest(AgentSim who, Predicate<Memory> changes)
        {
            if (who == null)
                return null;
            Memory best = null;
            float most = -1f;
            float now = Now;
            foreach (var memory in who.Memories.All)
            {
                if (!Sours(memory.Kind) && !BlowsUp(memory.Kind))
                    continue;
                float strength = Mathf.Abs(memory.StrengthAt(now));
                if (strength < most || !changes(memory))
                    continue;
                most = strength;
                best = memory;
            }
            return best;
        }

        // --- Resolving ---

        ProducerNote Resolve(ProducerMove move, AgentSim a, AgentSim b, List<ProducerNote> waits = null)
        {
            double roll = _rng.NextDouble();
            var picture = PictureOf(move, a, b, null);
            var outcome = Classify(picture, roll);
            var decisive = MemoryThatChangesRoll(move, a, b, roll, outcome, picture.Who);
            switch (move)
            {
                case ProducerMove.SeatRivals: return About(FinishSeat(a, b, picture.Who, outcome, decisive, waits), move, a, b);
                case ProducerMove.PlantRumour: return About(FinishRumour(a, b, picture.Who, outcome, decisive), move, a, b);
                default: return About(FinishStar(a, picture.Who, outcome, decisive), move, a, null);
            }
        }

        ProducerNote FinishSeat(AgentSim a, AgentSim b, AgentSim focus, ProducerOutcome outcome, Memory decisive, List<ProducerNote> waits)
        {
            if (outcome == ProducerOutcome.Worked)
            {
                var request = new Queued { Move = ProducerMove.SeatRivals, A = a.Id, B = b.Id, Day = _sim.Clock.Day, Waits = waits };
                if (!TryFreePair(a, b, out var left, out var right, out bool booth))
                {
                    request.BoothBlocked = booth;
                    _queued.Add(request);
                    return Waiting(request, _data.waitingSeats, a);
                }
                SendToSeat(a, left, "seatWorks", a == focus ? decisive : null);
                SendToSeat(b, right, "seatWorks", b == focus ? decisive : null);
                request.ToSit = true;
                request.SeatA = left.Id;
                request.SeatB = right.Id;
                request.FocusId = focus != null ? focus.Id : a.Id;
                request.Decisive = decisive;
                _queued.Add(request);
                return Waiting(request, _data.goingToSit, focus);
            }
            if (outcome == ProducerOutcome.Refused)
            {
                Say(focus, Spoken(focus, "seatRefuses", decisive), decisive);
                Remember(focus, "", MemoryKind.ProducerRefused, _data.refused);
                return Note(outcome, Quote("Refused to sit.", focus, "seatRefuses", decisive), decisive, focus);
            }
            Remember(a, b.Id, MemoryKind.ProducerMadeUp, _data.madeUp);
            Remember(b, a.Id, MemoryKind.ProducerMadeUp, _data.madeUp);
            LikeLess(a, _data.seatBackfireTrust);
            LikeLess(b, _data.seatBackfireTrust);
            Say(a, Spoken(a, "seatBackfire", a == focus ? decisive : null), a == focus ? decisive : null);
            Say(b, Spoken(b, "seatBackfire", b == focus ? decisive : null), b == focus ? decisive : null);
            return Note(outcome, Quote("They made up, and both like you less.", focus, "seatBackfire", decisive), decisive, focus);
        }

        ProducerNote FinishRumour(AgentSim listener, AgentSim subject, AgentSim focus, ProducerOutcome outcome, Memory decisive)
        {
            if (outcome == ProducerOutcome.Worked)
            {
                Remember(listener, subject.Id, MemoryKind.ProducerRumour, _data.rumour);
                // Drawn either way, so a cast with nobody else does not move the later rolls.
                bool pass = _rng.NextDouble() < _data.passOnChance;
                var third = pass ? SomeoneElse(listener, subject) : null;
                string lineKey = third != null ? "rumourPass" : "rumourWorks";
                Say(listener, Spoken(listener, lineKey, listener == focus ? decisive : null), listener == focus ? decisive : null);
                if (third != null)
                {
                    Remember(third, subject.Id, MemoryKind.ProducerPassed, _data.passed);
                    Say(third, Fill(_data.heardRumour, Cap(SocialMemory.PronounOf(third.Personality)), CastNames.Of(subject)), null);
                }
                string text = Quote(third != null ? "Believed, and passed on once." : "Believed it.", listener, lineKey, decisive);
                var note = Note(outcome, text, decisive, listener);
                note.PassedTo = third;
                // The producer hears this now. The wrap reuses the same observation.
                int id = _sim.Witnesses.Record(new FootageClip { kind = "rumour", minutes = Now,
                    who = listener.Id, about = subject.Id, line = note.Said });
                note.Rumour = _sim.Witnesses.Find(id);
                return note;
            }
            if (outcome == ProducerOutcome.Refused)
            {
                Say(listener, Spoken(listener, "rumourRefuses", decisive), decisive);
                Remember(listener, "", MemoryKind.ProducerRefused, _data.refused);
                return Note(outcome, Quote("Didn't buy it.", listener, "rumourRefuses", decisive), decisive, listener);
            }
            Remember(listener, subject.Id, MemoryKind.ProducerMadeUp, _data.madeUp);
            Remember(subject, listener.Id, MemoryKind.ProducerMadeUp, _data.madeUp);
            LikeLess(listener, _data.rumourBackfireTrust);
            LikeLess(subject, _data.rumourBackfireTrust);
            Say(listener, Spoken(listener, "rumourBackfire", listener == focus ? decisive : null), listener == focus ? decisive : null);
            Say(subject, Spoken(subject, "rumourBackfire", subject == focus ? decisive : null), subject == focus ? decisive : null);
            return Note(outcome, Quote("They traced it back to you, and both trust you less.", focus, "rumourBackfire", decisive), decisive, focus);
        }

        ProducerNote FinishStar(AgentSim star, AgentSim focus, ProducerOutcome outcome, Memory decisive)
        {
            if (outcome == ProducerOutcome.Worked)
            {
                Say(star, Spoken(star, "starWorks", decisive), decisive);
                foreach (var other in _sim.Agents)
                {
                    if (other == star)
                        continue;
                    Remember(other, star.Id, MemoryKind.ProducerStar, _data.starPull);
                }
                return Note(outcome, Quote("Has the star. The others will look for them.", star, "starWorks", decisive), decisive, star);
            }
            if (outcome == ProducerOutcome.Refused)
            {
                Say(star, Spoken(star, "starRefuses", decisive), decisive);
                Remember(star, "", MemoryKind.ProducerRefused, _data.refused);
                return Note(outcome, Quote("Handed the star back.", star, "starRefuses", decisive), decisive, star);
            }
            var others = new List<AgentSim>();
            foreach (var other in _sim.Agents)
            {
                if (other != star)
                    others.Add(other);
            }
            for (int i = 0; i < others.Count; i++)
            {
                Remember(others[i], star.Id, MemoryKind.ProducerLeftOut, _data.leftOut);
                LikeLess(others[i], _data.starBackfireTrust);
                Say(others[i], Spoken(others[i], "starBackfire", null), null);
                for (int j = i + 1; j < others.Count; j++)
                {
                    Remember(others[i], others[j].Id, MemoryKind.ProducerBonded, _data.bonded);
                    Remember(others[j], others[i].Id, MemoryKind.ProducerBonded, _data.bonded);
                }
            }
            LikeLess(star, _data.starBackfireOnStar);
            Say(star, Spoken(star, "starLeftOut", decisive), decisive);
            return Note(outcome, Quote("The others closed ranks, and the star is left out.", star, "starLeftOut", decisive), decisive, star);
        }

        void SendToSeat(AgentSim agent, OfficeObject seat, string key, Memory decisive)
        {
            if (seat == null)
            {
                Say(agent, Spoken(agent, key, decisive), decisive);
                return;
            }
            seat.Occupy(agent);
            if (!string.IsNullOrEmpty(seat.Id))
                _sceneSeats.Add(seat.Id);
            agent.Execute(Decision.GoTo(seat).Because(Spoken(agent, key, decisive), decisive));
        }

        // The chat called Halt, so the walk is gone and the seat is still theirs. Send that person on again.
        void ResumeSeatWalks(Conversation conversation)
        {
            if (conversation == null)
                return;
            ResumeSeatWalk(conversation.A);
            ResumeSeatWalk(conversation.B);
        }

        void ResumeSeatWalk(AgentSim agent)
        {
            if (agent == null || agent.State == AgentState.Talking)
                return;
            for (int i = 0; i < _queued.Count; i++)
            {
                var queued = _queued[i];
                if (!queued.ToSit)
                    continue;
                bool mine = queued.A == agent.Id;
                bool partner = queued.B == agent.Id;
                if (!mine && !partner)
                    continue;
                // They already took this seat, or their partner sat and left. A later chat does not send them back.
                if (mine && queued.SeenA)
                    return;
                if (partner && queued.SeenB)
                    return;
                if (PartnerSatAndLeft(queued, mine))
                    return;
                string seatId = mine ? queued.SeatA : queued.SeatB;
                if (seatId == null)
                    continue;
                if (UsingSeat(agent, seatId))
                    return;
                if (agent.State == AgentState.Walking && agent.TargetObject != null && agent.TargetObject.Id == seatId)
                    return;
                var seat = ById(seatId);
                if (seat == null)
                    return;
                SendToSeat(agent, seat, "seatWorks", agent.Id == queued.FocusId ? queued.Decisive : null);
                return;
            }
        }

        // One of them finished the seat before the other had sat down. Free both and wait, with the same yes.
        void PutAgreedBack(Queued queued)
        {
            ReleaseReserved(queued);
            queued.ToSit = false;
            queued.Agreed = true;
            queued.SeatA = null;
            queued.SeatB = null;
            queued.SeenA = false;
            queued.SeenB = false;
            queued.BoothBlocked = false;
        }

        // Send the pair that already agreed. Hunger, a chat, or a covered seat keeps it waiting. No new roll.
        bool SendAgreedSeat(Queued queued, AgentSim a, AgentSim b)
        {
            if (a.State == AgentState.Talking || (b != null && b.State == AgentState.Talking))
                return false;
            if (Held(a) || (b != null && Held(b)))
                return false;
            if (!TryFreePair(a, b, out OfficeObject left, out OfficeObject right, out bool booth))
            {
                queued.BoothBlocked = booth;
                return false;
            }
            var focus = Find(queued.FocusId) ?? a;
            SendToSeat(a, left, "seatWorks", a == focus ? queued.Decisive : null);
            SendToSeat(b, right, "seatWorks", b == focus ? queued.Decisive : null);
            queued.ToSit = true;
            queued.Agreed = false;
            queued.SeatA = left.Id;
            queued.SeatB = right.Id;
            queued.SeenA = false;
            queued.SeenB = false;
            queued.BoothBlocked = false;
            Waiting(queued, _data.goingToSit, focus);
            return true;
        }

        static void NoteSeen(AgentSim agent, string seatId, Queued queued, bool first)
        {
            if (!UsingSeat(agent, seatId))
                return;
            if (first)
                queued.SeenA = true;
            else
                queued.SeenB = true;
        }

        static bool UsingSeat(AgentSim agent, string seatId) =>
            agent != null && !string.IsNullOrEmpty(seatId) && agent.UsingObject != null && agent.UsingObject.Id == seatId;

        static bool LeftBeforeTheOtherArrived(AgentSim a, AgentSim b, Queued queued)
        {
            // Either one already up, including the step the other sits down. Waiting for the other to be unseen leaves the move stuck.
            bool aLeft = queued.SeenA && !UsingSeat(a, queued.SeatA);
            bool bLeft = queued.SeenB && !UsingSeat(b, queued.SeatB);
            return aLeft || bLeft;
        }

        bool PartnerSatAndLeft(Queued queued, bool agentIsA)
        {
            bool seen = agentIsA ? queued.SeenB : queued.SeenA;
            string seatId = agentIsA ? queued.SeatB : queued.SeatA;
            var partner = Find(agentIsA ? queued.B : queued.A);
            return seen && !UsingSeat(partner, seatId);
        }

        string Spoken(AgentSim agent, string key, Memory decisive) =>
            decisive != null ? _data.OwnReason(decisive.Kind) : Answer(agent.Id, key);

        string Quote(string what, AgentSim who, string key, Memory decisive)
        {
            _quoted = Spoken(who, key, decisive);
            return what + " " + CastNames.Of(who) + ": " + _quoted;
        }

        string Clause(AgentSim who, Memory memory, string bandId)
        {
            string pronoun = Cap(SocialMemory.PronounOf(who.Personality));
            if (memory == null)
                return Fill(_data.TrustReason(bandId), pronoun, CastNames.Of(who));
            return Fill(_data.MemoryReason(memory.Kind), pronoun, CastNames.Of(who));
        }

        // --- Waiting ---

        bool BothSeated(AgentSim a, AgentSim b, Queued queued)
        {
            var usedA = a != null ? a.UsingObject : null;
            var usedB = b != null ? b.UsingObject : null;
            if (usedA == null || usedB == null || usedA == usedB)
                return false;
            return (usedA.Id == queued.SeatA && usedB.Id == queued.SeatB) ||
                   (usedA.Id == queued.SeatB && usedB.Id == queued.SeatA);
        }

        void CompleteSeat(AgentSim a, AgentSim b, Queued queued)
        {
            var focus = Find(queued.FocusId) ?? a;
            Remember(a, b.Id, MemoryKind.ProducerTension, _data.tension);
            Remember(b, a.Id, MemoryKind.ProducerTension, _data.tension);
            About(Note(ProducerOutcome.Worked, Quote("Sat together, and it got cold.", focus, "seatWorks", queued.Decisive), queued.Decisive, focus), queued);
        }

        bool Held(AgentSim agent)
        {
            if (agent == null)
                return false;
            if (agent.Needs.Get(NeedType.Hunger) <= _data.needFirst)
                return true;
            if (agent.Needs.Get(NeedType.Energy) <= _data.needFirst)
                return true;
            if (EatingOrResting(agent))
                return true;
            return Confessing(agent);
        }

        // Already eating or resting, or walking there while that need is still in the range the brain acts on.
        // A seat from a producer move is a scene, not a meal or a rest, even though a couch restores energy.
        bool EatingOrResting(AgentSim agent)
        {
            var used = agent.UsingObject;
            if (FeedsOrRests(used) && !SceneSeat(used))
                return true;
            if (agent.State != AgentState.Walking)
                return false;
            var target = agent.TargetObject;
            if (!FeedsOrRests(target) || SceneSeat(target))
                return false;
            if (target.EffectOn(NeedType.Hunger) > 0f && agent.Needs.Get(NeedType.Hunger) <= BrainHeadsOffAt)
                return true;
            return target.EffectOn(NeedType.Energy) > 0f && agent.Needs.Get(NeedType.Energy) <= BrainHeadsOffAt;
        }

        bool SceneSeat(OfficeObject obj)
        {
            if (obj == null || string.IsNullOrEmpty(obj.Id) || !_sceneSeats.Contains(obj.Id))
                return false;
            if (SomeoneUsing(obj))
                return true;
            _sceneSeats.Remove(obj.Id);
            return false;
        }

        bool SomeoneUsing(OfficeObject obj)
        {
            foreach (var agent in _sim.Agents)
            {
                if (agent.UsingObject == obj)
                    return true;
                if (agent.State == AgentState.Walking && agent.TargetObject == obj)
                    return true;
            }
            return false;
        }

        static bool FeedsOrRests(OfficeObject obj) =>
            obj != null && (obj.EffectOn(NeedType.Hunger) > 0f || obj.EffectOn(NeedType.Energy) > 0f);

        bool Confessing(AgentSim agent)
        {
            foreach (var confession in _sim.Secrets.InBooth)
            {
                if (confession.Agent == agent)
                    return true;
            }
            var obj = agent.UsingObject;
            if (obj == null && agent.State == AgentState.Walking)
                obj = agent.TargetObject;
            return obj != null && obj.Type == OfficeObject.ConfessionBooth;
        }

        void OnDay(int day)
        {
            for (int i = _queued.Count - 1; i >= 0; i--)
            {
                var queued = _queued[i];
                if (queued.Day >= day)
                    continue;
                _queued.RemoveAt(i);
                if (queued.BoothBlocked && !queued.ToSit)
                {
                    RefundOne();
                    About(Note(ProducerOutcome.Returned, _data.cancelled, null, null), queued);
                    continue;
                }
                ReleaseReserved(queued);
                About(Note(ProducerOutcome.Expired, _data.expired, null, null), queued);
            }
            _used = 0;
        }

        void RefundOne()
        {
            if (_used > 0)
                _used--;
        }

        // The original two-point refusal fades in four hours. At the next
        // call, someone who turned the producer down yesterday remembers
        // doing so once. Never replay a charge, move, quote or interview.
        internal void CarryStanding(AgentSim agent, Producer previous, AgentSim before)
        {
            SetTrust(agent, previous.TrustOf(before));
            if (previous._notes.Exists(n => n.Outcome == ProducerOutcome.Refused && n.Who == before))
                agent.Memories.AddIfRoom(new Memory(MemoryKind.ProducerRefused, "", _data.refused, Now));
        }

        void Recover()
        {
            float step = _data.recoverPerMinute;
            if (step <= 0f)
                return;
            foreach (var standing in _trust.Values)
            {
                if (standing.Trust < standing.Baseline)
                    standing.Trust = Mathf.Min(standing.Baseline, standing.Trust + step);
            }
        }

        // --- Small helpers ---

        static bool NeedsTwo(ProducerMove move) => move == ProducerMove.SeatRivals || move == ProducerMove.PlantRumour;

        IEnumerable<AgentSim> Candidates(ProducerMove move, AgentSim a, AgentSim b)
        {
            if (a != null)
                yield return a;
            if (move == ProducerMove.SeatRivals && b != null && b != a)
                yield return b;
        }

        void Remember(AgentSim agent, string aboutId, MemoryKind kind, float strength)
        {
            if (agent == null || strength == 0f)
                return;
            agent.Memories.Add(new Memory(kind, aboutId ?? "", strength, Now));
        }

        /// <summary>
        /// The producer showed something of them in the episode, and they have seen it. They trust the
        /// producer less for it, also if their memory is too full of other things to keep it.
        /// </summary>
        internal void Mind(AgentSim agent, float strength, float trust)
        {
            agent.Memories.AddIfRoom(new Memory(MemoryKind.ProducerCut, "", strength, Now));
            LikeLess(agent, trust);
        }

        void LikeLess(AgentSim agent, float amount)
        {
            if (agent == null || amount == 0f)
                return;
            Join(agent);
            var standing = _trust[agent.Id];
            standing.Trust = Mathf.Clamp(standing.Trust - amount, 0f, 100f);
        }

        void Say(AgentSim agent, string text, Memory memory) =>
            agent.Reasons.Add(new Reason(text, Now, memory));

        // Left is for the first of the two and right for the second. A pair one of them would not sit at is no pair for them.
        bool TryFreePair(AgentSim first, AgentSim second, out OfficeObject left, out OfficeObject right, out bool boothBlocked)
        {
            left = null;
            right = null;
            bool covered = false;
            foreach (var pair in _sim.Office.SeatNeighbours)
            {
                var a = ById(pair.A);
                var b = ById(pair.B);
                if (a == null || b == null || a == b || !a.IsAvailable || !b.IsAvailable)
                    continue;
                if (!a.Suits(first) || !b.Suits(second))
                {
                    if (!a.Suits(second) || !b.Suits(first))
                        continue;
                    (a, b) = (b, a);
                }
                if (InsideActiveBooth(a) || InsideActiveBooth(b))
                {
                    covered = true;
                    continue;
                }
                left = a;
                right = b;
                boothBlocked = false;
                return true;
            }
            boothBlocked = covered;
            return false;
        }

        bool InsideActiveBooth(OfficeObject seat)
        {
            if (seat == null)
                return false;
            var agents = _sim.Agents;
            for (int i = 0; i < agents.Count; i++)
            {
                var booth = BoothPrivacy.BoothOf(agents[i]);
                if (booth != null && BoothPrivacy.AreaOf(booth).Contains(seat.UsePoint))
                    return true;
            }
            return false;
        }

        void ReleaseReserved(Queued queued)
        {
            if (queued == null || !queued.ToSit)
                return;
            FreeSeat(queued.SeatA, Find(queued.A));
            FreeSeat(queued.SeatB, Find(queued.B));
        }

        void FreeSeat(string seatId, AgentSim agent)
        {
            var seat = ById(seatId);
            // A confession or a meal is not this seat. Stopping them there cuts that short.
            if (agent != null && seat != null && agent.TargetObject == seat)
                agent.Halt();
            if (seat != null && agent != null && seat.IsOccupiedBy(agent))
                seat.Release(agent);
            if (!string.IsNullOrEmpty(seatId))
                _sceneSeats.Remove(seatId);
        }

        OfficeObject ById(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            foreach (var obj in _sim.Office.Objects)
            {
                if (obj.Id == id)
                    return obj;
            }
            return null;
        }

        AgentSim Find(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            foreach (var agent in _sim.Agents)
            {
                if (agent.Id == id)
                    return agent;
            }
            return null;
        }

        AgentSim SomeoneElse(AgentSim listener, AgentSim subject)
        {
            var others = new List<AgentSim>();
            foreach (var agent in _sim.Agents)
            {
                if (agent != listener && agent != subject)
                    others.Add(agent);
            }
            if (others.Count == 0)
                return null;
            return others[_rng.Next(others.Count)];
        }

        ProducerNote Note(ProducerOutcome outcome, string text, Memory memory, AgentSim who)
        {
            var note = new ProducerNote(outcome, text, Now, memory, who) { Said = _quoted };
            _quoted = "";
            _notes.Add(note);
            return note;
        }

        static ProducerNote About(ProducerNote note, ProducerMove move, AgentSim a, AgentSim b)
        {
            note.Move = move;
            note.A = a;
            note.B = NeedsTwo(move) ? b : null;
            return note;
        }

        ProducerNote Waiting(Queued queued, string text, AgentSim who)
        {
            var note = Note(ProducerOutcome.Waiting, text, null, who);
            (queued.Waits ??= new List<ProducerNote>()).Add(note);
            About(note, queued);
            return note;
        }

        void About(ProducerNote note, Queued queued)
        {
            About(note, queued.Move, Find(queued.A), Find(queued.B));
            if (note.Outcome == ProducerOutcome.Returned && queued.Waits != null)
                foreach (var wait in queued.Waits)
                    wait.CancelledWait = true;
        }

        static string Cap(string word)
        {
            if (string.IsNullOrEmpty(word))
                return word;
            return char.ToUpperInvariant(word[0]) + (word.Length > 1 ? word.Substring(1) : "");
        }

        static string Fill(string text, string pronoun, string name)
        {
            if (string.IsNullOrEmpty(text))
                return "";
            return text.Replace("{Pronoun}", pronoun).Replace("{name}", name ?? "");
        }
    }

    /// <summary>How long a result line stays up. Time counts only while the line is on screen.</summary>
    public struct ResultStrip
    {
        public float Left { get; private set; }
        public bool Showing => Left > 0f;

        public void Show(float seconds) => Left = seconds;

        public void Advance(float seconds, bool visible)
        {
            if (!visible || !(Left > 0f) || seconds <= 0f)
                return;
            Left -= seconds;
            if (Left < 0f)
                Left = 0f;
        }
    }
}
