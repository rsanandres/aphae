#import <Cocoa/Cocoa.h>
#import <Carbon/Carbon.h>
#import <sys/socket.h>
#import <errno.h>
#import "SayPanel.h"
#import "VoiceOutput.h"
#import "Questions.h"
#import <fcntl.h>

// Match the Pool's 90-minute dawn and dusk in CornerLife.LightRoom.
static NSColor *frameColor(NSInteger minute) {
    CGFloat day = MAX(0, MIN(1, (420 - labs(minute - 780)) / 90.0));
    day = day * day * (3 - 2 * day);
    return [NSColor colorWithRed:.14 + day * .78 green:.10 + day * .73 blue:.22 + day * .51 alpha:1];
}

@interface Room : NSView <NSApplicationDelegate, NSMenuDelegate>
@end

@implementation Room {
    NSPanel *_panel;
    SayPanel *_say;
    BOOL _testLog;
    NSString *_listener;
    NSMenuItem *_testFileItem;
    NSStatusItem *_status;
    NSTask *_player;
    CGImageRef _image, _prints[2];
    NSString *_titles[2];
    NSTimeInterval _until;
    BOOL _back, _printPress;
    uint8_t _underPrint;
    BOOL _framed, _sleeping, _displayOff, _locked;
    VoiceOutput _output;
    NSString *_line;
    NSPoint _speaker;
    NSPoint _start, _origin;
    BOOL _dragging, _grip, _cancelled, _onPerson;
    NSPoint _people[5];
    uint8_t _count, _radius;
    EventHotKeyRef _escape;
    NSTimer *_releaseCheck, *_hold;
    BOOL _asked, _picked;
    uint8_t _choice, _dismissedChoice;
    id _outsideClick;
    int _socket;
    dispatch_queue_t _commands;
    pid_t _fullPID;
}

- (void)applicationDidFinishLaunching:(NSNotification *)note {
    EventTypeSpec hotKey = { kEventClassKeyboard, kEventHotKeyPressed };
    InstallApplicationEventHandler(Escape, 1, &hotKey, (__bridge void *)self, NULL);
    _socket = -1;
    _panel = [[NSPanel alloc] initWithContentRect:NSZeroRect
        styleMask:NSWindowStyleMaskBorderless | NSWindowStyleMaskNonactivatingPanel
        backing:NSBackingStoreBuffered defer:NO];
    _framed = [NSUserDefaults.standardUserDefaults boolForKey:@"framed"];
    // WindowServer routes presses through zero-alpha pixels in the finished
    // window, including gaps around the native caption and grip. AppKit keeps
    // a drag with the view that received mouseDown, even across such gaps.
    _panel.opaque = NO;
    _panel.backgroundColor = NSColor.clearColor;
    _panel.hasShadow = _framed;
    // A hidden panel resized during AppKit's order animation can retain
    // its old WindowServer bounds, even after the content view has grown.
    _panel.animationBehavior = NSWindowAnimationBehaviorNone;
    _panel.level = NSFloatingWindowLevel;
    _panel.hidesOnDeactivate = NO;
    _panel.collectionBehavior = NSWindowCollectionBehaviorCanJoinAllSpaces |
        NSWindowCollectionBehaviorFullScreenAuxiliary | NSWindowCollectionBehaviorIgnoresCycle;
    _panel.contentView = self;
    _status = [NSStatusBar.systemStatusBar statusItemWithLength:NSVariableStatusItemLength];
    _status.button.title = @"aphae";
    [NSUserDefaults.standardUserDefaults registerDefaults:@{@"voices": @1}];
    NSInteger level = [NSUserDefaults.standardUserDefaults integerForKey:@"voices"];
    _output.voice.level = level >= 0 && level <= 2 ? (int)level : 1;
    NSNotificationCenter *workspace = NSWorkspace.sharedWorkspace.notificationCenter;
    for (NSString *name in @[NSWorkspaceWillSleepNotification, NSWorkspaceScreensDidSleepNotification,
            NSWorkspaceDidWakeNotification, NSWorkspaceScreensDidWakeNotification])
        [workspace addObserver:self selector:@selector(power:) name:name object:nil];
    for (NSString *name in @[@"com.apple.screenIsLocked", @"com.apple.screenIsUnlocked"])
        [NSDistributedNotificationCenter.defaultCenter addObserver:self selector:@selector(lock:)
            name:name object:nil suspensionBehavior:NSNotificationSuspensionBehaviorDeliverImmediately];
    [NSNotificationCenter.defaultCenter addObserver:self selector:@selector(occlusion:)
        name:NSWindowDidChangeOcclusionStateNotification object:_panel];
    [self show];
    [self startPlayer];
    [self updateVoice];
}

- (BOOL)applicationShouldHandleReopen:(NSApplication *)app hasVisibleWindows:(BOOL)visible {
    [self show];
    return NO;
}

- (void)applicationDidChangeScreenParameters:(NSNotification *)note { [self place]; }

