// Run only on a disposable hosted desktop. Never ask for event permissions.
#define main cornerMain
#import "main.m"
#undef main
#import <assert.h>

static NSString *folder, *mode;
static pid_t editorPID;
static int sequence;
static void pump(double seconds) {
    NSDate *until = [NSDate dateWithTimeIntervalSinceNow:seconds];
    while (until.timeIntervalSinceNow > 0) {
        NSEvent *event = [NSApp nextEventMatchingMask:NSEventMaskAny untilDate:until
            inMode:NSDefaultRunLoopMode dequeue:YES];
        if (event) [NSApp sendEvent:event];
    }
}
static NSString *state(void) {
    return [NSString stringWithContentsOfFile:[folder stringByAppendingPathComponent:@"state"]
        encoding:NSUTF8StringEncoding error:nil];
}
static void fail(NSString *reason) {
    fprintf(stderr,"FAIL exit %d (%s): %s. panelAppActive=%d front=%d menu=%d editor=%s\n",
        sequence,mode.UTF8String,reason.UTF8String,NSApp.active,
        NSWorkspace.sharedWorkspace.frontmostApplication.processIdentifier,
        NSWorkspace.sharedWorkspace.menuBarOwningApplication.processIdentifier,state().UTF8String);
    exit(1);
}
static void checkFront(void) {
    if (NSWorkspace.sharedWorkspace.frontmostApplication.processIdentifier != editorPID)
        fail(@"editor lost foreground");
    if (NSWorkspace.sharedWorkspace.menuBarOwningApplication.processIdentifier != editorPID)
        fail(@"editor lost menu bar");
}
static NSArray *snapshot(NSString *expected, BOOL typing, NSArray *before) {
    checkFront();
    NSString *raw = state();
    NSRange separator = [raw rangeOfString:@":"];
    if (!raw || separator.location == NSNotFound) fail(@"no editor snapshot");
    NSArray *fields = [[raw substringToIndex:separator.location] componentsSeparatedByString:@" "];
    NSString *text = [raw substringFromIndex:NSMaxRange(separator)];
    if (fields.count != 14 || [fields[0] intValue] != editorPID) fail(@"bad editor snapshot");
    if (![expected isEqual:text])
        fail([NSString stringWithFormat:@"expected '%@', received '%@'",expected,text]);
    if ([fields[5] intValue] != editorPID || ![fields[7] boolValue]) fail(@"editor lost menu or visible window");
    if (before && ![[fields subarrayWithRange:NSMakeRange(6,6)]
            isEqual:[before subarrayWithRange:NSMakeRange(6,6)]]) fail(@"editor window or frame changed");
    if (!typing && (![fields[1] boolValue] || ![fields[4] boolValue])) fail(@"editor did not regain keyboard");
    return fields;
}
static void key(CGKeyCode code, CGEventFlags flags) {
    checkFront();
    for (int down = 1; down >= 0; down--) {
        CGEventRef event = CGEventCreateKeyboardEvent(NULL, code, down);
        CGEventSetFlags(event, flags);
        CGEventPost(kCGHIDEventTap, event);
        CFRelease(event);
    }
    pump(.09);
}
static void toggleSpace(void) {
    [@"" writeToFile:[folder stringByAppendingPathComponent:@"toggle"] atomically:YES
        encoding:NSUTF8StringEncoding error:nil];
    pump(2);
}
@interface Delivery : Room
@property int sends;
@end
@implementation Delivery
- (void)command:(uint8_t)command x:(uint8_t)x y:(uint8_t)y {
    if (command == 'r') { if (y != 6) fail(@"Return sent a different topic"); self.sends++; }
}
@end

