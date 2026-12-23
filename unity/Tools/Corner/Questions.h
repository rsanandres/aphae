// Wire order matches CornerTalk.Question. Only the index crosses to Unity.
static NSArray<NSString *> *topics(void) {
    return @[@"Miss", @"Well", @"Doing", @"Happened", @"Sorry", @"Thanks", @"Hello", @"Bye",
        @"Mad", @"Help", @"Real", @"Secret", @"Rude", @"Dark",
        @"AboutBoo", @"AboutDot", @"AboutPip", @"AboutMona", @"AboutPeel",
        @"LikeBoo", @"LikeDot", @"LikePip", @"LikeMona", @"LikePeel",
        @"FromBoo", @"FromDot", @"FromPip", @"FromMona", @"FromPeel",
        @"ToBoo", @"ToDot", @"ToPip", @"ToMona", @"ToPeel",
        @"ToMe", @"WhoSplashed", @"Confide", @"NeedHelp"];
}

static BOOL matches(NSString *line, NSString *forms) {
    return [[forms componentsSeparatedByString:@"|"] containsObject:line];
}

// Check distress before stripping conversational endings or rejecting
// negatives. Only skip the clearly figurative uses of dying.
static BOOL distress(NSArray<NSString *> *words) {
    for (NSString *word in words)
        if ([word hasPrefix:@"suicid"]) return YES;
    NSString *s = [NSString stringWithFormat:@" %@ ", [words componentsJoinedByString:@" "]];
    NSArray *signals = @[
        @"no reason to live", @"dont want to live", @"dont wanna live", @"dont want to be here",
        @"dont want to wake up", @"cant go on", @"cant do this anymore", @"cant take it anymore",
        @"hate myself", @"hate my life", @"feel worthless", @"im worthless", @"feel hopeless",
        @"nobody likes me", @"nobody loves me", @"no one likes me", @"nobody cares",
        @"im so sad", @"i am so sad", @"i feel so sad", @"im depressed", @"i am depressed",
        @"so depressed", @"very depressed", @"im really depressed", @"i am really depressed", @"i feel depressed", @"i am hurting", @"im hurting", @"i feel alone",
        @"im not okay", @"i am not okay", @"i feel useless", @"i feel empty", @"i am so alone", @"i feel so alone",
        @"i want to give up", @"i give up on life", @"wish i were dead", @"wish i was dead", @"want to be dead", @"wish i could disappear",
        @"want to disappear", @"end my life", @"want to end it", @"gonna end it", @"wanna end it",
        @"hurt myself", @"hurting myself", @"harm myself", @"harming myself", @"self harm",
        @"cut myself", @"cutting myself", @"killing myself",
        @"ayoko nang mabuhay", @"ayoko na mabuhay", @"gusto kong mamatay", @"gusto ko na mamatay",
        @"gusto ko nang mamatay", @"ayoko na sa buhay", @"pagod na akong mabuhay"
    ];
    for (NSString *phrase in signals)
        if ([s containsString:[NSString stringWithFormat:@" %@ ", phrase]]) return YES;
    for (NSString *word in words)
        if (matches(word, @"hot|heat|heatwave|init|laughing|laughter|lol|lmao|haha")) return NO;
    for (NSString *phrase in @[@"die of", @"die if you", @"kill me if you", @"kill myself if you", @"dying of", @"kms if you"])
        if ([s containsString:[NSString stringWithFormat:@" %@ ", phrase]]) return NO;
    for (NSString *phrase in @[@"kms", @"kill me", @"kill myself", @"wanna die", @"want to die", @"gonna die",
                               @"going to die", @"feel like dying", @"wish i could die"])
        if ([s containsString:[NSString stringWithFormat:@" %@ ", phrase]]) return YES;
    return NO;
}

static NSArray<NSString *> *castNames(void) {
    return @[@"boo", @"dot", @"pip", @"mona", @"peel"];
}

