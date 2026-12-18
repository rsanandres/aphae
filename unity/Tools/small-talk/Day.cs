using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Aphae.Core;

namespace Aphae.SmallTalkTool
{
    /// <summary>
    /// Plays one day of free play, or one episode, and asks for lines as the
    /// game would. While anybody talks it runs in real time, so a deadline is
    /// the real one and two talks at once really ask at once. The rest of the
    /// day goes by as fast as it can. With wait set the day stands still until
    /// each answer is there, which is only for trying out words.
    /// </summary>
    sealed class Day
    {
        public static readonly string[] Places = { "studio", "velvet", "arcade", "pool", "story_room" };
        /// <summary>Free play is watched from 08:00 until 22:00.</summary>
        const float FreeEnd = 22 * 60;

        sealed class Open
        {
            public SmallTalkRequest Request;
            public Task<Answer> Task;
            public CancellationTokenSource Drop;
            public Stopwatch Clock;
            public bool Together;
        }

        sealed class Said
        {
            public int Number;
            public readonly List<(AgentSim who, string line)> Shown = new List<(AgentSim, string)>();
            public readonly List<Row> Rows = new List<Row>();
            public Open Open;
        }

        readonly Ollama _ollama; // null: nothing is asked, only counted
        readonly IReadOnlyDictionary<(int talk, int turn), Row> _replay; // answers from a saved run, judged again
        readonly string _model, _place;
        readonly int _speed, _seed;
        readonly bool _isEpisode, _wait;
        readonly Action _onAsk;
        readonly Simulation _sim;
        readonly Episode _episode;
        readonly SmallTalk _small;
        readonly HashSet<string> _today = new HashSet<string>();
        readonly Dictionary<Conversation, Said> _talks = new Dictionary<Conversation, Said>();
        readonly List<Row> _rows = new List<Row>();
        int _count;

        public Day(Ollama ollama, string model, string place, bool episode, int seed, int speed, bool wait = false, Action onAsk = null,
            IReadOnlyDictionary<(int talk, int turn), Row> replay = null)
        {
            _ollama = ollama;
            _replay = replay;
            _model = model;
            _isEpisode = episode;
            _seed = seed;
            _speed = speed;
            _wait = wait;
            _onAsk = onAsk;
            var set = PlayableSetDefinition.Load(episode ? EpisodeData.Load().set : place);
            _place = episode ? "episode" : place;
            _sim = episode ? Episode.Stage(set, seed) : PlayableSetBuilder.CreateSimulation(set, seed);
            if (episode)
                _episode = new Episode(_sim);
            _small = new SmallTalk(SmallTalkPrompt.Load(), SmallTalkCheck.Load(), set.place, episode);
            _sim.Conversations.LineSpoken += OnLine;
            _sim.Conversations.Ended += OnEnded;
        }

        public List<Row> Play()
        {
            _sim.Clock.SetSpeed(_speed);
            double real = _isEpisode ? Episode.StepMinutes / (double)_speed : Simulation.FixedStep;
            var wall = Stopwatch.StartNew();
            double due = 0;
            while (Step())
            {
                int talking = 0;
                foreach (var talk in _sim.Conversations.Active)
                    talking += talk.Finished ? 0 : 1;
                if (talking > 1)
                    foreach (var said in _talks.Values)
                        if (said.Open != null)
                            said.Open.Together = true;
                if (_ollama == null || _wait)
                    continue;
                if (talking == 0)
                {
                    due = wall.Elapsed.TotalSeconds;
                    continue;
                }
                due += real;
                while (wall.Elapsed.TotalSeconds < due)
                    Thread.Sleep(1);
            }
            foreach (var said in _talks.Values)
                Let(said);
            return _rows;
        }

        bool Step()
        {
            if (!_isEpisode)
            {
                if (_sim.Clock.GameMinutes >= FreeEnd)
                    return false;
                _sim.Tick(Simulation.FixedStep);
                return true;
            }
            if (_episode.Card == null)
                _episode.Step();
            else if (_episode.Card.Kind == EpisodeCardKind.Wrap)
                return false;
            else
                _episode.Answer(_episode.Card.Kind == EpisodeCardKind.Choice ? _seed % 3 : 0);
            return true;
        }