- (void)place {
    NSUserDefaults *prefs = NSUserDefaults.standardUserDefaults;
    NSScreen *screen = NSScreen.screens.firstObject;
    for (NSScreen *candidate in NSScreen.screens)
        if ([candidate.deviceDescription[@"NSScreenNumber"] isEqual:[prefs objectForKey:@"screen"]])
            screen = candidate;
    if (!screen) return;
    NSRect area = NSInsetRect(screen.visibleFrame, 12, 12);
    CGFloat sizes[] = {352, 448, 576};
    CGFloat w = MIN(sizes[(NSUInteger)[prefs integerForKey:@"size"] % 3], MIN(area.size.width, area.size.height * 1.6));
    CGFloat h = w * 5 / 8;
    CGFloat x = [prefs boolForKey:@"left"] ? NSMinX(area) : NSMaxX(area) - w;
    CGFloat y = [prefs boolForKey:@"top"] ? NSMaxY(area) - h : NSMinY(area);
    [_panel setFrame:NSMakeRect(x, y, w, h) display:YES];
}

- (NSRect)handle { return NSMakeRect(NSMidX(self.bounds) - 32, 0, 64, 18); }
- (void)resetCursorRects { [self addCursorRect:self.handle cursor:NSCursor.openHandCursor]; }
- (BOOL)acceptsFirstMouse:(NSEvent *)event { return YES; }
// A temporary Escape shortcut works while another application is key.
// Never activate the panel or install a monitor for other apps' typing.
static OSStatus Escape(EventHandlerCallRef next, EventRef event, void *context) {
    EventHotKeyID key;
    if (GetEventParameter(event, kEventParamDirectObject, typeEventHotKeyID, NULL,
                          sizeof(key), NULL, &key) != noErr || key.signature != 'apha')
        return eventNotHandledErr;
    [(__bridge Room *)context cancelDrag];
    return noErr;
}
- (void)endShortcut {
    [_hold invalidate];
    _hold = nil;
    [_releaseCheck invalidate];
    _releaseCheck = nil;
    if (_escape) UnregisterEventHotKey(_escape);
    _escape = NULL;
}
- (void)cancelDrag {
    [_say cancel];
    [self endShortcut];
    _printPress = NO;
    _dragging = NO;
    _asked = NO;
    [self setChoice:0];
    _cancelled = YES;
    [self command:'x' x:0 y:0];
}
// AppKit can consume the left release while tracking another menu.
- (void)menuWillOpen:(NSMenu *)menu { if (_dragging || _hold || _choice || _asked) [self cancelDrag]; }
- (NSMenu *)menuForEvent:(NSEvent *)event {
    if (_dragging || _hold || _choice || _asked) [self cancelDrag];
    return [super menuForEvent:event];
}
- (void)send:(uint8_t)command at:(NSPoint)p {
    [self command:command x:round(255 * MAX(0, MIN(1, p.x/self.bounds.size.width)))
                       y:round(255 * MAX(0, MIN(1, p.y/self.bounds.size.height)))];
}
// A print is a caption and the same bottom-up RGBA as the room.
// No desktop capture, file path or image codec crosses the socket.
enum { printWidth = 192, printHeight = 144, printBytes = 64 + 4 * printWidth * printHeight };
- (void)hang:(NSData *)pair {
    _until = 0;
    for (int i = 0; i < 2; i++) {
        CGImageRelease(_prints[i]);
        _prints[i] = NULL;
        if (pair.length < (i+1) * printBytes) break;
        const uint8_t *record = pair.bytes + i * printBytes;
        _titles[i] = [NSString stringWithUTF8String:(const char *)record];
        NSData *pixels = [NSData dataWithBytes:record + 64 length:printBytes - 64];
        CGDataProviderRef data = CGDataProviderCreateWithCFData((__bridge CFDataRef)pixels);
        CGColorSpaceRef space = CGColorSpaceCreateDeviceRGB();
        _prints[i] = CGImageCreate(printWidth, printHeight, 8, 32, printWidth*4, space,
            (CGBitmapInfo)kCGImageAlphaPremultipliedLast, data, NULL, true, kCGRenderingIntentDefault);
        CGColorSpaceRelease(space);
        CGDataProviderRelease(data);
    }
}
- (NSRect)printRect:(BOOL)large {
    CGFloat s = NSWidth(self.bounds) / 640;
    if (large) return NSMakeRect(98*s, 42*s, 444*s, 338*s);
    return NSMakeRect(423*s, 273*s, 88*s, 74*s);
}
- (void)drawPrint:(int)i large:(BOOL)large {
    CGContextRef c = NSGraphicsContext.currentContext.CGContext;
    NSRect r = [self printRect:large];
    CGFloat s = NSWidth(self.bounds)/640;
    CGContextSaveGState(c);
    if (large) {
        NSTimeInterval remaining = _until - NSProcessInfo.processInfo.systemUptime;
        CGFloat t = MAX(0, MIN(1, MIN(5 - remaining, remaining) / .24));
        t = t*t*(3 - 2*t);
        NSRect small = [self printRect:NO];
        CGContextTranslateCTM(c, NSMidX(small) + t*(NSMidX(r) - NSMidX(small)),
                              NSMaxY(small) + t*(NSMaxY(r) - NSMaxY(small)));
        s *= .22 + .78*t;
    } else CGContextTranslateCTM(c, NSMidX(r), NSMaxY(r));
    CGContextScaleCTM(c, s, s);
    if (!large) CGContextRotateCTM(c, i ? .18 : -.074);
    CGFloat w = large ? 444 : 88, h = large ? 338 : 74;
    NSRect paper = NSMakeRect(-w/2, -h, w, h);
    [[NSColor colorWithWhite:.08 alpha:.4] setFill];
    NSRectFill(NSOffsetRect(paper, 2, -4));
    [[NSColor colorWithRed:1 green:.97 blue:.87 alpha:1] setFill];
    NSRectFill(paper);
    [[NSColor colorWithRed:.19 green:.12 blue:.2 alpha:1] setStroke];
    [NSBezierPath strokeRect:paper];
    CGFloat width = large ? 368 : 78;
    NSRect picture = NSMakeRect(-width/2, large ? -288 : -63.5, width, width*.75);
    [[NSColor colorWithRed:.20 green:.16 blue:.32 alpha:1] setFill];
    NSRectFill(picture);
    CGContextSaveGState(c);
    CGContextTranslateCTM(c, 0, 2*NSMidY(picture));
    CGContextScaleCTM(c, 1, -1);
    CGContextSetInterpolationQuality(c, kCGInterpolationHigh);
    CGContextDrawImage(c, picture, _prints[i]);
    CGContextRestoreGState(c);
    if (large) {
        NSDictionary *attrs = @{ NSFontAttributeName:[NSFont systemFontOfSize:22 weight:NSFontWeightSemibold],
            NSForegroundColorAttributeName:[NSColor colorWithRed:.14 green:.1 blue:.22 alpha:1] };
        CGFloat width = [_titles[i] sizeWithAttributes:attrs].width;
        [_titles[i] drawAtPoint:NSMakePoint(-width/2, -324) withAttributes:attrs];
    } else if (!i) {
        [[NSColor colorWithRed:.34 green:.13 blue:.12 alpha:1] setFill];
        NSRectFill(NSMakeRect(-6, -11, 12, 20));
        [[NSColor colorWithRed:1 green:.52 blue:.19 alpha:1] setFill];
        NSRectFill(NSMakeRect(-4, -8, 8, 16));
    }
    CGContextRestoreGState(c);
}

