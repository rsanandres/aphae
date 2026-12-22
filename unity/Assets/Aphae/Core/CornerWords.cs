namespace Aphae.Core
{
    public enum PoolTopic
    {
        Fine, Habit, Friend, Wary, Nearby, Threw, Hit, TooMuch, Stung, Spilled, Soaked,
        Woke, Woken, Towel, Landed, Visitor, Left, Rejected, Truce, Busy, Cross, Sleep, Drink, Rival, Serve, Catch, Party, Poked, Bottle, Picture, ShyPicture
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
                    "Oh, listen to that water!|Stay a little longer, won't you?|A little wobbly. Still singing!|Lovely! Stay for a duet?|I could sing for hours!|Oh, I needed this!",
                    "I've had worse shifts.|You checking up on me?|I'll live.|Could use a quieter crowd.|Do I look worried?|I'm about ready for a refill.",
                    "Good! Was that too loud?|Am I doing relaxing right?|Ready! What are we doing?|I think I'm settling in!|Can I join in? With anything?|Great! A little jumpy. Great!"),
                PoolTopic.Habit => Pick(
                    "My turn to ask how you're doing.|It's lovely of you to keep checking in.|I'm fine, but how have you been?",
                    "Getting used to your landings.|You fly this route a lot.|I know that bump.",
                    "You're here for the splash encore!|Did you like this splash better?|Oh, you remember my water act!",
                    "You ask about the regulars more than me.|You ask about everybody, don't you?|Another question about the crowd?",
                    "You remembered! Can I borrow it?|Yes please! You thought of towels again!|Another towel? Yes! Please!"),
                PoolTopic.Friend => Pick(
                    "I do enjoy having them around.|We ought to invite them more often.|I'd be glad to see more of them.",
                    "We get along without talking much.|We can share a silence.|I like having them around.",
                    "Oh, I'd sing with them anytime!|Save them a spot beside me!|I hope they stay for ages!",
                    "I'd keep their glass full.|They can stay.|I wouldn't mind another hour with them.",
                    "Do you think they'd sit with me?|I like being on their team!|Can we go say hi?"),
                PoolTopic.Wary => Pick(
                    "We haven't been getting along lately.|We've had better days together.|I'd give them a little time.",
                    "Better from over here.|Long distance suits us.",
                    "Oh... maybe a solo today.|I need a little breathing room.|No duet just yet.",
                    "I can do without them today.|They can wait.|From here is close enough.",
                    "Maybe I'll hang back?|Do I have to go first?|I'll just... give them room."),
                PoolTopic.Nearby => Pick(
                    "Do you think they need anything?|Have you said hello to them yet?",
                    "Couldn't tell you what they're thinking.|We haven't got much to say.|They're hard to read.",
                    "Think they'd like a song?|Oh! Shall we wave?|I'd love to hear them sing.",
                    "What about them?|You'll have to ask them.|Haven't made up my mind.",
                    "Do you think they saw me?|I could introduce myself! Again!|Do they need a hand?"),
                PoolTopic.Threw => Pick(
                    "Yes, that was me getting carried away.|I thought a little splash might help.",
                    "Barely flicked a wing.|Gave them a little rinse.",
                    "I gave them a splashy little intro!|Did you see how high it went?",
                    "Who else would it be?|Yeah, I got them.",
                    "I did it! Can I go again?|My splash! Was it big enough?"),
                PoolTopic.Hit => Pick(
                    "Well, they got me fair and square.|That was rather good fun, actually.",
                    "Rain. From the side.|They got me pretty good.",
                    "Right on the beat! Again!|Oh! A whole wave for me!",
                    "I'll give them points for aim.|That one made me smile.",
                    "I caught it! With my face!|They got me!"),
                PoolTopic.TooMuch => Pick(
                    "I overdid that splash.|I should have asked them first.",
                    "Should've kept that one to myself.|I'll lay off the splashing.",
                    "Oh no. I went too big!|I splashed too hard, didn't I?",
                    "I'll quit splashing.|They didn't care for it.",
                    "Too much? Oh. Too much.|I thought they'd like a splash!"),
                PoolTopic.Stung => Pick(
                    "Quite enough splashing, thank you.|Let's keep the water down.",
                    "Didn't order rain.|Could've skipped the shower.",
                    "Right in my face! Oh!|Please, no encore of that!",
                    "Was that necessary?|Water belongs over there.",
                    "Can we skip that next time?|I wasn't ready for that!"),
                PoolTopic.Spilled => Pick(
                    "I owe them a towel and an apology.|I tipped the whole thing over them.",
                    "I poured it on the wrong end.|Slipped right out of my wings.",
                    "Oh! I poured it all over them!|I dropped it! Are they all right?",
                    "I'll get them a cloth.|I spilled their drink on them.",
                    "I dropped it! I'll get towels!|I spilled it! Are they mad?"),
                PoolTopic.Soaked => Pick(
                    "It went all the way down my back.|I could have done without the bottle.",
                    "Went straight through my feathers.|I caught the whole bottle.",
                    "I got a whole mouthful!|Even my toes got a drink!",
                    "I usually serve that in a glass.|Got some in my ear.",
                    "It got in my eyes! Both of them!|Was I supposed to catch that?"),
                PoolTopic.Picture => Pick(
                    "Look at us, dear.|Leave it there a little longer.",
                    "Huh. I'd keep it.|Got my good side.",
                    "Can we take another?|Oh, I want that one!",
                    "That one can stay.|Hang it over the bar.",
                    "Look! There I am!|Can I show everybody?"),
                PoolTopic.ShyPicture => Pick(
                    "Could we turn it over, dear?|I'd sooner see the other one.",
                    "Can we skip that one?|Yeah, I've seen it.",
                    "Oh, don't show that one!|Please, can we try again?",
                    "Turn it round.|Take it down a minute.",
                    "Did everybody see that?|Can I hide behind you?"),
                PoolTopic.Bottle => Pick(
                    "Would you kindly get this off my head?|Could somebody please take this bottle?",
                    "Bottle's getting heavy.|A little help up top?",
                    "How do I bow with this on?|Is it sitting straight?",
                    "Get this bottle off me.|You can take the bottle back.",
                    "Do I take it off myself?|If I move, will it fall?"),
                PoolTopic.Woke => Pick(
                    "I didn't mean to reach the lounger.|I did splash them, didn't I?",
                    "Didn't think it'd reach that far.|That one's on me.",
                    "All the way to the lounger!|I didn't mean to startle them!",
                    "That was my splash.|I got them pretty good.",
                    "I splashed them! Are they okay?|I didn't mean to get them wet!"),
                PoolTopic.Woken => Pick(
                    "That went right over the lounger.|I didn't expect a shower on the lounger.",
                    "So much for the dry side.|That's quite a reach.",
                    "Oh! Right down my neck!|I nearly jumped out of my skin!",
                    "I thought the lounger was safe.|I felt that one.",
                    "I jumped! Did anybody see?|How did it reach me?"),
                PoolTopic.Towel => Pick(
                    "Thank you, one should be quite enough.|Would you pass me a small one?",
                    "Only if it's dry.|One my size?",
                    "Yes! Something soft, please!|Oh, wrap me right up!",
                    "Clean one, please.|Make it a big one.",
                    "Yes! Do I bring it back here?|Please! I'll wash it afterwards!"),
                PoolTopic.Landed => Pick(
                    "A little warning would be lovely next time.|Thank you, I can manage from here.",
                    "Could've taxied a little longer.|Do I tip the pilot?",
                    "Oh! What an entrance!|I came down on the downbeat!",
                    "Was carrying me necessary?|I can get around myself.",
                    "Did I land right?|Can we do that again? Slower?"),
                PoolTopic.Visitor => Pick(
                    "I do hope they felt welcome.|There's always room for one more.",
                    "Looks like I ordered company.|They dropped in.",
                    "Oh! A surprise entrance!|Did you see them fly in?",
                    "Do we take walk-ins now?|That's one way to arrive.",
                    "Should I have stood up?|Was I meant to catch them?"),
                PoolTopic.Left => Pick(
                    "I couldn't say yes this time.|It wasn't a good time for us.",
                    "Took a rain check.|I needed the elbow room.",
                    "I couldn't quite face them.|A little solo time, please.",
                    "I said no.|I'm allowed some room.",
                    "I needed a second! Or ten!|Was it rude to say no?"),
                PoolTopic.Rejected => Pick(
                    "Let's respect their space.|Let's give them a little time.",
                    "Message received.|Solo it is.",
                    "Oh... they wanted space.|No duet this time.",
                    "I'll leave them alone.|I can take a hint.",
                    "Did I come too close?|I'll try again later. Maybe?"),
                PoolTopic.Truce => Pick(
                    "That went better this time.|I'm glad we had a word together.",
                    "Thawing out.|We managed a chat.",
                    "I'm so glad we talked!|Oh, that felt so much better!",
                    "At least we talked.|I missed talking to them.",
                    "We talked! That went better, right?|I think we're getting there!"),
                PoolTopic.Busy => Pick(
                    "One moment, please.|Let me finish here.",
                    "I'm in the middle of something.|Hold that thought.",
                    "Oh! Give me a beat!|Just a breath, please!",
                    "Wait your turn.|Do I look free?",
                    "Wait! One thing at a time!|Can I finish this first?"),
                PoolTopic.Cross => Pick(
                    "I'd rather leave that for another day.|I'm rather out of sorts, dear.",
                    "Closed for weather.|Try another bird.",
                    "Oh... I can't right now.|I need a quiet bar.",
                    "Read the room.|Try me later.",
                    "Can we pause? Please?|I can't do this bit yet!"),
                PoolTopic.Sleep => Pick(
                    "I'm rather tired, could we talk later?|Give me a moment to catch my breath.",
                    "My wings are tired.|Too tired to talk.",
                    "I think I'm all sung out.|Can we talk tomorrow? I'm worn out!",
                    "I'm beat.|I'm running out of steam.",
                    "Can I rest a bit?|I'm tired. Is that okay?"),
                PoolTopic.Drink => Pick(
                    "I thought it was my turn, dear.|I should have ordered two for us.",
                    "I had a hand on it.|I was getting fond of that drink.",
                    "Oh, but I wanted that one!|We could have shared!",
                    "I had dibs.|I wanted one for once.",
                    "Was that mine? I thought it was!|Should I have asked for two straws?"),
                PoolTopic.Rival => Pick(
                    "I'd have been happy to share.|I thought they'd saved it for me.",
                    "I wanted that last sip.|I got a little grabby.",
                    "I got it! Want a sip?|It looked so good!",
                    "I was thirsty too.|My turn to drink one.",
                    "I only wanted a sip!|Should I have let go?"),
                PoolTopic.Serve => Pick(
                    "I sent it straight back to them.|I hope they'll play with me again.",
                    "I could play all day.|I put a little spin on it.",
                    "Did you see that bounce?|Oh, can we play another round?",
                    "I thought they'd catch it.|That's enough exercise for me.",
                    "Did you see me hit it?|I got it over! I did!"),
                PoolTopic.Catch => Pick(
                    "I believe that was meant for me.|They gave me quite a workout.",
                    "I play better with my head.|I saw that one coming.",
                    "Oh! I wasn't ready for that one!|Oh my gosh! What a serve!",
                    "Nearly took my head off.|Easy on the next serve.",
                    "Am I allowed to use my head?|Did I do it right?"),
                PoolTopic.Party => Pick(
                    "I was glad everybody joined in.|I didn't think we'd get all five!",
                    "That was a lot of ball.|Hard to miss that one.",
                    "We all bounced together!|Can we do that for my birthday?",
                    "Who brought that enormous ball?|Even I got dragged into it.",
                    "I got to play with everybody!|Was I bouncing high enough?"),
                _ => Pick(
                    "Hands to yourself, please.|That's quite enough tapping.",
                    "Doorbell works.|Found me yet?",
                    "Oh! Please stop tapping!|I'm not a drum!",
                    "Poke the ice instead.|Keep your fingers.",
                    "I felt it the first time!|Please stop! I'm jumpy enough!")
            }).Split('|');
        }
    }
}
