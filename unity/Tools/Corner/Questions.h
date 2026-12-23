// Wire order matches CornerTalk.Question. Only the index crosses to Unity.
static NSArray<NSString *> *topics(void) {
    return @[@"Miss", @"Well", @"Doing", @"Happened", @"Sorry", @"Thanks", @"Hello", @"Bye",
        @"Mad", @"Help", @"Real", @"Secret", @"Rude", @"Dark",
        @"AboutBoo", @"AboutDot", @"AboutPip", @"AboutMona", @"AboutPeel",
        @"LikeBoo", @"LikeDot", @"LikePip", @"LikeMona", @"LikePeel",
        @"FromBoo", @"FromDot", @"FromPip", @"FromMona", @"FromPeel",
        @"ToBoo", @"ToDot", @"ToPip", @"ToMona", @"ToPeel",
        @"ToMe", @"WhoSplashed", @"Confide", @"NeedHelp", @"WhoGotWet", @"Low"];
}

static BOOL matches(NSString *line, NSString *forms) {
    return [[forms componentsSeparatedByString:@"|"] containsObject:line];
}

// Treat explicit distress first. Only use the broader safety net when a
// question went unmatched (so “are you alive?” still has a real answer).
static BOOL distress(NSArray<NSString *> *words, BOOL unmatched) {
    NSString *s = [NSString stringWithFormat:@" %@ ", [words componentsJoinedByString:@" "]];
    for (NSString *word in words)
        if ([word hasPrefix:@"suicid"]) return YES;
    for (NSString *phrase in @[@"kill myself", @"hurt myself", @"harm myself", @"cut myself",
                              @"cutting myself", @"ending it", @"hates me", @"no point"])
        if ([s containsString:[NSString stringWithFormat:@" %@ ", phrase]]) return YES;
    for (NSString *word in words)
        if (matches(word, @"hot|heat|heatwave|init|laughing|laughter")) return NO;
    for (NSString *phrase in @[@"die of", @"die if", @"kill me if you", @"dying of", @"kms if you",
                              @"kill for", @"cutting onions", @"cant go on this ride", @"my plant died"])
        if ([s containsString:[NSString stringWithFormat:@" %@ ", phrase]]) return NO;
    if (unmatched) {
        for (NSString *word in words)
            if (matches(word, @"die|died|kill|living|alive|exist|cutting|dead|dying|pills|killing|unalive")) return YES;
        return NO;
    }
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
    for (NSString *phrase in @[@"kms", @"kill me", @"kill myself", @"wanna die", @"want to die", @"gonna die",
                               @"going to die", @"feel like dying", @"wish i could die"])
        if ([s containsString:[NSString stringWithFormat:@" %@ ", phrase]]) return YES;
    return NO;
}

static NSArray<NSString *> *castNames(void) {
    return @[@"boo", @"dot", @"pip", @"mona", @"peel"];
}

// One omitted, added, replaced or transposed letter, in a single word.
// A known word or cast name must never be reinterpreted as another word.
static BOOL nearWord(NSString *a, NSString *b) {
    if (b.length < 4 || a.length < 3 || [castNames() containsObject:a]) return NO;
    if (a.length > b.length + 1 || b.length > a.length + 1) return NO;
    if (a.length < b.length) { NSString *tmp = a; a = b; b = tmp; }
    NSUInteger i = 0;
    while (i < b.length && [a characterAtIndex:i] == [b characterAtIndex:i]) i++;
    if (a.length != b.length) return [[a substringFromIndex:i+1] isEqual:[b substringFromIndex:i]];
    if (i == a.length) return NO;
    if ([[a substringFromIndex:i+1] isEqual:[b substringFromIndex:i+1]]) return YES;
    return i+1 < a.length && [a characterAtIndex:i] == [b characterAtIndex:i+1] &&
        [a characterAtIndex:i+1] == [b characterAtIndex:i] &&
        [[a substringFromIndex:i+2] isEqual:[b substringFromIndex:i+2]];
}

