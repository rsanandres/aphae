using System.Collections.Generic;
using System.Linq;
using Aphae.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Aphae.Game
{
    public sealed partial class EpisodeCards
    {
        internal Episode Screening { get; set; }
        Texture2D _stock;

        // Three sections of Tools/screening/Cards.svg at two pixels per unit.
        // The art never contains text, a quote, a grade or a cast member.
        void ScreeningCard(EpisodeCardKind kind)
        {
            int top = kind == EpisodeCardKind.Verdict ? 634 : 300;
            int height = top == 300 ? 332 : 296;
            UiKit.Stretch(_panel);
            _y = height - Padding;
            if (_stock == null) _stock = Resources.Load<Texture2D>("Screening/Cards");
            var backdrop = Print("Card stock", _stock, 0, 0, 532, height);
            backdrop.uvRect = new Rect(0, 1 - (top + height) / 930f, 1, height / 930f);
            switch (kind)
            {
                case EpisodeCardKind.Night:
                case EpisodeCardKind.LastTime: OnAir(kind == EpisodeCardKind.Night); break;
                case EpisodeCardKind.Week: WeekBoard(); break;
                case EpisodeCardKind.Verdict: FinalVerdict(); break;
            }
        }

        RawImage Print(string name, Texture texture, float x, float y, float w, float h)
        {
            var rect = UiKit.MakeRect(name, _panel);
            Place(rect, x, y, w, h);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.texture = texture;
            return image;
        }

        void Type(string text, float x, float y, float w, float h, float size, Color ink,
            bool bold = true, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            var label = UiKit.MakeText("Lettering", _panel, text, size, ink, align);
            if (bold) label.fontStyle = FontStyles.Bold;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.characterSpacing = 1;
            Place(label.rectTransform, x, y, w, h);
        }

        void ActionKey(int index, string key, string text, float x, float y, float w, bool primary = false)
        {
            var button = MakeButton(text, index, primary ? Palette.Teal : Palette.DarkGray);
            Place((RectTransform)button.transform, x, y, w, 24);
            Label(button, $"{key}    {text}");
        }

        readonly List<CanvasGroup> _tracks = new List<CanvasGroup>();

        // Reveal one column at a time while the simulation catches up. Leave
        // the same card up at full strength until the producer moves on.
        void OnAir(bool live)
        {
            var cut = Screening.Cut;
            int day = Screening.Week.Count + (live ? 1 : 0);
            var costs = Screening.TrustCosts();
            var objection = costs.FirstOrDefault(m => cut.letsOut.Any(s => s.owner == m.who)) ?? costs.FirstOrDefault();
            var closing = cut.At(2);
            string name = CastNames.Of(objection?.who ?? closing.who);
            bool turns = objection != null;
            string line = "";
            if (turns) line = Screening.Objection(objection);
            else (_, line, turns) = Screening.Reply();

            Type("ON AIR", 16, 9, 98, 30, 18, Warning);
            Type($"DAY {day}    /    {EpisodeCallSheet.NameOf(Screening.Sim.SetId)}", 270, 10, 245, 28, 12, Heading, true, TextAlignmentOptions.MidlineRight);
            Print("Evening", _stock, 16, 49, 140, 105).uvRect = new Rect(16f/532, 1 - 239f/930, 234f/532, 188f/930);
            Print("Screening cart", Resources.Load<Texture2D>("Screening/" + name + (turns ? "Away" : "Watch")), 16, 49, 140, 105);
            Type(name + (objection == null ? " closes the show" : " answers back"), 167, 49, 346, 22, 15, Heading);
            Type(line == "" ? "Watching the cut..." : line, 167, 72, 346, 50, 12, Body, false);
            string publicNames = string.Join(", ", cut.letsOut.Select(s => CastNames.Of(s.owner)).Distinct());
            string hurt = string.Join(", ", costs.Select(m => CastNames.Of(m.who)));
            if (publicNames != "") Type("Secret out: " + publicNames, 167, 122, 346, 15, 10, Warning);
            Type(hurt == "" ? "Trust safe" : "Trust down: " + hurt, 167, 138, 346, 16, 10, hurt == "" ? Palette.Green : Warning);

            Place(UiKit.MakePanel("Scores", _panel, FilmFace), 12, 156, 508, 91);
            for (int i = 0; i < 2; i++)
            {
                int y = 179 + i * 34;
                Type(i == 0 ? "Blankets" : "Keyholes", 18, y, 68, 16, 11, Body);
                float target = Screening.CutRules.letters.First(l => l.letter == "B").From(cut.grades[i].audience);
                Type($"B at {target:0.#}", 18, y + 16, 68, 14, 9, Quote);
            }
            for (int slot = 0; slot < 3; slot++)
            {
                int x = 126 + slot * 131;
                var clip = cut.At(slot);
                var tag = Screening.CutRules.Of(clip.kind).tag;
                Type($"{slot + 1}   {CastNames.Of(clip.who)}  /  {tag.ToUpperInvariant()}", x, 159, 127, 19, 10, Kind(tag).ink);
                int start = _panel.childCount;
                for (int i = 0; i < 2; i++) Reaction(cut.grades[i], slot, x, 179 + i * 34);
                Track(start);
            }
            int first = _panel.childCount;
            for (int i = 0; i < 2; i++)
            {
                var grade = cut.grades[i];
                int y = 179 + i * 34;
                Type(grade.letter, 88, y, 34, 19, 14, LetterColor(grade.letter), true, TextAlignmentOptions.Center);
                Type($"{grade.score:0.#}", 88, y + 19, 34, 13, 9, Body, true, TextAlignmentOptions.Center);
            }
            Track(first);
            if (live)
            {
                SetNight(0);
                return;
            }
            ActionKey(0, NextKey, day == Episode.Days ? "Final verdict" : "Week board", 366, 258, 150, true);
            ActionKey(2, WatchKey, "Free play", 16, 258, 114);
            if (day == Episode.Days) return;
            Type($"Start day {day + 1}", 146, 258, 206, 24, 11, Heading);
            for (int i = 0; i < EpisodeCallSheet.Sets.Count; i++)
                ActionKey(i + 3, (i + 1).ToString(), EpisodeCallSheet.NameOf(EpisodeCallSheet.Sets[i]), 16 + 101 * i, 294, 96, true);
        }

        void Track(int start)
        {
            var group = UiKit.MakeRect("Audience track", _panel);
            UiKit.Stretch(group);
            while (_panel.GetChild(start) != group)
                _panel.GetChild(start).SetParent(group, false);
            _tracks.Add(group.gameObject.AddComponent<CanvasGroup>());
        }

        // A story pays off when the second shot lands. Whole-cut effects
        // resolve on the last shot. Each reason contributes exactly once.
        void Reaction(CutGrade grade, int slot, int x, int y)
        {
            float net = 0;
            var positive = new List<string>();
            var negative = new List<string>();
            bool blankets = grade.audience == "blankets";
            foreach (var reason in grade.reasons)
            {
                int at = reason.what == "thread" || reason.what == "jumps" ? 2 :
                    Screening.Cut.PlaceOf(reason.second >= 0 ? reason.second : reason.clip);
                if (at != slot) continue;
                net += reason.worth;
                string why = reason.what switch
                {
                    "thread" => "One story", "jumps" => "No link", "repeat" => "Repeat",
                    "after_row" => "Kind turn", "payoff" => "Fallout", "request" => "As asked",
                    "scoop" => "Scoop",
                    _ => reason.worth > 0 ? (blankets ? "Warm" : "Drama") : (blankets ? "Harsh" : "Too soft")
                };
                (reason.worth > 0 ? positive : negative).Add(why);
            }
            if (slot == (blankets ? 2 : 0) && !positive.Contains("As asked") &&
                CutScreening.Request(Screening.CutRules, Screening.Cut, grade.audience) != "")
                negative.Add("Missed ask");
            string praise = positive.LastOrDefault();
            string gripe = negative.FirstOrDefault();
            string caption = praise == null ? gripe ?? "Flat" : gripe == null ? praise : $"{praise}\n{gripe}";
            var ink = net > 0 ? Palette.Green : net < 0 ? Warning : Dim;
            Place(UiKit.MakePanel("Reaction", _panel, Palette.Outline), x, y, 126, 30);
            Type($"{net:+0.#;-0.#;0}", x + 5, y, 40, 26, 11, ink);
            Type(caption, x + 46, y, 78, 26, 9, Body);
            Place(UiKit.MakePanel("Level", _panel, ink), x, y + 26, Mathf.Clamp(Mathf.Abs(net) * 7, 2, 126), 4);
        }

        // One contact print for each of the three slots. A handoff gets a
        // description only. Never get dialogue from a secret or a footage clip.
        static string Subject(WitnessBeat beat) => beat.Kind switch
        {
            "intro" => "Introduction",
            "confession" or "booth_warm" or "booth_sore" => "In the booth",
            "answer_air" => "Tape aired",
            "answer_warn" => "A warning",
            "answer_bury" => "Tape buried",
            "told" or "out" or "out_own" or "confide_told" => "A handoff",
            "confide" => "In confidence",
            "talk" => "A chat",
            "owns_up" => "Owning up",
            "ask" => "A question",
            "confront" => "A confrontation",
            "comes_back" => "A return",
            "made_up" => "Making up",
            "left_out" => "Left out",
            "star" => "In the spotlight",
            "sat_cold" => "A frosty meeting",
            "last_word_up" or "last_word_same" or "last_word_down" => "A last word",
            "kind" or "side_kind" or "visit_kind" => "Kind words",
            "cold" or "visit_unkind" or "side_unkind" => "A cold word",
            "row" => "A falling out",
            "joke" => "A joke",
            "grumble" => "A complaint",
            "praise" => "A good word",
            "rumour" => "A rumour",
            "refusal" => "A refusal",
            "accuse" => "An accusation",
            "thanks" or "thanks_false" => "A thank you",
            "piano" => "At the keys", "duet" => "A duet", "hockey" => "Air hockey",
            "cabinet" => "At the cabinet", "dance" => "Dance floor", "float" => "A float",
            "splash" => "A splash", "pin" => "A new pitch", "build" => "A shared pitch", "veto" => "A veto",
            _ => "On camera"
        };

        void Contact(Broadcast show, int slot, float x, float y)
        {
            var beat = show.At(Screening.Sim.Witnesses, slot);
            if (beat == null) return;
            string name = CastNames.Of(beat.Who);
            if (beat.Still > 0)
            {
                int shot = beat.Still - 1;
                if (_stills == null) _stills = Resources.Load<Texture2D>("StationStills");
                Print("Station still", _stills, x, y, 44, 33).uvRect =
                    new Rect(shot % 5 * .2f, .5f - shot / 5 * .5f, .2f, .5f);
            }
            else
            {
                Place(EpisodeCallSheet.Photo(_panel, show.Venue), x, y, 44, 33);
                Print("Cast still", Resources.Load<Texture2D>("Board/" + name), x + 5, y, 33, 33);
            }
            Type(name + "   " + EpisodeData.Time(beat.Minutes), x + 50, y + 1, 96, 15, 10, Body);
            Type(Subject(beat), x + 50, y + 16, 96, 16, 9, Quote, false);
        }

        void WeekBoard()
        {
            int count = Screening.Week.Count;
            Type("WEEK BOARD", 18, 10, 158, 28, 17, Heading);
            Type("OPENING   /   MIDDLE   /   ENDING", 270, 11, 244, 28, 10, Body, true, TextAlignmentOptions.MidlineRight);
            for (int i = 0; i < Episode.Days; i++)
            {
                int x = 16 + 169 * i;
                Place(UiKit.MakePanel("Contact sheet", _panel, Palette.Outline), x, 50, 162, 168);
                var show = i < count ? Screening.Week[i] : null;
                string where = show == null ? "" : "    " + EpisodeCallSheet.NameOf(show.Venue);
                Type($"DAY {i + 1}" + where, x + 8, 53, 146, 19, 11, Heading);
                if (show == null)
                {
                    for (int j = 0; j < 3; j++)
                        Place(UiKit.MakePanel("Empty frame", _panel, FilmFace), x + 8, 76 + 39 * j, 44, 33);
                    Type(i == count ? "Up next" : "To come", x + 58, 115, 95, 33, 10, Dim);
                    continue;
                }
                for (int j = 0; j < EpisodeCut.Places; j++) Contact(show, j, x + 8, 76 + 39 * j);
                Type($"Blankets  {show.Blankets}     Keyholes  {show.Keyholes}", x + 8, 193, 146, 20, 9, Heading);
            }
            ActionKey(0, BackKey, count == Episode.Days ? "Verdict" : "Reply", 418, 230, 98);
            if (count == Episode.Days)
            {
                Type("All three cuts aired", 18, 230, 385, 24, 12, Heading);
                for (int i = 0; i < PersonalityProfile.CastIds.Length; i++)
                    Portrait(PersonalityProfile.CastIds[i], 83 + i * 78, 257, 63);
                return;
            }
            Type($"Start day {count + 1}    /    Pick a location", 18, 230, 385, 24, 12, Heading);
            for (int i = 0; i < EpisodeCallSheet.Sets.Count; i++)
            {
                string id = EpisodeCallSheet.Sets[i];
                var button = MakeButton(id, i + 1, Palette.Teal);
                Place((RectTransform)button.transform, 16 + i * 101, 259, 96, 60);
                Place(EpisodeCallSheet.Photo((RectTransform)button.transform, id), 2, 2, 92, 38);
                var label = UiKit.MakeText("Venue", button.transform, $"{i + 1}   {EpisodeCallSheet.NameOf(id)}",
                    9.5f, Palette.White, TextAlignmentOptions.Center);
                label.fontStyle = FontStyles.Bold;
                Place(label.rectTransform, 0, 40, 96, 20);
            }
        }

        void Portrait(string id, float x, float y, float size) =>
            Print("Portrait", Resources.Load<Texture2D>("Board/" + CastNames.Of(id)), x, y, size, size);

        void FinalVerdict()
        {
            var result = Screening.Verdict();
            Type("FINAL VERDICT", 81, 24, 370, 20, 11, Heading, true, TextAlignmentOptions.Center);
            Type(result.title, 70, 45, 392, 32, 20, Palette.White, true, TextAlignmentOptions.Center);
            for (int i = 0; i < PersonalityProfile.CastIds.Length; i++)
                Portrait(PersonalityProfile.CastIds[i], 99 + 67 * i, 81, 67);
            Type("Episodes graded A or B", 60, 151, 412, 17, 10, Quote, true, TextAlignmentOptions.Center);
            Icon(_panel, 6, 100, 174, 18);
            Icon(_panel, 7, 276, 174, 18);
            Type($"Blankets   {result.blankets} / 3", 123, 171, 138, 24, 13, Body);
            Type($"Keyholes   {result.keyholes} / 3", 299, 171, 136, 24, 13, Body);
            var log = Screening.Sim.Witnesses;
            int reveals = new WitnessBoard(log, PersonalityProfile.CastIds).Revelations;
            Type($"3 broadcasts     /     9 moments     /     Public reveals   {reveals}", 57, 198, 418, 19, 10, Heading, true, TextAlignmentOptions.Center);
            ActionKey(0, NextKey, "Week board", 35, 244, 150, true);
            ActionKey(1, AgainKey, "New run", 195, 244, 140);
            ActionKey(2, WatchKey, "Free play", 345, 244, 150);
        }
    }
}
