using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// Who hides what. Everyone arrives with a secret, may whisper it to
    /// someone they trust after a talk, and may pass on what they were told;
    /// once three people know, it is out, and everyone involved remembers
    /// how. The player learns what it was only when its owner admits it in
    /// the confession booth. Port of autoloads/secret_manager.gd and
    /// scripts/utils/rumor_mill.gd, without the needling of secret holders.
    ///
    /// It draws from its own random numbers, so a run is the one the same
    /// seed always gave until a secret really changes something.
    /// </summary>
    public sealed class Secrets
    {
        /// <summary>People confide only in someone they trust more than this.</summary>
        public const float ConfideTrustGate = 40f;
        /// <summary>People pass on somebody else's secret only to someone they trust more than this.</summary>
        public const float PassTrustGate = 60f;
        /// <summary>This many people besides the owner, and it is not a secret.</summary>
        public const int ExposureCount = 3;
        const float ConfideChance = 0.25f;    // per finished talk
        const float PassChance = 0.15f;       // per finished talk, scaled by trust
        const float SecondHandScale = 0.5f;   // what one only heard about goes round more slowly

        /// <summary>A memory must have felt this strong, and still be felt after this long, to be worth hiding.</summary>
        public const float StrongMemory = 4f;
        public const float BroodMinutes = 60f;

        const float BoothChance = 0.25f;      // per decision with nothing pressing

        /// <summary>Game minutes between one person's admissions. A set can ask for longer in its data.</summary>
        internal float BoothRestMinutes = 360f;

        // How each event feels at first, on the scale of SocialMemory's.
        public const float TrustedMe = 4f;
        public const float LeakedMine = -8f;        // by someone I told myself
        public const float LeakedMineHeard = -5f;   // by someone who had only heard it
        public const float KeptMine = 4f;
        public const float MyLeak = -4f;            // ashamed to face them
        public const float SecretOut = 3f;
        public const float HidFromMe = -3f;
        public const float AboutMe = 5f;            // either way

        // What is kept per agent, in cast order.
        internal sealed class File
        {
            public AgentSim Agent;
            public Secret Hidden;
            public readonly HashSet<Memory> Used = new HashSet<Memory>(); // already a secret, or already admitted; only ever looked up
            public (Secret secret, Memory memory) Plan;
            public float NextVisit;
        }

        readonly Simulation _sim;
        readonly SecretPool _pool;
        readonly RunRandom _rng;
        readonly List<File> _files = new List<File>();
        readonly List<Secret> _all = new List<Secret>();
        readonly List<Confession> _inBooth = new List<Confession>();
        readonly List<Confession> _admissions = new List<Confession>();

        /// <summary>Every secret there has been, oldest first.</summary>
        public IReadOnlyList<Secret> All => _all;
        /// <summary>Who is in a booth right now.</summary>
        public IReadOnlyList<Confession> InBooth => _inBooth;
        /// <summary>Everything admitted so far, oldest first: what the player knows.</summary>
        public IReadOnlyList<Confession> Admissions => _admissions;

        /// <summary>speaker, listener, a line that gives nothing away. The secret was told in private.</summary>
        public event Action<AgentSim, AgentSim, string> Whispered;
        /// <summary>The third person has learned it. Raised once per secret, after the memories are written.</summary>
        public event Action<Secret> Exposed;

        /// <summary>Someone sat down in the booth: a camera can cut to them.</summary>
        public event Action<Confession> ConfessionStarted;
        /// <summary>confession, line, seconds of game time to show it. Spoken to the camera; nobody in the cast hears it.</summary>
        public event Action<Confession, string, float> BoothLine;
        /// <summary>The admission has been said to the end, and counts.</summary>
        public event Action<Confession> Admitted;
        /// <summary>They left the booth, with or without having said it (<see cref="Confession.Said"/>).</summary>
        public event Action<Confession> ConfessionEnded;

        internal Secrets(Simulation sim, SecretPool pool)
        {
            _sim = sim;
            _pool = pool;
            _rng = new RunRandom(unchecked(sim.Seed * 486187739 + 5));
            sim.Conversations.Ended += (conversation, _, completed) =>
            {
                if (completed)
                    TalkEnded(conversation.A, conversation.B);
            };
            sim.InteractionStarted += OnInteractionStarted;
            sim.Clock.TimeTick += _ => Brood();
        }

        bool Chance(float probability) => _rng.NextDouble() < probability;
        string Pick(IReadOnlyList<string> lines) => lines.Count > 0 ? lines[_rng.Next(lines.Count)] : "...";
        File FileOf(AgentSim agent) => _files.Find(file => file.Agent == agent);
        AgentSim AgentOf(string id) => _files.Find(file => file.Agent.Id == id)?.Agent;

        /// <summary>The secret someone is hiding now, or null.</summary>
        public Secret HiddenBy(AgentSim agent) => FileOf(agent)?.Hidden;

        // Carry the same secrets and their tellings. Plans, booths and today's
        // admission queue belong to the new room. Past admissions live in the log.
        internal void CarryFrom(Secrets past)
        {
            _all.Clear();
            _all.AddRange(past._all);
            foreach (var file in _files)
            {
                var before = past._files.Find(f => f.Agent.Id == file.Agent.Id);
                file.Hidden = before.Hidden;
                file.Used.UnionWith(before.Used);
                file.NextVisit = before.NextVisit;
            }
        }

        // --- Where they come from ---

        /// <summary>A new agent brings one of their own secrets.</summary>
        internal void Join(AgentSim agent)
        {
            var file = new File { Agent = agent };
            _files.Add(file);
            var pool = _pool.For(agent.Id);
            if (pool.Count == 0)
                return;
            var entry = pool[_rng.Next(pool.Count)];
            Hide(file, new Secret(entry.id, agent.Id, entry.text, _sim.Clock.GameMinutes));
        }

        void Hide(File file, Secret secret)
        {
            file.Hidden = secret;
            _all.Add(secret);
        }

        // Once a minute: anyone with nothing to hide may be nursing something.
        void Brood()
        {
            float now = _sim.Clock.GameMinutes;
            foreach (var file in _files)
            {
                if (file.Hidden != null)
                    continue;
                var memory = StrongestUnused(file, now, BroodMinutes);
                if (memory == null)
                    continue;
                var words = _pool.For(memory.Kind);
                file.Used.Add(memory);
                Hide(file, new Secret("about_" + memory.Who, file.Agent.Id, words.text, now, memory, words.warm));
            }
        }

        // The memory on their mind most that has been neither hidden nor admitted yet; the latest of equals.
        Memory StrongestUnused(File file, float now, float age, Memory without = null)
        {
            Memory best = null;
            foreach (var memory in file.Agent.Memories.All)
            {
                if (memory == without || IsProducerMove(memory.Kind) || Mathf.Abs(memory.Strength) < StrongMemory || Mathf.Abs(memory.StrengthAt(now)) < SocialMemory.Threshold || now - memory.Minutes < age || file.Used.Contains(memory) ||
                    _pool.For(memory.Kind) == null || AgentOf(memory.Who) == null)
                    continue;
                if (best == null || Mathf.Abs(memory.StrengthAt(now)) >= Mathf.Abs(best.StrengthAt(now)))
                    best = memory;
            }
            return best;
        }

        /// <summary>What a secret says, in its owner's words. Only for the booth: nothing else may show or speak it.</summary>
        public string Say(Secret secret) => Fill(secret.Template, secret.Source);

        /// <summary>How somebody would put a memory into words for a third person, or null if there are no words for it.</summary>
        internal string Retell(Memory memory)
        {
            var words = _pool.For(memory.Kind);
            return words == null || AgentOf(memory.Who) == null ? null : Fill(words.text, memory);
        }

        /// <summary>Whether a line is something they remember, in the words they have for it, and not small talk. Draws nothing.</summary>
        public bool IsNews(AgentSim speaker, string line)
        {
            foreach (var memory in speaker.Memories.All)
                if (Retell(memory) == line)
                    return true;
            return false;
        }

        /// <summary>Whether whoever a memory is about would be glad to hear how it is put.</summary>
        internal bool IsFond(Memory memory) => _pool.For(memory.Kind)?.warm ?? memory.Strength > 0f;

        // Names come from the character data each time, so a recast changes them here too.
        string Fill(string template, Memory memory) => memory == null ? template : template
            .Replace("{who}", AgentOf(memory.Who) is AgentSim who ? CastNames.Of(who) : "someone")
            .Replace("{object}", memory.Object);

        // --- Telling ---

        void TalkEnded(AgentSim a, AgentSim b)
        {
            MaybeTell(a, b);
            MaybeTell(b, a);
        }

        // After a talk, each may tell the other one thing: their own secret first, else one they were told.
        void MaybeTell(AgentSim teller, AgentSim listener)
        {
            float trust = teller.Relationships.With(listener.Name).Trust;
            if (trust <= ConfideTrustGate || teller.Memories.FeelingAbout(listener.Id, _sim.Clock.GameMinutes) <= -SocialMemory.Threshold)
                return; // not trusted, or trusted but not today

            float rate = _pool.TellingRate * (_sim.InCorner ? CornerPacing.TellingRate : 1f);
            var own = HiddenBy(teller);
            if (own != null && MayHear(own, listener) && Chance(ConfideChance * rate))
            {
                Tell(own, teller, listener);
                return;
            }
            if (trust <= PassTrustGate || NobodyPassesOn)
                return;
            var heard = _all.Find(secret => !secret.Exposed && secret.KnownBy(teller.Id) && MayHear(secret, listener));
            if (heard == null)
                return;
            float chance = PassChance * rate * Mathf.Clamp(trust / 60f, 0.3f, 1.2f);
            if (Chance(heard.ToldByOwner(teller.Id) ? chance : chance * SecondHandScale))
                Tell(heard, teller, listener);
        }

        // Nobody is told what they know, and nobody is told to their face what is being hidden about them.
        static bool MayHear(Secret secret, AgentSim listener) =>
            listener.Id != secret.Owner && listener.Id != secret.About && !secret.KnownBy(listener.Id);

        void Tell(Secret secret, AgentSim teller, AgentSim listener, string aloud = null)
        {
            float now = _sim.Clock.GameMinutes;
            bool own = teller.Id == secret.Owner;
            secret.Told(teller.Id, listener.Id, now);
            _sim.Witnesses.Whisper(secret, secret.Tellings[secret.Tellings.Count - 1]);
            if (own)
                SocialMemory.Remember(_sim, listener, teller, MemoryKind.TrustedMe, TrustedMe, over: secret);
            teller.Reasons.Add(new Reason((own ? "Trusting a secret to " : "Passing on a secret to ") + CastNames.Of(listener), now));
            if (secret.Tellings.Count >= ExposureCount)
                Expose(secret);
            if (Whispered != null) // a line is only drawn if there is somebody to hear it
            {
                aloud ??= Pick(own ? _pool.WhisperOwn : _pool.WhisperOther);
                Whispered(teller, listener, aloud);
            }
            WasTold?.Invoke(secret, teller, listener, aloud);
        }

        // --- Fallout ---

        void Expose(Secret secret)
        {
            if (secret.Exposed)
                return;
            secret.Exposed = true;
            _sim.Witnesses.Reveal(secret, _sim.Clock.GameMinutes);
            var owner = AgentOf(secret.Owner);
            FileOf(owner).Hidden = null;

            foreach (var telling in secret.Tellings)
            {
                if (telling.From == Secret.Tape)
                    continue; // they heard it from the producer, and the episode says how they took it
                var knower = AgentOf(telling.To);
                bool direct = secret.ToldByOwner(knower.Id);
                if (secret.PassedOnBy(knower.Id))
                {
                    if (HasUnknownTeller == null)
                        SocialMemory.Remember(_sim, owner, knower, MemoryKind.LeakedMine, direct ? LeakedMine : LeakedMineHeard, over: secret);
                    SocialMemory.Remember(_sim, knower, owner, MemoryKind.MyLeak, MyLeak, over: secret);
                }
                else if (direct)
                {
                    if (HasUnknownTeller?.Invoke(secret) != true) // it could have been any of them
                        SocialMemory.Remember(_sim, owner, knower, MemoryKind.KeptMine, KeptMine, over: secret);
                    SocialMemory.Remember(_sim, knower, owner, MemoryKind.SecretOut, SecretOut, over: secret);
                }
                else
                {
                    SocialMemory.Remember(_sim, knower, owner, MemoryKind.HidFromMe, HidFromMe, over: secret);
                }
            }
            var subject = AgentOf(secret.About);
            if (subject != null)
                SocialMemory.Remember(_sim, subject, owner, MemoryKind.AboutMe, secret.Warm ? AboutMe : -AboutMe, over: secret);
            Exposed?.Invoke(secret);
        }

        // --- What an episode can do ---

        /// <summary>While an episode runs nobody passes a secret on by themselves. It decides that for the one on the tape.</summary>
        internal bool NobodyPassesOn;
        /// <summary>
        /// Set while an episode runs: whether someone passed a secret on without its owner knowing who.
        /// The owner learns that from a person then, and not from the secret getting out.
        /// </summary>
        internal Func<Secret, bool> HasUnknownTeller;
        /// <summary>One person told another: which secret, who, whom, and what the others heard of it. That is null if nobody was listening.</summary>
        internal event Action<Secret, AgentSim, AgentSim, string> WasTold;

        /// <summary>
        /// Somebody tells a secret they know, without the chance and the trust it usually takes. False if the listener may not hear it.
        /// <paramref name="aloud"/> is what the others hear of it, in place of one of the usual lines.
        /// </summary>
        internal bool Confide(Secret secret, AgentSim teller, AgentSim listener, string aloud = null)
        {
            if (secret.Exposed || !MayHear(secret, listener) || (teller.Id != secret.Owner && !secret.KnownBy(teller.Id)))
                return false;
            Tell(secret, teller, listener, aloud);
            return true;
        }

        /// <summary>Whether someone could still be told this.</summary>
        internal static bool CanHear(Secret secret, AgentSim listener) => MayHear(secret, listener);

        /// <summary>Play the tape to everyone. Whoever had not been told hears it now, and it is out.</summary>
        internal void Air(Secret secret)
        {
            foreach (var file in _files)
                if (MayHear(secret, file.Agent))
                    secret.Told(Secret.Tape, file.Agent.Id, _sim.Clock.GameMinutes);
            Expose(secret);
        }

        /// <summary>Send someone to the booth to admit what they are hiding. Null if there is no free booth or nothing left to admit.</summary>
        internal Decision? SendToBooth(AgentSim agent)
        {
            var booth = HeuristicBrain.FindAvailable(agent, _sim.Privacy.Open(agent, _sim.Office.Objects), OfficeObject.ConfessionBooth);
            var file = FileOf(agent);
            if (booth == null || file?.Hidden == null || file.Hidden.Admitted)
                return null;
            file.Plan = (file.Hidden, null);
            return Decision.GoTo(booth);
        }

        // --- The booth ---

        /// <summary>
        /// With nothing pressing, a free booth and something unsaid, perhaps
        /// go and say it; otherwise null. The brain asks this; with no booth
        /// in the set it draws nothing and changes nothing.
        /// </summary>
        internal Decision? BoothVisit(AgentSim agent)
        {
            var booth = HeuristicBrain.FindAvailable(agent, _sim.Privacy.Open(agent, _sim.Office.Objects), OfficeObject.ConfessionBooth);
            var file = FileOf(agent);
            float now = _sim.Clock.GameMinutes;
            if (booth == null || file == null || now < file.NextVisit)
                return null;
            // Drawn whether or not there is something to say, so that a memory never moves the numbers on by itself.
            bool inTheMood = Chance(BoothChance);
            var plan = Unsaid(file, now);
            if ((plan.secret == null && plan.memory == null) || !inTheMood)
                return null;
            file.Plan = plan;
            string name = booth.DisplayName.ToLowerInvariant();
            if (plan.memory == null)
                return Decision.GoTo(booth).Because("A secret to get off my chest: going to the " + name);
            var who = AgentOf(plan.memory.Who);
            string about = $"To the {name} about {CastNames.Of(who)}: ";
            // Another like it would have them say the very same thing, so neither one is the reason.
            var next = StrongestUnused(file, now, 0f, without: plan.memory);
            if (next != null && next.Kind == plan.memory.Kind && next.Who == plan.memory.Who && next.Object == plan.memory.Object)
                return Decision.GoTo(booth).Because(about + SocialMemory.DescribeRepeated(plan.memory, who));
            return Decision.GoTo(booth).Because(about + SocialMemory.Describe(plan.memory, who, now), plan.memory);
        }

        // Their oldest secret the camera has not heard, or failing that what is on their mind most.
        (Secret secret, Memory memory) Unsaid(File file, float now)
        {
            var secret = _all.Find(s => s.Owner == file.Agent.Id && !s.Admitted);
            return secret != null ? (secret, null) : (null, StrongestUnused(file, now, 0f));
        }

        void OnInteractionStarted(AgentSim agent, OfficeObject obj)
        {
            if (obj.Type != OfficeObject.ConfessionBooth)
                return;
            var file = FileOf(agent);
            var plan = file.Plan;
            file.Plan = default;
            var interview = _sim.Producer?.InterviewAt(agent, obj);
            if (interview != null)
            {
                _inBooth.Add(interview);
                ConfessionStarted?.Invoke(interview);
                BoothLine?.Invoke(interview, _sim.Producer.CurrentLine(interview), Confession.OpenerSeconds);
                return;
            }
            // What they came to say, unless it has been forgotten or become a secret on the way.
            if (plan.secret == null && (plan.memory == null || file.Used.Contains(plan.memory) || !Remembers(agent, plan.memory)))
                plan = Unsaid(file, _sim.Clock.GameMinutes);
            if (plan.secret == null && plan.memory == null)
                return; // nothing to say: they sit there quietly
            string text = plan.secret != null ? Say(plan.secret) : Fill(_pool.For(plan.memory.Kind).text, plan.memory);
            var confession = new Confession(agent, obj, plan.secret, plan.memory, text);
            _inBooth.Add(confession);
            ConfessionStarted?.Invoke(confession);
            BoothLine?.Invoke(confession, Pick(_pool.BoothOpeners), Confession.OpenerSeconds);
        }

        // A producer move is made up for the show. It can sour a mood. It is not a secret, and it never becomes one.
        internal static bool IsProducerMove(MemoryKind kind)
        {
            switch (kind)
            {
                case MemoryKind.ProducerTension:
                case MemoryKind.ProducerMadeUp:
                case MemoryKind.ProducerRumour:
                case MemoryKind.ProducerPassed:
                case MemoryKind.ProducerStar:
                case MemoryKind.ProducerLeftOut:
                case MemoryKind.ProducerBonded:
                case MemoryKind.ProducerRefused:
                case MemoryKind.ProducerCut:
                    return true;
                default:
                    return false;
            }
        }

        static bool Remembers(AgentSim agent, Memory memory)
        {
            foreach (var kept in agent.Memories.All)
                if (kept == memory)
                    return true;
            return false;
        }

        internal void Tick(float simDelta)
        {
            for (int i = _inBooth.Count - 1; i >= 0; i--)
            {
                var confession = _inBooth[i];
                // Finished, or pulled away: either way the moment is over, and what was not said stays unsaid.
                if (confession.Agent.UsingObject != confession.Booth)
                {
                    _inBooth.RemoveAt(i);
                    ConfessionEnded?.Invoke(confession);
                    // Make room: whoever comes next stands on the same spot.
                    if (confession.Said && confession.Agent.State == AgentState.Idle)
                        confession.Agent.Execute(Decision.Wander.Because("Said my piece: leaving the booth"));
                    continue;
                }
                confession.Timer -= simDelta;
                if (confession.Timer > 0f || confession.Said)
                    continue;
                if (!confession.Speaking)
                {
                    if (confession.Question != BoothQuestion.None)
                        _sim.Producer.AnswerQuestion(confession);
                    confession.Speaking = true;
                    confession.Timer += Confession.AdmissionSeconds;
                    BoothLine?.Invoke(confession, confession.Text, Confession.AdmissionSeconds);
                }
                else
                {
                    Admit(confession);
                }
            }
        }

        // Only the player learns of it: no memory, no knowledge, for anyone else in the cast.
        void Admit(Confession confession)
        {
            var file = FileOf(confession.Agent);
            confession.Said = true;
            confession.Minutes = _sim.Clock.GameMinutes;
            if (confession.Question != BoothQuestion.None)
            {
                _sim.Producer.FinishInterview(confession);
                return;
            }
            file.NextVisit = confession.Minutes + BoothRestMinutes;
            if (confession.Secret != null)
                confession.Secret.Admitted = true;
            else
                file.Used.Add(confession.Memory);
            _admissions.Add(confession);
            _sim.Witnesses.Admission(confession, confession.Secret == null && IsFond(confession.Memory));
            Admitted?.Invoke(confession);
        }
    }
}