        void OnLine(Conversation talk, AgentSim speaker, AgentSim listener, string line, string kind, string tone)
        {
            if (!_talks.TryGetValue(talk, out var said))
                _talks[talk] = said = new Said { Number = _count++ };
            var row = new Row
            {
                Model = _model, Speed = _speed, Place = _place, Episode = _isEpisode, Seed = _seed, Talk = said.Number, Turn = talk.Turn,
                Minute = _sim.Clock.GameMinutes, Speaker = CastNames.Of(speaker), Listener = CastNames.Of(listener),
                Kind = kind, Written = talk.IsWritten, Ours = line, Shown = line,
            };
            if (said.Open != null)
                Settle(said.Open, row, line, kind);
            said.Open = null;
            said.Shown.Add((speaker, row.Shown));
            said.Rows.Add(row);
            _rows.Add(row);
            _today.Add(row.Shown);

            var request = _small.Next(_sim, talk, said.Shown);
            if (request == null)
                return;
            _onAsk?.Invoke();
            var drop = new CancellationTokenSource();
            int seed = unchecked(_seed * 1009 + said.Number * 31 + request.Turn) & 0x7fffffff;
            said.Open = new Open
            {
                Request = request, Drop = drop, Clock = Stopwatch.StartNew(),
                Task = _ollama == null ? Task.FromResult(new Answer()) : Task.Run(() => _ollama.Ask(request.System, request.User, seed, drop.Token)),
            };
        }

        // The line is due: use the answer if it is there and good, and drop it if it is not.
        void Settle(Open open, Row row, string line, string kind)
        {
            row.Asked = true;
            row.Tone = open.Request.Tone;
            row.Together = open.Together;
            row.WindowMs = open.Clock.Elapsed.TotalMilliseconds;
            row.Fits = _small.Fits(_sim, open.Request, line, kind);
            Answer answer;
            if (_replay != null)
                answer = Again(row);
            else if (_ollama == null)
                return;
            else
            {
                if (_wait)
                    open.Task.Wait();
                answer = open.Task.IsCompleted ? open.Task.Result : null;
            }
            row.OnTime = answer != null && answer.Error == "";
            row.Complete = answer?.Complete ?? false;
            if (_replay != null && _replay.TryGetValue((row.Talk, row.Turn), out var measured))
                row.WindowMs = measured.WindowMs; // the deadline as it was, not the replay's
            row.Ms = answer?.Ms ?? row.WindowMs;
            row.Raw = answer?.Text ?? "";
            row.Error = answer?.Error ?? "";
            row.PromptTokens = answer?.PromptTokens ?? 0;
            row.Tokens = answer?.Tokens ?? 0;
            var faults = _small.Judge(_sim, open.Request, answer?.Text, answer?.Complete ?? false, _today, out string theirs);
            row.Line = theirs;
            row.Faults = (int)faults;
            row.Used = row.OnTime && faults == SmallTalkFault.None && row.Fits;
            if (row.Used)
                row.Shown = theirs;
            if (answer == null)
                open.Drop.Cancel();
        }

        // What came back for this line in the saved run, or null if it was late there.
        // Runs since the answer's end was recorded say so. In older ones an answer that
        // was cut off was turned down as rubbish, so one that was not is taken as whole.
        Answer Again(Row row)
        {
            if (!_replay.TryGetValue((row.Talk, row.Turn), out var was) || !was.Asked)
                throw new InvalidOperationException($"{_place} {_seed}: talk {row.Talk} line {row.Turn} was not asked for in the saved run.");
            if (!was.OnTime && was.Error == "")
                return null;
            return new Answer
            {
                Text = was.Raw, Error = was.Error, Ms = was.Ms, PromptTokens = was.PromptTokens, Tokens = was.Tokens,
                Complete = was.Complete ?? (was.Faults & (int)SmallTalkFault.Rubbish) == 0,
            };
        }

        void OnEnded(Conversation talk, float affinity, bool completed)
        {
            if (!_talks.TryGetValue(talk, out var said))
                return;
            foreach (var row in said.Rows)
                row.TalkDone = completed;
            Let(said);
            _talks.Remove(talk);
        }

        static void Let(Said said)
        {
            said.Open?.Drop.Cancel();
            said.Open = null;
        }
    }
}
