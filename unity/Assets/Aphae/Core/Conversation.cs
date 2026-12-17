using System;
using System.Collections.Generic;

namespace Aphae.Core
{
    /// <summary>A line written for one talk, in place of one from the pools.</summary>
    public readonly struct ScriptLine
    {
        public readonly AgentSim Speaker;
        public readonly string Text;
        /// <summary>"positive", "neutral" or "negative", as the pools are called. A negative one is remembered as a cold word.</summary>
        public readonly string Kind;

        public ScriptLine(AgentSim speaker, string text, string kind)
        {
            Speaker = speaker;
            Text = text;
            Kind = kind;
        }
    }

    /// <summary>
    /// Two agents talking: four exchanges of one line each way, shown one
    /// at a time on game time. Port of the heuristic path through
    /// scenes/conversations/conversation_instance.gd.
    /// </summary>
    public sealed class Conversation
    {
        readonly ConversationManager _manager;
        readonly List<(string speaker, string line)> _history = new List<(string, string)>();
        float _lineTimer;
        bool _aWasCold, _bWasCold;
        bool _aSaidWhy, _bSaidWhy;

        public AgentSim A { get; }
        public AgentSim B { get; }
        /// <summary>Lines spoken so far.</summary>
        public int Turn { get; private set; }
        public int TotalLines => Script != null ? Script.Count : Config.ConversationTurns * 2;
        /// <summary>What they say, if it was written for them. Set while <see cref="ConversationManager.Started"/> is raised.</summary>
        internal IReadOnlyList<ScriptLine> Script;
        /// <summary>Somebody came over to say this, and it is not small talk.</summary>
        public bool IsWritten => Script != null;
        /// <summary>What the talk is for, if it was written: the key of the reason they had to go over.</summary>
        internal string Scene = "";
        public bool Finished { get; private set; }
        public IReadOnlyList<(string speaker, string line)> History => _history;
        public AgentSim CurrentSpeaker { get; private set; }

        internal Conversation(ConversationManager manager, AgentSim a, AgentSim b)
        {
            _manager = manager;
            A = a;
            B = b;
        }

        /// <summary>Whether this is a talk that can go on. A save that says otherwise is damaged.</summary>
        internal bool IsSound => A != B && Turn >= 0 && (Turn < TotalLines || Finished);

        internal void Start()
        {
            A.EnterTalking(B);
            B.EnterTalking(A);
            _manager.RaiseStarted(this);
            SpeakNext();
        }

        internal void Tick(float simDelta)
        {
            if (Finished)
                return;
            // Either of them being pulled out of the talk ends it cleanly.
            if (A.State != AgentState.Talking || B.State != AgentState.Talking)
            {
                Abort();
                return;
            }
            _lineTimer -= simDelta;
            if (_lineTimer > 0f)
                return;
            Turn++;
            if (Turn >= TotalLines)
                End();
            else
                SpeakNext();
        }

        void SpeakNext()
        {
            if (Script != null)
            {
                SpeakScript(Script[Turn]);
                return;
            }
            AgentSim speaker = Turn % 2 == 0 ? A : B;
            AgentSim listener = Turn % 2 == 0 ? B : A;
            string line = _manager.Lines.Pick(_manager.Sim, speaker, listener, out string kind);
            // One reroll if that exact line was already said in this conversation.
            foreach (var entry in _history)
            {
                if (entry.line == line)
                {
                    line = _manager.Lines.Pick(_manager.Sim, speaker, listener, out kind);
                    break;
                }
            }
            var pace = _manager.Sim.Pace;
            if (pace != null)
            {
                for (int tries = 0; pace.IsStale(line, tries); tries++)
                    line = _manager.Lines.Pick(_manager.Sim, speaker, listener, out kind);
                line = pace.Say(speaker, listener, Turn < 2, line, kind);
            }
            _history.Add((speaker.Name, line));
            CurrentSpeaker = speaker;
            _lineTimer = Config.ConversationLineDuration + Config.ConversationLineGap;
            float now = _manager.Sim.Clock.GameMinutes;
            string tone = SocialMemory.Tone(SocialMemory.Warmth(speaker, listener, now)) == "negative" ? "hostile" : "";
            NoteManner(speaker, listener, kind, now);
            _manager.RaiseLine(this, speaker, listener, line, kind, tone);
        }

        void SpeakScript(ScriptLine said)
        {
            _history.Add((said.Speaker.Name, said.Text));
            CurrentSpeaker = said.Speaker;
            _lineTimer = Config.ConversationLineDuration + Config.ConversationLineGap;
            bool cold = said.Kind == "negative";
            if (cold && said.Speaker == A) _aWasCold = true;
            if (cold && said.Speaker == B) _bWasCold = true;
            _manager.RaiseLine(this, said.Speaker, said.Speaker == A ? B : A, said.Text, said.Kind, cold ? "hostile" : "");
        }

