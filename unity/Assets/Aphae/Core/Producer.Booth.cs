using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    public enum BoothQuestion { None, Ask, Press, Bluff }

    public sealed partial class Producer
    {
        public const int BluffCost = 12;
        internal System.Func<float> InterviewDeadline;
        Confession _interview;

        // A reference into this place's log, never a bare clip index from a different stage.
        bool Usable(AgentSim who, BoothQuestion question, WitnessBeat beat)
        {
            if (question == BoothQuestion.Bluff)
                return beat == null;
            if (beat == null || !beat.Observed || beat.Minutes > Now || _sim.Witnesses.Find(beat.Id) != beat)
                return false;
            if (beat.Who != who.Id && beat.Other != who.Id)
                return false;
            switch (beat.Kind)
            {
                case "rumour": case "grumble": case "praise":
                    return question == BoothQuestion.Ask || question == BoothQuestion.Press;
                case "kind": case "joke": case "row": case "cold":
                    return question == BoothQuestion.Press;
                default: // Includes private whispers, tape, announcement cards and skipped intros.
                    return false;
            }
        }

        public IEnumerable<WitnessBeat> EvidenceFor(AgentSim who, BoothQuestion question)
        {
            if (who == null || Find(who.Id) != who)
                yield break;
            var beats = _sim.Witnesses.Beats;
            for (int i = beats.Count - 1; i >= 0; i--)
                if (Usable(who, question, beats[i]))
                    yield return beats[i];
        }

        OfficeObject OpenBooth(AgentSim who) => HeuristicBrain.FindAvailable(who,
            _sim.Privacy.Open(who, _sim.Office.Objects), OfficeObject.ConfessionBooth);

        public string BoothBlock(AgentSim who)
        {
            if (who == null || Find(who.Id) != who) return PickOne;
            if (MovesLeft == 0) return NoMovesLeft;
            if (_interview != null || _sim.Secrets.InBooth.Count > 0)
                return "Someone has the booth.";
            foreach (var person in _sim.Agents)
                if (_sim.Privacy.IsConfessing(person)) return "Someone has the booth.";
            if ((!who.CanThink && who.State != AgentState.Walking) || who.KeepsToThemselves ||
                who.OffTheFloor || Held(who) || IsOnTheWayToSit(who))
                return CastNames.Of(who) + " is busy.";
            var booth = OpenBooth(who);
            if (booth == null) return "No private booth available.";
            return FitsBeforeDeadline(booth, 0) ? null : "The booth is held for the episode.";
        }

        // The clock is rounded down to whole minutes. Leave the partial minute
        // clear as well as the whole visit, including the pause after the line.
        bool FitsBeforeDeadline(OfficeObject booth, float travel) =>
            InterviewDeadline == null || Now + 1f + travel + booth.InteractionDuration < InterviewDeadline();

        bool CanReachInTime(AgentSim who, OfficeObject booth)
        {
            var start = who.Position;
            var path = _sim.Space.WayTo(who, start, booth.UsePoint);
            if (path == null || path.Count == 0) return false;
            float length = 0;
            foreach (var point in path)
            {
                length += Vector2.Distance(start, point);
                start = point;
            }
            return FitsBeforeDeadline(booth, length / Config.AgentMoveSpeed);
        }

        public ProducerNote CallToBooth(AgentSim who, BoothQuestion question, WitnessBeat beat = null)
        {
            string block = BoothBlock(who);
            if (block != null)
                return Note(MovesLeft == 0 ? ProducerOutcome.Limited : ProducerOutcome.Unavailable, block, null, null);
            if (!Usable(who, question, beat))
                return Note(ProducerOutcome.Unavailable, "Choose a moment you heard with them.", null, null);
            var booth = OpenBooth(who);
            if (!CanReachInTime(who, booth))
                return Note(ProducerOutcome.Unavailable, "They can’t reach the booth in time.", null, null);
            who.Execute(Decision.GoTo(booth).Because("Called to the " + booth.DisplayName.ToLowerInvariant()));
            if (BoothPrivacy.BoothOf(who) != booth)
                return Note(ProducerOutcome.Unavailable, "No way to the booth.", null, null);
            _used++;
            _interview = new Confession(who, booth, null, null, "") { Question = question, Evidence = beat };
            return About(Note(ProducerOutcome.Waiting, CastNames.Of(who) + " is on the way to the booth.", null, who),
                ProducerMove.Booth, who, null);
        }

        internal Confession InterviewAt(AgentSim who, OfficeObject booth) =>
            _interview?.Agent == who && _interview.Booth == booth ? _interview : null;

        void CheckInterview()
        {
            if (_interview == null) return;
            var who = _interview.Agent;
            if (BoothPrivacy.BoothOf(who) == _interview.Booth)
            {
                // A detour or a newly exposed tape can bring the deadline forward.
                if (who.UsingObject != null || FitsBeforeDeadline(_interview.Booth, 0)) return;
                who.Halt();
            }
            _interview = null;
            About(Note(ProducerOutcome.Expired, CastNames.Of(who) + " left before the interview finished.", null, who),
                ProducerMove.Booth, who, null);
        }

        // The camera can pick up the current line after a load, never a later one.
        public string CurrentLine(Confession visit)
        {
            if (visit != _interview || visit == null || visit.Agent.UsingObject != visit.Booth) return "";
            if (visit.Speaking) return visit.Text;
            if (!Usable(visit.Agent, visit.Question, visit.Evidence))
                return "What did you want to ask me?";
            switch (visit.Question)
            {
                case BoothQuestion.Ask: return "You heard that story too?";
                case BoothQuestion.Press: return "Wait. You recorded that?";
                default: return "You say you have proof. Show me.";
            }
        }

        internal void AnswerQuestion(Confession visit)
        {
            var who = visit.Agent;
            var beat = visit.Evidence;
            if (!Usable(who, visit.Question, beat))
            {
                visit.Reply = ProducerOutcome.Expired;
                visit.Text = "There’s nothing here to play.";
                return;
            }
            bool bluff = visit.Question == BoothQuestion.Bluff;
            bool press = visit.Question == BoothQuestion.Press;
            float refusal = Mathf.Clamp(Refuse(who, null) + (bluff ? .25f : press ? -.12f : 0), .04f, .9f);
            double roll = _rng.NextDouble();
            if (bluff) LikeLess(who, BluffCost);
            if (roll < refusal)
            {
                visit.Reply = ProducerOutcome.Refused;
                visit.Text = bluff ? "Empty hands. We’re done." : "No. I’m not giving you that on camera.";
            }
            else if (roll < refusal + (bluff ? .38f : press ? .1f : .25f))
            {
                visit.Reply = ProducerOutcome.Dodged;
                visit.Text = bluff ? "Try that line on somebody else." : "Funny how the camera misses what came before.";
            }
            else
            {
                visit.Reply = ProducerOutcome.Worked;
                visit.Text = bluff ? "Fine. I was trying to get a reaction." : OwnUp(who, beat);
            }
        }

        static string OwnUp(AgentSim who, WitnessBeat beat)
        {
            if (beat.Who != who.Id)
                return "I heard it. I could’ve said something, but I let it go.";
            switch (beat.Kind)
            {
                case "rumour": return "I believed it. I should’ve checked first.";
                case "grumble": return "I said it behind their back. I was still angry.";
                case "praise": return "Yes, I talked them up. They earned it.";
                case "cold": case "row": return "I meant to sting. It sounded worse out loud.";
                case "joke": return "I went for the laugh. I wanted them on my side.";
                default: return "I meant every word. I wanted us to get closer.";
            }
        }

        internal void FinishInterview(Confession visit)
        {
            var who = visit.Agent;
            _interview = null;
            string result;
            switch (visit.Reply)
            {
                case ProducerOutcome.Refused:
                    Remember(who, "", MemoryKind.ProducerRefused, _data.refused);
                    result = "refused";
                    break;
                case ProducerOutcome.Worked: result = "answered"; break;
                case ProducerOutcome.Dodged: result = "dodged"; break;
                default: result = "couldn’t review the clip"; break;
            }
            string cost = visit.Question == BoothQuestion.Bluff ? $" Bluff cost {BluffCost} trust." : "";
            _quoted = visit.Text;
            About(Note(visit.Reply, CastNames.Of(who) + " " + result + " in the booth." + cost, null, who),
                ProducerMove.Booth, who, null);
        }
    }
}
