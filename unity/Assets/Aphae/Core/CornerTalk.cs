using System;
using UnityEngine;
using static Aphae.Core.PoolTopic;

namespace Aphae.Core
{
    // These live in the optional corner timing header, never the episode save.
    [Serializable]
    public sealed class PoolHabit
    {
        public bool familiar;
        public int lastTopic, lastIndex;
        public int[] next;
        public int turns;

        public string Answer(string id, PoolTopic topic)
        {
            int count = (int)ShyPicture + 1;
            if (next?.Length != count) Array.Resize(ref next, count);
            var lines = CornerWords.Lines(id, topic);
            ref int cursor = ref next[(int)topic];
            // Sometimes just act the answer. Keep the last spoken line even
            // through a gesture, including across a quit.
            if (++turns % 7 == 0) return "";
            int i = (int)((uint)cursor % lines.Length);
            if ((int)topic == lastTopic && i + 1 == lastIndex) i = (i + 1) % lines.Length;
            cursor = (i + 1) % lines.Length;
            lastTopic = (int)topic;
            lastIndex = i + 1;
            return lines[i];
        }
    }

    public sealed partial class CornerTalk
    {
        public const float ReplySeconds = 6;
        public event Action<int, int> MadeUp;

        sealed class Recent
        {
            public PoolTopic topic;
            public int other = -1;
            public float life, pokeLife;
            public int pokes, quietHolds;
        }

        readonly CornerRhythm _room;
        readonly Recent[] _recent;
        readonly bool[,] _apart;
        readonly PoolHabit[] _habits;

        public CornerTalk(CornerRhythm room)
        {
            _room = room;
            int n = room.Sim.Agents.Count;
            _recent = new Recent[n];
            _apart = new bool[n, n];
            if (room.Time.habits?.Length != n) room.Time.habits = new PoolHabit[n];
            _habits = room.Time.habits;
            for (int i = 0; i < n; i++)
            {
                _recent[i] = new Recent();
                _habits[i] ??= new PoolHabit();
            }
            // SocialMemory reports both sides consecutively. One friendly
            // side of a cold conversation does not make a reconciliation.
            int previous = -1, partner = -1;
            room.Sim.Remembered += (who, memory) =>
            {
                if (memory.Kind != MemoryKind.GoodTalk) { previous = -1; return; }
                int a = -1, b = -1;
                for (int i = 0; i < n; i++)
                {
                    if (Agent(i) == who) a = i;
                    if (Agent(i).Id == memory.Who) b = i;
                }
                bool mutual = previous == b && partner == a;
                previous = a;
                partner = b;
                if (mutual && a >= 0 && b >= 0 && _apart[a,b] && !_room.AtOdds(Agent(a), Agent(b)))
                {
                    previous = -1;
                    Record(a, b, Truce, Truce);
                    MadeUp?.Invoke(a, b);
                    _apart[a,b] = _apart[b,a] = false;
                }
            };
            if (room.Time.age < 90) Moment(room.Time.last, room.Time.first, room.Time.second, 90 - room.Time.age);
        }

        AgentSim Agent(int i) => _room.Sim.Agents[i];

        public void Tick(float seconds)
        {
            foreach (var r in _recent)
            {
                r.life -= seconds;
                r.pokeLife -= seconds;
            }
        }

        public void Poke(int i)
        {
            var r = _recent[i];
            r.pokes = r.pokeLife > 0 ? r.pokes + 1 : 1;
            r.pokeLife = 8;
        }

        void Record(int a, int b, PoolTopic first, PoolTopic second, float life = 90)
        {
            void Note(int i, int other, PoolTopic topic)
            {
                var r = _recent[i];
                r.life = life;
                r.topic = topic;
                r.other = other;
            }
            Note(a, b, first);
            if (b < 0) return;
            Note(b, a, second);
            if (first is Left or Rejected or TooMuch) _apart[a,b] = _apart[b,a] = true;
        }

        public void Moment(CornerMoment kind, int a, int b, float life = 90)
        {
            switch (kind)
            {
                case CornerMoment.Splash: Record(a, b, Threw, Hit, life); break;
                case CornerMoment.Snub: Record(a, b, TooMuch, Stung, life); break;
                case CornerMoment.Drench: Record(a, b, Woke, Woken, life); break;
                case CornerMoment.Spill: Record(a, b, Spilled, Soaked, life); break;
                case CornerMoment.LastDrink: Record(a, b, Drink, Rival, life); break;
                case CornerMoment.Volley: Record(a, b, Serve, Catch, life); break;
                case CornerMoment.Party:
                    for (int i = 0; i < _recent.Length; i++) Record(i, -1, Party, Party, life);
                    break;
                case CornerMoment.TurnAway: Record(a, b, Rejected, Left, life); break;
                case CornerMoment.Crush: Record(a, b, Friend, Friend, life); break;
            }
        }

        public void Drop(int guest, int host, DropBeat beat)
        {
            if (beat == DropBeat.Rebuff) Record(guest, host, Rejected, Left);
            else if (beat == DropBeat.Leave) Record(guest, host, Left, Rejected);
            else Record(guest, host, Landed, Visitor);
        }

