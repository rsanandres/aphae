using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Aphae.Core
{
    /// <summary>
    /// Everything the sim is made of, and what a save keeps of it. A new field
    /// or class in Core has to be named here, or a test fails: see "Saves" in
    /// unity/README.md. Loading builds the place from its data first, and then
    /// fills in what is named here.
    /// </summary>
    public static class SaveMap
    {
        static readonly Dictionary<Type, SavedType> ByType = new Dictionary<Type, SavedType>();
        static readonly Dictionary<string, SavedType> ByName = new Dictionary<string, SavedType>();
        static readonly Dictionary<Type, string> LeftOut = new Dictionary<Type, string>();

        internal static SavedType Of(Type type) => ByType.TryGetValue(type, out var saved) ? saved : null;
        internal static SavedType Of(string name) => ByName.TryGetValue(name, out var saved) ? saved : null;

        static SavedType Add(Type type, string name, bool isMade)
        {
            var saved = new SavedType(type, name, isMade);
            ByType.Add(type, saved);
            ByName.Add(name, saved);
            return saved;
        }

        // There once the place is built.
        static SavedType Part<T>(string name) => Add(typeof(T), name, false);
        // As many of them as there happen to be.
        static SavedType Made<T>(string name) => Add(typeof(T), name, true);

        static void Not(string reason, params Type[] types)
        {
            foreach (var type in types)
                LeftOut.Add(type, reason);
        }

        static SaveMap()
        {
            // --- The place ---

            Part<Simulation>("place")
                .Saves("_thinkTimer _thinkIndex ThinkCount EarlySocialHook _stepRemainder")
                .Added("Witnesses")
                .Has("_rng Clock Nav Office _agents Conversations Secrets Producer Activities Seats Pace Duet")
                .Built("Seed SetId _startingTrust Pathfinder Space Privacy")
                .Without("attached by CornerRhythm", "InCorner")
                .Without("nothing is saved during a step", "IsStepping")
                .Calls("Brain AgentStateChanged ActionStarted InteractionStarted InteractionFinished InteractionCancelled Remembered")
                .IsSound = o => ((Simulation)o).HasSoundTurns;
            Made<WitnessLog>("witness log").Saves("_beats").Added("_broadcasts");
            Made<Broadcast>("broadcast").Saves("Venue Frames Blankets Keyholes")
                .IsSound = o => ((Broadcast)o).IsSound;
            Made<WitnessBeat>("beat").Saves("Id Minutes Kind Who Other ObservedLine PublicAt? _witnesses Subject?").Added("About");
            Part<RunRandom>("random").Saves("_numbers _at _behind").IsSound = o => ((RunRandom)o).IsSound;
            Part<GameClock>("clock")
                .Saves("GameMinutes SpeedIndex _accumulator _lastDay")
                .Calls("TimeTick DayChanged SpeedChanged Paused Resumed")
                .IsSound = o => ((GameClock)o).IsSound;
            Part<NavGrid>("floor").Saves("Version").Built("_bounds Columns Rows").Without("worked out again from the furniture", "_blocked");
            Part<GridPathfinder>("paths").Built("_grid");
            Part<PersonalSpace>("room to stand")
                .Built("_sim _walkways Scale WalkRoundPeople")
                .Without("worked out again at every use", "_standing _withPeople _roundPeople _queue _seen");
            Part<BoothPrivacy>("privacy").Built("_sim");
            Part<HeuristicBrain>("brain").Built("_sim");
            Part<Office>("office")
                .Has("_objects")
                .Built("_decor _seatNeighbours Margin Width Height IsFixedLayout StaticBlockedCells")
                .Calls("ObjectAdded ObjectRemoved ObjectMoved PeoplePositions");
            var thing = Part<OfficeObject>("object")
                .Saves("Position _occupants") // where a set has put something is taken from the set, see SaveReader
                .Built("Id Type DisplayName Size InteractionDuration MaxOccupants NeedEffects BlocksNav IsMovable PrivateArea Way NotFor _customUsePoint");
            thing.KeyOf = o => ((OfficeObject)o).Id ?? "";
            thing.MayBeNew = true;

            // --- People ---

            Part<AgentSim>("person")
                .Saves("_path? _waypoint _destination _navVersion _retargetTimer _walkedUpFor _letsCatchUp? _partnerAt _position _wayObject? _along _onTheMove " +
                    "Facing State Action TargetObject? TargetAgent? TalkingTo? InteractTimer InteractDuration IdleFor _strolledAt QuietUntil")
                .Has("Needs Relationships Memories Reasons")
                .Built("_sim Id Name Personality")
                .KeyOf = o => ((AgentSim)o).Id;
            Part<Needs>("needs").Saves("_values").Built("_decay").Calls("Changed Critical");
            Part<Relationships>("relationships").Saves("_byName");
            Made<Relationship>("relationship").Saves("Affinity Trust Familiarity Interactions LastInteractionMinutes");
            Part<Memories>("memories").Saves("_all");
            Made<Memory>("memory").Saves("Kind Who Strength Minutes Object Over?")
                .Without("attached by CornerRhythm", "CornerFrom");
            Part<ReasonLog>("reasons").Saves("_recent");
            Made<Reason>("reason").Saves("Text Minutes Memory?");
            Part<SeatTurns>("seat turns").Saves("_recent").Built("_sim _passOver").Calls("_brain");

            Part<ConversationManager>("talks").Saves("_active CompletedCount").Built("Sim Lines").Calls("Started LineSpoken Ended");
            Made<Conversation>("talk").Saves("_manager _history _lineTimer _aWasCold _bWasCold _aSaidWhy _bSaidWhy A B Turn Script? Scene Finished CurrentSpeaker?")
                .IsSound = o => ((Conversation)o).IsSound;
            Made<ScriptLine>("script line").Saves("Speaker Text Kind");

            // --- Secrets ---

            Part<Secrets>("secrets")
                .Saves("_files _all _inBooth _admissions NobodyPassesOn")
                .Has("_rng")
                .Built("_sim _pool BoothRestMinutes")
                .Calls("HasUnknownTeller WasTold Whispered Exposed ConfessionStarted BoothLine Admitted ConfessionEnded");
            Made<Secrets.File>("file").Saves("Agent Hidden? Used Plan NextVisit");
            Made<Secret>("secret").Saves("_tellings Id Owner Source? Template Warm Minutes Exposed Admitted");
            Made<Telling>("telling").Saves("From To Minutes");
            Made<Confession>("confession").Saves("Agent Booth Secret? Memory? Text Speaking Said Minutes Timer").Added("Question Evidence? Reply");

            // --- The producer ---

            Part<Producer>("producer").Saves("_trust _queued _notes _sceneSeats _used _quoted").Added("_interview?").Has("_rng").Built("_sim _data Place").Calls("InterviewDeadline");
            Made<Producer.Standing>("standing").Saves("Trust Baseline");
            Made<Producer.Queued>("move").Saves("Move A B? Day ToSit Agreed SeatA? SeatB? FocusId? Decisive? SeenA SeenB BoothBlocked")
                .Without("the result strip starts empty after loading", "Waits");
            Made<ProducerNote>("note").Saves("Outcome Text Minutes Memory? Who? Move A? B? PassedTo? Said").Added("Rumour?")
                .Without("only affects waiting lines still on screen", "CancelledWait");

            // --- What there is to do ---

            var duet = Part<VelvetDuet>("duet")
                .Built("_sim _mic _harmony").Calls("Remarked Sung _brain")
                .Saves("_lead? _guest? _declined? _audience _wait _beat _rest Completed Refused");
            duet.MayBeNew = true;
            duet.IsSound = o => ((VelvetDuet)o).IsSound;
            Part<RoomActivities>("activities")
                .Saves("_noSoloWaitUntil _restedAt _shyDanceCooldownUntil _nextWatchAt _commented _watches _sessions " +
                    "MatchesCompleted MatchesTimedOut CabinetComments ShyDanceDeclines")
                .Saves("_replies _nextWord _stayedOut _hadEnoughUntil PoolChats Splashes")
                .Saves("_heardPitch _hasPitched _lookedUp _didTheirCard _atTheWallSince _writing _nextIdeaAt _stuckUntil _lastSaid _saidAt _atTable _ideasLeft " +
                    "_pitch? _waitsToPitch? _waitedToPitch _nextPitchInvite _tableFreeAt _wallFreeAt Pitches PitchesNobodyCameFor PitchesShotDown CardGrudges TimesStuck")
                .Has("_rng _circles _matches Cards")
                .Built("_sim _place _cabinets _dance _rings _edge _table _pitches _wall")
                .Calls("Remarked MatchFinished CabinetWatched DancedTogether ShyDeclinedDance Splashed Pitched PitchAnswered CardPlaced CardMissed");
            var match = Part<RoomActivities.MatchSlot>("match")
                .Saves("Waiter? WaitStation? WaitedMinutes NextInvite PlayerA? PlayerB?")
                .Built("EndA EndB");
            match.KeyOf = o => ((RoomActivities.MatchSlot)o).EndA.Id;
            match.MayBeNew = true;
            var circle = Part<RoomActivities.Circle>("circle")
                .Saves("Alone Shared")
                .Built("Type Line Spots Centre WatchRadius SocialBonus Warmth HasChats");
            circle.KeyOf = o => ((RoomActivities.Circle)o).Type;
            circle.MayBeNew = true;
            Made<RoomActivities.WatchIntent>("watch").Saves("Watcher Player Cabinet Spot StartedWalk");
            Made<RoomActivities.Session>("visit").Saves("Who Circle Spot Beside Partners");
            Made<RoomActivities.Reply>("reply").Saves("Who To Key Tone At");
            Made<RoomActivities.Pitch>("pitch").Saves("Who ToAnswer NextAt");
            Made<RoomActivities.Writing>("writing").Saves("StuckAt IsStuck");
            Part<CardWall>("card wall").Saves("_cards");
            Made<Card>("card").Saves("Number Owner Place Home MovedBy? Noticed Grudge?");

            // --- The episode ---

            Part<Episode>("episode")
                .Saves("_records _out _trustAtStart _cards _dayStart _owed _outNoted _minute _tellingsSeen _speedBefore _wrap? " +
                    "Phase Card? Steps Tape? WasKnown Choice ChoiceMinutes Ending TapeWasSent SentAgain TimesSent")
                .Added("_broadcasting")
                .Has("_call Words Rng Fallout Recorder _cutRoom")
                .Built("Sim Data Desk _cutData")
                .Without("nothing is saved during a step", "IsStepping")
                .Calls("_brain CardChanged Said Told Morning");
            Part<BoothCall>("booth call").Saves("_order _tries _brought _sent? _next").Built("_episode");
            Part<EpisodeWords>("words").Saves("_fills").Has("_rng").Built("_data");
            Part<EpisodeFallout>("fallout")
                .Saves("_errands _remarks _eveningLookedAt _trustOnceSpoken? Answer?")
                .Has("Spread")
                .Built("_episode _data _sim");
            Made<Errand>("errand").Saves("Kind Who To? NotBefore Until Tries Times Reason IsKind IsOnlyOne Scene? Heard? Tip? Seen TippedBy? Walker? Target? Talk?");
            Part<EpisodeSpread>("spread").Saves("_foundOut _heardOf _lettingOn?").Has("_rng").Built("_episode _fallout _data");
            Part<EpisodePace>("pace").Saves("_said _told _times").Built("_sim _data")
                .Make = sim => new EpisodePace((Simulation)sim, EpisodeData.Load().pace);
            Part<ProducerDesk>("desk").Built("_producer");
            Made<EpisodeRecord>("record").Saves("Kind Minutes Who? Other? Amount Memory? Confession? Choice Tip Deed?");
            Made<EpisodeCard>("episode card").Saves("Kind Heading Small Lines People Moments Audiences Places Warnings Options Who? Other?");
            Made<EpisodeLine>("line").Saves("Text From Who?");
            Made<EpisodeOption>("option").Saves("Label Body");

            // --- Cutting it ---

            Part<EpisodeFootage>("footage").Saves("_all _talks").Added("_star? _cue? _cueStep").Built("_episode _data");
            Made<EpisodeFootage.Spoken>("spoken").Saves("Who Line Kind Minutes IsNews");
            Made<FootageClip>("clip").Saves("id kind minutes who other about line secret owner since").Added("beatId replyTo");
            Part<CutRoom>("cut room").Has("Cut").Built("_episode Data")
                .Make = episode => new CutRoom((Episode)episode, CutData.Load(), new List<FootageClip>());
            Part<EpisodeCut>("cut").Saves("seed footage picks grades marks spoken letsOut due watched").IsSound = o => ((EpisodeCut)o).IsSound;
            Made<CutGrade>("grade").Saves("audience letter score reasons comments");
            Made<CutReason>("cut reason").Saves("what clip second who worth weak");
            Made<CutMark>("mark").Saves("who why about clip");
            Made<CutSecret>("cut secret").Saves("secret owner since");
            Made<CutMoment>("moment").Saves("Id Tag TagWord Time Caption Line Who Place").Added("Starred Still");
            Made<CutAudience>("audience").Saves("Id Name Taste? Letter Summary Comments");

            // --- Not in a save ---

            Not("read from the game's data", typeof(PlayableSetDefinition), typeof(SetMovedGroup), typeof(SetGridConfig), typeof(SetCameraConfig), typeof(SetLookConfig),
                typeof(SetPropData), typeof(SetFloorZone), typeof(SetBlockedRect), typeof(SetSpawnPoint), typeof(SetStationData), typeof(SetWayPoint), typeof(SetSeatPair),
                typeof(SetWalkTarget), typeof(DialogueLines), typeof(PlaceLines), typeof(SecretPool), typeof(StartingTrust), typeof(PersonalityProfile), typeof(ProducerData),
                typeof(EpisodeData), typeof(CutData), typeof(EpisodeWords.Entry), typeof(EpisodeWords.Voice), typeof(EpisodeWords.Data));
            Not("built with the place and never changed", typeof(WayIn), typeof(PrivateArea), typeof(Office.Decor), typeof(Office.SeatNeighbour));
            Not("made and used up within one step", typeof(Decision), typeof(Producer.Picture), typeof(GridPathfinder.Heap), typeof(EpisodeClosing), typeof(EpisodeForecast));
            Not("only on screen", typeof(ResultStrip), typeof(WitnessBoard));
            Not("kept in the separate corner save", typeof(CornerRhythm), typeof(CornerRhythm.Timing), typeof(PoolHabit));
            Not("recent events and choices in this open corner session", typeof(CornerTalk));
            Not("what saves are made with", typeof(SavedType), typeof(SavedType.Field), typeof(SaveWriter), typeof(SaveInput), typeof(SaveReader), typeof(SavedGame), typeof(SavedGame.PlayedPlace),
                typeof(SavedInfo), typeof(SaveException), typeof(SaveFile), typeof(SaveLines));
        }

        /// <summary>
        /// Everything in Core that a save does not know what to do with: a field or a
        /// class that nobody has named here. Empty when all is well. A class of data
        /// that is left out covers the ones inside it.
        /// </summary>
        public static IReadOnlyList<string> Problems()
        {
            var problems = new List<string>();
            foreach (var type in typeof(SaveMap).Assembly.GetTypes())
            {
                if (type.IsEnum || type.IsInterface || typeof(Delegate).IsAssignableFrom(type) || IsFromTheCompiler(type) || IsLeftOut(type))
                    continue;
                var saved = Of(type);
                foreach (var field in SavedType.FieldsOf(type))
                    if (saved == null || !saved.Named.Contains(SavedType.NameOf(field)))
                        problems.Add($"{type.FullName}.{SavedType.NameOf(field)} is not in SaveMap");
                // A static that changes is state as well, and one that no save can reach.
                foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (!field.IsLiteral && !field.IsInitOnly && !IsFromTheCompiler(field))
                        problems.Add($"{type.FullName}.{field.Name} is static and can change");
            }
            return problems;
        }

        static bool IsLeftOut(Type type)
        {
            for (; type != null; type = type.DeclaringType)
                if (LeftOut.ContainsKey(type))
                    return true;
            return false;
        }

        static bool IsFromTheCompiler(MemberInfo member)
        {
            for (; member != null; member = member.DeclaringType)
                if (member.IsDefined(typeof(CompilerGeneratedAttribute), false))
                    return true;
            return false;
        }

        /// <summary>Whether a field of something that is running may be another one after a load. For the test that compares the two.</summary>
        public static bool MayDiffer(Type type, string field) => IsLeftOut(type) || (Of(type)?.Scratch.Contains(field) ?? false);
    }
}
