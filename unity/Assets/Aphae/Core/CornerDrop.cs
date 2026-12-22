using UnityEngine;

namespace Aphae.Core
{
    public enum DropBeat { Land, Swim, Dry, Rest, Order, Chat, Toast, Dance, Rally, Play, WaterBall, Leave, Rebuff }

    // A drop is an invitation. Read both sides without creating even a blank
    // relationship. Only ordinary life afterwards can change their minds.
    public static class CornerDrop
    {
        public static DropBeat Answer(AgentSim guest, AgentSim host, float now,
            DropBeat previous = DropBeat.Land, bool overWater = false)
        {
            bool No(AgentSim a, AgentSim b)
            {
                float feeling = a.Memories.FeelingAbout(b.Id, now);
                return CornerPacing.Grudge(a, b, now) != null || feeling <= -SocialMemory.Threshold ||
                    !a.Relationships.All.TryGetValue(b.Name, out var tie) ||
                    tie.Affinity < -5 || tie.Trust + tie.Affinity + 6 * feeling < 40;
            }
            bool swim = host.InTheWater || overWater;
            if (swim && guest.Id == "dave") return DropBeat.Dry;
            if (No(host, guest)) return DropBeat.Rebuff;
            if (No(guest, host)) return DropBeat.Leave;
            if (swim) return previous == DropBeat.Play ? DropBeat.WaterBall : DropBeat.Play;

            // Trust opens the door, it doesn't make everyone drink. The
            // visitor brings a favourite activity and the host suggests
            // the next one. This history only lasts for this open session.
            var tie = host.Relationships.All[guest.Name];
            DropBeat Favourite(string id) => id switch
            {
                "bob" => DropBeat.Rally,
                "emma" => DropBeat.Dance,
                "alice" when tie.Trust >= 50 => DropBeat.Toast,
                "clara" when host.Id == "bob" => DropBeat.Toast,
                "clara" => DropBeat.Dance,
                _ => DropBeat.Chat
            };
            var first = host.UsingObject?.Type == OfficeObject.DrinkTable && tie.Affinity > 15
                ? DropBeat.Toast : Favourite(guest.Id);
            if (previous != first) return first;
            var reply = Favourite(host.Id);
            if (previous != reply) return reply;
            return previous == DropBeat.Chat ? DropBeat.Rally : DropBeat.Chat;
        }

        public static bool Water(float x, float z) =>
            x > -9.3f && x < 1.08f && z > -3.78f && z < 2.18f;

        // Coordinates in the presented Pool, projected onto the water/seat plane.
        public static DropBeat Place(float x, float z, string id)
        {
            if (Water(x, z))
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
