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
            int top = kind == EpisodeCardKind.LastTime ? 0 : kind == EpisodeCardKind.Week ? 300 : 634;
            int height = top == 0 ? 298 : top == 300 ? 332 : 296;
            UiKit.Stretch(_panel);
            _y = height - Padding;
            if (_stock == null) _stock = Resources.Load<Texture2D>("Screening/Cards");
            var backdrop = Print("Card stock", _stock, 0, 0, 532, height);
            backdrop.uvRect = new Rect(0, 1 - (top + height) / 930f, 1, height / 930f);
            switch (kind)
            {
                case EpisodeCardKind.LastTime: LastTime(); break;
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

        void LastTime()
        {
            int day = Screening.Week.Count;
            var show = Screening.Week[day - 1];
            var (beat, line, turns) = Screening.Reply();
            Type("LAST TIME", 16, 10, 156, 32, 21, Heading);
            Type($"DAY {day}    /    {EpisodeCallSheet.NameOf(show.Venue).ToUpperInvariant()}", 174, 12, 202, 28, 11, Quote);
            ActionKey(0, NextKey, "Week board", 366, 260, 150, true);
            ActionKey(2, WatchKey, "Leave for free play", 16, 260, 144);
            if (beat == null)
            {
                Type("Closing shot unavailable", 280, 97, 223, 91, 13, Palette.Outline);
                return;
            }
            string name = CastNames.Of(beat.Who);
            Print("Screening cart", Resources.Load<Texture2D>("Screening/" + name + (turns ? "Away" : "Watch")), 16, 58, 234, 175.5f);
            Type($"DAY {day + 1}    /    08:00", 266, 48, 249, 15, 10, Heading);
            Type(name + " answers the cut", 266, 63, 249, 24, 15, Palette.White);
            Type(line, 280, 97, 223, 91, 13, Palette.Outline, false);
            Type($"CLOSING SHOT    /    {EpisodeData.Time(beat.Minutes)}", 266, 202, 249, 14, 9, Heading);
            Type(name + "   /   " + Subject(beat), 266, 218, 249, 22, 11, Body);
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
            for (int i = 0; i < EpisodeCallSheet.Sets.Length; i++)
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
