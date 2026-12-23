// Exercise the shipping view without launching Unity or moving the mouse.
// Use an invisible panel and record the commands that would go to the player.
#define main cornerMain
#import "main.m"
#undef main
#import <assert.h>

@interface Probe : Room
@property(nonatomic, strong) NSMutableString *sent;
@property(nonatomic) uint8_t pickedRow;
@end

@implementation Probe
- (void)show {} // Episode return needs no real panel.
- (void)applySize:(NSInteger)size {} // no preference writes
- (void)command:(uint8_t)command x:(uint8_t)x y:(uint8_t)y {
    [self.sent appendFormat:@"%c", command];
    if (command == 'a') self.pickedRow = y;
}
@end

@implementation Room (Test)
- (void)checkEpisodeReturn {
    NSNotificationCenter *center = NSWorkspace.sharedWorkspace.notificationCenter;
    [center addObserver:self selector:@selector(power:) name:NSWorkspaceWillSleepNotification object:nil];
    NSRunningApplication *app = NSRunningApplication.currentApplication;
    _fullPID = app.processIdentifier;
    [self closed:[NSNotification notificationWithName:NSWorkspaceDidTerminateApplicationNotification
        object:nil userInfo:@{NSWorkspaceApplicationKey: app}]];
    assert(!_fullPID && !_sleeping);
    [center postNotificationName:NSWorkspaceWillSleepNotification object:nil];
    assert(_sleeping);
    [center removeObserver:self];
}

