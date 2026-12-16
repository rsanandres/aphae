using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// Reads the ending off what is true at the end, and writes the closing
    /// cards. Every line is made from records, and carries them.
    /// </summary>
    sealed class EpisodeClosing
    {
        readonly Episode _episode;
        readonly List<EpisodeRecord> _since = new List<EpisodeRecord>();
        readonly List<AgentSim> _for = new List<AgentSim>(), _against = new List<AgentSim>();
        readonly List<EpisodeRecord> _stands = new List<EpisodeRecord>();

        public EpisodeEnding Ending { get; }

        public EpisodeClosing(Episode episode)
        {
            _episode = episode;
            if (episode.Tape == null)
            {
                Ending = EpisodeEnding.NoTape;
                return;
            }
            bool since = false;
            foreach (var record in episode.Records)
            {
                if (since)
                    _since.Add(record);
                since |= record.Kind == RecordKind.Choice;
            }
            foreach (var other in episode.Fallout.Others())
            {
                float stand = Stand(other);
                if (stand > 0.01f) _for.Add(other);
                else if (stand < -0.01f) _against.Add(other);
            }
            bool isOut = episode.Tape.Secret.Exposed;
            Ending = isOut
                ? _for.Count >= _against.Count ? EpisodeEnding.OutAndStoodBy : EpisodeEnding.OutAndAlone
                : _against.Count == 0 ? EpisodeEnding.InAndFine : EpisodeEnding.InAndFellOut;
        }

        EpisodeWords Words => _episode.Words;
        AgentSim Owner => _episode.Owner;

        // Where one of the others stands with the owner because of the tape: what either remembers of it, and the trust it cost.
        float Stand(AgentSim other)
        {
            float sum = 0f;
            var shame = Shame(other);
            foreach (var record in _since)
            {
                bool between = (record.Who == Owner && record.Other == other) || (record.Who == other && record.Other == Owner);
                if (!between || (record.Kind != RecordKind.Memory && record.Kind != RecordKind.Trust))
                    continue;
                if (record.Kind == RecordKind.Memory && record.Memory.Over != _episode.Tape.Secret)
                    continue;
                if (record.Memory?.Kind == MemoryKind.HidFromMe)
                    continue; // it stung to hear it from someone else, and that is not a falling out
                if (record.Memory?.Kind == MemoryKind.MyLeak && record != shame)
                    continue; // faced about it, and then it got out as well: it is one thing to be ashamed of
                sum += record.Kind == RecordKind.Memory ? record.Amount : record.Amount * _episode.Data.trustWeight;
                _stands.Add(record);
            }
            return sum;
        }

        // Letting it out, as it weighed on them most.
        EpisodeRecord Shame(AgentSim other)
        {
            EpisodeRecord most = null;
            foreach (var record in _since)
                if (record.Kind == RecordKind.Memory && record.Who == other && record.Memory.Kind == MemoryKind.MyLeak && record.Memory.Over == _episode.Tape.Secret &&
                    (most == null || Mathf.Abs(record.Amount) > Mathf.Abs(most.Amount)))
                    most = record;
            return most;
        }

        // --- Finding records ---

        EpisodeRecord Find(RecordKind kind, MemoryKind? memory = null, AgentSim who = null) =>
            _since.Find(r => r.Kind == kind && (memory == null || r.Memory?.Kind == memory) && (who == null || r.Who == who));
        List<EpisodeRecord> All(RecordKind kind, MemoryKind? memory = null) => _since.FindAll(r => r.Kind == kind && (memory == null || r.Memory.Kind == memory));
        EpisodeRecord Anywhere(RecordKind kind, AgentSim who = null)
        {
            foreach (var record in _episode.Records)
                if (record.Kind == kind && (who == null || record.Who == who))
                    return record;
            return null;
        }

        static string Time(EpisodeRecord record) => EpisodeData.Time(record.Minutes);
        static string Names(List<EpisodeRecord> records, bool others = false) => EpisodeWords.Names(records.ConvertAll(r => others ? r.Other : r.Who));
        static EpisodeLine Line(string text, params EpisodeRecord[] from) => new EpisodeLine(text, new List<EpisodeRecord>(from).FindAll(r => r != null));

        // --- The cards ---

        public IEnumerable<EpisodeCard> Cards()
        {
            var moment = Moment();
            if (moment != null)
                yield return moment;
            yield return Headline();
            yield return Wrap();
        }

        EpisodeOption[] Next() => new[] { new EpisodeOption(Words.Say("button_next")) };

        // The one thing from tonight to look at again, if there is one.
        EpisodeCard Moment()
        {
            if (_episode.Tape == null)
                return null;
            var out_ = Find(RecordKind.Out);
            if (out_ != null && _episode.Choice != EpisodeChoice.Air)
                return Moment(out_, "moment_out_owner");
            var found = Find(RecordKind.FoundOut);
            if (found != null)
                return Moment(found, "moment_found");
            var blame = Find(RecordKind.Memory, MemoryKind.BlamedThem);
            if (blame != null)
                return Moment(blame, "moment_blame");
            // Whoever minded most is the one to show, or with nobody against, whoever was kindest.
            EpisodeRecord strongest = null;
            foreach (var record in _since)
                if (record.Kind == RecordKind.Memory && record.Who == Owner && (record.Memory.Kind == MemoryKind.TurnedOnMe || record.Memory.Kind == MemoryKind.StoodByMe) &&
                    (strongest == null || Mathf.Abs(record.Amount) > Mathf.Abs(strongest.Amount)))
                    strongest = record;
            if (strongest != null)
                return Moment(strongest, strongest.Memory.Kind == MemoryKind.TurnedOnMe ? "moment_unkind" : "moment_kind");
            return null;
        }

        EpisodeCard Moment(EpisodeRecord record, string key) => new EpisodeCard
        {
            Kind = EpisodeCardKind.Moment,
            Small = Time(record),
            Who = record.Who,
            Other = record.Other,
            Lines = new[] { Line(Words.With("who", record.Who).With("other", record.Other).Say(key), record) },
            Options = Next(),
        };

        EpisodeCard Headline()
        {
            var end = Find(RecordKind.End) ?? Anywhere(RecordKind.End);
            string key;
            switch (Ending)
            {
                case EpisodeEnding.OutAndStoodBy: key = "headline_out_for"; break;
                case EpisodeEnding.OutAndAlone: key = "headline_out_against"; break;
                case EpisodeEnding.InAndFine: key = "headline_in_fine"; break;
                case EpisodeEnding.InAndFellOut: key = "headline_in_fell_out"; break;
                default: key = TooLate().Count > 0 ? "headline_late" : "headline_none"; break;
            }
            var lines = new List<EpisodeLine>();
            if (_episode.Tape != null)
            {
                Words.With("owner", Owner).With("for", _for.Count).With("against", _against.Count)
                    .With("names", EpisodeWords.Names(Ending == EpisodeEnding.OutAndStoodBy ? _for : _against));
                if (Ending == EpisodeEnding.OutAndStoodBy && _for.Count == 0)
                    key = "headline_out_nobody"; // it got out, and there it ended
            }
            var basis = new List<EpisodeRecord>(_stands) { end };
            var out_ = Anywhere(RecordKind.Out);
            if (out_ != null)
                basis.Add(out_);
            if (_episode.Tape == null)
                basis.AddRange(TooLate());
            string heading = Words.Say(key);
            lines.Add(new EpisodeLine(heading, basis));
            var more = _episode.Tape == null ? null : out_ != null ? WhoLetItOut(out_) : Ending == EpisodeEnding.InAndFine ? AtTheEnd(end) : WhatTheyFellOutOver();
            if (more != null)
                lines.Add(more);
            return new EpisodeCard { Kind = EpisodeCardKind.Headline, Heading = heading, Who = Owner, Lines = lines, Options = Next() };
        }

        // When, and over what. Null if it was only lost trust, which has no moment of its own.
        EpisodeLine WhatTheyFellOutOver()
        {
            var found = Find(RecordKind.FoundOut);
            if (found != null)
                return Line(Words.With("who", found.Who).With("other", found.Other).With("when", Time(found)).Say("fell_out_found"), found);
            var record = Find(RecordKind.Memory, MemoryKind.BlamedThem) ?? Find(RecordKind.Memory, MemoryKind.DodgedMe);
            return record == null ? null : Line(Words.With("who", record.Who).With("other", record.Other).With("when", Time(record))
                .Say(record.Memory.Kind == MemoryKind.BlamedThem ? "fell_out_blamed" : "fell_out_asked"), record);
        }

        EpisodeLine WhoLetItOut(EpisodeRecord out_)
        {
            Words.With("when", Time(out_));
            // With no one's name on the telling, it was the tape.
            if (out_.Who == null)
                return Line(Words.Say("out_by_you"), out_);
            return Line(Words.With("who", out_.Who).With("other", out_.Other).Say(out_.Who == Owner ? "out_by_owner" : "out_by_other"), out_);
        }

        EpisodeCard Wrap()
        {
            var lines = new List<EpisodeLine>();
            var end = Anywhere(RecordKind.End);
            if (_episode.Tape == null)
            {
                var late = TooLate();
                lines.Add(late.Count == 0 ? Line(Words.Say("wrap_none"), end)
                    : new EpisodeLine(Words.With("names", Names(late)).With("when", Time(late[0])).Say("wrap_late"), late));
            }
            else
            {
                lines.Add(TheTape());
                lines.Add(BeforeTheChoice());
                lines.Add(TheChoice());
                var still = AtTheEnd(end);
                if (still != null)
                    lines.Add(still);
            }
            foreach (var record in _episode.Records)
                if (record.Kind == RecordKind.Move)
                    lines.Add(TheMove(record));
            return new EpisodeCard
            {
                Kind = EpisodeCardKind.Wrap,
                Heading = Words.Say("wrap_heading"),
                Lines = lines,
                People = HowTheyFeel(),
                Options = new[] { new EpisodeOption(Words.Say("cut_button_start")), new EpisodeOption(Words.Say("button_again")), new EpisodeOption(Words.Say("button_watch")) },
            };
        }

        // Told to the booth when the episode had stopped waiting for a tape.
        List<EpisodeRecord> TooLate()
        {
            var late = new List<EpisodeRecord>();
            foreach (var record in _episode.Records)
                if (record.Kind == RecordKind.Admission && !late.Exists(r => r.Who == record.Who))
                    late.Add(record);
            return late;
        }

        // What was asked and what came of it. One that was still waiting came to nothing, and says so.
        EpisodeLine TheMove(EpisodeRecord record)
        {
            var deed = record.Deed;
            string move = deed.Move == ProducerMove.SeatRivals ? "seat" : deed.Move == ProducerMove.PlantRumour ? "rumour" : "star";
            string came;
            switch (deed.Outcome)
            {
                case ProducerOutcome.Worked: came = deed.PassedTo != null ? "passed" : "worked"; break;
                case ProducerOutcome.Refused: came = "refused"; break;
                case ProducerOutcome.Backfired: came = "backfired"; break;
                default: came = "nothing"; break;
            }
            string text = Words.With("who", deed.A).With("other", deed.B).With("focus", deed.Who).With("third", deed.PassedTo)
                .With("when", Time(record)).Say($"move_{move}_{came}");
            var from = new List<EpisodeRecord> { record };
            // And what it turned, if that would have gone the other way without it.
            foreach (Tip tip in System.Enum.GetValues(typeof(Tip)))
            {
                // Passing it on can come before the choice, and then it may have been about a tape that is no longer the one.
                var tips = tip == Tip.Talked
                    ? new List<EpisodeRecord>(_episode.Records).FindAll(r => r.Kind == RecordKind.Tipped && r.Tip == tip && WasAboutTheTape(r) && IsOf(deed, r.Memory))
                    : _since.FindAll(r => r.Kind == RecordKind.Tipped && r.Tip == tip && IsOf(deed, r.Memory));
                if (tips.Count == 0)
                    continue;
                text += " " + Words.With("owner", Owner).With("names", Names(tips, others: tip == Tip.Blamed || tip == Tip.Told)).Say((tip == Tip.Asked && _episode.WasKnown ? "known_" : "") + "tipped_" + tip.ToString().ToLowerInvariant());
                from.AddRange(tips);
            }
            return new EpisodeLine(text, from);
        }

        // That they passed it on then, to that person, and not another secret before it.
        bool WasAboutTheTape(EpisodeRecord talked)
        {
            if (_episode.Tape != null)
                foreach (var telling in _episode.Tape.Secret.Tellings)
                    if (telling.From == talked.Who.Id && telling.To == talked.Other.Id && Mathf.Abs(telling.Minutes - talked.Minutes) < 0.01f)
                        return true;
            return false;
        }

        // A move writes its memories in the same moment as its note.
        static bool IsOf(ProducerNote deed, Memory memory)
        {
            if (Mathf.Abs(deed.Minutes - memory.Minutes) > 0.01f)
                return false;
            switch (memory.Kind)
            {
                case MemoryKind.ProducerTension: return deed.Move == ProducerMove.SeatRivals;
                case MemoryKind.ProducerMadeUp: return deed.Outcome == ProducerOutcome.Backfired && (memory.Who == deed.A.Id || memory.Who == deed.B?.Id);
                case MemoryKind.ProducerRumour: case MemoryKind.ProducerPassed: return deed.Move == ProducerMove.PlantRumour;
                default: return deed.Move == ProducerMove.PickStar;
            }
        }

        EpisodeLine TheTape()
        {
            EpisodeRecord admission = null, sent = null;
            foreach (var record in _episode.Records)
            {
                if (record.Kind == RecordKind.Admission && record.Confession == _episode.Tape)
                    admission = record;
                if (record.Kind == RecordKind.Sent && record.Who == Owner && admission == null)
                    sent = record; // the last time before they said it
            }
            Words.With("owner", Owner).With("time", Time(admission));
            return _episode.TapeWasSent
                ? Line(Words.With("when", Time(sent)).Say("wrap_tape_sent"), admission, sent)
                : Line(Words.Say("wrap_tape"), admission);
        }

        EpisodeLine BeforeTheChoice()
        {
            var choice = Anywhere(RecordKind.Choice);
            var told = new List<EpisodeRecord>();
            EpisodeRecord out_ = null;
            foreach (var record in _episode.Records)
            {
                if (record == choice)
                    break;
                if (record.Kind == RecordKind.Telling) told.Add(record);
                if (record.Kind == RecordKind.Out) out_ = record;
            }
            var from = new List<EpisodeRecord>(told) { choice };
            Words.With("when", Time(choice));
            if (out_ != null)
                return Line(Words.With("who", out_.Who).With("other", out_.Other).With("when", Time(out_)).Say("wrap_known_owner") + PassedOn(told), from.ToArray());
            string text = told.Count == 0 ? Words.Say("wrap_before_nobody") : Words.With("names", Names(told, others: true)).Say("wrap_before");
            return new EpisodeLine(text + PassedOn(told), from);
        }

        // " Dave told Clara at 14:02.", for each time someone other than the owner told it.
        string PassedOn(List<EpisodeRecord> tellings)
        {
            string text = "";
            foreach (var telling in tellings)
                if (telling.Who != null && telling.Who != Owner)
                    text += " " + Words.With("who", telling.Who).With("other", telling.Other).With("when", Time(telling)).Say("wrap_passed");
            return text;
        }

        /// <summary>What the player chose, and what came of it. If that was nothing, it says so.</summary>
        EpisodeLine TheChoice()
        {
            var choice = Anywhere(RecordKind.Choice);
            var from = new List<EpisodeRecord> { choice };
            string text = Words.With("owner", Owner).With("when", Time(choice)).Say((_episode.WasKnown ? "known_" : "") + "chose_" + _episode.Choice.ToString().ToLowerInvariant());

            void Add(string key, List<EpisodeRecord> records, bool others = false)
            {
                if (records.Count == 0)
                    return;
                text += " " + Words.With("names", Names(records, others)).With("when", Time(records[records.Count - 1])).Say(key);
                from.AddRange(records);
            }

            switch (_episode.Choice)
            {
                case EpisodeChoice.Air:
                    Add("came_stood_by", All(RecordKind.Memory, MemoryKind.StoodByThem));
                    Add("came_went_off", All(RecordKind.Memory, MemoryKind.WentOffThem));
                    break;
                case EpisodeChoice.Bury:
                    Add("came_told", Told(), others: true);
                    Add("came_talked", All(RecordKind.Memory, MemoryKind.ToldMeStraight));
                    Add(_episode.WasKnown ? "known_came_asked" : "came_asked", Asked());
                    break;
                default:
                    Add("came_told", Told(), others: true);
                    Add("came_talked", All(RecordKind.Memory, MemoryKind.ToldMeStraight));
                    Add("came_blamed", All(RecordKind.Memory, MemoryKind.BlamedThem), others: true);
                    var quiet = Find(RecordKind.Quiet);
                    if (quiet != null)
                    {
                        text += " " + Words.With("until", EpisodeData.Time(quiet.Minutes + quiet.Amount)).Say("came_quiet");
                        from.Add(quiet);
                    }
                    break;
            }
            if (_episode.Choice != EpisodeChoice.Air)
            {
                var passed = _since.FindAll(r => r.Kind == RecordKind.Telling && r.Who != null && r.Who != Owner);
                text += PassedOn(passed);
                from.AddRange(passed);
                var found = All(RecordKind.FoundOut);
                foreach (var record in found)
                    Add("came_found", new List<EpisodeRecord> { record }, others: true);
                var never = new List<EpisodeRecord>();
                foreach (var record in _episode.Records)
                    if (record.Kind == RecordKind.Telling && record.Who != null && record.Who != Owner && !found.Exists(f => f.Other == record.Who))
                        never.Add(record);
                if (!_episode.WasKnown)
                    Add("came_unknown", never);
            }
            if (from.Count == 1)
                text += " " + Words.Say("came_nothing");
            return new EpisodeLine(text, from);
        }

        List<EpisodeRecord> Told() => _since.FindAll(r => r.Kind == RecordKind.Telling && r.Who == Owner);
        // Whoever asked trusts the producer less for it. The owner's own change is not an asking.
        List<EpisodeRecord> Asked() => _since.FindAll(r => r.Kind == RecordKind.ProducerTrust && r.Who != Owner);

        // Where the secret had got to, when that is not told already.
        EpisodeLine AtTheEnd(EpisodeRecord end)
        {
            if (_episode.Tape.Secret.Exposed)
                return null;
            var knew = new List<EpisodeRecord>();
            foreach (var record in _episode.Records)
                if (record.Kind == RecordKind.Telling)
                    knew.Add(record);
            string text = knew.Count == 0 ? Words.Say("wrap_in_nobody") : Words.With("names", Names(knew, others: true)).Say("wrap_in_some");
            return new EpisodeLine(text, new List<EpisodeRecord>(knew) { end });
        }

        List<EpisodeLine> HowTheyFeel()
        {
            var lines = new List<EpisodeLine>();
            foreach (var record in _episode.Records)
            {
                if (record.Kind != RecordKind.Standing)
                    continue;
                float change = record.Amount - _episode.TrustAtStart(record.Who);
                string how = change >= _episode.Data.feelChange ? "up" : change <= -_episode.Data.feelChange ? "down" : "same";
                string feels = Words.Say("feel_" + how), says = Words.Say(record.Who, "feel_" + how);
                _episode.Recorder.OnLastWord(record.Who, how, says);
                lines.Add(new EpisodeLine(feels + "\n" + says, new[] { record }, record.Who));
            }
            return lines;
        }
    }
}
