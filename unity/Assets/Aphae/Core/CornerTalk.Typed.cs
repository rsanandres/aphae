using static Aphae.Core.PoolTopic;

namespace Aphae.Core
{
    public sealed partial class CornerTalk
    {
        // The panel sends this one byte, never a string. See Questions.h.
        public enum Question : byte
        {
            Miss, Well, Doing, Happened, Sorry, Thanks, Hello, Bye, Mad, Help, Real, Secret, Rude, Dark,
            AboutBoo, AboutDot, AboutPip, AboutMona, AboutPeel,
            LikeBoo, LikeDot, LikePip, LikeMona, LikePeel,
            FromBoo, FromDot, FromPip, FromMona, FromPeel,
            ToBoo, ToDot, ToPip, ToMona, ToPeel,
            ToMe, WhoSplashed, Confide, NeedHelp, WhoGotWet, Low
        }

        public enum Manner { Usual, Tilt, Turn, Still }
        readonly int[,] _turns = new int[5, 5];
        public byte Voice(int i) => Agent(i).Id switch
        {
            "alice" => 0, "bob" => 1, "clara" => 2, "dave" => 3, _ => 4
        };
        int _misses;

        public (PoolTopic topic, string line, Manner manner, int other) Typed(
            int i, Question question, bool quiet, bool propsHidden = false)
        {
            var a = Agent(i);
            int voice = Voice(i);
            string Next(int group, string lines)
            {
                var choices = lines.Split('|');
                int index = _turns[voice, group];
                _turns[voice, group] = (index + 1) % choices.Length;
                return choices[index];
            }
            string Pick(string boo, string dot, string pip, string mona, string peel) => voice switch
            {
                0 => boo, 1 => dot, 2 => pip, 3 => mona, _ => peel
            };
            (PoolTopic, string, Manner, int) Missed() =>
                (Fine, ++_misses % 2 == 0 ? "What?" : "", Manner.Tilt, -1);

            // These paths never consult a secret, relationship, mood or recent
            // partner. The same gesture is as important as the same words.
            switch (question)
            {
                case Question.Dark:
                    return (Fine, "I'm sorry you're hurting. Can you call someone?", Manner.Still, -1);
                case Question.Low:
                    return (Fine, Next(4, Pick(
                        "Oh, sweetheart. I'm sorry.|There's room beside me, dear.",
                        "That's rough. I'm sorry.|I'm glad you said it.",
                        "I'll sit quietly with you.|I'm glad you're here with me.",
                        "Rough one, huh. I'm sorry.|This seat's yours.",
                        "Oh. I'm glad you told me.|I... I'm sorry it hurts.")),
                        Manner.Still, -1);
                case Question.Confide:
                    return (Fine, Pick("You can keep that one, dear.", "I'll leave it alone.",
                        "Ooh! I won't guess!", "I'll mind my business.", "Oh! It's okay to keep it."),
                        Manner.Still, -1);
                case Question.NeedHelp:
                    return (Fine, Pick("Is there someone you can call, dear?", "Can someone come over?",
                        "Could you call a friend?", "Ask someone close by.", "Is anybody there with you?"),
                        Manner.Still, -1);
                case Question.ToMe:
                    return (Fine, Pick("No, dear.", "Nope.", "You? No!", "No.", "I didn't!"), Manner.Usual, -1);
                case Question.Secret:
                    return (Busy, Pick("Let's give people some privacy.", "Pass.", "Oh, let's talk about something else.",
                        "I don't tell tales.", "Please don't ask me that."), Manner.Turn, -1);
                case Question.Rude:
                    return (Busy, "", Manner.Turn, -1);
                case Question.Miss:
                    return Missed();
            }

            var recent = _recent[i];
            bool fresh = recent.life > 0;
            int other = -1;
            PoolTopic topic = Fine;
            if (question is Question.WhoSplashed or Question.WhoGotWet)
            {
                if (fresh && (recent.topic is Hit or Threw or Stung or Woken ||
                    question == Question.WhoGotWet && recent.topic == Soaked))
                    other = recent.other;
            }
            else if (question >= Question.AboutBoo && question <= Question.ToPeel)
            {
                string id = (((int)question - (int)Question.AboutBoo) % 5) switch
                {
                    0 => "alice", 1 => "bob", 2 => "clara", 3 => "dave", _ => "emma"
                };
                for (int j = 0; j < _recent.Length; j++)
                    if (Agent(j).Id == id) other = j;
                if (other < 0 || other == i) return Missed();
                if (question < Question.FromBoo) topic = Regard(i, other);
                else
                {
                    bool hit = question < Question.ToBoo;
                    if (fresh && recent.other == other && recent.topic is Hit or Threw)
                        topic = hit ? Hit : Threw; // the second throw is friendly
                    else if (fresh && recent.other == other && (hit
                        ? recent.topic is Stung or Woken
                        : recent.topic is TooMuch or Woke)) topic = recent.topic;
                    else other = -1;
                }
            }
            else if (question is Question.Well or Question.Mad)
            {
                // Only the person holding a grudge answers for it.
                for (int j = 0; j < _recent.Length; j++)
                    if (j != i && CornerPacing.Grudge(a, Agent(j), _room.Sim.Clock.GameMinutes) != null)
                    {
                        other = j;
                        topic = Wary;
                        break;
                    }
                if (topic == Fine && fresh && recent.topic is Hit or Threw or Stung or TooMuch or
                    Woken or Woke or Soaked or Spilled or Rejected or Left or Rival or Catch)
                {
                    topic = recent.topic;
                    other = recent.other;
                }
            }
            else if (question == Question.Happened && fresh)
            {
                other = recent.other;
                topic = recent.topic;
            }
            else if (question == Question.Help && fresh && recent.topic is Hit or Stung or Woken or Soaked)
                topic = Towel;

            // Use the same refusal rules and whole lines as a pick. Rebuild
            // the offer now, even if the original rows were open a long time.
            var refusal = Refusal(i, other, topic, true, quiet);
            if (refusal.HasValue)
                return (refusal.Value, _habits[i].Answer(a.Id, refusal.Value), Manner.Turn, -1);
            if (question == Question.Mad && topic is Hit or Threw)
                return (Fine, Pick("No, dear. I enjoyed that.", "No. Fair play.", "No! Let's do it again!",
                    "Nah. That was fun.", "No! Are they mad at me?"), Manner.Usual, -1);
            if (question is Question.WhoSplashed or Question.WhoGotWet)
            {
                string who = other < 0 ? "I don't remember." : Agent(other).Id switch
                {
                    "alice" => "Boo did.", "bob" => "Dot did.", "clara" => "Pip did.",
                    "dave" => "Mona did.", _ => "Peel did."
                };
                return (Fine, who, Manner.Usual, -1);
            }
            // The regular “And Pip?” pick allows a change of subject. A
            // direct question needs an answer even when the tie is neutral.
            if (topic == Nearby && question >= Question.AboutBoo && question < Question.FromBoo)
            {
                string neutral = question >= Question.LikeBoo
                    ? Pick("I hardly know them, dear.", "Too soon to say.", "I'd like to know them better!",
                        "Haven't decided yet.", "I think so. Do they like me?")
                    : Pick("I'd like them to join us.", "Hard to tell.", "I hope they're staying!",
                        "Ask them yourself.", "I hope I didn't bother them.");
                return (Nearby, neutral, Manner.Usual, other);
            }
            if (topic != Fine || question == Question.Well)
            {
                var reply = Answer(new Offer(i, other, topic, Fine, ""), false, quiet, propsHidden);
                return (reply.topic, reply.line, Manner.Usual, other);
            }

            string line = question switch
            {
                Question.Doing when a.State == AgentState.Walking => Pick("Just going over there, dear.", "Going for a walk.",
                    "Going for a little stroll!", "Stretching my legs.", "Am I in your way?"),
                Question.Doing => Pick("Seeing how everyone's getting on.", "Taking my time.", "Humming to myself!",
                    "Taking a minute.", "Trying to get comfortable."),
                Question.Happened => Pick("I didn't notice anything, dear.", "Missed it.", "Did I miss something?",
                    "I wasn't looking.", "Oh, did something happen?"),
                Question.Sorry => Next(0, Pick(
                    "It's all right, dear.|I know you didn't mean to.|Come sit with us.",
                    "We're good.|Already forgotten.|No harm done.",
                    "Oh, come here!|It's okay!|Can we try again?",
                    "Forget it.|It's fine.|Leave it there.",
                    "Was it my fault?|Oh, don't worry!|I thought you were mad at me.")),
                Question.Thanks => Next(1, Pick(
                    "Any time, dear.|You're quite welcome.|Glad I could help.",
                    "Sure.|Yep.|No trouble.",
                    "You're so welcome!|Gladly!|Oh, thank you too!",
                    "No problem.|Don't mention it.|You got it.",
                    "I helped?|Oh! You're welcome!|Did I do it right?")),
                Question.Hello => Next(2, Pick(
                    "There you are. Come sit.|Hello, dear.|How have you been?",
                    "Hey.|Oh, hi.|How's it going?",
                    "Hello! You made it!|Hi! Over here!|Oh, good! It's you!",
                    "Hi.|Hey there.|What'll you have?",
                    "Oh! Hi!|Were you waving at me?|Hi! Am I in the way?")),
                Question.Bye => Pick("Get home safe, dear.", "Later.", "Come back soon!", "Take care.", "You'll come back, right?"),
                Question.Mad => Pick("Oh, I'm all right.", "I'm fine.", "We're okay!", "Just tired.", "Do I look mad?"),
                Question.Help => Pick("I'm sorted, thank you.", "I'm good.", "Thanks! I'm all set!", "I've got it.", "No, thanks. I think."),
                Question.Real => Next(3, Pick(
                    "I'm a game character, dear.|I'm pixels. Have you eaten yet?|I'm in the game. You can wave.",
                    "Pixels. Zoom in.|I came with the game.|I live in a window.",
                    "I'm in a game! See me wave?|Even my feet are pixels!|I'm in the game. Sing with me!",
                    "I'm in a game. Still on shift.|Pixels. Long day.|The drinks are pretend too.",
                    "I'm pixels. Are they showing?|I'm in your game. Is that okay?|Game character. Did I miss my cue?")),
                _ => Pick("I don't remember that, dear.", "Can't remember.", "I don't think so!",
                    "Not that I recall.", "Wait, when?")
            };
            return (Fine, line, Manner.Usual, -1);
        }
    }
}