- (void)mouseDown:(NSEvent *)event {
    NSPoint point = [self convertPoint:event.locationInWindow fromView:nil];
    // The answer frame may already have replaced the rows by the time
    // AppKit delivers the second half of a double click.
    _printPress = NO;
    if (_picked && event.clickCount > 1) { _cancelled = YES; return; }
    _picked = NO;
    if (_choice) {
        _picked = YES;
        _cancelled = YES; // consume the matching mouseUp too
        if (NSPointInRect(point, [self choiceRect:2])) {
            uint8_t choice = _choice;
            [self setChoice:0];
            CGFloat x = MAX(5, MIN(point.x - 125, NSWidth(self.bounds) - 255));
            CGFloat y = MAX(5, MIN(point.y - 13, NSHeight(self.bounds) - 32));
            NSPoint origin = [_panel convertPointToScreen:[self convertPoint:NSMakePoint(x,y) toView:nil]];
            [self command:'q' x:choice y:0];
            _say = [SayPanel new];
            __weak Room *weak = self;
            [_say openAbove:_panel at:origin finish:^(NSString *line) {
                [weak finishQuestion:line choice:choice];
            }];
            // AppKit may deliver didBecomeKey after mouseDown returns.
            [self checkFocus:_say];
            return;
        }
        for (int row = 0; row < 2; row++) {
            if (!NSPointInRect(point, [self choiceRect:row])) continue;
            [self command:'a' x:_choice y:row];
            [self setChoice:0];
            return;
        }
        [self cancelDrag];
        return;
    }
    if (_dragging || _hold || _asked) [self cancelDrag];
    _cancelled = NO;
    _start = [_panel convertPointToScreen:event.locationInWindow];
    _origin = _panel.frame.origin;
    _dragging = NO;
    _grip = NSPointInRect(point, self.handle);
    if (_grip) { _until = 0; return; }
    // Pick against the displayed frame. The player may be a frame
    // ahead by the time it receives the press.
    uint8_t person = UINT8_MAX;
    CGFloat best = _radius / 255. * self.bounds.size.height;
    for (uint8_t i = 0; i < _count; i++) {
        CGFloat distance = hypot(point.x - _people[i].x * self.bounds.size.width,
                                 point.y - _people[i].y * self.bounds.size.height);
        if (distance >= best) continue;
        person = i;
        best = distance;
    }
    _onPerson = person != UINT8_MAX;
    NSTimeInterval now = NSProcessInfo.processInfo.systemUptime;
    BOOL open = now < _until;
    // Resolve an open print on release. A drag still picks up the
    // person from the displayed frame, but a click never pokes through.
    if (_prints[0] && ((!_onPerson && NSPointInRect(point, [self printRect:NO])) ||
        (open && NSPointInRect(point, [self printRect:YES])))) {
        _printPress = YES;
        _underPrint = person;
        return;
    }
    _until = 0;
    [self command:'p' x:person y:0];
    if (_onPerson) {
        _hold = [NSTimer scheduledTimerWithTimeInterval:.5 repeats:NO block:^(NSTimer *timer) {
            self->_hold = nil;
            self->_asked = YES;
            [self command:'t' x:0 y:0];
        }];
    }
}
- (void)mouseDragged:(NSEvent *)event {
    if (_cancelled) return;
    NSPoint p = [_panel convertPointToScreen:event.locationInWindow];
    CGFloat dx = p.x - _start.x, dy = p.y - _start.y;
    if (!_dragging && hypot(dx, dy) > 4) {
        [_hold invalidate];
        _hold = nil;
        _asked = NO;
        if (_printPress) {
            _printPress = NO;
            if (!_onPerson) { _cancelled = YES; return; }
            _until = 0;
            [self command:'p' x:_underPrint y:0];
        }
        _dragging = YES;
        if (!_grip && _onPerson) {
            RegisterEventHotKey(kVK_Escape, 0, (EventHotKeyID){'apha', 1},
                                GetApplicationEventTarget(), 0, &_escape);
            // Also recover if the release goes to another app or Space.
            // Only poll for a physical press, never a synthetic event.
            if (NSEvent.pressedMouseButtons & 1) {
                // One poll can see the physical release just before AppKit
                // delivers mouseUp. Give it another tick to complete the drop.
                __block BOOL wasUp = NO;
                _releaseCheck = [NSTimer scheduledTimerWithTimeInterval:.25 repeats:YES block:^(NSTimer *timer) {
                    BOOL up = !(NSEvent.pressedMouseButtons & 1);
                    if (up && wasUp) [self cancelDrag];
                    wasUp = up;
                }];
            }
        }
    }
    if (!_grip && _onPerson && _dragging) [self send:'m' at:[self convertPoint:event.locationInWindow fromView:nil]];
    if (_grip && _dragging) [_panel setFrameOrigin:NSMakePoint(_origin.x + dx, _origin.y + dy)];
}
- (void)mouseUp:(NSEvent *)event {
    [self endShortcut];
    if (_cancelled) return;
    if (_printPress) {
        _printPress = NO;
        _picked = YES;
        NSTimeInterval now = NSProcessInfo.processInfo.systemUptime;
        _back = now < _until && !_back && _prints[1];
        _until = now + 5;
        self.needsDisplay = YES;
        return;
    }
    if (_asked) {
        _asked = NO;
        [self command:'u' x:0 y:0];
        return;
    }
    if (!_grip) {
        NSPoint point = [self convertPoint:event.locationInWindow fromView:nil];
        if (!NSPointInRect(point, self.bounds)) [self cancelDrag];
        else {
            NSPoint end = [_panel convertPointToScreen:event.locationInWindow];
            BOOL drop = _dragging && hypot(end.x - _start.x, end.y - _start.y) > 4;
            [self send:drop ? 'd' : 'c' at:point];
        }
        _dragging = NO;
        return;
    }
    if (!_dragging) return;
    _dragging = NO;
    NSScreen *screen = _panel.screen ?: NSScreen.mainScreen;
    NSRect area = screen.visibleFrame;
    NSUserDefaults *prefs = NSUserDefaults.standardUserDefaults;
    [prefs setObject:screen.deviceDescription[@"NSScreenNumber"] forKey:@"screen"];
    [prefs setBool:NSMidX(_panel.frame) < NSMidX(area) forKey:@"left"];
    [prefs setBool:NSMidY(_panel.frame) > NSMidY(area) forKey:@"top"];
    [self place];
}