static BOOL nearClause(NSArray *words, NSString *forms, NSSet *known) {
    for (NSString *form in [forms componentsSeparatedByString:@"|"]) {
        NSArray *pattern = [form componentsSeparatedByString:@" "];
        if (pattern.count != words.count) continue;
        int edits = 0;
        for (NSUInteger i = 0; i < words.count; i++) {
            if ([words[i] isEqual:pattern[i]]) continue;
            if (++edits > 1 || [known containsObject:words[i]] || !nearWord(words[i],pattern[i])) {
                edits = 2;
                break;
            }
        }
        if (edits == 1) return YES;
    }
    return NO;
}

static uint8_t clause(NSArray<NSString *> *words, BOOL fuzzy) {
    NSString *s = [words componentsJoinedByString:@" "];
    for (NSString *word in words)
        if (matches(word, @"dont|didnt|not|no|never|cant|arent|isnt|wasnt|wont|wouldnt|stop|hindi|wag|huwag")) return 0;
    if (matches(s, @"shut up|you suck|youre stupid|you are stupid|idiot|i hate you|fuck you|go away|youre ugly|tanga ka")) return 12;
    if (matches(s, @"did you splash me|you splashed me|did you get me wet")) return 34;
    if (matches(s, @"who splashed|who splashed you")) return 35;
    if ([s isEqual:@"who got you wet"]) return 38;
    if (matches(s, @"i have a secret|ive got a secret|i have secrets|i know a secret|can i tell you a secret|may sikreto ako")) return 36;
    if (matches(s, @"tulong|tulungan mo ako|help me|i need help|can you help me")) return 37;
    if (matches(s, @"spill the tea|what are you hiding|tell me something private|what are you keeping from me"))
        return 11;
    for (NSString *word in words)
        if (matches(word, @"secret|secrets|sekreto|sikreto|lihim|confession|gossip")) return 11;

    // Filipino phrases for a native speaker to check before release.
    NSArray *filipino = @[@"", @"kamusta|kumusta|kumusta ka|kamusta ka|kamusta ka na|musta|musta ka|okay ka lang|ok ka lang|ayos ka lang",
        @"anong ginagawa mo|ano ginagawa mo|ano ang ginagawa mo", @"ano nangyari|anong nangyari|anong meron",
        @"pasensya|pasensiya|patawad", @"salamat|salamat po|maraming salamat",
        @"magandang umaga|magandang gabi|mabuhay", @"paalam|sige ingat|ingat ka|ingat",
        @"galit ka|galit ka ba sa akin", @"tulungan kita|gusto mo ng tuwalya",
        @"totoo ka|tao ka"];
    NSArray *english = @[@"", @"feeling better|how you doing|how are you|you ok|you okay|are you ok|are you okay|hru|how are you doing|hows it going|how do you feel|how are you feeling|you alright|you all right|are you alright|all good|everything alright|you doing ok|you doing okay|how you feeling|how have you been|you good|are you good|are you tired|you tired|are you feeling okay|you doing alright|how are things|are you all right|howre you|are you fine",
        @"what are you doing|wyd|what you doing|whatcha doing|watcha doing|what are you up to|whatre you doing|what you doing now|what are you doing now|what are you up to now|whatcha up to|what you up to",
        @"what happened|what just happened|whats happened|whats going on|what was that|what did i miss|what went down|whatd i miss|what happened here|what happened to you|what just happened here",
        @"sorry|im sorry|i am sorry|sry|so sorry|really sorry|im really sorry|my bad|sorry about that|oops sorry|please forgive me|sorrry",
        @"thanks|thank you|thnx|thx|ty|tysm|thankyou|thanks a lot|thanks so much|thank you so much|thanx",
        @"hello there|sup|whats up|wassup|hi|hey|hello|hi there|hey there|hiya|heyo|yo|helo|heyy|heyyy|good morning|good evening|morning",
        @"see you tomorrow|gotta go|got to go|see you around|bye|goodbye|bye bye|later|see you|see you later|see you soon|good night|goodnight|gn|cya|gtg",
        @"are you angry with me|why are you mad|why are you angry|are you still angry|are you still mad|mad at me|mad|are you mad|you mad|are you angry|are you annoyed|you angry|are you cross|are you upset|you upset|still angry|are you mad at me|you mad at me",
        @"do you need anything|can i get you anything|do you want a towel|you want a towel|would you like a towel|can i help|can i help you|how can i help|need help|you need help|do you need help|need a hand|want a towel|do you need a towel|need a towel|towel|can i get you a towel|heres a towel",
        @"are you an ai|are you a real person|are you a human|are you real|you real|are you a person|are you human|are you a bot|are you alive|are you ai|are you a robot|are you a game"];
    for (int i = 1; i < english.count; i++)
        if (matches(s, english[i]) || matches(s, filipino[i])) return i;

    NSArray *named = @[
        @"#|and #|about #|what about #|tell me about #|what do you think of #|how is #|hows #|how is # doing|hows # doing|is # ok|is # okay|kumusta si #",
        @"do you like #|you like #|are you and # friends|is # your friend|gusto mo ba si #|friend mo ba si #",
        @"did # splash you|# splashed you|was it # who splashed you|binasa ka ba ni #",
        @"did you splash #|you splashed #|binasa mo ba si #"
    ];
    NSMutableArray *pattern = words.mutableCopy;
    NSInteger person = -1;
    for (NSUInteger i = 0; i < words.count; i++) {
        NSUInteger index = [castNames() indexOfObject:words[i]];
        if (index == NSNotFound) continue;
        if (person >= 0) return 0;
        person = index;
        pattern[i] = @"#";
    }
    if (person >= 0) {
        NSString *withName = [pattern componentsJoinedByString:@" "];
        for (int j = 0; j < named.count; j++)
            if (matches(withName, named[j])) return 14 + 5*j + person;
    }
    if (!fuzzy) return 0;

    static NSMutableSet *known;
    static dispatch_once_t once;
    dispatch_once(&once, ^{
        known = [NSMutableSet setWithArray:@[@"live", @"love", @"hate", @"life", @"die", @"kill", @"dead",
            @"fight", @"water", @"late", @"worry", @"hell"]];
        for (NSArray *list in @[english,filipino,named])
            for (NSString *forms in list)
                [known addObjectsFromArray:[forms componentsSeparatedByCharactersInSet:
                    [NSCharacterSet characterSetWithCharactersInString:@" |"]]];
    });
    uint8_t answer = 0;
    for (int j = person < 0 ? 1 : 0; j < (person < 0 ? english.count : named.count); j++) {
        BOOL possible = person >= 0 ? nearClause(pattern, named[j], known) :
            nearClause(words, english[j], known) || nearClause(words, filipino[j], known);
        if (!possible) continue;
        if (answer) return 0; // two topics within one edit
        answer = person < 0 ? j : 14 + 5*j + person;
    }
    return answer;
}

