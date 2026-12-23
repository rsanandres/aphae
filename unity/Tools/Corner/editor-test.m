// A disposable foreground editor for the hosted macOS runner. Only its own
// test field is shared with the harness, never global keyboard events.
#import <Cocoa/Cocoa.h>
int main(int argc, const char **argv) {
    @autoreleasepool {
        [NSApplication sharedApplication];
        NSString *folder = @(argv[1]);
        [NSApp setActivationPolicy:NSApplicationActivationPolicyRegular];
        // Give the foreground app a real menu bar whose owner we can check.
        NSMenu *bar = [NSMenu new];
        NSMenuItem *app = [bar addItemWithTitle:@"Test Editor" action:NULL keyEquivalent:@""];
        app.submenu = [[NSMenu alloc] initWithTitle:@"Test Editor"];
        [app.submenu addItemWithTitle:@"Quit Test Editor" action:@selector(terminate:) keyEquivalent:@"q"];
        NSApp.mainMenu = bar;
        [NSApp finishLaunching];
        NSWindow *editor = [[NSWindow alloc] initWithContentRect:NSMakeRect(60,320,760,160)
            styleMask:NSWindowStyleMaskTitled | NSWindowStyleMaskResizable
            backing:NSBackingStoreBuffered defer:NO];
        editor.collectionBehavior = NSWindowCollectionBehaviorFullScreenPrimary;
        NSTextField *field = [[NSTextField alloc] initWithFrame:NSMakeRect(12,65,736,30)];
        field.font = [NSFont monospacedSystemFontOfSize:10 weight:NSFontWeightRegular];
        field.usesSingleLineMode = YES;
        [editor.contentView addSubview:field];
        [editor makeKeyAndOrderFront:nil];
        [editor makeFirstResponder:field];
        [NSApp activateIgnoringOtherApps:YES];
        __block NSString *previous;
        [NSTimer scheduledTimerWithTimeInterval:.02 repeats:YES block:^(NSTimer *timer) {
            NSFileManager *files = NSFileManager.defaultManager;
            NSString *command = [folder stringByAppendingPathComponent:@"toggle"];
            if ([files fileExistsAtPath:command]) {
                [files removeItemAtPath:command error:nil];
                [editor toggleFullScreen:nil];
            }
            if ([files fileExistsAtPath:[folder stringByAppendingPathComponent:@"quit"]]) [NSApp terminate:nil];
            // The editor reports its own state. Keep the first three fields
            // suitable for the launcher's readiness check.
            NSText *input = field.currentEditor;
            NSRect frame = editor.frame;
            NSPoint end = [editor convertPointToScreen:NSMakePoint(NSMaxX(field.frame)-15, NSMidY(field.frame))];
            NSString *status = [NSString stringWithFormat:
                @"%d %d %d %d %d %d %d %d %.0f %.0f %.0f %.0f %.0f %.0f:%@",
                getpid(), editor.keyWindow, !!(editor.styleMask & NSWindowStyleMaskFullScreen),
                NSApp.active, input && editor.firstResponder == input,
                NSWorkspace.sharedWorkspace.menuBarOwningApplication.processIdentifier,
                (int)editor.windowNumber, editor.visible && !editor.miniaturized,
                frame.origin.x, frame.origin.y, frame.size.width, frame.size.height, end.x,
                CGDisplayBounds(CGMainDisplayID()).size.height - end.y, input.string ?: field.stringValue];
            if (![status isEqual:previous]) {
                [status writeToFile:[folder stringByAppendingPathComponent:@"state"] atomically:YES
                    encoding:NSUTF8StringEncoding error:nil];
                previous = status;
            }
        }];
        [NSApp run];
    }
}
