// Test-only stand-in for the Unity executable. Only the CI work directory
// contains this Player folder. Never package it.
#include "view.h"
#include <cassert>
#include <cstdio>
#include <psapi.h>

int main(int argc,char **argv) {
    if (argc<7 || strcmp(argv[4],"--corner-pipes")) return 1;
    HANDLE input=HANDLE(_strtoui64(argv[5],nullptr,10));
    HANDLE output=HANDLE(_strtoui64(argv[6],nullptr,10));
    HANDLE answered=OpenEvent(EVENT_MODIFY_STATE,FALSE,L"CornerTestAnswer");
    auto frame=std::make_unique<Frame>();
    memset(frame->room,255,sizeof frame->room);
    frame->header[241]=1;
    frame->header[242]=32;
    frame->header[243]=frame->header[244]=128;
    frame->header[254]=128;
    frame->header[255]=150;
    // Only the pipe probe in test.cpp requests PCM.
    if (argc==8 && !strcmp(argv[7],"--voice-test")) frame->header[238]=2;
    BYTE offer=0;
    DWORD n;
    for (;;) {
        if (!WriteFile(output,frame.get(),256+sizeof frame->room,&n,nullptr)) return 2;
        if (frame->header[238]) {
            const int16_t samples[]={10000,-10000,0};
            DWORD bytes=sizeof samples;
            if (!WriteFile(output,&bytes,sizeof bytes,&n,nullptr) ||
                !WriteFile(output,samples,bytes,&n,nullptr)) return 2;
            frame->header[238]=0;
        }
        BYTE msg[3]{};
        for (DWORD pos=0;pos<3;pos+=n) {
            if (!ReadFile(input,msg+pos,3-pos,&n,nullptr)) return 0;
        }
        printf("Synthetic control %c %d %d\n",msg[0],msg[1],msg[2]);
        fflush(stdout);
        if (msg[0]=='t') {
            memcpy(frame->header,"hello\nbye",10);
            frame->header[253]=++offer;
        }
        if (msg[0]=='q' || msg[0]=='x') {
            frame->header[0]=frame->header[253]=0;
        }
        if (msg[0]=='r' && msg[1]==offer && msg[2]==6) SetEvent(answered);
    }
}
