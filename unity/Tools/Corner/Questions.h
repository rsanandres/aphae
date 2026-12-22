// Wire order matches CornerTalk.Question. Only the index crosses to Unity.
static NSArray<NSString *> *topics(void) {
    return @[@"Miss", @"Well", @"Doing", @"Happened", @"Sorry", @"Thanks", @"Hello", @"Bye",
        @"Mad", @"Help", @"Real", @"Secret", @"Rude", @"Dark",
        @"AboutBoo", @"AboutDot", @"AboutPip", @"AboutMona", @"AboutPeel",
        @"LikeBoo", @"LikeDot", @"LikePip", @"LikeMona", @"LikePeel",
        @"FromBoo", @"FromDot", @"FromPip", @"FromMona", @"FromPeel",
        @"ToBoo", @"ToDot", @"ToPip", @"ToMona", @"ToPeel"];
}

static BOOL matches(NSString *line, NSString *forms) {
    return [[forms componentsSeparatedByString:@"|"] containsObject:line];
}

static uint8_t understand(NSString *text) {
    NSString *plain = [[text.lowercaseString stringByReplacingOccurrencesOfString:@"’" withString:@""]
        stringByReplacingOccurrencesOfString:@"'" withString:@""];
    NSMutableArray *words = [NSMutableArray array];
    NSDictionary *shortcuts = @{@"u":@"you", @"r":@"are", @"ya":@"you", @"yuo":@"you",
        @"ur":@"your", @"doin":@"doing", @"splsh":@"splash", @"splah":@"splash",
        @"happend":@"happened", @"rn":@"now", @"pls":@"please"};
    for (NSString *word in [plain componentsSeparatedByCharactersInSet:
            [NSCharacterSet.alphanumericCharacterSet invertedSet]])
        if (word.length) [words addObject:shortcuts[word] ?: word];
    NSString *s = [words componentsJoinedByString:@" "];
    NSString *padded = [NSString stringWithFormat:@" %@ ",s];
    for (NSString *phrase in [@"i hate myself|i wanna die|i want to die|i wish i were dead|i wish i was dead|i want to end it all|i want to end it|i want to disappear forever|i dont wanna live|im going to die|i feel like dying|i wanna hurt myself|i want to kms|i wanna kms|im going to kms|i want to be dead|i feel worthless|i cant go on|i dont want to live|i dont want to be here|im suicidal|kill myself|hurt myself|harm myself|end my life|i want to disappear|i feel hopeless|ayoko nang mabuhay|gusto kong mamatay" componentsSeparatedByString:@"|"])
        if ([padded containsString:[NSString stringWithFormat:@" %@ ",phrase]]) return 13;
    for (NSString *word in words)
        if (matches(word, @"dont|didnt|not|no|never|cant|arent|isnt|wasnt|wont|wouldnt|stop|hindi|wag|huwag")) return 0;
    if (matches(s, @"shut up|you suck|youre stupid|you are stupid|idiot|i hate you|fuck you|go away|youre ugly|tanga ka")) return 12;
    if (matches(s, @"spill the tea|what are you hiding|tell me something private|what are you keeping from me"))
        return 11;
    for (NSString *word in words)
        if (matches(word, @"secret|secrets|sekreto|sikreto|lihim|confession|gossip")) return 11;

    // Filipino phrases for a native speaker to check before release.
    NSArray *filipino = @[@"", @"kumusta|kumusta ka|kamusta ka|kamusta ka na|musta|musta ka|okay ka lang|ok ka lang ba|ayos ka lang ba",
        @"anong ginagawa mo|ano ginagawa mo|ano ang ginagawa mo", @"ano nangyari|anong nangyari|anong meron",
        @"pasensya na|patawad|pasensiya na", @"salamat|salamat po|maraming salamat",
        @"magandang umaga|magandang gabi|mabuhay", @"paalam|sige ingat|ingat ka",
        @"galit ka ba|galit ka ba sa akin", @"tulong|tulungan kita|gusto mo ng tuwalya",
        @"totoo ka ba|tao ka ba"];
    NSArray *english = @[@"", @"how are you|you ok|you okay|are you ok|are you okay|hru|how are you doing|hows it going|how do you feel|how are you feeling|you alright|you all right|are you alright|all good|everything alright|you doing ok|you doing okay|how you feeling|how have you been",
        @"what are you doing|wyd|what you doing|whatcha doing|watcha doing|what are you up to|whatre you doing|what you doing now|whats up|sup",
        @"what happened|what just happened|whats happened|whats going on|what was that|what did i miss|what went down",
        @"sorry|im sorry|i am sorry|sry|so sorry|really sorry|im really sorry|my bad|sorry about that|oops sorry|please forgive me|sorrry",
        @"thanks|thank you|thx|ty|tysm|thankyou|thanks a lot|thanks so much|thank you so much|thanx",
        @"hi|hey|hello|hi there|hey there|hiya|heyo|yo|helo|heyy|heyyy|good morning|good evening|morning",
        @"bye|goodbye|bye bye|later|see you|see you later|see you soon|good night|goodnight|gn|cya|gtg",
        @"mad|are you mad|you mad|are you angry|are you annoyed|you angry|are you cross|are you upset|you upset|still angry|are you mad at me|you mad at me",
        @"can i help|can i help you|how can i help|need help|you need help|do you need help|need a hand|want a towel|do you need a towel|need a towel|towel|can i get you a towel|heres a towel",
        @"are you real|you real|are you a person|are you human|are you a bot|are you alive|are you ai|are you a robot|are you a game"];
    for (int i = 1; i < english.count; i++)
        if (matches(s, english[i]) || matches(s, filipino[i])) return i;

    // Match the whole clause. Two names, an extra object or a different
    // subject must not turn a question into an accusation.
    NSArray *names = @[@"boo", @"dot", @"pip", @"mona", @"peel"];
    for (int i = 0; i < names.count; i++) {
        if (![words containsObject:names[i]]) continue;
        [words replaceObjectAtIndex:[words indexOfObject:names[i]] withObject:@"#"];
        s = [words componentsJoinedByString:@" "];
        if (matches(s, @"#|and #|about #|what about #|tell me about #|what do you think of #|how is #|hows #|how is # doing|hows # doing|is # ok|is # okay|kumusta si #")) return 14+i;
        if (matches(s, @"do you like #|you like #|are you and # friends|is # your friend|gusto mo ba si #")) return 19+i;
        if (matches(s, @"did # splash you|# splashed you|was it # who splashed you|binasa ka ba ni #")) return 24+i;
        if (matches(s, @"did you splash #|you splashed #|binasa mo ba si #")) return 29+i;
        return 0;
    }
    return 0;
}
