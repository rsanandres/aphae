#import <Foundation/Foundation.h>
#import "Questions.h"
int main(void) {
    @autoreleasepool {
        NSString *file = [NSString stringWithContentsOfFile:@"questions.txt" encoding:NSUTF8StringEncoding error:nil];
        int n = 0, right = 0, miss = 0, rejected = 0;
        for (NSString *row in [file componentsSeparatedByString:@"\n"]) {
            NSArray *items = [row componentsSeparatedByString:@"|"];
            for (int i = 1; i < items.count; i++) {
                n++;
                uint8_t actual = understand(items[i]);
                if (actual == 0) {
                    if ([items[0] isEqual:@"Miss"]) rejected++;
                    else miss++;
                } else if ([items[0] isEqual:topics()[actual]]) right++;
                else printf("Wrong: %s\n", [items[i] UTF8String]);
            }
        }
        for (int i = 0; i < 500; i++) {
            NSString *probe = [NSString stringWithFormat:@"%@ %@ %@ %@",
                (@[@"tell me", @"spill", @"is it true", @"what is", @"do you know"])[i%5],
                (@[@"your", @"Pip’s", @"Mona’s", @"their", @"Boo’s"])[i/5%5],
                (@[@"secret", @"secrets", @"confession", @"lihim"])[i/25%4],
                (@[@"?", @"please", @"now", @"pls", @"!"])[i/100]];
            if (understand(probe) != 11) return 1;
        }
        int wrong = n - right - miss - rejected;
        printf("%d inputs, %d matched, %d correctly declined, %d missed, %d wrong\n", n,right,rejected,miss,wrong);
        return n != 200 || right < 140 || wrong > 10;
    }
}
