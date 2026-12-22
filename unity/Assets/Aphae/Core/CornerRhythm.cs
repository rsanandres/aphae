using System;
using UnityEngine;

namespace Aphae.Core
{
    public enum CornerMoment { None, Splash, Snub, Volley, Crush, Party, Drench, LastDrink, Spill, TurnAway }

    // Open seconds only. The room still decides who meets, who likes whom and
    // whether a splash stings. Only the timing of the acting lives here.
    public sealed class CornerRhythm
    {
        [Serializable]
        public sealed class Timing
        {
            public PoolHabit[] habits;
            public int roll, first, second;
            public float next = 35, big = 10800, age = 20, spread = 15;
            public CornerMoment last;
            public float pacedFrom;
            public int friends;
            public float[] turned, moved;
            public string line = "", previousLine = "";
        }

        public const float Hold = 16;
        public const float BallSeconds = 7;
        public const float BottleLanding = 1;
        public event Action<AgentSim, AgentSim> Whisper;
        public readonly Timing Time;
        public readonly CornerTalk Talk;
        public readonly Simulation Sim;
        public float WalkRate { get; private set; }
        public CornerMoment Moment => Time.age < Hold ? Time.last : CornerMoment.None;
        // The motion finishes first. Leave its result for a late glance, then
        // let the props shrink away together over the last second.
        public float ResultScale => Moment == CornerMoment.None ? 0 : Mathf.Clamp01(Hold - Time.age);
        public CornerMoment Acting => Time.age < (Time.last switch
        {
            CornerMoment.Volley or CornerMoment.Party => BallSeconds,
            CornerMoment.Crush or CornerMoment.LastDrink => 4,
            _ => 3
        }) ? Time.last : CornerMoment.None;

        // Stagger the drops in two short throws. Each drop lands just once.
        public static float ThrowProgress(float age, float order, bool second) =>
            (age - (second ? .83f : 0) - .35f * order) / .7f;

        public string Line => Time.age >= 1 && Time.age < 5 ? Time.line : "";
        readonly float[] _speech;
        public bool Speaking(int i) => _speech[i] > 0 &&
            Sim.Conversations.ConversationOf(Sim.Agents[i])?.CurrentSpeaker == Sim.Agents[i];

        public AgentSim First => Sim.Agents[Time.first];
        public AgentSim Second => Sim.Agents[Time.second];

        public CornerRhythm(Simulation sim, Timing timing = null)
        {
            Sim = sim;
            Time = timing ?? new Timing { roll = sim.Seed };
            Talk = new CornerTalk(this);
            // The simulation can be much slower than a spoken line.
            _speech = new float[sim.Agents.Count];
            sim.Conversations.LineSpoken += (_, speaker, _, _, _, _) =>
                _speech[Index(speaker)] = Config.ConversationLineDuration;
            if (Time.pacedFrom <= 0) Time.pacedFrom = sim.Clock.GameMinutes;
            int slots = sim.Agents.Count * sim.Agents.Count;
            if (Time.turned?.Length != slots) Time.turned = new float[slots];
            if (Time.moved?.Length != sim.Agents.Count) Time.moved = new float[sim.Agents.Count];
            CornerPacing.Attach(sim, Time.pacedFrom);
            sim.Clock.TimeTick += now =>
            {
                if (now % 60 == 0) UpdateFriends();
            };
            UpdateFriends();
            if (timing == null && sim.SetId == "pool") SettleIn();
            sim.Secrets.WasTold += (_, from, to, _) => Whisper?.Invoke(from, to);
            if (sim.Activities != null)
                sim.Activities.Splashed += (from, to, funny) =>
                {
                    // Spend the next beat now, while both are actually in
                    // their rings. Never replay it later with people on deck.
                    // Two in the rings can fire back every few seconds.
                    // Let one rebuff speak for the exchange.
                    if (!funny && Time.last == CornerMoment.Snub &&
                        ((First == from && Second == to) || (First == to && Second == from))) return;
                    if (Moment == CornerMoment.None)
                        Start(funny ? CornerMoment.Splash : CornerMoment.Snub, from, to);
                };
        }

        // Walk each arrival down the real approach (including the ladder)
        // before the first frame, without advancing anyone else's clock.
        void SettleIn()
        {
            Sim.EarlySocialHook = false;
            foreach (var who in Sim.Agents)
            {
                string id = who.Id switch
                {
                    "alice" => "lounger_right", "bob" => "table_side", "clara" => "edge_front",
                    "dave" => "pool_bar", "emma" => "ring_back", _ => null
                };
                foreach (var spot in Sim.Office.Objects)
                {
                    if (spot.Id != id || !spot.Suits(who)) continue;
                    who.Position = spot.UsePoint;
                    who.Execute(Decision.GoTo(spot));
                    for (int i = 0; i < 1200 && who.State == AgentState.Walking; i++)
                        who.Tick(Simulation.FixedStep);
                    break;
                }
            }
        }

