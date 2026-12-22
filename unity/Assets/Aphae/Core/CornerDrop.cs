using UnityEngine;

namespace Aphae.Core
{
    public enum DropBeat { Land, Swim, Dry, Rest, Order, Chat, Toast, Play, Leave, Rebuff }

    // A drop is an invitation. Read both sides without creating even a blank
    // relationship. Only ordinary life afterwards can change their minds.
    public static class CornerDrop
    {
        public static DropBeat Answer(AgentSim guest, AgentSim host, float now)
        {
            bool No(AgentSim a, AgentSim b)
            {
                float feeling = a.Memories.FeelingAbout(b.Id, now);
                return feeling <= -SocialMemory.Threshold ||
                    !a.Relationships.All.TryGetValue(b.Name, out var tie) ||
                    tie.Affinity < -5 || tie.Trust + tie.Affinity + 6 * feeling < 40;
            }
            if (No(host, guest)) return DropBeat.Rebuff;
            if (No(guest, host)) return DropBeat.Leave;
            if (host.InTheWater && guest.Id != "dave") return DropBeat.Play;
            return host.Relationships.All[guest.Name].Trust >= 50 ? DropBeat.Toast : DropBeat.Chat;
        }

        // Coordinates in the presented Pool, projected onto the water/seat plane.
        public static DropBeat Place(float x, float z, string id)
        {
            if (x > -9.3f && x < 1.08f && z > -3.78f && z < 2.18f)
                return id == "dave" ? DropBeat.Dry : DropBeat.Swim;
            if (x > 2.6f && x < 9.2f && z > -4.25f && z < .75f) return DropBeat.Rest;
            if (x > 1.6f && x < 6.8f && z > 2.2f && z < 5.5f) return DropBeat.Order;
            return DropBeat.Land;
        }

        // Never break a live conversation, evict another occupant or steal a
        // seat somebody is already walking to. Use the normal way into a ring.
        public static void SetDown(Simulation sim, AgentSim guest, Vector2 floor, string station = null)
        {
            if (guest.State == AgentState.Talking || guest.UsingObject?.Type == OfficeObject.ConfessionBooth) return;
            guest.StandUp();
            foreach (var spot in sim.Office.Objects)
            {
                if (spot.Id != station || !spot.IsAvailable || !spot.Suits(guest)) continue;
                bool taken = false;
                foreach (var other in sim.Agents)
                    if (other.TargetObject == spot) taken = true;
                if (taken) break;
                guest.Position = spot.UsePoint;
                guest.Execute(Decision.GoTo(spot));
                for (int i = 0; i < 1200 && guest.State == AgentState.Walking; i++)
                    guest.Tick(Simulation.FixedStep);
                return;
            }
            if (!sim.Nav.IsWalkable(floor)) floor = sim.Nav.CentreOf(sim.Nav.NearestFree(floor));
            guest.Position = sim.Space.ClearSpot(guest, floor);
        }
    }
}