- (void)checkFocus:(SayPanel *)panel {
    dispatch_after(dispatch_time(DISPATCH_TIME_NOW, NSEC_PER_SEC / 2), dispatch_get_main_queue(), ^{
        if (!panel.keyWindow) [panel cancel];
    });
}

- (void)finishQuestion:(NSString *)line choice:(uint8_t)choice {
    _say = nil;
    if (!line.length) { [self command:'x' x:0 y:0]; return; }
    uint8_t topic = understandFor(line, _listener);
    [self command:'r' x:choice y:topic];
    if (_testLog) [self logQuestion:line topic:topic];
}

// Deliberately session-only. Nothing is opened or created until opt-in.
- (NSString *)testFile {
    return [@"~/Library/Logs/AphaeQuestions.txt" stringByExpandingTildeInPath];
}
- (void)logQuestion:(NSString *)line topic:(uint8_t)topic {
    int fd = open(self.testFile.fileSystemRepresentation, O_WRONLY | O_APPEND | O_CREAT | O_NOFOLLOW, 0600);
    if (fd < 0) return;
    dprintf(fd, "%s\t%s\n", line.UTF8String, topics()[topic].UTF8String);
    close(fd);
}
- (void)toggleLog:(id)sender {
    _testLog = !_testLog;
    [self updateMenu];
}
- (void)showLog:(id)sender {
    [NSWorkspace.sharedWorkspace selectFile:self.testFile inFileViewerRootedAtPath:@""];
}

