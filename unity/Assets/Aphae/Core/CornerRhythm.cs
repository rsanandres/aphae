using System;
using UnityEngine;

namespace Aphae.Core
{
    public enum CornerMoment { None, Splash, Snub, Volley, Crush, Party, Drench, LastDrink, Spill }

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
            public string line = "", previousLine = "";
        }

        public const float Hold = 16;
        public event Action<AgentSim, AgentSim> Whisper;
        public readonly Timing Time;
        public readonly CornerTalk Talk;
        public readonly Simulation Sim;
        public float WalkRate { get; private set; }
        public CornerMoment Moment => Time.age < Hold ? Time.last : CornerMoment.None;
        public string Line => Time.age >= 1 && Time.age < 5 ? Time.line : "";
        public AgentSim First => Sim.Agents[Time.first];
        public AgentSim Second => Sim.Agents[Time.second];

        public CornerRhythm(Simulation sim, Timing timing = null)
        {
            Sim = sim;
            Time = timing ?? new Timing { roll = sim.Seed };
            Talk = new CornerTalk(this);
            if (timing == null && sim.SetId == "pool") SettleIn();
            sim.Secrets.WasTold += (_, from, to, _) => Whisper?.Invoke(from, to);
            if (sim.Activities != null)
                sim.Activities.Splashed += (from, to, funny) =>
                {
                    // Spend the next beat now, while both are actually in
                    // their rings. Never replay it later with people on deck.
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

        // Only a free bystander moves. Never pull apart an ongoing talk,
        // cancel a reservation or interrupt a booth visit.
        void MakeSpace()
        {
            foreach (var who in Sim.Agents)
            {
                if (!who.CanThink || who.OffTheFloor || Sim.AgentsNear(who.Position, 55, who).Count < 3) continue;
                OfficeObject best = null;
                float space = 0;
                foreach (var spot in Sim.Office.Objects)
                {
                    if (spot.Type == OfficeObject.ConfessionBooth || !spot.IsAvailable || !spot.Suits(who)) continue;
                    float gap = float.MaxValue;
                    foreach (var other in Sim.Agents)
                        if (other != who) gap = Mathf.Min(gap, other.TargetObject == spot ? 0 :
                            Vector2.Distance(other.Position, spot.UsePoint));
                    if (gap <= space) continue;
                    space = gap;
                    best = spot;
                }
                if (best != null) who.Execute(Decision.GoTo(best));
                break;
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
            Talk.Tick(seconds);
            Time.age += seconds;
            Time.next -= seconds * (quiet ? .72f : 1);
            Time.big -= seconds;
            // Give a gesture room to land before either participant moves on.
            WalkRate = Moment != CornerMoment.None ? .025f : quiet ? .22f : .45f;
            Sim.Advance(seconds * WalkRate);
            // A conversation or a leak can start during the hold, including on resume.
            if (Moment == CornerMoment.Crush && !CanShowHearts(First, Second)) Time.age = Hold;
            if (Moment != CornerMoment.None) return;
            Time.spread -= seconds;
            if (Time.spread <= 0)
            {
                Time.spread = quiet ? 45 : 36;
                MakeSpace();
            }
            if (Time.next > 0) return;

            AgentSim a = null, b = null;
            float best = float.MinValue;
            foreach (var one in Sim.Agents)
            foreach (var other in Sim.Agents)
            {
                if (one == other || !Available(one) || !Available(other)) continue;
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
                one.Relationships.All.TryGetValue(other.Name, out var tie) && tie.Affinity >= 15 &&
                one.Memories.FeelingAbout(other.Id, Sim.Clock.GameMinutes) > -SocialMemory.Threshold;
            return WillLean(a, b) && WillLean(b, a);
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
                CornerMoment.Snub => Draw(2) == 0 ? "Cut it out." : "Not funny.",
                CornerMoment.Drench when Draw(3) == 0 => "I was asleep!",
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
