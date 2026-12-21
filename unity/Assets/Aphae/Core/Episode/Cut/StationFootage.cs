namespace Aphae.Core
{
    sealed partial class EpisodeFootage
    {
        void WatchStations(Simulation sim)
        {
            if (sim.Duet != null)
                sim.Duet.Sung += Duet;
            if (sim.Duet != null || sim.SetId == PlayableSetDefinition.Pool)
                sim.InteractionFinished += Finished;
            var room = sim.Activities;
            if (room == null) return;
            room.MatchFinished += Hockey;
            room.CabinetWatched += Cabinet;
            room.DancedTogether += Dance;
            room.Splashed += Splash;
            room.CardPlaced += Wall;
            room.PitchAnswered += Pitch;
        }

        void LeaveStations(Simulation sim)
        {
            if (sim.Duet != null)
                sim.Duet.Sung -= Duet;
            sim.InteractionFinished -= Finished;
            var room = sim.Activities;
            if (room == null) return;
            room.MatchFinished -= Hockey;
            room.CabinetWatched -= Cabinet;
            room.DancedTogether -= Dance;
            room.Splashed -= Splash;
            room.CardPlaced -= Wall;
            room.PitchAnswered -= Pitch;
        }

        // A camera caption, never a quote. Only the action and its participants
        // are in frame. No card text, speech, private motives or secret subjects.
        void Still(string kind, AgentSim who, AgentSim other = null) =>
            Add(kind, _episode.Now, who, other, _episode.Words.Say("still_" + kind, 0));

        void Finished(AgentSim who, OfficeObject station)
        {
            if (station.Id == OfficeObject.PianoId) Still("piano", who);
            if (station.Type == OfficeObject.SwimRing) Still("float", who);
        }

        void Duet(AgentSim lead, AgentSim guest) => Still("duet", lead, guest);
        void Hockey(AgentSim winner, AgentSim loser, OfficeObject table) => Still("hockey", winner, loser);
        void Cabinet(AgentSim watcher, AgentSim player, OfficeObject game) => Still("cabinet", watcher, player);
        void Dance(AgentSim who, AgentSim partner) => Still("dance", who, partner);
        void Splash(AgentSim who, AgentSim target, bool friendly) => Still("splash", who, target);
        void Wall(AgentSim who, Card card, bool pinned)
        {
            if (pinned) Still("pin", who);
        }

        void Pitch(AgentSim pitcher, AgentSim respondent, PitchAnswer answer)
        {
            if (answer == PitchAnswer.Builds) Still("build", respondent, pitcher);
            if (answer == PitchAnswer.ShootsDown) Still("veto", respondent, pitcher);
        }
    }
}