// Anchor to the frame that opened the offer, even if the speaker walks.
- (NSRect)choiceRect:(int)row {
    CGFloat w = 118, h = 27;
    CGFloat x = _speaker.x * NSWidth(self.bounds);
    CGFloat y = _speaker.y * NSHeight(self.bounds);
    // The person they are talking about is often right beside them.
    // Keep both faces visible and leave the window grip clear.
    CGFloat below = y - NSHeight(self.bounds) * .105 - 57;
    x = MAX(5, MIN(x - w / 2, NSWidth(self.bounds) - w - 5));
    y = below >= 19 ? below : MIN(y + NSHeight(self.bounds) * .13, NSHeight(self.bounds) - 62);
    if (row == 2) {
        CGFloat side = x + w + 60 <= NSWidth(self.bounds) ? x + w + 4 : x - 55;
        return NSMakeRect(round(side), round(y) + 15, 51, h);
    }
    return NSMakeRect(round(x), round(y) + (1 - row) * 30, w, h);
}

- (void)setChoice:(uint8_t)choice {
    // The renderer may already have queued more frames of this offer
    // before it receives the pick or cancellation.
    if (choice && (!_panel.visible || choice == _dismissedChoice)) {
        _line = nil;
        choice = 0;
    }
    if (_choice && !choice) _dismissedChoice = _choice;
    if (_choice && !choice && [_line containsString:@"\n"]) {
        _line = nil;
        self.needsDisplay = YES;
    }
    _choice = choice;
    if (choice && !_outsideClick) {
        // Nonactivating panel: resign-key cannot tell us about a click outside.
        _outsideClick = [NSEvent addGlobalMonitorForEventsMatchingMask:
            NSEventMaskLeftMouseDown | NSEventMaskRightMouseDown handler:^(NSEvent *event) {
                if (self->_choice) [self cancelDrag];
            }];
    } else if (!choice && _outsideClick) {
        [NSEvent removeMonitor:_outsideClick];
        _outsideClick = nil;
    }
}

- (void)drawRect:(NSRect)dirty {
    CGContextRef context = NSGraphicsContext.currentContext.CGContext;
    if (_framed) {
        NSDateComponents *now = [NSCalendar.currentCalendar components:NSCalendarUnitHour | NSCalendarUnitMinute
                                                            fromDate:NSDate.date];
        [frameColor(now.hour * 60 + now.minute) setFill];
        NSRectFill(self.bounds);
    } else if (!_image) {
        CGContextClearRect(context, self.bounds);
    }
    if (_image) {
        CGContextSaveGState(context);
        // Replace the previous frame, including places people just left.
        if (!_framed) CGContextSetBlendMode(context, kCGBlendModeCopy);
        CGContextTranslateCTM(context, 0, self.bounds.size.height);
        CGContextScaleCTM(context, 1, -1); // ReadPixels starts at the bottom.
        CGContextDrawImage(context, self.bounds, _image);
        CGContextRestoreGState(context);
    }
    if (_framed) {
        [[NSColor colorWithWhite:1 alpha:.24] setStroke];
        [NSBezierPath strokeRect:NSInsetRect(self.bounds, .5, .5)];
    }
    if (!_framed) {
        // One alpha step keeps the whole grip in WindowServer's hit region.
        [[NSColor colorWithWhite:0 alpha:1.0/255] setFill];
        NSRectFillUsingOperation(self.handle, NSCompositingOperationSourceOver);
    }
    [[NSColor colorWithWhite:0 alpha:.5] setFill];
    [[NSBezierPath bezierPathWithRoundedRect:NSInsetRect(self.handle, 6, 4) xRadius:5 yRadius:5] fill];
    [[NSColor colorWithWhite:1 alpha:.9] setFill];
    [[NSBezierPath bezierPathWithRoundedRect:NSInsetRect(self.handle, 14, 7.5) xRadius:1.5 yRadius:1.5] fill];
    if (_prints[0] && !(_dragging && _onPerson && !_grip)) {
        if (_prints[1]) [self drawPrint:1 large:NO];
        [self drawPrint:0 large:NO];
        if (NSProcessInfo.processInfo.systemUptime < _until && !_choice) {
            [self drawPrint:_back large:YES];
            return;
        }
    }
    if (!_line.length) return;
    NSMutableParagraphStyle *style = [NSMutableParagraphStyle new];
    style.alignment = NSTextAlignmentCenter;
    NSDictionary *attrs = @{
        NSFontAttributeName: [NSFont systemFontOfSize:13 weight:NSFontWeightSemibold],
        NSForegroundColorAttributeName: [NSColor colorWithRed:.14 green:.1 blue:.22 alpha:1],
        NSParagraphStyleAttributeName: style
    };
    if (_choice) {
        NSArray *rows = [[_line componentsSeparatedByString:@"\n"] arrayByAddingObject:@"say..."];
        for (int row = 0; row < MIN(3, rows.count); row++) {
            NSRect box = [self choiceRect:row];
            NSBezierPath *pill = [NSBezierPath bezierPathWithRoundedRect:box xRadius:13 yRadius:13];
            [[NSColor colorWithRed:1 green:.96 blue:.85 alpha:1] setFill];
            [pill fill];
            [[NSColor colorWithRed:.14 green:.1 blue:.22 alpha:.8] setStroke];
            [pill stroke];
            [rows[row] drawInRect:NSInsetRect(box, 3, 5) withAttributes:attrs];
        }
        return;
    }
    CGFloat w = MIN(self.bounds.size.width - 20, ceil([_line sizeWithAttributes:attrs].width) + 24);
    NSStringDrawingOptions options = NSStringDrawingUsesLineFragmentOrigin | NSStringDrawingTruncatesLastVisibleLine;
    NSRect text = [_line boundingRectWithSize:NSMakeSize(w - 22, 100) options:options attributes:attrs];
    CGFloat h = MIN(34, ceil(text.size.height)) + 12;
    // Leave space for the head and flip below the speaker at the back wall.
    CGFloat x = _speaker.x * self.bounds.size.width;
    CGFloat y = _speaker.y * self.bounds.size.height;
    CGFloat gap = self.bounds.size.height * .115;
    BOOL above = y + gap + h + 12 <= NSMaxY(self.bounds);
    CGFloat tip = y + (above ? gap : -gap);
    NSRect box = NSMakeRect(round(MAX(5, MIN(x - w/2, NSMaxX(self.bounds) - w - 5))),
                            round(above ? tip + 8 : tip - 8 - h), w, h);
    CGFloat base = MAX(NSMinX(box) + 14, MIN(x, NSMaxX(box) - 14));
    CGFloat edge = above ? NSMinY(box) + 2 : NSMaxY(box) - 2;
    NSBezierPath *tail = [NSBezierPath bezierPath];
    [tail moveToPoint:NSMakePoint(base - 6, edge)];
    [tail lineToPoint:NSMakePoint(x, tip)];
    [tail lineToPoint:NSMakePoint(base + 6, edge)];
    [tail closePath];
    [[NSColor colorWithRed:1 green:.96 blue:.85 alpha:1] setFill];
    [tail fill];
    [[NSBezierPath bezierPathWithRoundedRect:box xRadius:13 yRadius:13] fill];
    [_line drawWithRect:NSInsetRect(box, 11, 6) options:options attributes:attrs];
}

