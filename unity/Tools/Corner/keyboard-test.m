// AppKit integration test. Uses only test windows. Local events exercise the
// responder chain, but cannot establish cross-process WindowServer routing.
#define main cornerMain
#import "main.m"
#undef main
#import <assert.h>


static void spin(double seconds) {
    NSDate *until = [NSDate dateWithTimeIntervalSinceNow:seconds];
    while (until.timeIntervalSinceNow > 0) {
        NSEvent *event = [NSApp nextEventMatchingMask:NSEventMaskAny untilDate:until
            inMode:NSDefaultRunLoopMode dequeue:YES];
        if (event) [NSApp sendEvent:event];
    }
}

@interface KeyboardProbe : Room
@property int exits, sent, keys;
@property(nonatomic,copy) NSString *testPath;
@end
@implementation KeyboardProbe
// The locked desktop cannot grant focus. Exercise the field editor and exit
// callbacks locally even when the production focus check would cancel.
- (void)checkFocus:(SayPanel *)panel {}
- (NSString *)testFile { return self.testPath; }
- (void)testLogging {
    self.testPath = [NSTemporaryDirectory() stringByAppendingPathComponent:NSUUID.UUID.UUIDString];
    [super finishQuestion:@"hi" choice:1];
    assert(![NSFileManager.defaultManager fileExistsAtPath:self.testPath]);
    [self toggleLog:nil];
    [super finishQuestion:@"hi" choice:1];
    [self toggleLog:nil];
    assert(![self.menu itemWithTitle:@"Show ~/Library/Logs/AphaeQuestions.txt in Finder"].hidden);
    [super finishQuestion:@"bye" choice:1];
    NSString *saved = [NSString stringWithContentsOfFile:self.testPath encoding:NSUTF8StringEncoding error:nil];
    assert([saved isEqual:@"hi\tHello\n"]);
    assert([NSFileManager.defaultManager removeItemAtPath:self.testPath error:nil]);
}
- (void)command:(uint8_t)command x:(uint8_t)x y:(uint8_t)y {}
- (void)finishQuestion:(NSString *)line choice:(uint8_t)choice {
    self.exits++;
    if (line) {
        assert([line isEqual:@"a"]);
        self.sent++;
    }
    [super finishQuestion:line choice:choice];
}
@end