@implementation Room (DeliveryTest)
- (void)checkKeys {
    _panel = [[NSPanel alloc] initWithContentRect:NSMakeRect(30,50,352,220)
        styleMask:NSWindowStyleMaskBorderless | NSWindowStyleMaskNonactivatingPanel
        backing:NSBackingStoreBuffered defer:NO];
    _panel.contentView = self;
    _panel.level = NSFloatingWindowLevel;
    _panel.animationBehavior = NSWindowAnimationBehaviorNone;
    _panel.hidesOnDeactivate = NO;
    _panel.collectionBehavior = NSWindowCollectionBehaviorCanJoinAllSpaces |
        NSWindowCollectionBehaviorFullScreenAuxiliary | NSWindowCollectionBehaviorIgnoresCycle;
    NSMutableString *expected = [NSMutableString string];
    NSArray *ordinary = @[@"Return", @"Escape", @"outside", @"Hide", @"Tab", @"accent"];
    NSMutableArray *schedule = [ordinary mutableCopy];
    [schedule addObjectsFromArray:@[@"app switch", @"timeout", @"full screen", @"Space"]];
    for (int i = 0; i < 15; i++) [schedule addObjectsFromArray:ordinary];
    BOOL full = NO;
    int returns = 0;
    for (NSString *planned in schedule) @autoreleasepool {
        mode = planned;
        sequence++;
        fprintf(stderr,"Testing %d %s\n",sequence,mode.UTF8String);
        if ([mode isEqual:@"full screen"]) {
            toggleSpace();
            full = [snapshot(expected,NO,nil)[2] boolValue];
            if (!full) {
                fprintf(stderr,"No full-screen Space available, using Return and Escape instead\n");
                mode = @"Return";
            }
        }
        if ([mode isEqual:@"Space"] && !full) mode = @"Escape";
        NSArray *before = snapshot(expected,NO,nil);
        [_panel orderFrontRegardless];
        _speaker = NSMakePoint(.5,.5);
        _line = @"Hello?\nOkay?";
        [self setChoice:sequence];
        NSRect box = [self choiceRect:2];
        for (int t = 1; t <= 2; t++)
            [NSApp sendEvent:[NSEvent mouseEventWithType:t location:NSMakePoint(NSMidX(box),NSMidY(box))
                modifierFlags:0 timestamp:NSProcessInfo.processInfo.systemUptime windowNumber:_panel.windowNumber
                context:nil eventNumber:1 clickCount:1 pressure:1]];
        pump(.55);
        NSArray *during = snapshot(expected,YES,before);
        if (_panel.keyWindow || !_say.visible || !_say.keyWindow) fail(@"wrong key window on open");
        BOOL panelActive = NSApp.active;
        NSTextView *field = (NSTextView *)_say.firstResponder;
        if ([mode isEqual:@"timeout"]) pump(7.8);
        else {
            key(kVK_ANSI_H, 0);
            key(kVK_ANSI_I, 0);
            if (![field.string isEqual:@"hi"]) fail([NSString stringWithFormat:@"expected hi in child, got '%@'",field.string]);
            snapshot(expected,YES,before);
            if ([mode isEqual:@"Return"] || [mode isEqual:@"full screen"]) {
                key(kVK_Return,0);
                returns++;
            } else if ([mode isEqual:@"Hide"]) [self toggle:nil];
            else if ([mode isEqual:@"outside"]) {
                // A real click in the blank area after the editor's text.
                CGPoint point = CGPointMake([before[12] doubleValue],[before[13] doubleValue]);
                for (int t = 1; t <= 2; t++) {
                    CGEventRef e = CGEventCreateMouseEvent(NULL,t,point,kCGMouseButtonLeft);
                    CGEventPost(kCGHIDEventTap,e);
                    CFRelease(e);
                }
            } else if ([mode isEqual:@"app switch"]) {
                NSRunningApplication *editor = NSWorkspace.sharedWorkspace.frontmostApplication;
                NSRunningApplication *finder = [NSRunningApplication runningApplicationsWithBundleIdentifier:@"com.apple.finder"].firstObject;
                [finder activateWithOptions:NSApplicationActivateIgnoringOtherApps];
                pump(.6);
                if (NSWorkspace.sharedWorkspace.frontmostApplication.processIdentifier != finder.processIdentifier || _say)
                    fail(@"switch to Finder did not dismiss child");
                [editor activateWithOptions:NSApplicationActivateIgnoringOtherApps];
                pump(.6);
            } else if ([mode isEqual:@"Space"]) {
                toggleSpace();
                if ([snapshot(expected,YES,nil)[2] boolValue]) fail(@"editor did not leave full-screen Space");
            } else {
                if ([mode isEqual:@"Tab"]) {
                    key(kVK_Tab,0);
                    key(kVK_ANSI_X,0);
                    if (![field.string isEqual:@"hix"]) fail([NSString stringWithFormat:@"expected hix after Tab, got '%@'",field.string]);
                }
                if ([mode isEqual:@"accent"]) {
                    key(kVK_ANSI_E,kCGEventFlagMaskAlternate);
                    if (!field.hasMarkedText) fail(@"Option-E did not start a marked accent");
                }
                key(kVK_Escape,0);
            }
        }
        pump(.1);
        if (_say || _panel.keyWindow || NSApp.keyWindow) fail(@"corner retained key window on exit");
        if (((Delivery *)self).sends != returns) fail(@"wrong send count");
        key(kVK_ANSI_E,0);
        [expected appendString:@"e"];
        pump(.15);
        NSArray *after = snapshot(expected,NO,[mode isEqual:@"Space"] ? nil : before);
        fprintf(stderr,"%d %s: once, front/menu unchanged, panelAppActive=%d/%d editorActive=%d/%d/%d editorKey=%d/%d/%d\n",
            sequence,mode.UTF8String,panelActive,NSApp.active,[before[3] intValue],[during[3] intValue],[after[3] intValue],
            [before[1] intValue],[during[1] intValue],[after[1] intValue]);
    }
    pump(.5);
    snapshot(expected,NO,nil);
    assert(sequence == 100);
    puts("100 real next letters received exactly once");
}
@end

int main(int argc, const char **argv) {
    @autoreleasepool {
        assert(argc == 2 && getenv("GITHUB_ACTIONS") && getenv("RUNNER_TEMP"));
        if (!CGPreflightPostEventAccess()) {
            puts("::warning::Runner denied system key posting. Keep the unlocked TextEdit hand check.");
            return 0;
        }
        folder = @(argv[1]);
        [NSApplication sharedApplication];
        [NSApp finishLaunching];
        pump(.5);
        editorPID = state().intValue;
        assert(editorPID > 0);
        [[Delivery new] checkKeys];
    }
}
