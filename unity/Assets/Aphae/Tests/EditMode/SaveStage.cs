using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aphae.Core;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    /// <summary>Days and episodes for the save tests: the same one can be played twice, and one of the two saved and loaded on the way.</summary>
    static class SaveStage
    {
        public const string Office = SavedGame.TestOffice;
        public static readonly string[] Sets = { "studio", "velvet", "arcade", "pool", "story_room" };
        public static readonly string[] Places = Sets.Append(Office).ToArray();
        public const float Frame = 1f / 60f;
        public const int FramesPerDay = 1440 * 60;

        public static Simulation Open(string place, int seed)
        {
            var sim = place == Office ? new Simulation(seed) : PlayableSetBuilder.CreateSimulation(PlayableSetDefinition.Load(place), seed);
            sim.EarlySocialHook = place != Office || seed % 2 == 1;
            Listen(sim);
            return sim;
        }

        /// <summary>As the screen does. Some lines are only drawn when somebody is there to hear them, so without this a loaded day is another one.</summary>
        public static void Listen(Simulation sim)
        {
            sim.Secrets.BoothLine += (_, __, ___) => { };
            sim.Secrets.Whispered += (_, __, ___) => { };
            if (sim.Activities != null)
                sim.Activities.Remarked += (_, __, ___) => { };
        }

        public static void Listen(Episode episode)
        {
            Listen(episode.Sim);
            episode.Told += (_, __, ___) => { };
            episode.Said += (_, __, ___) => { };
        }

        public static byte[] Save(string place, Simulation sim, Episode episode = null) =>
            SavedGame.Write(place, sim.Seed, new[] { new SavedGame.PlayedPlace(place, sim) }, episode);

        public static SavedGame Load(byte[] save)
        {
            var game = SavedGame.Read(save);
            foreach (var place in game.Places)
                if (game.Episode == null || place.Sim != game.Episode.Sim)
                    Listen(place.Sim);
            if (game.Episode != null)
                Listen(game.Episode);
            return game;
        }

        /// <summary>One frame of free play, with a producer who makes moves and somebody who pushes the furniture about where that can be done.</summary>
        public static void Play(Simulation sim, int frame)
        {
            int time = frame % FramesPerDay, day = frame / FramesPerDay;
            var cast = sim.Agents;
            if (time == FramesPerDay / 8)
                sim.Producer.Issue(ProducerMove.SeatRivals, cast[0], cast[1]);
            if (time == FramesPerDay / 4)
                sim.Producer.Issue(ProducerMove.PlantRumour, cast[2], cast[(day + 1) % 2]);
            if (time == FramesPerDay / 3)
                sim.Producer.Issue(ProducerMove.PickStar, cast[day % cast.Count], cast[(day + 1) % cast.Count]);
            if (sim.Office.Objects[0].IsMovable && frame % 20000 == 7777)
                sim.Office.MoveObject(sim.Office.Objects[frame / 20000 % 4], new Vector2(40 + frame * 7 % 240, 40 + frame * 3 % 100));
            if (time == FramesPerDay / 2)
                sim.Clock.SetSpeed(day % 3 + 1);
            if (sim.Activities != null)
                sim.Tick(Frame);
            else
                sim.Advance(Frame * (0.8f + frame % 5 * 0.1f)); // the office as with --fixed-step, where a part of a step is always left over
        }

        /// <summary>The same day twice. One of them is saved, closed and loaded every so many frames, and goes on with what was loaded.</summary>
        public static void RelayFreePlay(string place, int seed, int frames, int every)
        {
            Simulation whole = Open(place, seed), relay = Open(place, seed);
            for (int frame = 0; frame < frames; frame++)
            {
                Play(whole, frame);
                Play(relay, frame);
                if (frame % every != every - 1)
                    continue;
                relay = Load(Save(place, relay)).Sim;
                if (frame / every % 60 == 0)
                    StateOf.AreSame(whole, relay, $"{place}, seed {seed}, {whole.Clock.TimeString} on day {whole.Clock.Day}");
            }
            StateOf.AreSame(whole, relay, $"{place}, seed {seed}, at the end");
        }
    }

    /// <summary>
    /// An episode as a player might have it: two moves, the choice, a wrong
    /// turn or two at the edit desk, back from the grades for another cut, the
    /// night, and some of the next morning.
    /// </summary>
    sealed class SavedEpisode
    {
        public const int NightPiece = 128; // a minute of it
        const int MorningFrames = 60 * 120;

        public readonly string Set;
        public Episode Episode { get; private set; }
        readonly EpisodeChoice _choice;
        readonly int _seed;
        readonly bool _leaky;
        int _moves, _desk, _after, _tenMinutes;

        /// <param name="leaky">Every tape is out with three people as soon as it is in, so somebody is sent again, and the choice is about what everybody knows.</param>
        public SavedEpisode(string set, int seed, EpisodeChoice choice, bool leaky = false)
        {
            _leaky = leaky;
            Set = set;
            _seed = seed;
            _choice = choice;
            Episode = new Episode(Episode.Stage(PlayableSetDefinition.Load(set), seed));
            Sim = Episode.Sim;
            SaveStage.Listen(Episode);
        }

        public Simulation Sim { get; private set; }
        public bool IsOver => _after >= MorningFrames;
        /// <summary>Where it is, for telling which places have been saved in.</summary>
        public string Moment => Episode.Card != null ? Episode.Card.Kind.ToString() : Episode.Phase.ToString();

        public void Reload()
        {
            var game = SaveStage.Load(SaveStage.Save(Set, Sim, Episode));
            Assert.AreEqual(Episode.IsRunning, game.Episode != null);
            Sim = game.Sim;
            if (game.Episode != null)
                Episode = game.Episode;
        }

        /// <summary>One frame, one card or one press at the edit desk.</summary>
        public void Next()
        {
            if (Episode.Phase == EpisodePhase.Night)
            {
                Episode.RunNight(NightPiece);
                return;
            }
            if (!Episode.IsRunning)
            {
                Sim.Tick(SaveStage.Frame);
                _after++;
                return;
            }
            if (Episode.Card == null)
            {
                if (Episode.Tape != null && _moves < 2 && Sim.Clock.GameMinutes > 790f + _moves * 50f)
                {
                    int who = (_seed + _moves) % Sim.Agents.Count;
                    Sim.Producer.Issue((ProducerMove)((_seed + _moves) % 3), Sim.Agents[who], Sim.Agents[(who + 1 + _seed % 3) % Sim.Agents.Count]);
                    _moves++;
                }
                // Faster and slower, and by frames that are no round number of steps.
                int tenMinutes = (int)Sim.Clock.GameMinutes / 10;
                if (tenMinutes != _tenMinutes)
                    Sim.Clock.SetSpeed((_tenMinutes = tenMinutes) % 3 + 1);
                if (_leaky && Episode.Tape != null && Episode.Choice == EpisodeChoice.None)
                    Leak(Episode.Tape.Secret);
                Episode.Status();
                Episode.Advance(0.0149f);
                return;
            }
            switch (Episode.Card.Kind)
            {
                case EpisodeCardKind.Choice:
                    Episode.Answer((int)_choice - 1);
                    break;
                case EpisodeCardKind.Wrap:
                    Episode.StartCut();
                    break;
                case EpisodeCardKind.Cut:
                    AtTheDesk(Episode.Card.Moments);
                    break;
                case EpisodeCardKind.Grades:
                    if (_desk < 8)
                        Episode.StartCut();
                    else
                        Episode.KeepWatching();
                    break;
                default:
                    Episode.Answer(0);
                    break;
            }
        }

        void Leak(Secret secret)
        {
            var owner = Sim.Agents.First(a => a.Id == secret.Owner);
            foreach (var other in Sim.Agents)
                if (!secret.Exposed && other != owner && !secret.KnownBy(other.Id))
                    typeof(Secrets).GetMethod("Confide", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(Sim.Secrets, new object[] { secret, owner, other, null });
        }

        void AtTheDesk(IReadOnlyList<CutMoment> moments)
        {
            switch (_desk++)
            {
                case 0: Episode.PickMoment(moments[1].Id); break;
                case 1: Episode.LeaveCut(); break; // half made, and back to it
                case 2: Episode.PickMoment(moments[2].Id); break;
                case 3: Episode.PickMoment(moments[3].Id); break;
                case 4: Episode.SwapMoments(0); break;
                case 5: Episode.ShowCut(); break;
                case 6: Episode.PickMoment(moments[2].Id); break;
                case 7: Episode.PickMoment(moments[0].Id); break;
                default: Episode.ShowCut(); break;
            }
        }
    }
}
