// Exercise the shipping view without launching Unity or moving the mouse.
// Use an invisible panel and record the commands that would go to the player.
#define main cornerMain
#import "main.m"
#undef main
#import <assert.h>

@interface Probe : Room
@property(nonatomic, strong) NSMutableString *sent;
@end

@implementation Probe
- (void)applySize:(NSInteger)size {} // no preference writes
- (void)command:(uint8_t)command x:(uint8_t)x y:(uint8_t)y {
    [self.sent appendFormat:@"%c", command];
}
@end

@implementation Room (Test)
- (void)checkInput:(CGFloat)width {
    _panel = [[NSPanel alloc] initWithContentRect:NSMakeRect(0, 0, width, width * 5 / 8)
        styleMask:NSWindowStyleMaskBorderless | NSWindowStyleMaskNonactivatingPanel
        backing:NSBackingStoreBuffered defer:NO];
    _panel.contentView = self;
    _panel.alphaValue = 0;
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

int main(void) {
    @autoreleasepool {
        [NSApplication sharedApplication];
        for (NSNumber *width in @[@352, @448, @576]) {
            Probe *view = [Probe new];
            view.sent = [NSMutableString string];
            [view checkInput:width.doubleValue];
        }
    }
    return 0;
}
