#pragma once
#include <stdint.h>
#include <stdlib.h>
#include <string.h>

// A single cursor, owned by the window thread. Queue only a few milliseconds
// ahead so replacing a line can ramp the next unqueued samples down to zero.
enum { voiceBlock = 320, voiceFade = 160, voiceLimit = 32*64000 };
typedef struct {
    int16_t *samples;
    size_t at, count;
    int level;
} Voice;

static void voiceClear(Voice *v) {
    free(v->samples);
    v->samples = NULL;
    v->at = v->count = 0;
}

static void voiceReplace(Voice *v, const void *pcm, size_t bytes) {
    size_t tail = v->count - v->at;
    if (tail > voiceFade) tail = voiceFade;
    size_t count = tail + bytes/2;
    int16_t *samples = count ? (int16_t *)malloc(count*2) : NULL;
    if (!samples) { voiceClear(v); return; }
    for (size_t i = 0; i < tail; i++)
        samples[i] = (int16_t)(v->samples[v->at+i] * (int)(tail-1-i) / (int)tail);
    if (bytes) memcpy(samples+tail, pcm, bytes);
    voiceClear(v);
    v->samples = samples;
    v->count = count;
}

static size_t voiceRead(Voice *v, int16_t *out) {
    size_t n = v->count - v->at;
    if (n > voiceBlock) n = voiceBlock;
    int gain = v->level == 2 ? 40 : v->level == 1 ? 12 : 0;
    for (size_t i = 0; i < n; i++) out[i] = (int16_t)(v->samples[v->at++] * gain / 100);
    if (v->at == v->count) voiceClear(v);
    return n*2;
}
