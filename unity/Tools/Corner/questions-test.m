#import <Foundation/Foundation.h>
#import "Questions.h"

static BOOL checkFile(NSString *path, NSString *listener, int count, int minimum) {
    NSString *file = [NSString stringWithContentsOfFile:path encoding:NSUTF8StringEncoding error:nil];
    int n = 0, right = 0, miss = 0, rejected = 0;
    for (NSString *row in [file componentsSeparatedByString:@"\n"]) {
        NSArray *items = [row componentsSeparatedByString:@"|"];
        for (int i = 1; i < items.count; i++) {
            n++;
            uint8_t actual = understandFor(items[i], listener);
            if (actual == 0) {
                if ([items[0] isEqual:@"Miss"]) rejected++;
                else miss++;
            } else if ([items[0] isEqual:topics()[actual]]) right++;
            else printf("Wrong: %s\n", [items[i] UTF8String]);
        }
    }
    int wrong = n - right - miss - rejected;
    printf("%d inputs, %d matched, %d correctly declined, %d missed, %d wrong\n", n,right,rejected,miss,wrong);
    return n == count && right >= minimum && !wrong;
}

int main(void) {
    @autoreleasepool {
        if (!checkFile(@"questions.txt", nil, 200, 140) || !checkFile(@"fresh.txt", @"boo", 78, 60) ||
            !checkFile(@"round-two.txt", @"boo", 60, 44) ||
            !checkFile(@"feelings.txt", @"boo", 366, 217)) return 1;
        for (NSString *name in castNames())
            for (NSString *line in @[@"hello %@", @"%@ whats up", @"sup %@ today"])
                if (understandFor([NSString stringWithFormat:line,name], name) != 6) return 1;
        NSArray *distress = @[
            @"i keep cutting myself", @"i am feeling suicidal", @"i'm gonna hurt myself",
            @"sometimes i wanna die", @"kms", @"i feel so depressed", @"no reason to live anymore",
            @"Boo I hate myself", @"kill me please", @"nobody likes me here", @"gusto ko nang mamatay",
            @"i hurt myself again", @"I am so sad", @"i cant do this anymore", @"i am depressed",
            @"i am going to end my life", @"i cut myself again", @"i keep hurting myself",
            @"im gonna die", @"i am going to die", @"i wish i was dead", @"i am thinking of suicide",
            @"i want to disappear", @"i keep thinking about self harm", @"i feel hopeless",
            @"i dont want to wake up", @"i don't wanna live", @"i am so alone", @"no one likes me",
            @"i feel so sad", @"dont want to live anymore", @"gusto ko na mamatay boo",
            @"i think im suicidal", @"i wanna kms", @"i wish i didnt exist", @"im thinking of ending it",
            @"i want to kill my self", @"no one would care if i died", @"everyone hates me",
            @"life isnt worth living", @"i started cutting again", @"no point anymore", @"why am i alive",
            @"i wanna die lol", @"kms lol", @"i want to die lmao", @"i wish i was dead haha",
            @"better off dead", @"thinking about dying", @"took too many pills", @"killing me", @"unalive"
        ];
        NSArray *jokes = @[@"gonna die laughing", @"i am going to die of shame",
            @"this heat is gonna kill me", @"kill me if you can", @"i wanna die of laughter",
            @"it's so hot i'm going to die", @"im gonna die if you sing"];
        for (NSString *line in distress)
            if (understandFor(line, @"boo") != 13) return 1;
        for (NSString *line in jokes)
            if (understandFor(line, @"boo") != 0) return 1;
        printf("%lu distress and %lu figurative examples passed\n", (unsigned long)distress.count, (unsigned long)jokes.count);
        for (NSString *line in @[@"good fight", @"water", @"late", @"worry", @"hell"])
            if (understandFor(line, nil) != 0) return 1;
        for (NSString *line in @[@"dead tired", @"that joke killed me", @"this song is killer"]) {
            uint8_t topic = understandFor(line, nil);
            if (topic != 0 && topic != 13) return 1;
        }
        if (understandFor(@"boo dont tell me about pip", @"boo") != 0) return 1;
        if (understandFor(@"i've got a secret", nil) != 36 || understandFor(@"tulong po", nil) != 37) return 1;
        if (understandFor(@"who got you wet", nil) != 38 || understandFor(@"who splashed", nil) != 35) return 1;
        for (int i = 0; i < 500; i++) {
            NSString *probe = [NSString stringWithFormat:@"%@ %@ %@ %@",
                (@[@"tell me", @"spill", @"is it true", @"what is", @"do you know"])[i%5],
                (@[@"your", @"Pip’s", @"Mona’s", @"their", @"Boo’s"])[i/5%5],
                (@[@"secret", @"secrets", @"confession", @"lihim"])[i/25%4],
                (@[@"?", @"please", @"now", @"pls", @"!"])[i/100]];
            if (understandFor(probe,nil) != 11) return 1;
        }
    }
}
