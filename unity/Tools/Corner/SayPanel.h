@interface SayBackground : NSView
@end

@implementation SayBackground
- (void)drawRect:(NSRect)dirty {
    NSBezierPath *pill = [NSBezierPath bezierPathWithRoundedRect:NSInsetRect(self.bounds, .5, .5)
        xRadius:13 yRadius:13];
    [[NSColor colorWithRed:1 green:.96 blue:.85 alpha:1] setFill];
    [pill fill];
    [[NSColor colorWithRed:.14 green:.1 blue:.22 alpha:.8] setStroke];
    [pill stroke];
}
@end

// A fresh field editor for each question. The room itself never becomes key.
@interface SayPanel : NSPanel <NSTextFieldDelegate, NSWindowDelegate>
- (void)openAbove:(NSPanel *)room at:(NSPoint)origin finish:(void (^)(NSString *))finish;
- (void)cancel;
@end

@implementation SayPanel {
    NSTextField *_field;
    NSTimer *_timeout;
    id _outside, _inside;
    void (^_finish)(NSString *);
}

- (BOOL)canBecomeKeyWindow { return YES; }
- (BOOL)canBecomeMainWindow { return NO; }

- (instancetype)init {
    self = [super initWithContentRect:NSMakeRect(0, 0, 250, 27)
        styleMask:NSWindowStyleMaskBorderless | NSWindowStyleMaskNonactivatingPanel
        backing:NSBackingStoreBuffered defer:NO];
    if (!self) return nil;
    self.delegate = self;
    self.animationBehavior = NSWindowAnimationBehaviorNone;
    self.hidesOnDeactivate = NO;
    self.restorable = NO;
    self.opaque = NO;
    self.backgroundColor = NSColor.clearColor;
    self.hasShadow = NO;
    self.contentView = [[SayBackground alloc] initWithFrame:self.contentView.bounds];
    _field = [[NSTextField alloc] initWithFrame:NSMakeRect(10, 3, 230, 20)];
    _field.placeholderAttributedString = [[NSAttributedString alloc] initWithString:@"say something"
        attributes:@{ NSForegroundColorAttributeName:[NSColor colorWithRed:.14 green:.1 blue:.22 alpha:.48] }];
    _field.usesSingleLineMode = YES;
    _field.bordered = NO;
    _field.drawsBackground = NO;
    _field.textColor = [NSColor colorWithRed:.14 green:.1 blue:.22 alpha:1];
    _field.font = [NSFont systemFontOfSize:14];
    _field.delegate = self;
    [self.contentView addSubview:_field];
    return self;
}

- (void)openAbove:(NSPanel *)room at:(NSPoint)origin finish:(void (^)(NSString *))finish {
    _finish = [finish copy];
    self.level = room.level;
    self.collectionBehavior = room.collectionBehavior;
    [self setFrameOrigin:origin];
    [room addChildWindow:self ordered:NSWindowAbove];
    // Order a nonactivating child without asking the app to come forward.
    [self orderFrontRegardless];
    [self makeKeyWindow];
    [self makeFirstResponder:_field];
    NSTextView *editor = (NSTextView *)_field.currentEditor;
    if (!editor) { [self cancel]; return; }
    editor.allowsUndo = NO;
    editor.automaticQuoteSubstitutionEnabled = NO;
    editor.automaticDashSubstitutionEnabled = NO;
    editor.smartInsertDeleteEnabled = NO;
    editor.automaticTextCompletionEnabled = NO;
    editor.automaticSpellingCorrectionEnabled = NO;
    editor.continuousSpellCheckingEnabled = NO;
    editor.automaticTextReplacementEnabled = NO;
    editor.automaticLinkDetectionEnabled = NO;
    NSNotificationCenter *workspace = NSWorkspace.sharedWorkspace.notificationCenter;
    for (NSString *name in @[NSWorkspaceDidActivateApplicationNotification, NSWorkspaceActiveSpaceDidChangeNotification,
            NSWorkspaceWillSleepNotification, NSWorkspaceScreensDidSleepNotification, NSWorkspaceSessionDidResignActiveNotification])
        [workspace addObserver:self selector:@selector(leave:) name:name object:nil];
    [NSDistributedNotificationCenter.defaultCenter addObserver:self selector:@selector(leave:)
        name:@"com.apple.screenIsLocked" object:nil suspensionBehavior:NSNotificationSuspensionBehaviorDeliverImmediately];
    [NSNotificationCenter.defaultCenter addObserver:self selector:@selector(leave:)
        name:NSApplicationWillHideNotification object:nil];
    __weak SayPanel *weak = self;
    NSEventMask clicks = NSEventMaskLeftMouseDown | NSEventMaskRightMouseDown | NSEventMaskOtherMouseDown;
    _outside = [NSEvent addGlobalMonitorForEventsMatchingMask:clicks handler:^(NSEvent *e) {
        [weak cancel];
    }];
    _inside = [NSEvent addLocalMonitorForEventsMatchingMask:clicks handler:^NSEvent *(NSEvent *e) {
        if (e.window != weak) [weak cancel];
        return e;
    }];
    [self resetTimeout:editor];
}

