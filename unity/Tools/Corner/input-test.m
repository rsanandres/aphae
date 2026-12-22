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
- (void)command:(uint8_t)command x:(uint8_t)x y:(uint8_t)y {
    [self.sent appendFormat:@"%c", command];
}
@end

@implementation Room (Test)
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
    [NSGraphicsContext restoreGraphicsState];
    CGImageRelease(_image);
    _image = NULL;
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
    void (^post)(NSEventType, CGFloat, CGFloat) = ^(NSEventType type, CGFloat x, CGFloat y) {
        NSEvent *event = [NSEvent mouseEventWithType:type location:NSMakePoint(x, y)
            modifierFlags:0 timestamp:NSProcessInfo.processInfo.systemUptime
            windowNumber:self->_panel.windowNumber context:nil eventNumber:1 clickCount:1 pressure:1];
        [NSApp sendEvent:event];
    };
    post(NSEventTypeLeftMouseDown, 40, 60);
    post(NSEventTypeLeftMouseDragged, 43, 60);
    post(NSEventTypeLeftMouseUp, 43, 60);
    assert([commands isEqual:@"pc"]);
    post(NSEventTypeLeftMouseDown, 40, 60);
    post(NSEventTypeLeftMouseDragged, 120, 80);
    post(NSEventTypeLeftMouseUp, 110, 90);
    assert([commands isEqual:@"pcpmd"]);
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
    assert(!_panel.keyWindow && NSEqualRects(before, _panel.frame));
    post(NSEventTypeLeftMouseDown, width / 2, 10);
    post(NSEventTypeLeftMouseDragged, width / 2 + 20, 10);
    assert(!NSEqualRects(before, _panel.frame));
    assert(commands.length == 0);
    [_panel orderOut:nil];
    _panel.contentView = nil;
}
@end

int main(void) {
    @autoreleasepool {
        [NSApplication sharedApplication];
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