// Exercise the same composition that supplies WindowServer's hit region.
// Draw over an opaque frame first to catch stale pixels after a switch.
- (void)checkAlpha {
    int w = NSWidth(self.bounds), h = NSHeight(self.bounds);
    CGColorSpaceRef space = CGColorSpaceCreateDeviceRGB();
    CGContextRef bitmap = CGBitmapContextCreate(NULL, w, h, 8, 4*w, space, kCGImageAlphaPremultipliedLast);
    CGColorSpaceRelease(space);
    CGContextSetRGBFillColor(bitmap, 1, 1, 1, 1);
    CGContextFillRect(bitmap, CGRectMake(w/4, h/4, w/2, h/2));
    _image = CGBitmapContextCreateImage(bitmap);
    [NSGraphicsContext saveGraphicsState];
    NSGraphicsContext.currentContext = [NSGraphicsContext graphicsContextWithCGContext:bitmap flipped:NO];
    uint8_t *pixels = CGBitmapContextGetData(bitmap);
    _framed = YES;
    [self drawRect:self.bounds];
    assert(pixels[3] == 255);
    _framed = NO;
    _line = @"Hello";
    _speaker = NSMakePoint(.5, .68);
    [self drawRect:self.bounds];
    assert(pixels[3] == 0);
    assert(pixels[4 * (w * (h/2) + w/2) + 3] == 255); // white stays solid
    // The pill itself is narrower than its target. Keep both margins
    // clickable without turning the clear strip under the deck into a bar.
    for (int y = 1; y <= 16; y++)
        for (int x = w/2 - 32; x < w/2 + 32; x++)
            assert(pixels[4 * (w * (h-1-y) + x) + 3] != 0);
    assert(pixels[4 * (w * (h-10) + w/2 - 32) + 3] == 1);
    assert(pixels[4 * (w * (h-10) + w/2 - 33) + 3] == 0);
    assert(pixels[4 * (w * (int)(h * .205 - 15) + w/2) + 3] == 255); // bubble
    CGImageRelease(_image);
    _image = NULL;
    // Each row must have its own solid hit surface even over empty sky.
    _line = @"Soft landing?\nAnd Pip?";
    _choice = 1;
    [self drawRect:self.bounds];
    for (int row = 0; row < 2; row++) {
        NSRect box = [self choiceRect:row];
        int y = h - (int)NSMidY(box);
        for (int x = NSMinX(box) + 2; x < NSMaxX(box) - 2; x++)
            assert(pixels[4 * (w * y + x) + 3] == 255);
    }
    [NSGraphicsContext restoreGraphicsState];
    _choice = 0;
    _line = nil;
    CGContextRelease(bitmap);
}
- (void)checkInput:(CGFloat)width {
    _panel = [[NSPanel alloc] initWithContentRect:NSMakeRect(0, 0, width, width * 5 / 8)
        styleMask:NSWindowStyleMaskBorderless | NSWindowStyleMaskNonactivatingPanel
        backing:NSBackingStoreBuffered defer:NO];
    _panel.contentView = self;
    _panel.alphaValue = 0;
    [self checkAlpha];
    [_panel orderFrontRegardless];
    _count = 2;
    _radius = 27;
    _people[0] = NSMakePoint(40 / width, 60 / NSHeight(self.bounds));
    _people[1] = NSMakePoint(160 / width, 40 / NSHeight(self.bounds));
    NSRect before = _panel.frame;
    NSMutableString *commands = ((Probe *)self).sent;
    __block NSInteger clicks = 1;
    void (^post)(NSEventType, CGFloat, CGFloat) = ^(NSEventType type, CGFloat x, CGFloat y) {
        NSEvent *event = [NSEvent mouseEventWithType:type location:NSMakePoint(x, y)
            modifierFlags:0 timestamp:NSProcessInfo.processInfo.systemUptime
            windowNumber:self->_panel.windowNumber context:nil eventNumber:1 clickCount:clicks pressure:1];
        [NSApp sendEvent:event];
    };
    // Click the hanging print twice without sending the room a poke.
    // The same person can still be picked up through the enlarged print.
    [self hang:[NSMutableData dataWithLength:2 * printBytes]];
    NSRect print = [self printRect:NO];
    NSRect large = [self printRect:YES];
    assert(NSContainsRect(self.bounds, large) && !NSIntersectsRect(self.handle, large));
    for (int i = 0; i < 2; i++) {
        post(NSEventTypeLeftMouseDown, NSMidX(print), NSMidY(print));
        post(NSEventTypeLeftMouseUp, NSMidX(print), NSMidY(print));
        assert(_until > NSProcessInfo.processInfo.systemUptime && _back == i && !commands.length);
        clicks = 2;
        post(NSEventTypeLeftMouseDown, NSMidX(print), NSMidY(print));
        post(NSEventTypeLeftMouseUp, NSMidX(print), NSMidY(print));
        assert(_back == i && !commands.length);
        clicks = 1;
    }
    NSPoint saved = _people[0];
    _people[0] = NSMakePoint(.5, .5);
    post(NSEventTypeLeftMouseDown, NSMidX(large), NSMidY(large));
    post(NSEventTypeLeftMouseUp, NSMidX(large), NSMidY(large));
    assert(!_back && !commands.length);
    post(NSEventTypeLeftMouseDown, NSMidX(large), NSMidY(large));
    post(NSEventTypeLeftMouseDragged, 130, 90);
    post(NSEventTypeLeftMouseUp, 130, 90);
    assert(!_until && [commands isEqual:@"pmd"]);
    _people[0] = saved;
    [commands setString:@""];
    post(NSEventTypeLeftMouseDown, 40, 60);
    post(NSEventTypeLeftMouseDragged, 43, 60);
    post(NSEventTypeLeftMouseUp, 43, 60);
    assert([commands isEqual:@"pc"]);
    post(NSEventTypeLeftMouseDown, 40, 60);
    post(NSEventTypeLeftMouseDragged, 120, 80);
    post(NSEventTypeLeftMouseUp, 110, 90);
    assert([commands isEqual:@"pcpmd"] && !_escape);
    post(NSEventTypeLeftMouseDown, 40, 60);
    post(NSEventTypeLeftMouseDragged, -10, 60);
    post(NSEventTypeLeftMouseUp, -10, 60);
    assert([commands isEqual:@"pcpmdpmx"]);
    post(NSEventTypeLeftMouseDown, 40, 60);
    post(NSEventTypeLeftMouseDragged, 120, 80);
    [self cancelDrag];
    post(NSEventTypeLeftMouseDragged, 130, 90);
    post(NSEventTypeLeftMouseUp, 130, 90);
    assert([commands isEqual:@"pcpmdpmxpmx"]);
    [commands setString:@""];
    post(NSEventTypeLeftMouseDown, 40, 60);
    post(NSEventTypeLeftMouseDragged, 46, 60);
    post(NSEventTypeLeftMouseUp, 42, 60);
    assert([commands isEqual:@"pmc"] && !_escape);
    // A context menu can eat the left release. Dispatch a right click
    // with no menu items so this cannot wait for input on the runner.
    post(NSEventTypeLeftMouseDown, 40, 60);
    post(NSEventTypeLeftMouseDragged, 120, 80);
    post(NSEventTypeRightMouseDown, 120, 80);
    assert([commands isEqual:@"pmcpmx"] && !_escape && !_dragging);
    post(NSEventTypeLeftMouseDown, 160, 40);
    post(NSEventTypeLeftMouseDragged, 120, 80);
    post(NSEventTypeLeftMouseUp, 120, 80);
    assert([commands isEqual:@"pmcpmxpmd"] && !_escape);
    [commands setString:@""];
    post(NSEventTypeLeftMouseDown, 240, 120);
    post(NSEventTypeLeftMouseDragged, 120, 80);
    assert(!_escape && !_onPerson && [commands isEqual:@"p"]);
    post(NSEventTypeLeftMouseUp, 120, 80);
    [commands setString:@""];
    post(NSEventTypeLeftMouseDown, 40, 60);
    post(NSEventTypeLeftMouseDragged, 120, 80);
    [self menuWillOpen:self.menu];
    assert(!_escape && !_dragging && [commands isEqual:@"pmx"]);
    [commands setString:@""];
    post(NSEventTypeLeftMouseDown, 40, 60);
    [_hold fire];
    post(NSEventTypeLeftMouseUp, 40, 60);
    assert([commands isEqual:@"ptu"]);
    _speaker = _people[0];
    _line = @"You okay?\nAnd Pip?";
    [self setChoice:1];
    NSRect lower = [self choiceRect:1];
    assert(NSContainsRect(self.bounds, lower));
    post(NSEventTypeLeftMouseDown, NSMidX(lower), NSMidY(lower));
    post(NSEventTypeLeftMouseUp, NSMidX(lower), NSMidY(lower));
    assert([commands isEqual:@"ptua"] && !_outsideClick);
    for (int frame = 0; frame < 2; ++frame) {
        _line = @"You okay?\nAnd Pip?";
        [self setChoice:1];
        assert(!_line && !_choice && !_outsideClick);
    }
    _line = @"Cruising.";
    [self setChoice:0];
    assert([_line isEqual:@"Cruising."]);
    clicks = 2;
    post(NSEventTypeLeftMouseDown, NSMidX(lower), NSMidY(lower));
    post(NSEventTypeLeftMouseUp, NSMidX(lower), NSMidY(lower));
    assert([commands isEqual:@"ptua"]);
    clicks = 1;
    [self setChoice:2];
    post(NSEventTypeLeftMouseDown, 40, 60);
    post(NSEventTypeLeftMouseUp, 40, 60);
    assert([commands isEqual:@"ptuax"]);
    assert(!_outsideClick && !_choice);
    for (int corner = 0; corner < 4; corner++) {
        _speaker = NSMakePoint(corner & 1, corner >> 1);
        for (int row = 0; row < 2; row++) {
            NSRect box = [self choiceRect:row];
            assert(NSContainsRect(self.bounds, box) && !NSIntersectsRect(self.handle, box));
            [commands setString:@""];
            _line = @"Soft landing?\nAnd Pip?";
            [self setChoice:10 + corner * 2 + row];
            post(NSEventTypeLeftMouseDown, NSMidX(box), NSMidY(box));
            post(NSEventTypeLeftMouseUp, NSMidX(box), NSMidY(box));
            assert([commands isEqual:@"a"] && ((Probe *)self).pickedRow == row);
            assert(!_choice && !_outsideClick && !_line);
        }
    }
    [commands setString:@""];
    [self setChoice:3];
    post(NSEventTypeRightMouseDown, 10, 65);
    assert(!_choice && !_outsideClick && [commands isEqual:@"x"]);
    [self setChoice:4];
    [self resize:nil];
    assert(!_choice && !_outsideClick && [commands isEqual:@"xx"]);
    post(NSEventTypeLeftMouseDown, 40, 60);
    post(NSEventTypeLeftMouseDragged, -10, 60);
    post(NSEventTypeLeftMouseUp, -10, 60);
    assert(!_escape && !_hold && [commands isEqual:@"xxpmx"]);
    [commands setString:@""];
    post(NSEventTypeLeftMouseDown, 40, 60);
    [_hold fire];
    post(NSEventTypeLeftMouseDragged, 120, 80);
    post(NSEventTypeLeftMouseUp, 120, 80);
    assert([commands isEqual:@"ptmd"]);
    [commands setString:@""];
    assert(!_panel.keyWindow && NSEqualRects(before, _panel.frame));
    post(NSEventTypeLeftMouseDown, width / 2, 10);
    post(NSEventTypeLeftMouseDragged, width / 2 + 20, 10);
    assert(!NSEqualRects(before, _panel.frame));
    assert(commands.length == 0);
    [self setChoice:5];
    [self toggle:nil];
    [self setChoice:5]; // stale packet
    assert(!_choice && !_outsideClick && !_panel.visible);
    _panel.contentView = nil;
}
@end