- (void)menuNeedsUpdate:(NSMenu *)menu {
    _testFileItem.hidden = ![NSFileManager.defaultManager fileExistsAtPath:self.testFile];
}
- (void)updateMenu {
    NSMenu *menu = [NSMenu new];
    menu.delegate = self;
    for (NSString *title in @[@"Small", @"Medium", @"Large"]) {
        NSInteger i = menu.numberOfItems;
        NSMenuItem *item = [menu addItemWithTitle:title action:@selector(resize:) keyEquivalent:@""];
        item.tag = i;
        item.state = i == [NSUserDefaults.standardUserDefaults integerForKey:@"size"];
    }
    NSMenuItem *background = [menu addItemWithTitle:@"See-through" action:@selector(changeBackground:) keyEquivalent:@""];
    background.state = !_framed;
    NSMenu *voices = [NSMenu new];
    for (NSString *title in @[@"Off", @"Quiet", @"Normal"]) {
        NSMenuItem *item = [voices addItemWithTitle:title action:@selector(volume:) keyEquivalent:@""];
        item.tag = voices.numberOfItems - 1;
        item.state = item.tag == _output.voice.level;
        item.target = self;
    }
    [menu addItemWithTitle:@"Voices" action:nil keyEquivalent:@""].submenu = voices;
    [menu addItem:NSMenuItem.separatorItem];
    NSMenuItem *logging = [menu addItemWithTitle:@"Save typed lines for testing" action:@selector(toggleLog:) keyEquivalent:@""];
    logging.state = _testLog;
    _testFileItem = [menu addItemWithTitle:@"Show ~/Library/Logs/AphaeQuestions.txt in Finder"
        action:@selector(showLog:) keyEquivalent:@""];
    [self menuNeedsUpdate:menu];
    [menu addItemWithTitle:_panel.visible ? @"Hide" : @"Show" action:@selector(toggle:) keyEquivalent:@""];
    [menu addItemWithTitle:@"Open episode" action:@selector(full:) keyEquivalent:@""];
    [menu addItemWithTitle:@"Quit aphae" action:@selector(quit:) keyEquivalent:@""];
    for (NSMenuItem *item in menu.itemArray) item.target = self;
    self.menu = _status.menu = menu;
}
- (BOOL)audible {
    return _output.voice.level && !_sleeping && !_displayOff && !_locked && _panel.visible &&
        (_panel.occlusionState & NSWindowOcclusionStateVisible);
}
- (void)updateVoice {
    BOOL enabled = self.audible;
    if (!enabled) silence(&_output);
    [self command:'v' x:enabled y:0];
}
- (void)power:(NSNotification *)note {
    if ([note.name isEqual:NSWorkspaceWillSleepNotification]) _sleeping = YES;
    if ([note.name isEqual:NSWorkspaceDidWakeNotification]) _sleeping = NO;
    if ([note.name isEqual:NSWorkspaceScreensDidSleepNotification]) _displayOff = YES;
    if ([note.name isEqual:NSWorkspaceScreensDidWakeNotification]) _displayOff = NO;
    [self updateVoice];
}
- (void)lock:(NSNotification *)note {
    _locked = [note.name isEqual:@"com.apple.screenIsLocked"];
    [self updateVoice];
}
- (void)occlusion:(NSNotification *)note { [self updateVoice]; }
- (void)volume:(NSMenuItem *)sender {
    _output.voice.level = (int)sender.tag;
    [NSUserDefaults.standardUserDefaults setInteger:sender.tag forKey:@"voices"];
    [self updateVoice];
    [self updateMenu];
}
- (void)changeBackground:(NSMenuItem *)sender {
    _framed = !_framed;
    _panel.hasShadow = _framed;
    [NSUserDefaults.standardUserDefaults setBool:_framed forKey:@"framed"];
    self.needsDisplay = YES;
    [self updateMenu];
}
- (void)resize:(NSMenuItem *)sender {
    if (_dragging || _hold || _choice || _asked) [self cancelDrag];
    [self applySize:sender.tag];
}
- (void)applySize:(NSInteger)size {
    [NSUserDefaults.standardUserDefaults setInteger:size forKey:@"size"];
    [self show];
}
- (void)show {
    [self place];
    [_panel orderFrontRegardless];
    [self command:'s' x:0 y:0];
    [self updateMenu];
}
- (void)toggle:(id)sender {
    if (!_panel.visible) { [self show]; return; }
    [self cancelDrag];
    silence(&_output);
    [_panel orderOut:nil];
    [self command:'h' x:0 y:0];
    [self updateMenu];
}
- (NSURL *)game {
    return [NSBundle.mainBundle.bundleURL URLByAppendingPathComponent:@"Contents/Helpers/Aphae.app"];
}
// Preserve the game's isolated save folder when exercising the launcher.
- (NSArray<NSString *> *)saveArguments {
    NSArray<NSString *> *args = NSProcessInfo.processInfo.arguments;
    NSUInteger i = [args indexOfObject:@"--save-folder"];
    if (i == NSNotFound || i + 1 >= args.count) return @[];
    return [args subarrayWithRange:NSMakeRange(i, 2)];
}
- (void)full:(id)sender {
    if (_panel.visible) [self toggle:nil];
    NSWorkspaceOpenConfiguration *config = [NSWorkspaceOpenConfiguration configuration];
    config.arguments = self.saveArguments;
    [NSWorkspace.sharedWorkspace openApplicationAtURL:self.game configuration:config
        completionHandler:^(NSRunningApplication *app, NSError *error) {
            dispatch_async(dispatch_get_main_queue(), ^{
                if (error || !app || app.terminated) { [self show]; return; }
                if (self->_fullPID == app.processIdentifier) return;
                self->_fullPID = app.processIdentifier;
                [NSWorkspace.sharedWorkspace.notificationCenter addObserver:self selector:@selector(closed:)
                    name:NSWorkspaceDidTerminateApplicationNotification object:nil];
            });
        }];
}
- (void)closed:(NSNotification *)note {
    NSRunningApplication *app = note.userInfo[NSWorkspaceApplicationKey];
    if (app.processIdentifier != _fullPID) return;
    _fullPID = 0;
    [NSWorkspace.sharedWorkspace.notificationCenter removeObserver:self
        name:NSWorkspaceDidTerminateApplicationNotification object:nil];
    [self show];
}
- (void)quit:(id)sender { [NSApp terminate:nil]; }
- (void)applicationWillTerminate:(NSNotification *)note {
    silence(&_output);
    [_say cancel];
    [self endShortcut];
    if (_socket >= 0) shutdown(_socket, SHUT_RDWR);
}
- (void)disconnected {
    shutdown(_socket, SHUT_RDWR);
    dispatch_async(dispatch_get_main_queue(), ^{ [NSApp terminate:nil]; });
}

