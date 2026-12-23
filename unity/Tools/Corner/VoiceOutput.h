#import <AudioToolbox/AudioToolbox.h>
#import "Voice.h"

// AudioQueue calls back on the main run loop, including during menu tracking.
// Dispose the queue after the last buffer drains, even on a failed start.
enum { queueBuffers = 3 };
typedef struct {
    Voice voice;
    AudioQueueRef queue;
    int queued;
    NSTimeInterval lastFill;
} VoiceOutput;

static void silence(VoiceOutput *out) {
    AudioQueueRef q = out->queue;
    out->queue = NULL;
    if (q) AudioQueueDispose(q, true);
    out->queued = 0;
    voiceClear(&out->voice);
}

static void refill(void *context, AudioQueueRef q, AudioQueueBufferRef buf) {
    VoiceOutput *out = context;
    if (q != out->queue) return;
    out->queued--;
    buf->mAudioDataByteSize = (UInt32)voiceRead(&out->voice, buf->mAudioData);
    if (buf->mAudioDataByteSize && !AudioQueueEnqueueBuffer(q, buf, 0, NULL)) {
        out->queued++;
        out->lastFill = NSProcessInfo.processInfo.systemUptime;
    }
    if (!out->queued) {
        // Disposal cannot run inside the callback.
        dispatch_async(dispatch_get_main_queue(), ^{
            if (out->queue == q && !out->queued) silence(out);
        });
    }
}

static void speak(VoiceOutput *out, NSData *data) {
    // A draining queue has retired buffers. Its remaining audio is the
    // synth's silent tail. Reopen with every buffer for the new line.
    if (out->queue && data.length) {
        UInt32 running = 0, size = sizeof running;
        if (out->queued < queueBuffers ||
            NSProcessInfo.processInfo.systemUptime - out->lastFill > .25 ||
            AudioQueueGetProperty(out->queue,kAudioQueueProperty_IsRunning,&running,&size) || !running)
            silence(out);
    }
    voiceReplace(&out->voice, data.bytes, data.length);
    if (!out->voice.count || out->queue) return;
    AudioStreamBasicDescription format = {32000,kAudioFormatLinearPCM,
        kLinearPCMFormatFlagIsSignedInteger | kLinearPCMFormatFlagIsPacked,2,1,2,1,16,0};
    if (AudioQueueNewOutput(&format, refill, out, CFRunLoopGetMain(), kCFRunLoopCommonModes,
                            0, &out->queue)) { silence(out); return; }
    for (int i = 0; i < queueBuffers; i++) {
        AudioQueueBufferRef buf;
        if (AudioQueueAllocateBuffer(out->queue, voiceBlock*2, &buf)) { silence(out); return; }
        out->queued++;
        refill(out, out->queue, buf);
    }
    if (!out->queued || AudioQueueStart(out->queue,NULL)) silence(out);
}
