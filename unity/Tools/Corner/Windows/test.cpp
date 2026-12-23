#include "view.h"
#include "questions.h"
#include <fstream>
#include <cstdio>
#include <cassert>

static int clicks,voiceFrames;
static LRESULT CALLBACK events(HWND w, UINT m, WPARAM a, LPARAM b) {
    if (m==FRAME) {
        auto &packet=*reinterpret_cast<Frame*>(b);
        if (!voiceFrames) {
            assert(packet.header[238]==2 && packet.voice.size()==6);
            Voice cursor{};
            cursor.level=1;
            voiceReplace(&cursor,packet.voice.data(),packet.voice.size());
            int16_t out[voiceBlock]{};
            assert(voiceRead(&cursor,out)==6 && out[0]==1200 && out[1]==-1200 && !out[2]);
        } else assert(!packet.header[238] && packet.voice.empty() && packet.header[241]==1);
        voiceFrames++;
        return 0;
    }
    if (m == WM_LBUTTONDOWN) ++clicks;
    return layerEvents(w,m,a,b);
}

static void pump() {
    for (int i=0; i<10; ++i) {
        MSG msg;
        while (PeekMessage(&msg,nullptr,0,0,PM_REMOVE)) {
            TranslateMessage(&msg);
            DispatchMessage(&msg);
        }
        Sleep(10);
    }
}

static void click(POINT pt, HWND expected) {
    assert(WindowFromPoint(pt) == expected);
    assert(SetCursorPos(pt.x,pt.y));
    INPUT buttons[2]{};
    buttons[0].mi.dwFlags = MOUSEEVENTF_LEFTDOWN;
    buttons[1].mi.dwFlags = MOUSEEVENTF_LEFTUP;
    assert(SendInput(2,buttons,sizeof(INPUT)) == 2);
    pump();
}

static void still(POINT at, const char *name) {
    Surface shot;
    assert(shot.resize(352,220));
    auto screen = GetDC(nullptr);
    assert(BitBlt(shot.dc,0,0,352,220,screen,at.x,at.y,SRCCOPY|CAPTUREBLT));
    ReleaseDC(nullptr,screen);
    GdiFlush();
    DWORD bytes = 352*220*4;
    BITMAPFILEHEADER file{0x4d42,54+bytes,0,0,54};
    BITMAPINFOHEADER info{40,352,-220,1,32,BI_RGB};
    FILE *out = nullptr;
    assert(!fopen_s(&out,name,"wb"));
    fwrite(&file,sizeof file,1,out);
    fwrite(&info,sizeof info,1,out);
    fwrite(shot.pixels,bytes,1,out);
    fclose(out);
}

#include "integration.h"
static void checkQuestions(const char *path,unsigned listener,int count,int minimum) {
    std::ifstream file(path);
    int seen=0,matched=0;
    for (std::string line; std::getline(file,line);) {
        auto row=questions::split(line,'|');
        for (size_t i=1;i<row.size();++i) {
            ++seen;
            int topic=questions::understand(row[i],listener);
            if (!topic) continue;
            assert(questions::topics[topic]==row.front());
            ++matched;
        }
    }
    assert(seen==count && matched>=minimum);
}

int main() {
    checkQuestions("../questions.txt",255,200,140);
    checkQuestions("../fresh.txt",0,78,60);
    checkQuestions("../round-two.txt",0,60,44);
    checkQuestions("../feelings.txt",0,196,116);
    assert(questions::understand("héllo",0)==6);
    assert(questions::understand("are you réal",0)==10);
    assert(questions::understand("hi 你好",0)==0);
    assert(questions::understand("I feel so alone",0)==13);
    assert(questions::understand("gonna die laughing",0)==0);
    SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    RECT work;
    assert(SystemParametersInfo(SPI_GETWORKAREA,0,&work,0));
    POINT at{work.right-364,work.bottom-232};
    HWND behind = CreateWindow(L"STATIC", L"", WS_POPUP|SS_NOTIFY|SS_WHITERECT,
        at.x,at.y,352,220,nullptr,nullptr,GetModuleHandle(nullptr),nullptr);
    ShowWindow(behind,SW_SHOW);
    SetForegroundWindow(behind);
    pump();
    assert(GetForegroundWindow() == behind);
    HWND w = createLayer(events);
    Surface layer;
    assert(layer.resize(352,220));
    for (int frame=0; frame<10; ++frame) {
        int center = 86+frame*20;
        for (int y=0;y<220;++y) for (int x=0;x<352;++x) {
            double coverage = std::clamp((74-std::hypot(x-center,y-110))/14,0.,1.);
            layer.pixels[y*352+x] = DWORD(255*coverage)<<24 | DWORD(86*coverage)<<16 |
                                     DWORD(64*coverage)<<8 | DWORD(163*coverage);
        }
        assert(layer.present(w,at));
        if (!frame) ShowWindow(w,SW_SHOWNOACTIVATE);
        pump();
        if (frame==0 || frame==9) {
            still(at,frame ? "end.bmp" : "start.bmp");
            int before = clicks;
            click({at.x+352-center,at.y+110},behind);
            assert(clicks == before);
            click({at.x+center,at.y+110},w);
            assert(clicks == before+1 && GetForegroundWindow()==behind);
        }
    }
    LONG mask = WS_EX_TOPMOST|WS_EX_NOACTIVATE|WS_EX_TOOLWINDOW;
    assert((GetWindowLong(w,GWL_EXSTYLE)&mask)==mask);
    Gdiplus::GdiplusStartupInput input;
    ULONG_PTR token;
    assert(Gdiplus::GdiplusStartup(&token,&input,nullptr)==Gdiplus::Ok);
    View view;
    view.at=at;
    auto frame=std::make_unique<Frame>();
    for (int i=0;i<640*400;++i) {
        BYTE *pixel=frame->room+i*4;
        if (i/640<100) { pixel[1]=190; pixel[2]=220; pixel[3]=255; }
    }
    memcpy(frame->header,"hello\nbye",10);
    frame->header[241]=1;
    frame->header[242]=20;
    frame->header[243]=frame->header[254]=128;
    frame->header[244]=frame->header[255]=150;
    frame->header[253]=1;
    view.accept(*frame);
    assert(view.person(176,90)==0 && view.person(5,5)==255);
    assert(view.paint(w,false));
    pump();
    assert(WindowFromPoint({at.x+30,at.y+10})==behind);
    assert(WindowFromPoint({at.x+30,at.y+190})==w);
    still(at,"offer.bmp");
    view.dismiss();
    view.accept(*frame);
    assert(!view.choice && view.caption.empty());
    view.framed=true;
    for (float scale : {1.f,1.5f,2.f}) {
        view.scale=scale;
        assert(view.paint(w,false));
        assert(view.layer.w==352*scale && view.layer.h==220*scale);
        assert(WindowFromPoint({at.x+30,at.y+10})==w);
    }
    // Real pipe and receiver, fake sink. Check alignment on the next frame.
    Player probe;
    probe.path=L"Player\\Aphae.exe";
    assert(probe.start(w,L" --voice-test"));
    probe.send('s');
    for (int i=0;i<40 && voiceFrames<2;i++) pump();
    assert(voiceFrames==2);
    DestroyWindow(w);
    probe.stop();
    integration(behind);
    Gdiplus::GdiplusShutdown(token);
    puts("Moving layer, hit testing and foreground passed");
}
