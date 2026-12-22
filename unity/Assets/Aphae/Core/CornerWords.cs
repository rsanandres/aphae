namespace Aphae.Core
{
    public enum PoolTopic
    {
        Fine, Habit, Friend, Wary, Nearby, Threw, Hit, TooMuch, Stung, Spilled, Witness,
        Woke, Woken, Towel, Landed, Visitor, Left, Rejected, Truce, Busy, Cross, Sleep, Poked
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
                    "All accounted for. Including me.|Taking my own advice. A little break.|Off duty. More or less.|Still here, dear. As ever.",
                    "Cruising.|Big plans. Mostly horizontal.|Taking it slow. For speed reasons.|No complaints worth standing up for.|Nice day for doing less.|Coasting. Good mileage.",
                    "Oh, listen to that water!|I'm humming along inside.|A little wobbly. Still singing!|Lovely! Stay for a duet?|My heart's doing little trills.|Oh, I needed this!",
                    "Nobody's asked for ice lately. Good.|Fine. You checking up on me?|Still standing my ground.|Could use a quieter crowd.|Do I look worried?|The view could be worse.",
                    "Good! Was that too loud?|Am I doing relaxing right?|Ready! What are we doing?|I think I'm settling in!|Can I join in? With anything?|Great! A little jumpy. Great!"),
                PoolTopic.Habit => Pick(
                    "Our little roll call again.|Checking on me again, dear?|Your rounds again? I'll take mine later.",
                    "The usual checkup. Pulse optional.|Back for the slow report?|Still cruising. Same as you asked.",
                    "Oh! Our little refrain!|You came back for another verse!|You keep asking. That's so sweet!",
                    "Another inspection? Bring ice next time.|You do like checking in.|Again? I'm almost touched.",
                    "Our check-in! I remembered!|You asked again! Is that our thing?|I know this one! Hi again!"),
                PoolTopic.Friend => Pick(
                    "I'd keep a place for them.|Good company. I'll check in.|Always room for one more.",
                    "Good company. Low effort.|We can share a silence.|My speed.",
                    "Oh, I'd sing with them anytime!|Save them a spot beside me!|We're lovely together, aren't we?",
                    "I'd keep their glass full.|They can stay.|I'd save them the good ice.",
                    "Do you think they'd sit with me?|I like being on their team!|Can we go say hi?"),
                PoolTopic.Wary => Pick(
                    "Some distance seems wise.|Let's allow a little space.|Separate breaks for now.",
                    "Better from over here.|Long distance suits us.|Different ends. Good system.",
                    "Oh... maybe a solo today.|I need a little breathing room.|No duet just yet.",
                    "I'd rather keep a counter between us.|They can wait.|From here is close enough.",
                    "Maybe I'll hang back?|Do I have to go first?|I'll just... give them room."),
                PoolTopic.Nearby => Pick(
                    "Just seeing who's about.|Someone should check in.",
                    "People watching. Free seats.|Just looking.|No rush to find out.",
                    "Think they'd like a song?|Oh! Shall we wave?|I wonder what they're hearing.",
                    "What about them?|I have eyes, don't I?|They know where the bar is.",
                    "Should I wave? Is that weird?|I could introduce myself! Again!|Do they need a hand?"),
                PoolTopic.Threw => Pick(
                    "I started the waterworks.|One splash. For morale.",
                    "Sent a little weather.|Local rain. My doing.",
                    "I gave them a splashy little intro!|That splash was my opening note!",
                    "My splash. Any complaints?|I supplied the water.",
                    "I did it! Can I go again?|My splash! Was it big enough?"),
                PoolTopic.Hit => Pick(
                    "A refreshing interruption.|Splash received. Carry on.",
                    "Rain. From the side.|Got me. Decent aim.",
                    "Right on the beat! Again!|Oh! A whole wave for me!",
                    "Good aim. I'll give them that.|Wet. Surprisingly tolerable.",
                    "I caught it! With my face!|They got me!"),
                PoolTopic.TooMuch => Pick(
                    "I overdid that splash.|My mistake. No more splashing.",
                    "Bad aim. Worse timing.|Retiring the wave.",
                    "Oh no. I went too big!|I splashed too hard, didn't I?",
                    "Fine. I'll stop splashing.|My splash. Poorly received.",
                    "Too much? Oh. Too much.|I thought they'd like a splash!"),
                PoolTopic.Stung => Pick(
                    "Quite enough splashing, thank you.|Let's keep the water down.",
                    "Didn't order rain.|Could've skipped the shower.",
                    "Right in my face! Oh!|Please, no encore of that!",
                    "Was that necessary?|Water belongs over there.",
                    "Can we stop splashing now?|I wasn't ready for that!"),
                PoolTopic.Spilled => Pick(
                    "My spill. Mind your step.|I'll handle the cleanup.",
                    "Lost a drink. Floor won.|Gravity. Undefeated.",
                    "My drink! What a tragic finale!|Oh! I dropped the whole thing!",
                    "My spill. Don't make it two.|There goes a perfectly good drink.",
                    "I dropped it! I'll get towels!|I can fix it! Where's a mop?"),
                PoolTopic.Witness => Pick(
                    "Let's get that spill cleared.|Careful around that puddle.",
                    "Floor looked thirsty.|Drink went south.",
                    "Oh! That poor little drink!|What a crash of a finish!",
                    "Another spill. Who's mopping?|That's coming out of somebody's tips.",
                    "I can help clean up!|Should I get a cloth? Two?"),
                PoolTopic.Woke => Pick(
                    "My splash ended the break.|I interrupted a perfectly good nap.",
                    "Accidental alarm clock.|Sent a wake-up splash.",
                    "Oh! I splashed them awake!|That was a terrible wake-up song!",
                    "My wake-up call. With water.|Well, that ended the nap.",
                    "I woke them! Oh no!|Was I supposed to let them sleep?"),
                PoolTopic.Woken => Pick(
                    "Break interrupted. By water.|I'd scheduled a longer rest.",
                    "Wet alarm. No snooze.|Well. That ended the nap.",
                    "Oh! My dream just splashed apart!|What a way to wake up!",
                    "Next time, knock.|Who ordered a wet wake-up?",
                    "I'm up! Did I miss something?|Wait, why am I wet?"),
                PoolTopic.Towel => Pick(
                    "Yes, please. One will do.|Thank you. Folded, if possible.",
                    "Sure. Make it dry.|A small one. Bird size.",
                    "Yes! Something soft, please!|Oh, wrap me right up!",
                    "Clean one, please.|Only if it's dry.",
                    "Yes! Do I bring it back here?|Please! I'll wash it afterwards!"),
                PoolTopic.Landed => Pick(
                    "Arrival noted. A little abrupt.|Next time, a little notice?",
                    "Flight short. Landing shorter.|Skipped the stairs.",
                    "Oh! What an entrance!|I came down on the downbeat!",
                    "Was carrying me necessary?|I can get around myself.",
                    "Did I land right?|Can we do that again? Slower?"),
                PoolTopic.Visitor => Pick(
                    "An unexpected arrival.|We've got company.",
                    "Delivery. Apparently.|Company by air.",
                    "Oh! A surprise entrance!|Look who just flew in!",
                    "Do we take walk-ins now?|That's one way to arrive.",
                    "A visitor! Do I stand up?|Was I meant to catch them?"),
                PoolTopic.Left => Pick(
                    "I needed a little space.|I'm taking a separate break.",
                    "Took a rain check.|Space. Big fan.",
                    "I couldn't quite face them.|A little solo time, please.",
                    "I said no. That'll do.|I'm allowed some room.",
                    "I needed a second! Or ten!|Can I sit this one out?"),
                PoolTopic.Rejected => Pick(
                    "Let's respect their space.|I'll leave them to it.",
                    "Message received.|Solo it is.",
                    "Oh... they wanted space.|No duet this time.",
                    "Fine. I'll leave them alone.|I can take a hint.",
                    "Did I come too close?|I'll try again later. Maybe?"),
                PoolTopic.Truce => Pick(
                    "That went better this time.|A civil chat. Good start.",
                    "Thawing out.|Talked. No casualties.",
                    "We found a gentler note!|Oh, that felt so much better!",
                    "We talked. It's a start.|Civil enough, wasn't it?",
                    "We talked! That went better, right?|I think we're getting there!"),
                PoolTopic.Busy => Pick(
                    "One moment, please.|Let me finish here.",
                    "Currently occupied. Rare event.|Hold that thought.",
                    "Oh! Give me a beat!|Just a breath, please!",
                    "Wait your turn.|Do I look free?",
                    "Wait! One thing at a time!|Can I finish this first?"),
                PoolTopic.Cross => Pick(
                    "Let's adjourn.|A little quiet, please.",
                    "Closed for weather.|Try another bird.",
                    "Oh... I can't right now.|I need a quiet bar.",
                    "Read the room.|Try me later.",
                    "Can we pause? Please?|I can't do this bit yet!"),
                PoolTopic.Sleep => Pick(
                    "Break in progress...|Five more minutes, dear.",
                    "Out to lunch...|Leave it at the beep.",
                    "Hush... soft part...|Just one more dream...",
                    "Come back later.|Quiet, please.",
                    "Can I rest a bit longer?|Just a tiny break..."),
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
