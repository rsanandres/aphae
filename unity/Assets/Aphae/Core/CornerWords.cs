namespace Aphae.Core
{
    public enum PoolTopic
    {
        Fine, Habit, Friend, Wary, Nearby, Threw, Hit, TooMuch, Stung, Spilled, Soaked,
        Woke, Woken, Towel, Landed, Visitor, Left, Rejected, Truce, Busy, Cross, Sleep, Drink, Rival, Serve, Catch, Party, Poked
    }

    // Only literal words. No dialogue, memories or confession text enter the caption.
    public static class CornerWords
    {
        public static string[] Lines(string id, PoolTopic topic)
        {
            string Pick(string boo, string dot, string pip, string mona, string peel) => id switch
            {
                "alice" => boo, "bob" => dot, "clara" => pip, "dave" => mona, _ => peel
            };
            return (topic switch
            {
                PoolTopic.Fine => Pick(
                    "Quite well, dear. How are you getting on?|I'm fine, have you had enough water?|I do like having everyone here.|Very well, thank you for asking.",
                    "Cruising.|Big plans. Mostly horizontal.|Haven't had to run once.|Doing a whole lot of nothing.|Nice day for doing less.|I'm good right here.",
                    "Oh, listen to that water!|I'm humming along inside.|A little wobbly. Still singing!|Lovely! Stay for a duet?|I could sing for hours!|Oh, I needed this!",
                    "Nobody's whistled for service yet.|You checking up on me?|I'll live.|Could use a quieter crowd.|Do I look worried?|I'm about ready for a refill.",
                    "Good! Was that too loud?|Am I doing relaxing right?|Ready! What are we doing?|I think I'm settling in!|Can I join in? With anything?|Great! A little jumpy. Great!"),
                PoolTopic.Habit => Pick(
                    "Present and well, since you're taking attendance again.|Still doing nicely, dear. How about you?|I'm well. You're quite regular with these visits.",
                    "Getting used to your landings.|You fly this route a lot.|I know that bump.",
                    "You're here for the splash encore!|Did you like this splash better?|Oh, you remember my water act!",
                    "You ask about the regulars more than me.|Keeping tabs on my customers again?|Another question about the crowd?",
                    "You remembered! Can I borrow it?|Yes please! You thought of towels again!|Another towel? Yes! Please!"),
                PoolTopic.Friend => Pick(
                    "I do enjoy having them around.|They're good company, aren't they?|I'd be glad to see more of them.",
                    "We get along without talking much.|We can share a silence.|I like having them around.",
                    "Oh, I'd sing with them anytime!|Save them a spot beside me!|I light up when they're here!",
                    "I'd keep their glass full.|They can stay.|I'd save them the good ice.",
                    "Do you think they'd sit with me?|I like being on their team!|Can we go say hi?"),
                PoolTopic.Wary => Pick(
                    "I'm afraid we're not getting along.|We've had better days together.|I'd give them a little time.",
                    "Better from over here.|Long distance suits us.|Different ends. Good system.",
                    "Oh... maybe a solo today.|I need a little breathing room.|No duet just yet.",
                    "I'd rather keep a counter between us.|They can wait.|From here is close enough.",
                    "Maybe I'll hang back?|Do I have to go first?|I'll just... give them room."),
                PoolTopic.Nearby => Pick(
                    "Do you think they need anything?|Have you said hello to them yet?",
                    "Couldn't tell you what they're thinking.|We haven't got much to say.|They're hard to read.",
                    "Think they'd like a song?|Oh! Shall we wave?|I'd love to hear them sing.",
                    "What about them?|They can order for themselves.|They know where the bar is.",
                    "Do you think they saw me?|I could introduce myself! Again!|Do they need a hand?"),
                PoolTopic.Threw => Pick(
                    "I started the waterworks.|I thought a little splash might help.",
                    "Sent a little weather.|Gave them a little rinse.",
                    "I gave them a splashy little intro!|That splash was my opening note!",
                    "Who else would it be?|I supplied the water.",
                    "I did it! Can I go again?|My splash! Was it big enough?"),
                PoolTopic.Hit => Pick(
                    "Well, they got me fair and square.|That was rather good fun, actually.",
                    "Rain. From the side.|They got me pretty good.",
                    "Right on the beat! Again!|Oh! A whole wave for me!",
                    "I'll give them points for aim.|That one made me smile.",
                    "I caught it! With my face!|They got me!"),
                PoolTopic.TooMuch => Pick(
                    "I overdid that splash.|I'd best stop before they get upset.",
                    "Should've kept that one to myself.|I'll lay off the splashing.",
                    "Oh no. I went too big!|I splashed too hard, didn't I?",
                    "I'll quit splashing.|They didn't care for it.",
                    "Too much? Oh. Too much.|I thought they'd like a splash!"),
                PoolTopic.Stung => Pick(
                    "Quite enough splashing, thank you.|Let's keep the water down.",
                    "Didn't order rain.|Could've skipped the shower.",
                    "Right in my face! Oh!|Please, no encore of that!",
                    "Was that necessary?|Water belongs over there.",
                    "Can we stop splashing now?|I wasn't ready for that!"),
                PoolTopic.Spilled => Pick(
                    "I owe them a towel and an apology.|I'm afraid I tipped it over them.",
                    "I poured it on the wrong end.|My fault. Slippery bottle.",
                    "Oh! I poured it all over them!|I dropped it! Are they all right?",
                    "I'll get them a cloth.|I spilled their drink on them.",
                    "I dropped it! I'll get towels!|I spilled it! Are they mad?"),
                PoolTopic.Soaked => Pick(
                    "Would you kindly get this off my head?|I'm afraid it's all down my back.",
                    "Apparently I'm the glass.|Goes better in a cup.",
                    "Oh! It's dripping into my mouth!|I'm going to smell like mint forever!",
                    "I usually serve that in a glass.|Get this bottle off me.",
                    "Do I take it off myself?|It's in my eyes! Both of them!"),
                PoolTopic.Woke => Pick(
                    "I'm afraid my splash reached them.|I shouldn't have aimed at the lounger.",
                    "Didn't think it'd reach that far.|That one's on me.",
                    "Oh! I hit them from here!|I didn't mean to startle them!",
                    "That was my splash.|I got them pretty good.",
                    "I splashed them! Are they okay?|I didn't mean to get them wet!"),
                PoolTopic.Woken => Pick(
                    "That went right over the lounger, dear.|Could somebody dry this cushion for me?",
                    "So much for the dry side.|That's quite a reach.",
                    "Oh! Right down my neck!|I nearly jumped out of my skin!",
                    "Who's drying this cushion?|Keep that on your side.",
                    "I'm up! Did I miss something?|Wait, why am I wet?"),
                PoolTopic.Towel => Pick(
                    "Thank you, one should be quite enough.|Would you pass me a small one?",
                    "Only if it's dry.|One my size?",
                    "Yes! Something soft, please!|Oh, wrap me right up!",
                    "Clean one, please.|Only if it's dry.",
                    "Yes! Do I bring it back here?|Please! I'll wash it afterwards!"),
                PoolTopic.Landed => Pick(
                    "A little warning would be lovely next time.|Thank you, I can manage from here.",
                    "Could've taxied a little longer.|Do I tip the pilot?",
                    "Oh! What an entrance!|I came down on the downbeat!",
                    "Was carrying me necessary?|I can get around myself.",
                    "Did I land right?|Can we do that again? Slower?"),
                PoolTopic.Visitor => Pick(
                    "Let's make our visitor feel welcome.|Do come and join us, dear.",
                    "Looks like I ordered company.|They dropped in.",
                    "Oh! A surprise entrance!|Look who just flew in!",
                    "Do we take walk-ins now?|That's one way to arrive.",
                    "A visitor! Do I stand up?|Was I meant to catch them?"),
                PoolTopic.Left => Pick(
                    "I had to decline, dear.|It wasn't a good time for us.",
                    "Took a rain check.|Space. Big fan.",
                    "I couldn't quite face them.|A little solo time, please.",
                    "I said no.|I'm allowed some room.",
                    "I needed a second! Or ten!|Can I sit this one out?"),
                PoolTopic.Rejected => Pick(
                    "Let's respect their space.|Let's give them a little time, dear.",
                    "Message received.|Solo it is.",
                    "Oh... they wanted space.|No duet this time.",
                    "I'll leave them alone.|I can take a hint.",
                    "Did I come too close?|I'll try again later. Maybe?"),
                PoolTopic.Truce => Pick(
                    "That went better this time.|I'm glad we had a word together.",
                    "Thawing out.|We managed a chat.",
                    "We found a gentler note!|Oh, that felt so much better!",
                    "At least we're talking.|Civil enough, wasn't it?",
                    "We talked! That went better, right?|I think we're getting there!"),
                PoolTopic.Busy => Pick(
                    "One moment, please.|Let me finish here.",
                    "I'm in the middle of something.|Hold that thought.",
                    "Oh! Give me a beat!|Just a breath, please!",
                    "Wait your turn.|Do I look free?",
                    "Wait! One thing at a time!|Can I finish this first?"),
                PoolTopic.Cross => Pick(
                    "Let's adjourn.|I'm rather out of sorts, dear.",
                    "Closed for weather.|Try another bird.",
                    "Oh... I can't right now.|I need a quiet bar.",
                    "Read the room.|Try me later.",
                    "Can we pause? Please?|I can't do this bit yet!"),
                PoolTopic.Sleep => Pick(
                    "Give me a moment to gather myself.|Could we leave this until later, dear?",
                    "Out to lunch...|Leave it at the beep.",
                    "Hush... soft part...|Just one more dream...",
                    "Come back later.|Quiet, please.",
                    "Can I rest a bit longer?|Just a tiny break..."),
                PoolTopic.Drink => Pick(
                    "I think it was my turn, dear.|Surely we can find another glass?",
                    "I had a hand on it.|I was getting fond of that drink.",
                    "Oh, but I wanted that one!|Can we split it? Please?",
                    "I've been pouring these all day.|Let me have one for once.",
                    "Was that mine? I thought it was!|Do we need two straws?"),
                PoolTopic.Rival => Pick(
                    "I'd rather we shared the last one.|I'm still thirsty too, dear.",
                    "I wanted that last sip.|Guess I'm sharing.",
                    "Wait! I wanted a sip too!|Oh, save a little for me!",
                    "Get your own straw.|I'm keeping the orange slice.",
                    "I only wanted a sip!|Am I supposed to let go?"),
                PoolTopic.Serve => Pick(
                    "I sent it straight back to them.|I do hope they're ready for another.",
                    "Could keep this up all day.|I put a little spin on it.",
                    "One, two, back to you!|Oh, can we play another round?",
                    "I thought they'd catch it.|That's enough exercise for me.",
                    "Did you see me hit it?|I got it over! I did!"),
                PoolTopic.Catch => Pick(
                    "I believe that was meant for me.|That ball certainly gets around.",
                    "I play better with my head.|I saw that one coming.",
                    "Oh! I wasn't ready for that one!|Oh my gosh! What a serve!",
                    "Do I look like a goalie?|Easy on the serve.",
                    "Am I allowed to use my head?|I'll get it! Maybe!"),
                PoolTopic.Party => Pick(
                    "Do make sure everybody gets a turn.|Everybody in, there's room for all of us.",
                    "That's a lot of ball.|Hard to miss that one.",
                    "Everybody's bouncing! Oh, look at us!|All together now! From the top!",
                    "Who's going to put that away?|Mind the glasses.",
                    "Everybody gets to play? Even me?|I'm in! What are the rules?"),
                _ => Pick(
                    "Hands to yourself, please.|That's quite enough tapping.",
                    "Doorbell works.|Yep. Still solid.",
                    "Oh! Please stop tapping!|I'm not a drum!",
                    "Poke the ice instead.|Keep your fingers.",
                    "I felt it the first time!|Please stop! I'm jumpy enough!")
            }).Split('|');
        }
    }
}
