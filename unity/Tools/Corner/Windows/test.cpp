#include "layer.h"
#include <cstdio>
#include <cassert>

static int clicks;
static LRESULT CALLBACK events(HWND w, UINT m, WPARAM a, LPARAM b) {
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

int main() {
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
    puts("Moving layer, hit testing and foreground passed");
}