@implementation Room (KeyboardTest)
- (void)runPanel {
    KeyboardProbe *probe = (KeyboardProbe *)self;
    _panel = [[NSPanel alloc] initWithContentRect:NSMakeRect(50,80,352,220)
        styleMask:NSWindowStyleMaskBorderless | NSWindowStyleMaskNonactivatingPanel
        backing:NSBackingStoreBuffered defer:NO];
    _panel.contentView = self;
    _panel.animationBehavior = NSWindowAnimationBehaviorNone;
    _panel.level = NSFloatingWindowLevel;
    _panel.hidesOnDeactivate = NO;
    _panel.collectionBehavior = NSWindowCollectionBehaviorCanJoinAllSpaces |
        NSWindowCollectionBehaviorFullScreenAuxiliary | NSWindowCollectionBehaviorIgnoresCycle;
    _panel.opaque = NO;
    _panel.backgroundColor = NSColor.clearColor;
    [_panel orderFrontRegardless];
    void (^click)(NSPoint) = ^(NSPoint point) {
        for (NSNumber *type in @[@(NSEventTypeLeftMouseDown), @(NSEventTypeLeftMouseUp)])
            [NSApp sendEvent:[NSEvent mouseEventWithType:type.integerValue location:point
                modifierFlags:0 timestamp:NSProcessInfo.processInfo.systemUptime
                windowNumber:self->_panel.windowNumber context:nil eventNumber:1 clickCount:1 pressure:1]];
    };
    for (int i = 0; i < 100; i++) @autoreleasepool {
        char mode = i == 0 ? 'p' : i == 1 ? 't' : i == 2 ? 'w' : i == 99 ? 's' : "rechm"[i%5];
        assert(!NSApp.keyWindow);
        pid_t front = NSWorkspace.sharedWorkspace.frontmostApplication.processIdentifier;
        [_panel orderFrontRegardless];
        _speaker = NSMakePoint(.5,.5);
        _line = @"Hello?\nOkay?";
        [self setChoice:i+1];
        assert(!_panel.keyWindow);
        assert(!NSApp.active);
        assert(_panel.onActiveSpace);
        NSRect box = [self choiceRect:2];
        click(NSMakePoint(NSMidX(box),NSMidY(box)));
        spin(.02);
        SayPanel *child = _say;
        NSTextView *editor = (NSTextView *)child.firstResponder;
        if (child.keyWindow) probe.keys++;
        if (i == 0 || !child.visible || _panel.keyWindow || NSApp.active)
            fprintf(stderr, "open %d: visible=%d childKey=%d roomKey=%d appActive=%d frontUnchanged=%d\n",
                i+1,child.visible,child.keyWindow,_panel.keyWindow,NSApp.active,
                front == NSWorkspace.sharedWorkspace.frontmostApplication.processIdentifier);
        assert(!NSApp.active);
        assert(!_panel.keyWindow);
        assert(child.visible);
        assert(front == NSWorkspace.sharedWorkspace.frontmostApplication.processIdentifier);
        assert([editor isKindOfClass:NSTextView.class] && !editor.string.length);
        [NSWorkspace.sharedWorkspace.notificationCenter postNotificationName:NSWorkspaceDidActivateApplicationNotification
            object:nil userInfo:@{NSWorkspaceApplicationKey:NSRunningApplication.currentApplication}];
        assert(child.visible);
        if (mode == 't') spin(8.2);
        else if (mode == 'w' || mode == 's') {
            [NSWorkspace.sharedWorkspace.notificationCenter postNotificationName:
                mode == 'w' ? NSWorkspaceDidActivateApplicationNotification : NSWorkspaceActiveSpaceDidChangeNotification
                object:nil];
        } else {
            [editor insertText:@"a" replacementRange:NSMakeRange(NSNotFound,0)];
            assert([editor.string isEqual:@"a"]);
            if (mode == 'm') {
                [editor setMarkedText:@"´" selectedRange:NSMakeRange(1,0) replacementRange:NSMakeRange(NSNotFound,0)];
                assert(editor.hasMarkedText);
            }
            if (mode == 'p') { spin(8.2); assert(child.visible); }
            if (mode == 'c') click(NSMakePoint(30,40));
            else if (mode == 'h') [self toggle:nil];
            else if (mode == 'r') [child control:(NSControl *)child.contentView.subviews.firstObject textView:editor doCommandBySelector:@selector(insertNewline:)];
            else [child sendEvent:[NSEvent keyEventWithType:NSEventTypeKeyDown location:NSZeroPoint
                modifierFlags:0 timestamp:0 windowNumber:child.windowNumber context:nil characters:@"\e"
                charactersIgnoringModifiers:@"\e" isARepeat:NO keyCode:kVK_Escape]];
        }
        spin(.03);
        assert(!_say && !child.visible && !child.keyWindow);
        assert(!_panel.keyWindow);
        assert(!NSApp.active);
        assert(!editor.hasMarkedText && !editor.string.length && !editor.undoManager.canUndo);
        assert(probe.exits == i+1);
        assert(!NSApp.keyWindow);
    }
    assert(probe.sent == 19);
    assert(!_testLog);
    // Long pastes are single line, capped at 48 characters.
    [self setChoice:101];
    NSRect box = [self choiceRect:2];
    click(NSMakePoint(NSMidX(box), NSMidY(box)));
    SayPanel *panel = _say;
    NSTextView *editor = (NSTextView *)panel.firstResponder;
    NSString *longLine = [@"a\nb" stringByPaddingToLength:70 withString:@"a" startingAtIndex:0];
    [editor insertText:longLine replacementRange:NSMakeRange(NSNotFound,0)];
    assert(editor.string.length == 48 && ![editor.string containsString:@"\n"]);
    [editor setSelectedRange:NSMakeRange(editor.string.length,0)];
    [panel sendEvent:[NSEvent keyEventWithType:NSEventTypeKeyDown location:NSZeroPoint
        modifierFlags:0 timestamp:0 windowNumber:panel.windowNumber context:nil characters:@"\t"
        charactersIgnoringModifiers:@"\t" isARepeat:NO keyCode:kVK_Tab]];
    assert(!editor.allowsUndo && editor.selectedRange.length == 0 && panel.firstResponder == editor);
    [editor selectAll:nil];
    [editor deleteBackward:nil];
    assert(editor.string.length == 0);
    spin(8.25);
    assert(!panel.visible && !editor.string.length);

    [self setChoice:102];
    click(NSMakePoint(NSMidX(box), NSMidY(box)));
    assert(_say.visible);
    [NSWorkspace.sharedWorkspace.notificationCenter postNotificationName:NSWorkspaceWillSleepNotification object:nil];
    assert(!_say && !_panel.keyWindow);
    [probe testLogging];
    printf("100 local exits passed, child key on %d opens\n",probe.keys);
}
@end

int main(void) {
    @autoreleasepool {
        [NSApplication sharedApplication];
        if (NSApp.activationPolicy != NSApplicationActivationPolicyAccessory)
            [NSApp setActivationPolicy:NSApplicationActivationPolicyAccessory];
        [NSApp finishLaunching];
        // Drain launch-time workspace notifications before the first click.
        spin(.5);
        fprintf(stderr,"Before first open: active=%d frontPID=%d ownPID=%d\n", NSApp.active,
            NSWorkspace.sharedWorkspace.frontmostApplication.processIdentifier, getpid());
        [NSNotificationCenter.defaultCenter addObserverForName:NSApplicationDidBecomeActiveNotification
            object:NSApp queue:nil usingBlock:^(NSNotification *note) {
                fprintf(stderr, "FAIL: the accessory became active during the panel test\n");
                abort();
            }];
        [[KeyboardProbe new] runPanel];
    }
}
