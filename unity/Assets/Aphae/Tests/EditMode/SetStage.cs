using System.Linq;
using System.Text.RegularExpressions;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>What the tests of every set to play have in common: opening one, sending people about, how wide the cast are drawn, and words that belong somewhere else.</summary>
    static class SetStage
    {
        public const float Frame = 1f / 60f;
        public const int Minute = 60;
        public const int Day = Minute * 1440;

        public static Simulation Open(string set, int seed) => PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load(set), seed);

        /// <summary>Nobody decides anything, so only what the test asks for happens.</summary>
        public static Simulation Quiet(string set, int seed = 1)
        {
            var sim = Open(set, seed);
            sim.EarlySocialHook = false;
            sim.Brain = _ => Decision.Idle;
            return sim;
        }

        public static AgentSim Who(Simulation sim, string id) => sim.Agents.Single(a => a.Id == id);
        public static OfficeObject At(Simulation sim, string id) => sim.Office.Objects.Single(o => o.Id == id);

        public static void Run(Simulation sim, float minutes)
        {
            for (int i = Mathf.RoundToInt(minutes * Minute); i > 0; i--)
                sim.Tick(Frame);
        }

        /// <summary>Puts them where the thing is used from and waits until they are on it, however far in that is.</summary>
        public static void Use(Simulation sim, AgentSim agent, string station)
        {
            var obj = At(sim, station);
            agent.Position = obj.UsePoint;
            agent.Execute(Decision.GoTo(obj));
            for (int i = 0; i < 20 * Minute && agent.UsingObject != obj; i++)
                sim.Tick(Frame);
            Assert.AreSame(obj, agent.UsingObject, $"{agent.Id} at {station}");
        }

        public static void Content(AgentSim agent)
        {
            foreach (var need in NeedTypes.Core)
                agent.Needs.Set(need, 95f);
        }

        // --- How they are drawn ---

        /// <summary>On the station while using it, else on the floor.</summary>
        public static Vector2 Drawn(PlayableSetDefinition set, AgentSim agent)
        {
            var seat = set.FindStation(agent.UsingObject?.Id);
            return seat != null ? new Vector2(seat.useWorldX, seat.useWorldZ) : set.SimToWorldXZ(agent.Position);
        }

        /// <summary>Half of each body without its hands, from the models: Boo, Dot, Pip, Mona, Peel.</summary>
        public static float HalfWidth(AgentSim agent) =>
            agent.Id switch { "alice" => 0.456f, "bob" => 0.334f, "clara" => 0.39f, "dave" => 0.315f, _ => 0.418f };

        /// <summary>The edge of Boo's sheet may brush somebody's side. Deeper than this and one stands in the other.</summary>
        public const float Brush = 0.15f;

        public static bool Overlap(PlayableSetDefinition set, AgentSim a, AgentSim b) =>
            Vector2.Distance(Drawn(set, a), Drawn(set, b)) < (HalfWidth(a) + HalfWidth(b)) * set.primitiveCharacterScale - Brush;

        // --- What they say ---

        public static readonly Regex OldNames = new Regex(@"\b(Alice|Bob|Clara|Dave|Emma)\b");

        public static readonly Regex OfficeTalk = new Regex(
            @"\b(office|desks?|microwave|whiteboard|meetings?|spreadsheet|break room|coffee machine|screen|couch|deadlines?|promotion|budget|projects?|contracts|fridge|code files|printers?|e-?mails?|bugs?|any other business|stairs|stairwell|corridor|car park|columns?|agenda|calendar|group chat|vending machine|intern|a message about)\b|\{goal\}|\{quirk\}|\{l_quirk\}",
            RegexOptions.IgnoreCase);

        /// <summary>A sheet with two round hands, a bluebird, a frog, a cat and a banana. The bird has feet, and may forget how they work.</summary>
        public static readonly Regex NotTheirBodies = new Regex(
            @"\b(hair|ponytail|beard|hands?|fingers?|fingertips|thumbs?|wrists?|elbows?|knuckles|shoes?|sneakers|laces|socks|sleeves?|pocket\w*|bag|legs?|knees?|foot)\b|" + OldNames,
            RegexOptions.IgnoreCase);

        public static readonly string[] ProducerAnswers =
        {
            "seatWorks", "seatRefuses", "seatBackfire", "rumourWorks", "rumourRefuses", "rumourBackfire", "rumourPass",
            "starWorks", "starRefuses", "starBackfire", "starLeftOut",
        };
    }
}