        public readonly struct Offer
        {
            public readonly int Person, Other;
            public readonly PoolTopic First, Second;
            public readonly string Caption;

            public Offer(int person, int other, PoolTopic first, PoolTopic second, string name)
            {
                Person = person;
                Other = other;
                First = first;
                Second = second;
                string ask = first switch
                {
                    Threw => "Your splash?", Hit => "Fun?", TooMuch => "Too much?", Stung => "That splash?",
                    Woke => "Your splash?", Woken => "Startled?", Spilled => "Your spill?", Soaked => "Sticky?",
                    Drink or Rival => "Last drink?", Serve or Catch => "That volley?", Party => "Big party?",
                    Landed => "Soft landing?", Visitor => "Company?", Left => "Needed space?",
                    Rejected => "That snub?", Truce => "Better now?", Friend => "Good company?",
                    _ => "You okay?"
                };
                if (second == Picture) { Caption = "You okay?\nThat picture?"; return; }
                Caption = ask + "\n" + (second == Towel ? "Towel?" : second == Fine ? (first == Fine ? "How’s today?" : "You okay?") : $"And {name}?");
            }
        }

        public Offer Ask(int i, bool inPicture = false)
        {
            var r = _recent[i];
            int other = r.life > 0 ? r.other : -1;
            PoolTopic first = r.life > 0 ? r.topic : Fine;
            if (other < 0 && first == Fine)
            {
                float best = float.MaxValue;
                for (int j = 0; j < _recent.Length; j++)
                {
                    if (j == i || Agent(j).UsingObject?.Type == OfficeObject.ConfessionBooth) continue;
                    float gap = Vector2.Distance(Agent(i).Position, Agent(j).Position);
                    if (gap < best) { best = gap; other = j; }
                }
            }
            PoolTopic second = first is Hit or Stung or Woken or Soaked ? Towel :
                other < 0 || first == Friend ? Fine : Regard(i, other);
            if (inPicture && first == Fine && ++r.quietHolds % 3 == 2) second = Picture;
            return new Offer(i, other, first, second, other < 0 ? "" : CastNames.Of(Agent(other)));
        }

        PoolTopic Regard(int i, int other)
        {
            var a = Agent(i);
            var b = Agent(other);
            var feeling = a.Memories.FeelingAbout(b.Id, _room.Sim.Clock.GameMinutes);
            a.Relationships.All.TryGetValue(b.Name, out var tie);
            if (_room.AtOdds(a, b) || feeling <= -SocialMemory.Threshold || tie?.Affinity < -5) return Wary;
            return tie?.Affinity >= 15 || feeling >= SocialMemory.Threshold ? Friend : Nearby;
        }

        PoolTopic? Refusal(int i, int other, PoolTopic topic, bool quietQuestion, bool quiet)
        {
            var r = _recent[i];
            var a = Agent(i);
            if (r.pokeLife > 0 && r.pokes >= 3) return Poked;
            else if (a.UsingObject?.Type == OfficeObject.ConfessionBooth ||
                a.TalkingTo != null && quietQuestion) return Busy;
            else if (topic == Wary && CornerPacing.Grudge(a, Agent(other), _room.Sim.Clock.GameMinutes) != null)
                return Cross;
            else if (quietQuestion && a.Needs.Get(NeedType.Energy) < (quiet ? 65 : 25)) return Sleep;
            else if (quietQuestion && (a.Needs.Get(NeedType.Hunger) < 30 ||
                a.Needs.Get(NeedType.Social) < 25)) return Cross;
            return null;
        }

        public (PoolTopic topic, string line) Answer(Offer offer, bool second, bool quiet, bool propsHidden = false, bool waryPicture = false)
        {
            int i = offer.Person;
            var a = Agent(i);
            var habit = _habits[i];
            var topic = second ? offer.Second : offer.First;
            if (topic == Picture && waryPicture) topic = ShyPicture;
            // They can fall out between the hearts, the hold and the pick.
            if (topic == Truce && _room.AtOdds(a, Agent(offer.Other))) topic = Wary;
            if (topic is Friend or Wary or Nearby) topic = Regard(i, offer.Other);
            // Check at the pick, not when the rows opened. A drop hides
            // the props and the bottle spends its first second in flight.
            var time = _room.Time;
            if (topic == Soaked && !propsHidden && _room.Moment == CornerMoment.Spill &&
                time.first == offer.Other && time.second == i && time.age >= CornerRhythm.BottleLanding &&
                time.age + ReplySeconds <= CornerRhythm.Hold) topic = Bottle;
            var refusal = Refusal(i, offer.Other, topic, offer.First == Fine, quiet);
            if (refusal.HasValue) topic = refusal.Value;
            else
            {
                bool ritual = a.Id switch
                {
                    "alice" => topic == Fine,
                    "bob" => topic == Landed,
                    "clara" => topic == Threw,
                    "dave" => second && topic is Nearby or Friend,
                    "emma" => topic == Towel,
                    _ => false
                };
                if (ritual)
                {
                    if (habit.familiar && habit.lastTopic != (int)Habit) topic = Habit;
                    habit.familiar = true;
                }
            }
            return (topic, habit.Answer(a.Id, topic));
        }
    }
}
