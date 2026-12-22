using System;
using UnityEngine;

namespace Aphae.Core
{
    public enum CornerMoment { None, Splash, Snub, Volley, Crush, Party }

    // Open seconds only. The room still decides who meets, who likes whom and
    // whether a splash stings. Only the timing of the acting lives here.
    public sealed class CornerRhythm
    {
        [Serializable]
        public sealed class Timing
        {
            public int roll, first, second;
            public float next = 35, big = 10800, age = 20;
            public CornerMoment last;
            public string line = "", previousLine = "";
        }

        public const float Hold = 16;
        public event Action<AgentSim, AgentSim> Whisper;
        public readonly Timing Time;
        public readonly Simulation Sim;
        public CornerMoment Moment => Time.age < Hold ? Time.last : CornerMoment.None;
        public string Line => Time.age >= 1 && Time.age < 5 ? Time.line : "";
        public AgentSim First => Sim.Agents[Time.first];
        public AgentSim Second => Sim.Agents[Time.second];

        public CornerRhythm(Simulation sim, Timing timing = null)
        {
            Sim = sim;
            Time = timing ?? new Timing { roll = sim.Seed };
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

        int Draw(int count)
        {
            // Keep this stream separate from the cast, including across a save.
            Time.roll = unchecked(Time.roll * 1664525 + 1013904223);
            return (int)(((uint)Time.roll >> 8) * (count / 16777216.0));
        }

        public void Tick(float seconds, bool quiet)
        {
            Time.age += seconds;
            Time.next -= seconds * (quiet ? .72f : 1);
            Time.big -= seconds;
            // Give a gesture room to land before either participant moves on.
            Sim.Advance(seconds * (Moment != CornerMoment.None ? .025f : quiet ? .22f : .45f));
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
            // Only show affection where there is some already.
            AgentSim fan = null, friend = null;
            if (Time.last != CornerMoment.Crush)
            {
                foreach (var one in Sim.Agents)
                foreach (var other in Sim.Agents)
                {
                    if (one == other || !Available(one) || !Available(other) ||
                        !one.Relationships.All.TryGetValue(other.Name, out var tie) || tie.Affinity < 15 ||
                        !other.Relationships.All.TryGetValue(one.Name, out var back) || back.Affinity < 15) continue;
                    float gap = Vector2.Distance(one.Position, other.Position);
                    if (gap < 22 || gap > 70 || (fan != null && Draw(2) == 0)) continue;
                    fan = one;
                    friend = other;
                }
            }
            if (fan != null) Start(CornerMoment.Crush, fan, friend);
            else Start(CornerMoment.Volley, a, b);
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
            Time.next = 135 + Draw(136);
            Time.line = kind switch
            {
                CornerMoment.Splash => Draw(2) == 0 ? "Again!" : "My turn!",
                CornerMoment.Snub => Draw(2) == 0 ? "Cut it out." : "Not funny.",
                CornerMoment.Party => "Everybody in!",
                CornerMoment.Crush when Draw(3) == 0 => "Stay a bit?",
                _ => ""
            };
            if (Time.line == Time.previousLine) Time.line = "";
            if (Time.line.Length > 0) Time.previousLine = Time.line;
        }
    }
}