        // Keep track of who has been cold, and note once each when a memory is what set their manner.
        void NoteManner(AgentSim speaker, AgentSim listener, string kind, float now)
        {
            bool isA = speaker == A;
            if (kind == "negative")
            {
                if (isA) _aWasCold = true;
                else _bWasCold = true;
            }
            if (isA ? _aSaidWhy : _bSaidWhy)
                return;
            var reason = SocialMemory.ForLine(speaker, listener, kind, now);
            if (reason == null)
                return;
            speaker.Reasons.Add(reason);
            if (isA) _aSaidWhy = true;
            else _bSaidWhy = true;
        }

        void End()
        {
            float minutes = _manager.Sim.Clock.GameMinutes;
            float deltaA = A.Relationships.UpdateAfterInteraction(A, B, minutes);
            float deltaB = B.Relationships.UpdateAfterInteraction(B, A, minutes);
            A.Needs.Restore(NeedType.Social, 20f);
            B.Needs.Restore(NeedType.Social, 20f);
            SocialMemory.TalkEnded(_manager.Sim, A, B, _aWasCold, _bWasCold);
            Close((deltaA + deltaB) * 0.5f, completed: true);
        }

        void Abort() => Close(0f, completed: false);

        void Close(float affinityDelta, bool completed)
        {
            Finished = true;
            CurrentSpeaker = null;
            A.ExitTalking();
            B.ExitTalking();
            _manager.RaiseEnded(this, affinityDelta, completed);
        }
    }

    /// <summary>
    /// Starts conversations, keeps anyone from being in two at once, and
    /// advances the ones in progress. Port of conversation_manager.gd.
    /// </summary>
    public sealed class ConversationManager
    {
        readonly List<Conversation> _active = new List<Conversation>();

        public Simulation Sim { get; }
        public DialogueLines Lines { get; internal set; }
        public IReadOnlyList<Conversation> Active => _active;
        /// <summary>Conversations that ran to their last line.</summary>
        public int CompletedCount { get; private set; }

        public event Action<Conversation> Started;
        /// <summary>conversation, speaker, listener, line, kind, tone.</summary>
        public event Action<Conversation, AgentSim, AgentSim, string, string, string> LineSpoken;
        /// <summary>conversation, the average change in affinity, whether it ran to the end.</summary>
        public event Action<Conversation, float, bool> Ended;

        public ConversationManager(Simulation sim, DialogueLines lines)
        {
            Sim = sim;
            Lines = lines;
        }

        public bool IsBusy(AgentSim agent)
        {
            foreach (var conversation in _active)
                if (conversation.A == agent || conversation.B == agent)
                    return true;
            return false;
        }

        public Conversation ConversationOf(AgentSim agent)
        {
            foreach (var conversation in _active)
                if (conversation.A == agent || conversation.B == agent)
                    return conversation;
            return null;
        }

        /// <summary>
        /// The initiator has reached the other agent. Fails (with a small
        /// social top-up for trying) if either is already talking or the
        /// other is busy using something. Someone confessing is left alone.
        /// </summary>
        public bool TryStart(AgentSim a, AgentSim b)
        {
            if (a == null || b == null || a == b || Sim.Privacy.IsConfessing(b)) // not a snub, so it leaves no memory
                return false;
            if (a.OffTheFloor || (b.OffTheFloor && b.State == AgentState.Walking)) // nobody stops for a chat on the ladder
                return false;
            if (IsBusy(a) || IsBusy(b) || b.State == AgentState.Interacting || b.KeepsToThemselves)
            {
                a.Needs.Restore(NeedType.Social, 5f);
                if (!IsBusy(a))
                    SocialMemory.TurnedAway(Sim, a, b, otherWasTalking: IsBusy(b));
                return false;
            }
            a.Halt(); // the initiator lets go of anything they were using
            b.Halt(); // whatever they were walking toward can wait
            var conversation = new Conversation(this, a, b);
            _active.Add(conversation);
            conversation.Start();
            return true;
        }

        internal void Tick(float simDelta)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                _active[i].Tick(simDelta);
                if (_active[i].Finished)
                    _active.RemoveAt(i);
            }
        }

        internal void RaiseStarted(Conversation conversation) => Started?.Invoke(conversation);

        internal void RaiseLine(Conversation conversation, AgentSim speaker, AgentSim listener, string line, string kind, string tone)
        {
            LineSpoken?.Invoke(conversation, speaker, listener, line, kind, tone);
        }

        internal void RaiseEnded(Conversation conversation, float affinityDelta, bool completed)
        {
            if (completed)
                CompletedCount++;
            Ended?.Invoke(conversation, affinityDelta, completed);
        }
    }
}