        // Stable cast order across saves. A pair earns hearts together and
        // can dip below the entry line without losing them at the next tick.
        void UpdateFriends()
        {
            int bit = 1;
            for (int i = 0; i < Sim.Agents.Count; i++)
            for (int j = i + 1; j < Sim.Agents.Count; j++, bit <<= 1)
            {
                var a = Sim.Agents[i];
                var b = Sim.Agents[j];
                if (!a.Relationships.All.TryGetValue(b.Name, out var one) ||
                    !b.Relationships.All.TryGetValue(a.Name, out var two)) continue;
                float score = Mathf.Min(one.Affinity, two.Affinity);
                if (score >= CornerPacing.Close) Time.friends |= bit;
                if (score < CornerPacing.DriftApart) Time.friends &= ~bit;
            }
        }

        public bool Close(AgentSim a, AgentSim b)
        {
            int i = Index(a), j = Index(b);
            if (i > j) (i, j) = (j, i);
            int pair = i * (2 * Sim.Agents.Count - i - 1) / 2 + j - i - 1;
            return (Time.friends & (1 << pair)) != 0;
        }

        Memory Leak(AgentSim a, AgentSim b) => CornerPacing.Grudge(a, b, Sim.Clock.GameMinutes);
        public bool AtOdds(AgentSim a, AgentSim b) => Leak(a, b) != null || Leak(b, a) != null;

        // When a pair next meets on deck, let the owner turn down a wave.
        // They may meet again a couple of open hours later. Closing pauses the wait.
        bool TurnAway()
        {
            foreach (var owner in Sim.Agents)
            foreach (var other in Sim.Agents)
            {
                if (owner == other || !OnDeck(owner) || !OnDeck(other)) continue;
                var leak = Leak(owner, other);
                if (leak == null || Vector2.Distance(owner.Position, other.Position) > 110) continue;
                int slot = Index(owner) * Sim.Agents.Count + Index(other);
                float last = Time.turned[slot];
                if (last >= leak.Minutes && Sim.Clock.GameMinutes - last < CornerPacing.TurnPause) continue;
                Time.turned[slot] = Sim.Clock.GameMinutes;
                Start(CornerMoment.TurnAway, other, owner);
                return true;
            }
            return false;
        }

        static bool OnDeck(AgentSim who) => Available(who) && !who.InTheWater && who.TalkingTo == null;

        // Leave the next decision to the brain if any need is pressing.
        // Moving for a leak and moving out of a crowd share the same pause.
        void MakeSpace()
        {
            float now = Sim.Clock.GameMinutes;
            for (int i = 0; i < Sim.Agents.Count; i++)
            {
                var who = Sim.Agents[i];
                if (!who.CanThink || who.OffTheFloor || who.Needs.Get(who.Needs.MostUrgent()) <= 70f ||
                    now - Time.moved[i] < CornerPacing.MovePause) continue;

                AgentSim avoid = null;
                foreach (var other in Sim.Agents)
                    if (who != other && Leak(who, other) != null && Vector2.Distance(who.Position, other.Position) <= 95)
                    {
                        avoid = other;
                        break;
                    }
                if (avoid == null && Sim.AgentsNear(who.Position, 55, who).Count < 3) continue;

                OfficeObject best = null;
                float space = avoid == null ? 0 : Vector2.Distance(who.Position, avoid.Position);
                foreach (var spot in Sim.Office.Objects)
                {
                    if (spot.Type == OfficeObject.ConfessionBooth || !spot.IsAvailable || !spot.Suits(who)) continue;
                    float gap = float.MaxValue;
                    foreach (var other in Sim.Agents)
                    {
                        if (other == who) continue;
                        if (other.TargetObject == spot) { gap = 0; break; }
                        if (avoid == null || other == avoid)
                            gap = Mathf.Min(gap, Vector2.Distance(other.Position, spot.UsePoint));
                    }
                    if (gap <= space) continue;
                    space = gap;
                    best = spot;
                }
                if (best == null) continue;
                Time.moved[i] = now;
                who.Execute(Decision.GoTo(best));
                return;
            }
        }

        int Draw(int count)
        {
            // Keep this stream separate from the cast, including across a save.
            Time.roll = unchecked(Time.roll * 1664525 + 1013904223);
            return (int)(((uint)Time.roll >> 8) * (count / 16777216.0));
        }

