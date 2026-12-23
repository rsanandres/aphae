// Run only on a disposable hosted desktop. Never ask for event permissions.
#define main cornerMain
#import "main.m"
#undef main
#import <assert.h>

static NSString *folder;
static pid_t editorPID;
static void pump(double seconds) {
    NSDate *until = [NSDate dateWithTimeIntervalSinceNow:seconds];
    while (until.timeIntervalSinceNow > 0) {
        NSEvent *event = [NSApp nextEventMatchingMask:NSEventMaskAny untilDate:until
            inMode:NSDefaultRunLoopMode dequeue:YES];
        if (event) [NSApp sendEvent:event];
    }
}
static void checkFront(void) {
    assert(!NSApp.active);
    assert(NSWorkspace.sharedWorkspace.frontmostApplication.processIdentifier == editorPID);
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
static NSString *state(void) {
    return [NSString stringWithContentsOfFile:[folder stringByAppendingPathComponent:@"state"]
        encoding:NSUTF8StringEncoding error:nil];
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
    if (command == 'r') { assert(y == 6); self.sends++; }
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
    int sequence = 0;
    for (NSString *mode in @[@"Return", @"Escape", @"outside", @"Hide", @"Tab", @"accent",
                              @"app switch", @"timeout", @"lock notification", @"full screen", @"Space"]) {
        fprintf(stderr,"Testing %s\n",mode.UTF8String);
        if ([mode isEqual:@"full screen"]) toggleSpace();
        BOOL full = [mode isEqual:@"full screen"] || [mode isEqual:@"Space"];
        assert(([state() isEqual:[NSString stringWithFormat:@"%d 1 %d %@",editorPID,full,expected]]));
        checkFront();
        [_panel orderFrontRegardless];
        _speaker = NSMakePoint(.5,.5);
        _line = @"Hello?\nOkay?";
        [self setChoice:++sequence];
        NSRect box = [self choiceRect:2];
        for (int t = 1; t <= 2; t++)
            [NSApp sendEvent:[NSEvent mouseEventWithType:t location:NSMakePoint(NSMidX(box),NSMidY(box))
                modifierFlags:0 timestamp:NSProcessInfo.processInfo.systemUptime windowNumber:_panel.windowNumber
                context:nil eventNumber:1 clickCount:1 pressure:1]];
        pump(.55);
        checkFront();
        assert(!_panel.keyWindow);
        assert(_say.visible);
        assert(_say.keyWindow);
        NSTextView *field = (NSTextView *)_say.firstResponder;
        if ([mode isEqual:@"timeout"]) pump(7.8);
        else {
            key(kVK_ANSI_H, 0);
            key(kVK_ANSI_I, 0);
            assert([field.string isEqual:@"hi"]);
            if ([mode isEqual:@"Return"] || [mode isEqual:@"full screen"]) key(kVK_Return,0);
            else if ([mode isEqual:@"Hide"]) [self toggle:nil];
            else if ([mode isEqual:@"outside"]) {
                CGPoint point = CGPointMake(520,CGDisplayBounds(CGMainDisplayID()).size.height-340);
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
                assert(finder.active && !_say);
                [editor activateWithOptions:NSApplicationActivateIgnoringOtherApps];
                pump(.6);
            } else if ([mode isEqual:@"Space"]) toggleSpace();
            else if ([mode isEqual:@"lock notification"]) {
                // Locking the runner would strand it. Exercise only the callback.
                [_say leave:[NSNotification notificationWithName:@"com.apple.screenIsLocked" object:nil]];
            } else {
                if ([mode isEqual:@"Tab"]) {
                    key(kVK_Tab,0);
                    key(kVK_ANSI_X,0);
                    assert([field.string isEqual:@"hix"]);
                }
                if ([mode isEqual:@"accent"]) {
                    key(kVK_ANSI_E,kCGEventFlagMaskAlternate);
                    assert(field.hasMarkedText);
                }
                key(kVK_Escape,0);
            }
        }
        pump(.1);
        assert(!_say && !_panel.keyWindow);
        key(kVK_ANSI_E,0);
        [expected appendString:@"e"];
        pump(.15);
        assert(([state() isEqual:[NSString stringWithFormat:@"%d 1 %d %@",editorPID,
            [mode isEqual:@"full screen"],expected]]));
        fprintf(stderr,"%s: next letter arrived once\n",mode.UTF8String);
    }
    assert(((Delivery *)self).sends == 2);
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