// A blocking stream on a serial queue preserves order under backpressure
// without holding up AppKit. Shutdown wakes a writer even if Unity hangs.
- (void)command:(uint8_t)command x:(uint8_t)x y:(uint8_t)y {
    if (_socket < 0) return;
    dispatch_async(_commands, ^{
        uint8_t message[] = {command, x, y};
        size_t offset = 0;
        while (offset < sizeof(message)) {
            ssize_t n = send(self->_socket, message + offset, sizeof(message) - offset, 0);
            if (n < 0 && (errno == EINTR || errno == EAGAIN)) continue;
            if (n <= 0) { [self disconnected]; return; }
            offset += n;
        }
    });
}

- (void)startPlayer {
    int pair[2];
    if (socketpair(AF_UNIX, SOCK_STREAM, 0, pair)) { [NSApp terminate:nil]; return; }
    _socket = pair[0];
    _commands = dispatch_queue_create("aphae.controls", DISPATCH_QUEUE_SERIAL);
    NSFileHandle *input = [[NSFileHandle alloc] initWithFileDescriptor:pair[1] closeOnDealloc:YES];
    _player = [NSTask new];
    _player.standardInput = input;
    NSURL *helpers = [NSBundle.mainBundle.bundleURL URLByAppendingPathComponent:@"Contents/Helpers"];
    _player.executableURL = [helpers URLByAppendingPathComponent:@"Watch"];
    NSString *player = [helpers URLByAppendingPathComponent:@"Room.app/Contents/MacOS/Aphae"].path;
    _player.arguments = [@[player, @"-batchmode", @"-noaudio", @"--corner", @"-logFile",
        [@"~/Library/Logs/AphaeCorner.log" stringByExpandingTildeInPath]]
        arrayByAddingObjectsFromArray:self.saveArguments];
    _player.terminationHandler = ^(NSTask *task) {
        dispatch_async(dispatch_get_main_queue(), ^{ [NSApp terminate:nil]; });
    };
    NSError *error;
    if (![_player launchAndReturnError:&error]) { NSLog(@"%@", error); [NSApp terminate:nil]; return; }
    [input closeFile];
    dispatch_async(dispatch_get_global_queue(QOS_CLASS_USER_INITIATED, 0), ^{ [self readFrames]; });
}

