using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aphae.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Aphae.Game
{
    /// <summary>
    /// Started with the command-line flag --play-episode air|bury|warn folder:
    /// plays one episode from the title to the last card by pressing the
    /// buttons a player would, as slowly as one would read, and saves a
    /// picture of every card and one of the room each half hour. Then it cuts
    /// the episode, sleeps on it, goes on as free play for a little, and
    /// quits. Run against a player build, it proves the whole episode works in
    /// it. Add --speed 3 to hurry, and --moves to make both of the producer's
    /// moves on the way.
    /// </summary>
    public sealed class EpisodeSelfPlay : MonoBehaviour
    {
        public const string Flag = "--play-episode";

        string _folder;
        int _picture;
        bool _moves;

        public static void BeginIfAsked(GameRoot root)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, Flag);
            if (at < 0 || at + 2 >= args.Length || !Enum.TryParse(args[at + 1], true, out EpisodeChoice choice))
                return;
            int speedAt = Array.IndexOf(args, "--speed");
            int speed = speedAt >= 0 && speedAt + 1 < args.Length && int.TryParse(args[speedAt + 1], out int n) ? n : 1;
            Application.runInBackground = true;
            // Waiting for the display would stop it for good when that goes to sleep.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            var play = root.gameObject.AddComponent<EpisodeSelfPlay>();
            play._folder = args[at + 2];
            play._moves = Array.IndexOf(args, "--moves") >= 0;
            play.StartCoroutine(play.Run(root, choice, speed));
        }

        IEnumerator Run(GameRoot root, EpisodeChoice choice, int speed)
        {
            Directory.CreateDirectory(_folder);
            float started = Time.realtimeSinceStartup, longest = 0f;
            int frames = 0;
            void Log(string text) => Debug.Log($"[self-play] {Time.realtimeSinceStartup - started:0.0}s {root.ActiveSim.Clock.TimeString} {text}");
            yield return new WaitForSecondsRealtime(3f);
            yield return Picture("title-screen");
            Log("pressing " + root.Shell.EpisodeButton.name);
            root.Shell.EpisodeButton.onClick.Invoke();
            var director = root.Episode;
            director.Episode.Said += (who, line, _) => Log($"{who.Name}: {line}");
            root.ActiveSim.Conversations.LineSpoken += (_, who, to, line, __, ___) => Log($"{who.Name} to {to.Name}: {line}");
            root.ActiveSim.Secrets.BoothLine += (confession, line, _) => Log($"{confession.Agent.Name} in the booth: {line}");
            root.ActiveSim.Clock.SpeedChanged += index => Log("speed " + index);
            int half = -1, made = 0;
            while (true)
            {
                var card = director.Episode.Card;
                if (card != null)
                {
                    string words = string.Join(" / ", new[] { card.Small, card.Heading }.Concat(card.Lines.Select(l => l.Text)).Concat(card.People.Select(l => l.Text.Replace("\n", " ")))
                        .Concat(card.Options.Select(o => $"[{o.Label}] {o.Body}")));
                    Log($"card {card.Kind}: {words}");
                    yield return new WaitForSecondsRealtime(0.5f);
                    yield return Picture("card-" + card.Kind);
                    yield return new WaitForSecondsRealtime(1f + words.Split(' ').Length / 3.5f); // about how fast people read
                    if (card.Kind == EpisodeCardKind.Wrap)
                        break;
                    int option = card.Kind == EpisodeCardKind.Choice ? (int)choice - 1 : 0;
                    director.Cards.Buttons[option].onClick.Invoke();
                    if (director.Episode.Card == null && speed != 1)
                        root.ActiveSim.Clock.SetSpeed(speed);
                    continue;
                }
                longest = Mathf.Max(longest, Time.unscaledDeltaTime);
                frames++;
                int now = (int)(root.ActiveSim.Clock.GameMinutes / 30f);
                if (now != half)
                {
                    half = now;
                    Log("status: " + director.Bar.Text);
                    yield return Picture("room-" + root.ActiveSim.Clock.TimeString.Replace(":", ""));
                }
                // One at 11:00 and one at 13:00, with the panel's own buttons.
                if (_moves && made < 2 && director.Episode.Phase == EpisodePhase.Midday && now >= (made == 0 ? 22 : 26)) // half hours: 11:00, 13:00
                {
                    var sim = root.ActiveSim;
                    root.Producer.ButtonRect.GetComponent<Button>().onClick.Invoke();
                    root.Producer.Choose(made == 0 ? ProducerMove.SeatRivals : ProducerMove.PlantRumour);
                    root.Producer.Pick(sim.Agents[made]);
                    root.Producer.Pick(sim.Agents[made + 2]);
                    yield return Picture("move-panel");
                    root.Producer.Ask();
                    Log($"move {++made}: {root.Producer.ForecastText} / {sim.Producer.Notes.Last().Text} / {director.Bar.Text}");
                    yield return Picture("move-asked");
                    root.Producer.SetOpen(false);
                }
                yield return null;
            }
            foreach (var note in root.ActiveSim.Producer.Notes)
                Log($"note {EpisodeData.Time(note.Minutes)} {note.Move} {note.Outcome}: {note.Text}");
            Log($"over: {director.Episode.Ending}, {director.Episode.Steps} steps, {frames} frames, longest {longest * 1000f:0} ms");
            yield return Cut(director, Log);
            yield return new WaitForSecondsRealtime(10f);
            yield return Picture("kept-watching");
            Log($"still going: running {director.Running}, card {director.CardUp}");
            Application.Quit(0);
        }

        // A booth secret first if there is one, as that has the most to say afterwards.
        IEnumerator Cut(EpisodeDirector director, Action<string> log)
        {
            IEnumerator Press(Button button)
            {
                while (!director.Cards.Ready)
                    yield return null;
                button.onClick.Invoke();
                yield return null;
            }
            yield return Press(director.Cards.Buttons[0]);
            foreach (var moment in director.Episode.Card.Moments)
                log($"on the desk: {moment.TagWord} {moment.Time} {moment.Caption}: {moment.Line}");
            yield return Picture("desk");
            var ids = director.Episode.Card.Moments.OrderBy(m => m.Tag == "secret" ? 0 : 1).Take(3).Select(m => m.Id).ToList();
            foreach (int id in ids)
                yield return Press(director.Cards.Moments[director.Episode.Cut.footage.FindIndex(c => c.id == id)]);
            yield return Press(director.Cards.Swaps[1]);
            yield return Picture("desk-full");
            yield return Press(director.Cards.Buttons[0]);
            foreach (var audience in director.Episode.Card.Audiences)
                log($"{audience.Name}: {audience.Letter} {audience.Summary} / {string.Join(" / ", audience.Comments)}");
            foreach (var line in director.Episode.Card.Lines.Concat(director.Episode.Card.Warnings))
                log(line.Text);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Picture("grades");
            yield return Press(director.Cards.Buttons[2]);
            float from = Time.realtimeSinceStartup, longest = 0f;
            yield return Picture("night");
            while (director.Running)
            {
                longest = Mathf.Max(longest, Time.unscaledDeltaTime);
                yield return null;
            }
            log($"the night took {Time.realtimeSinceStartup - from:0.0} s, longest frame {longest * 1000f:0} ms");
            yield return new WaitForSecondsRealtime(1f);
            yield return Picture("morning");
        }

        IEnumerator Picture(string what)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_folder, $"{_picture++:00}-{what}.png"));
            yield return null;
        }
    }
}
