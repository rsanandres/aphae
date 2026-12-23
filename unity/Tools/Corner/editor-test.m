// A disposable foreground editor for the hosted macOS runner. Only its own
// test field is shared with the harness, never global keyboard events.
#import <Cocoa/Cocoa.h>
int main(int argc, const char **argv) {
    @autoreleasepool {
        [NSApplication sharedApplication];
        NSString *folder = @(argv[1]);
        [NSApp setActivationPolicy:NSApplicationActivationPolicyRegular];
        [NSApp finishLaunching];
        NSWindow *editor = [[NSWindow alloc] initWithContentRect:NSMakeRect(470,320,340,160)
            styleMask:NSWindowStyleMaskTitled | NSWindowStyleMaskResizable
            backing:NSBackingStoreBuffered defer:NO];
        editor.collectionBehavior = NSWindowCollectionBehaviorFullScreenPrimary;
        NSTextField *field = [[NSTextField alloc] initWithFrame:NSMakeRect(12,65,312,30)];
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
            NSString *status = [NSString stringWithFormat:@"%d %d %d %@",getpid(),NSApp.active,
                !!(editor.styleMask & NSWindowStyleMaskFullScreen), field.currentEditor.string ?: field.stringValue];
            if (![status isEqual:previous]) {
                [status writeToFile:[folder stringByAppendingPathComponent:@"state"] atomically:YES
                    encoding:NSUTF8StringEncoding error:nil];
                previous = status;
            }
        }];
        [NSApp run];
    }
}