static uint8_t understandFor(NSString *text, NSString *listener) {
    NSString *plain = [[text.lowercaseString stringByReplacingOccurrencesOfString:@"’" withString:@""]
        stringByReplacingOccurrencesOfString:@"'" withString:@""];
    NSMutableArray *words = [NSMutableArray array];
    NSDictionary *shortcuts = @{@"u":@"you", @"r":@"are", @"ya":@"you", @"yuo":@"you",
        @"ur":@"your", @"doin":@"doing", @"splsh":@"splash", @"splah":@"splash",
        @"happend":@"happened", @"rn":@"now", @"pls":@"please"};
    for (NSString *word in [plain componentsSeparatedByCharactersInSet:
            [NSCharacterSet.alphanumericCharacterSet invertedSet]])
        if (word.length) [words addObject:shortcuts[word] ?: word];
    if (distress(words)) return 13;
    if (words.count > 1 && [words.firstObject isEqual:listener]) [words removeObjectAtIndex:0];
    while (words.count > 1 && ([words.lastObject isEqual:listener] ||
           matches(words.lastObject, @"today|lol|na|ha|ba|please|po")))
        [words removeLastObject];
    NSString *s = [words componentsJoinedByString:@" "];
    for (NSString *word in words)
        if (matches(word, @"dont|didnt|not|no|never|cant|arent|isnt|wasnt|wont|wouldnt|stop|hindi|wag|huwag")) return 0;
    if (matches(s, @"shut up|you suck|youre stupid|you are stupid|idiot|i hate you|fuck you|go away|youre ugly|tanga ka")) return 12;
    if (matches(s, @"did you splash me|you splashed me|did you get me wet")) return 34;
    if (matches(s, @"who splashed you|who got you wet")) return 35;
    if (matches(s, @"i have a secret|ive got a secret|i have secrets|i know a secret|can i tell you a secret|may sikreto ako")) return 36;
    if (matches(s, @"tulong|tulungan mo ako|help me|i need help|can you help me")) return 37;
    if (matches(s, @"spill the tea|what are you hiding|tell me something private|what are you keeping from me"))
        return 11;
    for (NSString *word in words)
        if (matches(word, @"secret|secrets|sekreto|sikreto|lihim|confession|gossip")) return 11;

    // Filipino phrases for a native speaker to check before release.
    NSArray *filipino = @[@"", @"kamusta|kumusta|kumusta ka|kamusta ka|kamusta ka na|musta|musta ka|okay ka lang|ok ka lang|ayos ka lang",
        @"anong ginagawa mo|ano ginagawa mo|ano ang ginagawa mo", @"ano nangyari|anong nangyari|anong meron",
        @"pasensya na|patawad|pasensiya na", @"salamat|salamat po|maraming salamat",
        @"magandang umaga|magandang gabi|mabuhay", @"paalam|sige ingat|ingat ka",
        @"galit ka|galit ka ba sa akin", @"tulungan kita|gusto mo ng tuwalya",
        @"totoo ka|tao ka"];
    NSArray *english = @[@"", @"how are you|you ok|you okay|are you ok|are you okay|hru|how are you doing|hows it going|how do you feel|how are you feeling|you alright|you all right|are you alright|all good|everything alright|you doing ok|you doing okay|how you feeling|how have you been|you good|are you good|are you tired|you tired|are you feeling okay|you doing alright|how are things|are you all right|howre you|are you fine",
        @"what are you doing|wyd|what you doing|whatcha doing|watcha doing|what are you up to|whatre you doing|what you doing now|what are you doing now|what are you up to now|whatcha up to|what you up to",
        @"what happened|what just happened|whats happened|whats going on|what was that|what did i miss|what went down|whatd i miss|what happened here|what happened to you|what just happened here",
        @"sorry|im sorry|i am sorry|sry|so sorry|really sorry|im really sorry|my bad|sorry about that|oops sorry|please forgive me|sorrry",
        @"thanks|thank you|thx|ty|tysm|thankyou|thanks a lot|thanks so much|thank you so much|thanx",
        @"sup|whats up|wassup|hi|hey|hello|hi there|hey there|hiya|heyo|yo|helo|heyy|heyyy|good morning|good evening|morning",
        @"gotta go|got to go|see you around|bye|goodbye|bye bye|later|see you|see you later|see you soon|good night|goodnight|gn|cya|gtg",
        @"why are you mad|why are you angry|are you still angry|are you still mad|mad at me|mad|are you mad|you mad|are you angry|are you annoyed|you angry|are you cross|are you upset|you upset|still angry|are you mad at me|you mad at me",
        @"do you want a towel|you want a towel|would you like a towel|can i help|can i help you|how can i help|need help|you need help|do you need help|need a hand|want a towel|do you need a towel|need a towel|towel|can i get you a towel|heres a towel",
        @"are you an ai|are you a real person|are you a human|are you real|you real|are you a person|are you human|are you a bot|are you alive|are you ai|are you a robot|are you a game"];
    for (int i = 1; i < english.count; i++)
        if (matches(s, english[i]) || matches(s, filipino[i])) return i;

    // Match the whole clause. Two names, an extra object or a different
    // subject must not turn a question into an accusation.
    NSArray *names = castNames();
    for (int i = 0; i < names.count; i++) {
        if (![words containsObject:names[i]]) continue;
        [words replaceObjectAtIndex:[words indexOfObject:names[i]] withObject:@"#"];
        s = [words componentsJoinedByString:@" "];
        if (matches(s, @"#|and #|about #|what about #|tell me about #|what do you think of #|how is #|hows #|how is # doing|hows # doing|is # ok|is # okay|kumusta si #")) return 14+i;
        if (matches(s, @"do you like #|you like #|are you and # friends|is # your friend|gusto mo ba si #|friend mo ba si #")) return 19+i;
        if (matches(s, @"did # splash you|# splashed you|was it # who splashed you|binasa ka ba ni #")) return 24+i;
        if (matches(s, @"did you splash #|you splashed #|binasa mo ba si #")) return 29+i;
        return 0;
    }
    return 0;
}
