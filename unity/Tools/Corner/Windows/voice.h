#pragma once
#include <mmsystem.h>
#include "../Voice.h"
#pragma comment(lib,"winmm.lib")

// CALLBACK_WINDOW keeps buffer ownership on the same thread as menu and
// visibility changes. No mixer volume changes, no device between lines.
struct VoiceOutput {
    Voice voice{};
    HWAVEOUT device{};
    WAVEHDR buffers[3]{};
    int16_t samples[3][voiceBlock]{};
    int queued{};

    void silence() {
        if (device) {
            waveOutReset(device);
            for (auto &b:buffers) waveOutUnprepareHeader(device,&b,sizeof b);
            waveOutClose(device);
            device=nullptr;
        }
        queued=0;
        voiceClear(&voice);
    }

    void fill(WAVEHDR *b) {
        b->dwBufferLength=DWORD(voiceRead(&voice,reinterpret_cast<int16_t*>(b->lpData)));
        if (b->dwBufferLength && !waveOutWrite(device,b,sizeof *b)) queued++;
    }

    void done(HWAVEOUT source,WAVEHDR *b) {
        if (!device || source!=device || !(b->dwFlags & WHDR_DONE)) return;
        queued--;
        fill(b);
        if (!queued) silence();
    }

    void speak(HWND host,const std::vector<BYTE> &data) {
        voiceReplace(&voice,data.data(),data.size());
        if (!voice.count || device) return;
        WAVEFORMATEX format{WAVE_FORMAT_PCM,1,32000,64000,2,16,0};
        if (waveOutOpen(&device,WAVE_MAPPER,&format,DWORD_PTR(host),0,CALLBACK_WINDOW)) {
            device=nullptr;
            voiceClear(&voice);
            return;
        }
        for (int i=0;i<3;i++) {
            auto &b=buffers[i];
            b={};
            b.lpData=reinterpret_cast<char*>(samples[i]);
            b.dwBufferLength=sizeof samples[i];
            if (waveOutPrepareHeader(device,&b,sizeof b)) { silence(); return; }
            fill(&b);
        }
        if (!queued) silence();
    }
};