// Exercise the same output cursor without opening an audio device.
static void checkVoice(void) {
    Voice v = { .level = 1 };
    int16_t first[640], second[640], out[voiceBlock];
    for (int i = 0; i < 640; i++) { first[i] = 10000; second[i] = -10000; }
    voiceReplace(&v, first, sizeof first);
    assert(voiceRead(&v, out) == sizeof out && out[voiceBlock-1] == 1200);
    voiceReplace(&v, second, sizeof second);
    assert(voiceRead(&v, out) == sizeof out);
    assert(out[0] > 1180 && !out[voiceFade-1] && out[voiceFade] == -1200);
    voiceReplace(&v, NULL, 0);
    assert(voiceRead(&v, out) == 2*voiceFade && !out[voiceFade-1] && !v.samples);
}

int main(void) {
    checkVoice();
    @autoreleasepool {
        [NSApplication sharedApplication];
        [[Probe new] checkEpisodeReturn];
        NSColor *night = frameColor(23 * 60);
        NSColor *day = frameColor(13 * 60);
        assert(night.redComponent < .2 && day.redComponent > .9);
        assert(frameColor(19 * 60).redComponent > night.redComponent);
        assert(frameColor(19 * 60).redComponent < day.redComponent);
        assert([frameColor(7 * 60) isEqual:frameColor(19 * 60)]);
        for (NSNumber *width in @[@352, @448, @576]) {
            Probe *view = [Probe new];
            view.sent = [NSMutableString string];
            [view checkInput:width.doubleValue];
        }
    }
    return 0;
}