static void releasePacket(void *info, const void *bytes, size_t size) {
    CFRelease(info);
}

- (BOOL)receive:(NSMutableData *)data {
    size_t offset = 0;
    while (offset < data.length) {
        ssize_t n = recv(_socket, data.mutableBytes + offset, data.length - offset, 0);
        if (n < 0 && errno == EINTR) continue;
        if (n <= 0) return NO;
        offset += n;
    }
    return YES;
}

// Each packet is a UTF-8 caption, hit circles, speaker coordinates and
// a premultiplied RGBA frame, bottom row first. A changed pair follows it.
// Bound the queue even while AppKit tracks a menu or the Mac goes to sleep.
- (void)readFrames {
    const int w = 640;
    int h = w * 5 / 8;
    size_t bytes = 256 + w*h*4;
    while (YES) @autoreleasepool {
        NSMutableData *packet = [NSMutableData dataWithLength:bytes];
        if (![self receive:packet]) { [self disconnected]; return; }
        const uint8_t *header = packet.bytes;
        NSString *line = [NSString stringWithUTF8String:packet.bytes];
        NSMutableData *prints = nil;
        if (header[240]) {
            if (header[240] > 2) { [self disconnected]; return; }
            prints = [NSMutableData dataWithLength:header[240] * printBytes];
            if (![self receive:prints]) { [self disconnected]; return; }
        }
        NSMutableData *voice = nil;
        if (header[238] == 2) {
            NSMutableData *length = [NSMutableData dataWithLength:4];
            if (![self receive:length]) { [self disconnected]; return; }
            uint32_t bytes;
            [length getBytes:&bytes length:4];
            if (bytes > voiceLimit || bytes % 2) { [self disconnected]; return; }
            voice = [NSMutableData dataWithLength:bytes];
            if (![self receive:voice]) { [self disconnected]; return; }
        }
        NSPoint speaker = NSMakePoint(header[254] / 255., header[255] / 255.);
        CGColorSpaceRef space = CGColorSpaceCreateDeviceRGB();
        CGDataProviderRef data = CGDataProviderCreateWithData((void *)CFBridgingRetain(packet),
            packet.bytes + 256, bytes - 256, releasePacket);
        CGImageRef image = CGImageCreate(w, h, 8, 32, w*4, space, (CGBitmapInfo)kCGImageAlphaPremultipliedLast,
            data, NULL, true, kCGRenderingIntentDefault);
        CGDataProviderRelease(data);
        CGColorSpaceRelease(space);
        dispatch_sync(dispatch_get_main_queue(), ^{
            CGImageRelease(self->_image);
            self->_image = image;
            if (prints) [self hang:prints];
            if (header[238] && self.audible) speak(&self->_output, voice);
            self->_line = line;
            self->_speaker = speaker;
            const uint8_t *hits = packet.bytes;
            if (hits[253] && hits[239] < castNames().count) self->_listener = castNames()[hits[239]];
            [self setChoice:hits[253]];
            self->_count = MIN(hits[241], 5);
            self->_radius = hits[242];
            for (int i = 0; i < self->_count; i++)
                self->_people[i] = NSMakePoint(hits[243 + 2*i] / 255., hits[244 + 2*i] / 255.);
            self.needsDisplay = YES;
        });
    }
}
@end

int main(void) {
    @autoreleasepool {
        signal(SIGPIPE, SIG_IGN);
        [NSApplication sharedApplication];
        Room *room = [Room new];
        NSApp.delegate = room;
        [NSApp run];
        return 0;
    }
}