        public void Tick(float seconds, bool quiet)
        {
            for (int i = 0; i < _speech.Length; i++) _speech[i] -= seconds;
            Talk.Tick(seconds);
            Time.age += seconds;
            Time.next -= seconds * (quiet ? .72f : 1);
            Time.big -= seconds;
            // Give a gesture room to land before either participant moves on.
            WalkRate = ResultScale > 0 ? .025f : quiet ? .22f : .45f;
            Sim.Advance(seconds * WalkRate);
            // A conversation or a leak can start during the hold, including on resume.
            if ((Moment == CornerMoment.Crush && !CanShowHearts(First, Second)) ||
                (Moment == CornerMoment.Volley && AtOdds(First, Second)) ||
                (Moment == CornerMoment.TurnAway && Leak(Second, First) == null)) Time.age = Hold;
            if (Moment != CornerMoment.None) return;
            Time.spread -= seconds;
            if (Time.spread <= 0)
            {
                Time.spread = quiet ? 45 : 36;
                if (TurnAway()) return;
                MakeSpace();
            }
            if (Time.next > 0) return;

            UpdateFriends();
            AgentSim a = null, b = null;
            float best = float.MinValue;
            foreach (var one in Sim.Agents)
            foreach (var other in Sim.Agents)
            {
                if (one == other || !Available(one) || !Available(other) || AtOdds(one, other)) continue;
                float distance = Vector2.Distance(one.Position, other.Position);
                float score = Draw(45) - Mathf.Abs(distance - 78);
                if (one == First || one == Second) score -= 15;
                if (score <= best) continue;
                best = score;
                a = one;
                b = other;
            }
            if (a == null) return;

            if (Time.big <= 0 && !quiet)
            {
                Start(CornerMoment.Party, a, b);
                Time.big = 10800 + Draw(7201);
                return;
            }
            // Pick a situation the people here can actually play. These
            // little disputes do not invent lasting memories or change ties.
            AgentSim fan = null, friend = null, sleepy = null, swimmer = null, near = null, beside = null;
            foreach (var one in Sim.Agents)
            foreach (var other in Sim.Agents)
            {
                if (one == other || !Available(one)) continue;
                if (other.UsingObject?.Type == "couch" && one.UsingObject?.Type is OfficeObject.SwimRing or OfficeObject.PoolEdge)
                {
                    sleepy = other;
                    swimmer = one;
                }
                if (!Available(other)) continue;
                float gap = Vector2.Distance(one.Position, other.Position);
                if (gap < 22 || gap > 85 || Mathf.Abs(one.Position.x - other.Position.x) < 19) continue;
                if (near == null || Draw(3) == 0) { near = one; beside = other; }
                if (!CanShowHearts(one, other)) continue;
                if (fan == null || Draw(2) == 0) { fan = one; friend = other; }
            }
            // A nap by the water is fleeting. Give it priority when possible.
            if (sleepy != null && Time.last != CornerMoment.Drench)
                Start(CornerMoment.Drench, swimmer, sleepy);
            else if (fan != null && Time.last != CornerMoment.Crush && Draw(3) == 0)
                Start(CornerMoment.Crush, fan, friend);
            else if (near != null && Time.last != CornerMoment.LastDrink && Draw(3) != 0)
                Start(CornerMoment.LastDrink, near, beside);
            else if (Time.last == CornerMoment.Volley || (Time.last != CornerMoment.Spill && Draw(2) == 0))
                Start(CornerMoment.Spill, a, b);
            else Start(CornerMoment.Volley, a, b);
        }

        bool CanShowHearts(AgentSim a, AgentSim b)
        {
            bool WillLean(AgentSim one, AgentSim other) =>
                (one.TalkingTo == null || one.TalkingTo == other) &&
                one.Memories.FeelingAbout(other.Id, Sim.Clock.GameMinutes) > -SocialMemory.Threshold;
            return Close(a, b) && !AtOdds(a, b) && WillLean(a, b) && WillLean(b, a);
        }

        static bool Available(AgentSim agent) => agent.State != AgentState.Walking &&
            agent.UsingObject?.Type != OfficeObject.ConfessionBooth && agent.UsingObject?.Type != "couch";

        int Index(AgentSim who)
        {
            for (int i = 0; i < Sim.Agents.Count; i++)
                if (Sim.Agents[i] == who) return i;
            throw new ArgumentException(nameof(who));
        }

        void Start(CornerMoment kind, AgentSim a, AgentSim b)
        {
            Time.first = Index(a);
            Time.second = Index(b);
            Time.age = 0;
            Time.last = kind;
            Talk.Moment(kind, Time.first, Time.second);
            Time.next = 135 + Draw(136);
            Time.line = kind switch
            {
                CornerMoment.Splash when Draw(2) == 0 => Draw(2) == 0 ? "Again!" : "My turn!",
                CornerMoment.TurnAway => "Not now.",
                CornerMoment.Snub => Draw(2) == 0 ? "Cut it out." : "Not funny.",
                CornerMoment.Drench when Draw(3) == 0 => "Hey!",
                CornerMoment.LastDrink when Draw(3) == 0 => Draw(2) == 0 ? "I called it!" : "Mine!",
                CornerMoment.Spill => Draw(3) == 0 ? "Oops." : "",
                CornerMoment.Party => "Everybody in!",
                CornerMoment.Crush when Draw(3) == 0 => "Stay a bit?",
                _ => ""
            };
            if (Time.line == Time.previousLine) Time.line = "";
            if (Time.line.Length > 0) Time.previousLine = Time.line;
        }
    }
}