- (void)resetTimeout:(NSTextView *)editor {
    [_timeout invalidate];
    if (editor.string.length || editor.hasMarkedText || !_finish) return;
    __weak SayPanel *weak = self;
    _timeout = [NSTimer scheduledTimerWithTimeInterval:8 repeats:NO block:^(NSTimer *timer) {
        if (!editor.string.length && !editor.hasMarkedText) [weak cancel];
    }];
}

- (void)controlTextDidChange:(NSNotification *)note {
    NSTextView *editor = (NSTextView *)_field.currentEditor;
    [self resetTimeout:editor];
    if (editor.hasMarkedText) return;
    NSString *s = editor.string;
    NSUInteger end = 0;
    for (int i = 0; i < 48 && end < s.length; i++)
        end = NSMaxRange([s rangeOfComposedCharacterSequenceAtIndex:end]);
    NSString *line = [[s substringToIndex:end] stringByReplacingOccurrencesOfString:@"[\\p{Cc}\\p{Zl}\\p{Zp}]"
        withString:@" " options:NSRegularExpressionSearch range:NSMakeRange(0,end)];
    if (![line isEqual:s]) editor.string = line;
}

- (void)sendEvent:(NSEvent *)event {
    if (event.type == NSEventTypeKeyDown && event.keyCode == kVK_Tab) return;
    if (event.type == NSEventTypeKeyDown && event.keyCode == kVK_Escape) {
        [self cancel];
        return;
    }
    [super sendEvent:event];
}

- (BOOL)control:(NSControl *)control textView:(NSTextView *)editor doCommandBySelector:(SEL)command {
    if (command == @selector(insertTab:) || command == @selector(insertBacktab:)) return YES;
    if (command == @selector(insertNewline:)) {
        [self finish:[editor.string copy]];
        return YES;
    }
    if (command == @selector(cancelOperation:)) { [self cancel]; return YES; }
    return NO;
}

- (void)leave:(NSNotification *)note {
    if ([note.name isEqual:NSWorkspaceDidActivateApplicationNotification]) {
        NSRunningApplication *app = note.userInfo[NSWorkspaceApplicationKey];
        if (app.processIdentifier == NSRunningApplication.currentApplication.processIdentifier) return;
    }
    [self cancel];
}
- (void)windowDidResignKey:(NSNotification *)note { [self cancel]; }
- (void)cancel { [self finish:nil]; }

- (void)finish:(NSString *)line {
    if (!_finish) return;
    void (^done)(NSString *) = _finish;
    _finish = nil;
    [_timeout invalidate];
    _timeout = nil;
    [NSWorkspace.sharedWorkspace.notificationCenter removeObserver:self];
    [NSNotificationCenter.defaultCenter removeObserver:self];
    [NSDistributedNotificationCenter.defaultCenter removeObserver:self];
    if (_outside) [NSEvent removeMonitor:_outside];
    if (_inside) [NSEvent removeMonitor:_inside];
    NSTextView *editor = (NSTextView *)_field.currentEditor;
    if (editor.hasMarkedText) [editor.inputContext discardMarkedText];
    editor.string = @"";
    [editor.undoManager removeAllActions];
    [_field abortEditing];
    _field.stringValue = @"";
    [self.parentWindow removeChildWindow:self];
    [self orderOut:nil];
    done(line);
}
@end