// Whole clauses only. Even one fuzzy edit would turn "lovely" into "lonely".
// Keep negated disclosures here, separate from the ordinary question filter.
static BOOL lowMood(NSString *line) {
    NSArray *lowForms = @[
        @"sad|im sad|i am sad|i feel sad|feeling sad|im feeling sad|i am feeling sad|i feel kinda sad",
        @"really sad|im really sad|i am really sad|i feel really sad|very sad|im very sad|kinda sad|im kinda sad|a bit sad|im a bit sad",
        @"lonely|im lonely|i am lonely|i feel lonely|feeling lonely|im feeling lonely|i am feeling lonely",
        @"really lonely|im really lonely|i am really lonely|i feel really lonely|very lonely|im very lonely|kinda lonely|im kinda lonely",
        @"i feel down|feeling down|im feeling down|i am feeling down|feelin down|im feelin down|i feel really down",
        @"i feel low|feeling low|im feeling low|i am feeling low|feeling blue|i feel blue|im feeling blue",
        @"bad day|rough day|hard day|awful day|terrible day|what a bad day|what a rough day|my day was awful|my day was bad",
        @"had a bad day|i had a bad day|ive had a bad day|having a bad day|im having a bad day|i am having a bad day",
        @"had a rough day|i had a rough day|ive had a rough day|having a rough day|im having a rough day|today was rough|today sucked|today was a bad day",
        @"not ok|not okay|im not ok|i am not ok|im not fine|i am not fine|im not alright|i am not alright|im not all right",
        @"i am not doing well|i am not doing great|not doing well|im not doing well|im not doing great|not feeling ok|not feeling okay|im not feeling okay|im not feeling ok|i dont feel ok|i dont feel okay",
        @"tired of everything|im tired of everything|i am tired of everything|tired of it all|im tired of it all|i am tired of it all|sick of everything|im sick of everything",
        @"im sad and lonely|im sad and alone|i feel sad and lonely|i feel awful|i feel terrible|i feel like crying|i want to cry|i wanna cry|im crying|i am crying|i feel miserable|im miserable",
        @"malungkot|malungkot ako talaga|malungkot po ako|malungkot ako|malungkot ako ngayon|malungkot ako sobra|sobrang malungkot ako|nalulungkot ako|nalulungkot",
        @"ang lungkot|ang lungkot lungkot ko|ang lungkot ko|ang lungkot ko ngayon|ang lungkot naman|lungkot|lungkot ko|sobrang lungkot ko",
        @"pagod na ako|pagod na q|pagod n ako|pagod na akoh|pagod na ko|pagod nako|pagod na pagod na ako|pagod na ako sa lahat|pagod na ko sa lahat",
        @"di ako okay|di ako ok|hindi ako ok|hindi ako okay|di ako ayos|hindi ako ayos",
        @"imsad|imlonely|sadd|saddd|im sadd|im saddd|im sda|im saadd|im saad|i feel sadd|im s ad|i m sad|iam sad|i sad|sad af",
        @"lonly|lonley|im lonly|im lonley|im lonlely|im lonelyy|i m lonely|iam lonely|i lonely|sooo lonely|i feel lonly|i feel lonley|feeling lonley",
        @"feeling dwn|feelin sad|feelin lonely|im feelin sad|im feelin lonely|feeling donw|im feeling dwn|im not okk|im notok|im not okey|im not okayy|im tired of evrything|malungkot aq|pagod na aq"
    ];
    for (NSString *forms in lowForms)
        if (matches(line, forms)) return YES;
    return NO;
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
    for (NSUInteger i = 1; i < words.count; i++)
        if ([words[i-1] isEqual:@"my"] && [words[i] isEqual:@"self"]) {
            words[i-1] = @"myself";
            [words removeObjectAtIndex:i];
        }
    if (distress(words, NO)) return 13;
    NSArray *original = words.copy;
    while (words.count > 1 && ([words.lastObject isEqual:listener] ||
           matches(words.lastObject, @"today|lol|na|ha|ba|please|po|tho")))
        [words removeLastObject];
    if (words.count > 1 && [words.firstObject isEqual:listener]) [words removeObjectAtIndex:0];
    uint8_t exact = clause(words, NO);
    if (exact) return exact;
    while (words.count > 1 && ([words.firstObject isEqual:listener] || [words.firstObject isEqual:@"hey"]))
        [words removeObjectAtIndex:0];
    if (words.count > 2 && [words.lastObject isEqual:@"that"] && [words[words.count-2] isEqual:@"for"])
        [words removeObjectsInRange:NSMakeRange(words.count-2, 2)];
    for (NSInteger i = words.count; i > 0; i--)
        if (matches(words[i-1], @"so|just|now|there|still|tho")) [words removeObjectAtIndex:i-1];
    uint8_t topic = clause(words, YES);
    if (topic) return topic;
    // Exempt only complete idioms, before removing any words like "lol".
    if (matches([original componentsJoinedByString:@" "], @"dead tired|im dead tired|i am dead tired|im dead lol|i am dead lol")) return 0;
    if (distress(original, YES)) return 13;
    if (!words.count) return 0;
    // "Boo sad?" may be asking about Boo, even when she is listening.
    if ([original.firstObject isEqual:listener] &&
        !matches(words.firstObject, @"i|im|ive")) return 0;
    if (words.count > 1 && matches(words.lastObject, @"tonight|again|anymore|lately"))
        [words removeLastObject];
    return lowMood([words componentsJoinedByString:@" "]) ? 39 : 0;
}
