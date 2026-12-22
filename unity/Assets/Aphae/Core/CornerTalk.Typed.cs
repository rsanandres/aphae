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
            ToBoo, ToDot, ToPip, ToMona, ToPeel
        }

        public enum Manner { Usual, Tilt, Turn, Still }
        readonly int[] _real = new int[5];
        int _misses;

        public (PoolTopic topic, string line, Manner manner, int other) Typed(
            int i, Question question, bool quiet, bool propsHidden = false)
        {
            var a = Agent(i);
            int voice = a.Id switch { "alice" => 0, "bob" => 1, "clara" => 2, "dave" => 3, _ => 4 };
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
                    return (Fine, "I'm sorry you're hurting. You matter.", Manner.Still, -1);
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
            if (question >= Question.AboutBoo)
            {
                if (question > Question.ToPeel) return Missed();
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
                    if (fresh && recent.other == other && (hit
                        ? recent.topic is Hit or Stung or Woken
                        : recent.topic is Threw or TooMuch or Woke)) topic = recent.topic;
                    else other = -1;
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
            // The regular “And Pip?” pick allows a change of subject. A
            // direct question needs an answer even when the tie is neutral.
            if (topic == Nearby && question >= Question.AboutBoo && question < Question.FromBoo)
            {
                string neutral = question >= Question.LikeBoo
                    ? Pick("We're still getting acquainted.", "Too soon to say.", "I'd like to know them better!",
                        "Haven't decided yet.", "I think so. Do they like me?")
                    : Pick("Shall we ask how they're doing?", "Hard to tell.", "Let's go ask them!",
                        "Ask them yourself.", "I can't quite tell. Should we ask?");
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
                    "Trying a little marching tune!", "Stretching my legs.", "Am I in your way?"),
                Question.Doing => Pick("Seeing how everyone's getting on.", "Taking my time.", "Working out a tune!",
                    "Taking a minute.", "Trying to get comfortable."),
                Question.Happened => Pick("I didn't notice anything, dear.", "Missed it.", "Did I miss something?",
                    "I wasn't looking.", "Oh, did something happen?"),
                Question.Sorry => Pick("It's all right, dear.", "We're good.", "Oh, come here!", "Forget it.", "Was it my fault?"),
                Question.Thanks => Pick("Any time, dear.", "Sure.", "You're so welcome!", "Anytime.", "I helped?"),
                Question.Hello => Pick("There you are. Come sit.", "Hey.", "Hello! You made it!", "Hi.", "Oh! Hi!"),
                Question.Bye => Pick("Get home safe, dear.", "Later.", "Come back soon!", "Take care.", "You'll come back, right?"),
                Question.Mad => Pick("Oh, I'm all right.", "I'm fine.", "We're okay!", "Just tired.", "Do I look mad?"),
                Question.Help => Pick("I'm sorted, thank you.", "I'm good.", "Thanks! I'm all set!", "I've got it.", "No, thanks. I think."),
                Question.Real => Pick("I'm in the game, dear. Mind the glass.|I'm pixels. Have you eaten yet?|I'm a game character. You can wave.",
                    "Pixels. Zoom in.|I came with the game.|I live in a window.",
                    "I'm a singing game character. Sound's off!|I'm pixels! Can you hear me humming?|I sing in a game! Silently!",
                    "I'm in a game. Still on shift.|Pixels. Long day.|The game came with me.",
                    "I'm pixels. Are they showing?|I'm in a game. Am I winning?|Game character. Did I miss my cue?").Split('|')[_real[voice]++ % 3],
                _ => Pick("I don't remember that, dear.", "Didn't see that.", "I don't think so!",
                    "Not that I recall.", "Wait, when?")
            };
            return (Fine, line, Manner.Usual, -1);
        }
    }
}
