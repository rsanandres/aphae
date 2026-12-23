#include "view.h"
#include "questions.h"
#include "voice.h"
#include <shellapi.h>
#include <shlobj.h>
#include <shellscalingapi.h>
#include <fstream>
#include <commctrl.h>
#include <wtsapi32.h>

namespace {
using namespace std;
constexpr UINT TRAY=WM_APP+2, REOPEN=WM_APP+3;
constexpr UINT toggleVisibility=7;
constexpr COLORREF cream=RGB(255,245,217);
HBRUSH creamBrush;
bool composing;
const UINT taskbarCreated=RegisterWindowMessage(L"TaskbarCreated");
HWND host,editor,field,previous;
HFONT font;
HANDLE episode;
NOTIFYICONDATA tray{sizeof tray};
wstring prefs,logPath,saveArgs;
Player player;
View view;
VoiceOutput output;
bool locked,suspended;
bool hidden,away,logging,leftSide,topSide;
int sizeIndex,typing,person;
wstring monitor;
ULONGLONG emptySince,pressedAt,lastPick;
POINT start,origin;
bool pressed,dragging,grip,printPress,asked,wasDown,wasSecondary;

POINT cursor() {
    POINT p{};
    GetCursorPos(&p);
    return p;
}

void savePlacement() {
    auto save=[](const wchar_t *key,int value) {
        WritePrivateProfileString(L"room",key,to_wstring(value).c_str(),prefs.c_str());
    };
    save(L"size",sizeIndex);
    save(L"left",leftSide);
    save(L"top",topSide);
    save(L"frame",view.framed);
    WritePrivateProfileString(L"room",L"display",monitor.c_str(),prefs.c_str());
}

MONITORINFOEX info(HMONITOR display) {
    MONITORINFOEX mi{sizeof mi};
    GetMonitorInfo(display,&mi);
    return mi;
}

BOOL CALLBACK findDisplay(HMONITOR display,HDC,LPRECT,LPARAM target) {
    if (monitor!=info(display).szDevice) return TRUE;
    *reinterpret_cast<HMONITOR*>(target)=display;
    return FALSE;
}

HMONITOR display() {
    HMONITOR found=MonitorFromPoint({0,0},MONITOR_DEFAULTTOPRIMARY);
    if (!monitor.empty()) EnumDisplayMonitors(nullptr,nullptr,findDisplay,reinterpret_cast<LPARAM>(&found));
    return found;
}

void redraw() {
    if (!hidden && !away) view.paint(host,dragging && !grip && person!=255);
}

void place() {
    auto screen=display();
    auto r=info(screen).rcWork;
    UINT dpi=96,y=96;
    GetDpiForMonitor(screen,MDT_EFFECTIVE_DPI,&dpi,&y);
    view.scale=dpi/96.f;
    int gap=int(round(12*view.scale));
    InflateRect(&r,-gap,-gap);
    constexpr float sizes[]={352,448,576};
    view.width=min({sizes[sizeIndex],(r.right-r.left)/view.scale,(r.bottom-r.top)*1.6f/view.scale});
    view.height=view.width*.625f;
    view.at={leftSide ? r.left : r.right-LONG(round(view.width*view.scale)),
             topSide ? r.top : r.bottom-LONG(round(view.height*view.scale))};
    redraw();
}

bool fullscreen() {
    HWND w=GetForegroundWindow();
    if (!w || w==host || w==editor || w==GetShellWindow() || IsIconic(w)) return false;
    // Maximized apps with custom chrome can fill the entire monitor.
    if (IsZoomed(w) && (GetWindowLong(w,GWL_STYLE)&WS_CAPTION)==WS_CAPTION) return false;
    wchar_t name[128]{};
    GetClassName(w,name,128);
    if (!wcscmp(name,L"WorkerW") || !wcscmp(name,L"Progman") || !wcscmp(name,L"Shell_TrayWnd")) return false;
    auto screen=display();
    auto r=info(screen).rcMonitor;
    RECT client;
    if (!GetClientRect(w,&client)) return false;
    MapWindowPoints(w,nullptr,reinterpret_cast<POINT*>(&client),2);
    return client.left<=r.left && client.top<=r.top && client.right>=r.right && client.bottom>=r.bottom;
}

void finish(bool submit) {
    if (!editor) return;
    wchar_t line[97]{};
    if (submit) GetWindowText(field,line,97);
    HWND old=editor;
    editor=field=nullptr;
    if (GetForegroundWindow()==old && IsWindow(previous)) SetForegroundWindow(previous);
    DestroyWindow(old);
    DeleteObject(font);
    if (!*line) { player.send('x'); return; }
    for (auto &c : line) if (c && (iswcntrl(c) || c==0x2028 || c==0x2029)) c=L' ';
    char utf8[400]{};
    WideCharToMultiByte(CP_UTF8,0,line,-1,utf8,sizeof utf8,nullptr,nullptr);
    int topic=questions::understand(utf8,view.listener);
    player.send('r',typing,topic);
    if (logging) ofstream(logPath.c_str(),ios::app)<<utf8<<"\t"<<questions::topics[topic]<<"\n";
}

LRESULT CALLBACK fieldEvents(HWND w,UINT m,WPARAM a,LPARAM b,UINT_PTR,DWORD_PTR) {
    if (m==WM_IME_STARTCOMPOSITION) composing=true;
    if (m==WM_IME_ENDCOMPOSITION) {
        composing=false;
        emptySince=GetTickCount64();
    }
    return DefSubclassProc(w,m,a,b);
}

LRESULT CALLBACK editEvents(HWND w,UINT m,WPARAM a,LPARAM b) {
    if (m==WM_CTLCOLOREDIT) {
        SetBkColor(HDC(a),cream);
        SetTextColor(HDC(a),RGB(36,26,56));
        return LRESULT(creamBrush);
    }
    if (m==WM_ACTIVATE && LOWORD(a)==WA_INACTIVE) PostMessage(w,WM_CLOSE,0,0);
    if (m==WM_CLOSE) { finish(false); return 0; }
    if (m==WM_COMMAND && HIWORD(a)==EN_CHANGE) emptySince=GetTickCount64();
    return DefWindowProc(w,m,a,b);
}

void say(POINT p,int id) {
    previous=GetForegroundWindow();
    typing=id;
    int width=int(250*view.scale),height=int(27*view.scale);
    int x=clamp<int>(p.x-width/2,view.at.x,view.at.x+max(0,view.layer.w-width));
    int y=clamp<int>(p.y-height/2,view.at.y,view.at.y+max(0,view.layer.h-height));
    editor=CreateWindowEx(WS_EX_TOOLWINDOW|WS_EX_TOPMOST,L"AphaeSay",L"",WS_POPUP,
                          x,y,width,height,host,nullptr,GetModuleHandle(nullptr),nullptr);
    if (!editor) { player.send('x'); return; }
    field=CreateWindow(L"EDIT",L"",WS_CHILD|WS_VISIBLE|ES_AUTOHSCROLL,5,3,width-10,height-6,
                       editor,nullptr,GetModuleHandle(nullptr),nullptr);
    composing=false;
    SetWindowSubclass(field,fieldEvents,1,0);
    SendMessage(field,EM_SETCUEBANNER,TRUE,LPARAM(L"say something"));
    SendMessage(field,EM_SETLIMITTEXT,48,0);
    font=CreateFont(int(-16*view.scale),0,0,0,FW_NORMAL,0,0,0,DEFAULT_CHARSET,0,0,0,0,L"Segoe UI");
    SendMessage(field,WM_SETFONT,WPARAM(font),TRUE);
    player.send('q',id);
    emptySince=GetTickCount64();
    ShowWindow(editor,SW_SHOW);
    SetForegroundWindow(editor);
    SetFocus(field);
    if (!field || GetFocus()!=field || GetForegroundWindow()!=editor) finish(false);
}

void reset() {
    pressed=dragging=asked=printPress=grip=false;
    if (!view.choice) KillTimer(host,2);
    UnregisterHotKey(host,1);
    if (GetCapture()==host) ReleaseCapture();
}

void cancel() {
    view.dismiss();
    reset();
    if (editor) finish(false);
    else player.send('x');
    place();
}

void updateVoice() {
    bool enabled=output.voice.level && !hidden && !away && !locked && !suspended;
    if (!enabled) output.silence();
    player.send('v',enabled);
}

void visibility(bool hide,bool covered) {
    bool before=hidden || away;
    hidden=hide;
    away=covered;
    if (before==(hidden || away)) return;
    updateVoice();
    if (hidden || away) {
        cancel();
        ShowWindow(host,SW_HIDE);
        player.send('h');
    } else {
        place();
        ShowWindow(host,SW_SHOWNOACTIVATE);
        player.send('s');
    }
}

void down(POINT p) {
    if (editor) { finish(false); return; }
    if (pressed) cancel();
    float x=(p.x-view.at.x)/view.scale,y=(p.y-view.at.y)/view.scale;
    if (view.choice) {
        int id=view.choice;
        KillTimer(host,2);
        view.dismiss();
        redraw();
        lastPick=GetTickCount64();
        if (view.row(2).Contains(x,y)) say(p,id);
        else if (view.row(0).Contains(x,y)) player.send('a',id,0);
        else if (view.row(1).Contains(x,y)) player.send('a',id,1);
        else player.send('x');
        return;
    }
    pressedAt=GetTickCount64();
    if (lastPick && pressedAt-lastPick<GetDoubleClickTime()) return;
    start=p;
    origin=view.at;
    pressed=true;
    SetCapture(host);
    SetTimer(host,2,30,nullptr);
    grip=view.grip().Contains(x,y);
    if (grip) { view.until=0; return; }
    person=view.person(x,y);
    printPress=view.count && ((person==255 && view.paper(false).Contains(x,y)) ||
                               (pressedAt<view.until && view.paper(true).Contains(x,y)));
    if (!printPress) {
        view.until=0;
        player.send('p',person);
    }
}

void sendAt(char cmd,POINT p) {
    int x=MulDiv(p.x-view.at.x,255,view.layer.w);
    int y=255-MulDiv(p.y-view.at.y,255,view.layer.h);
    player.send(cmd,clamp(x,0,255),clamp(y,0,255));
}

// A background window's capture is limited. Track only an existing drag
// over transparent gaps and outside the room, without activating the host.
void track(POINT p,bool release) {
    if (!pressed) return;
    int dx=p.x-start.x,dy=p.y-start.y;
    bool moved=hypot(dx,dy)>4*view.scale;
    if (!dragging && moved) {
        if (printPress) {
            if (person==255) { reset(); return; }
            printPress=false;
            view.until=0;
            player.send('p',person);
        }
        dragging=true;
        asked=false;
        RegisterHotKey(host,1,MOD_NOREPEAT,VK_ESCAPE);
    }
    if (dragging && grip) {
        view.at={origin.x+dx,origin.y+dy};
        SetWindowPos(host,nullptr,view.at.x,view.at.y,0,0,SWP_NOSIZE|SWP_NOACTIVATE|SWP_NOZORDER);
    } else if (dragging && person!=255 && !release) sendAt('m',p);
    else if (!release && !asked && !grip && !dragging && !printPress && person!=255 &&
             GetTickCount64()-pressedAt>=500) {
        asked=true;
        player.send('t');
    }
    if (!release) return;
    if (printPress) {
        lastPick=GetTickCount64();
        view.back=lastPick<view.until && !view.back && view.count>1;
        view.until=lastPick+5000;
    } else if (grip && dragging) {
        auto mi=info(MonitorFromWindow(host,MONITOR_DEFAULTTONEAREST));
        monitor=mi.szDevice;
        leftSide=view.at.x*2+view.layer.w<mi.rcWork.left+mi.rcWork.right;
        topSide=view.at.y*2+view.layer.h<mi.rcWork.top+mi.rcWork.bottom;
        savePlacement();
    } else if (asked) player.send('u');
    else if (!grip) {
        RECT r;
        GetWindowRect(host,&r);
        if (PtInRect(&r,p)) sendAt(dragging && moved ? 'd' : 'c',p);
        else player.send('x');
    }
    reset();
    place();
}

void openEpisode() {
    if (episode) return;
    visibility(true,away);
    STARTUPINFO si{sizeof si};
    PROCESS_INFORMATION pi{};
    auto cmd=L"\""+player.path+L"\""+saveArgs;
    if (!CreateProcess(player.path.c_str(),cmd.data(),nullptr,nullptr,FALSE,0,nullptr,nullptr,&si,&pi)) {
        visibility(false,fullscreen());
        return;
    }
    CloseHandle(pi.hThread);
    episode=pi.hProcess;
}

void menu() {
    if (pressed || editor || view.choice) cancel();
    previous=GetForegroundWindow();
    HMENU popup=CreatePopupMenu();
    auto item=[&](int id,const wchar_t *title,bool checked=false) {
        AppendMenu(popup,MF_STRING|(checked?MF_CHECKED:0),id,title);
    };
    item(1,L"Small",sizeIndex==0);
    item(2,L"Medium",sizeIndex==1);
    item(3,L"Large",sizeIndex==2);
    item(4,L"See-through",!view.framed);
    HMENU voices=CreatePopupMenu();
    AppendMenu(voices,MF_STRING,10,L"Off");
    AppendMenu(voices,MF_STRING,11,L"Quiet");
    AppendMenu(voices,MF_STRING,12,L"Normal");
    CheckMenuRadioItem(voices,10,12,10+output.voice.level,MF_BYCOMMAND);
    AppendMenu(popup,MF_POPUP,UINT_PTR(voices),L"Voices");
    AppendMenu(popup,MF_SEPARATOR,0,nullptr);
    item(5,L"Save typed lines for testing",logging);
    if (GetFileAttributes(logPath.c_str())!=INVALID_FILE_ATTRIBUTES) item(6,L"Show AphaeQuestions.txt in Explorer");
    item(toggleVisibility,hidden?L"Show":L"Hide");
    item(8,L"Open episode");
    item(9,L"Quit aphae");
    POINT p=cursor();
    SetForegroundWindow(host);
    int id=TrackPopupMenu(popup,TPM_RETURNCMD|TPM_RIGHTBUTTON,p.x,p.y,0,host,nullptr);
    DestroyMenu(popup);
    PostMessage(host,WM_NULL,0,0);
    if (GetForegroundWindow()==host && IsWindow(previous)) SetForegroundWindow(previous);
    switch (id) {
        case 1: case 2: case 3:
            sizeIndex=id-1;
            savePlacement();
            visibility(false,fullscreen());
            place();
            break;
        case 4: view.framed=!view.framed; savePlacement(); redraw(); break;
        case 5: logging=!logging; break;
        case 6: ShellExecute(nullptr,L"open",L"explorer.exe",(L"/select,\""+logPath+L"\"").c_str(),nullptr,SW_SHOW); break;
        case toggleVisibility: SendMessage(host,WM_COMMAND,toggleVisibility,0); break;
        case 8: openEpisode(); break;
        case 10: case 11: case 12:
            output.voice.level=id-10;
            WritePrivateProfileString(L"room",L"voices",to_wstring(id-10).c_str(),prefs.c_str());
            updateVoice();
            break;
        case 9: PostMessage(host,WM_CLOSE,0,0); break;
    }
}

LRESULT CALLBACK events(HWND w,UINT m,WPARAM a,LPARAM b) {
    if (taskbarCreated && m==taskbarCreated) Shell_NotifyIcon(NIM_ADD,&tray);
    switch (m) {
        case MM_WOM_DONE:
            if (output.device && fullscreen()) output.silence();
            else output.done(reinterpret_cast<HWAVEOUT>(a),reinterpret_cast<WAVEHDR*>(b));
            return 0;
        case FRAME:
            if (!hidden && !away) {
                auto &frame=*reinterpret_cast<Frame*>(b);
                if (frame.header[238] && output.voice.level && !locked && !suspended && !fullscreen())
                    output.speak(host,frame.voice);
                bool offered=view.choice!=0;
                view.accept(*reinterpret_cast<Frame*>(b));
                if (view.choice && !offered) SetTimer(host,2,30,nullptr);
                if (offered && !view.choice && !pressed) KillTimer(host,2);
                redraw();
            } else if (reinterpret_cast<Frame*>(b)->header[240]) {
                view.accept(*reinterpret_cast<Frame*>(b));
                view.dismiss();
            }
            return 0;
        case REOPEN: visibility(false,fullscreen()); return 0;
        case WM_COMMAND:
            if (LOWORD(a)==toggleVisibility) visibility(!hidden,fullscreen());
            return 0;
        case WM_SETCURSOR: {
            POINT p=cursor();
            if (view.grip().Contains((p.x-view.at.x)/view.scale,(p.y-view.at.y)/view.scale)) {
                SetCursor(LoadCursor(nullptr,IDC_HAND));
                return TRUE;
            }
            break;
        }
        case WM_LBUTTONDOWN: down(cursor()); return 0;
        case WM_LBUTTONUP: track(cursor(),true); return 0;
        case WM_MOUSEMOVE: if (pressed) track(cursor(),false); return 0;
        case WM_HOTKEY: cancel(); return 0;
        case WM_CAPTURECHANGED: if (pressed) cancel(); return 0;
        case WM_RBUTTONUP: menu(); return 0;
        case TRAY: if (b==WM_RBUTTONUP || b==WM_LBUTTONUP) menu(); return 0;
        case WM_WTSSESSION_CHANGE:
            if (a==WTS_SESSION_LOCK || a==WTS_SESSION_UNLOCK) {
                locked=a==WTS_SESSION_LOCK;
                updateVoice();
                if (locked) finish(false);
            }
            return 0;
        case WM_POWERBROADCAST:
            if (a==PBT_APMSUSPEND || a==PBT_APMRESUMEAUTOMATIC || a==PBT_APMRESUMESUSPEND) {
                suspended=a==PBT_APMSUSPEND;
                updateVoice();
                if (suspended) finish(false);
            }
            return TRUE;
        case WM_DISPLAYCHANGE: case WM_SETTINGCHANGE: case WM_DPICHANGED:
            if (host && !dragging) SetTimer(w,3,100,nullptr);
            return 0;
        case WM_TIMER:
            if (a==3) { KillTimer(w,3); if (!dragging) place(); }
            if (a==1) {
                if (WaitForSingleObject(player.process,0)==WAIT_OBJECT_0) { PostMessage(w,WM_CLOSE,0,0); return 0; }
                if (episode && WaitForSingleObject(episode,0)==WAIT_OBJECT_0) {
                    CloseHandle(episode);
                    episode=nullptr;
                    visibility(false,fullscreen());
                }
                visibility(hidden,fullscreen());
                if (editor && !composing && !GetWindowTextLength(field) && GetTickCount64()-emptySince>=8000) finish(false);
            } else if (a==2) {
                // GetAsyncKeyState reports physical buttons, unlike WM_LBUTTONDOWN.
                bool swapped=GetSystemMetrics(SM_SWAPBUTTON)!=0;
                bool held=(GetAsyncKeyState(swapped ? VK_RBUTTON : VK_LBUTTON)&0x8000)!=0;
                bool secondary=(GetAsyncKeyState(swapped ? VK_LBUTTON : VK_RBUTTON)&0x8000)!=0;
                if (pressed) track(cursor(),!held);
                else if (view.choice && ((held && !wasDown) || (secondary && !wasSecondary)) &&
                         WindowFromPoint(cursor())!=host) cancel();
                wasDown=held;
                wasSecondary=secondary;
            }
            return 0;
        case WM_QUERYENDSESSION: return TRUE;
        case WM_ENDSESSION:
            if (!a) return 0;
            // Windows may terminate us as soon as this handler returns.
            [[fallthrough]];
        case WM_CLOSE:
            if (editor) finish(false);
            output.silence();
            WTSUnRegisterSessionNotification(w);
            Shell_NotifyIcon(NIM_DELETE,&tray);
            DestroyWindow(w);
            player.stop();
            PostQuitMessage(0);
            return 0;
    }
    return layerEvents(w,m,a,b);
}
}

int WINAPI wWinMain(HINSTANCE instance,HINSTANCE,PWSTR,int) {
    HANDLE single=CreateMutex(nullptr,FALSE,L"Local\\AphaeCorner");
    if (!single) return 1;
    if (GetLastError()==ERROR_ALREADY_EXISTS) {
        if (HWND running=FindWindow(L"AphaeCorner",nullptr)) PostMessage(running,REOPEN,0,0);
        return 0;
    }
    wchar_t path[MAX_PATH]{};
    if (!GetModuleFileName(nullptr,path,MAX_PATH)) return 1;
    player.path=wstring(path).substr(0,wstring(path).find_last_of(L'\\')+1)+L"Player\\Aphae.exe";
    int argc;
    auto argv=CommandLineToArgvW(GetCommandLine(),&argc);
    for (int i=1;i+1<argc;++i) if (!wcscmp(argv[i],L"--save-folder"))
        saveArgs=L" --save-folder \""+wstring(argv[i+1])+L"\"";
    LocalFree(argv);
    if (FAILED(SHGetFolderPath(nullptr,CSIDL_LOCAL_APPDATA,nullptr,0,path))) return 1;
    wstring dir=wstring(path)+L"\\Aphae Corner";
    CreateDirectory(dir.c_str(),nullptr);
    prefs=dir+L"\\Room.ini";
    logPath=dir+L"\\AphaeQuestions.txt";
    auto get=[](const wchar_t *key) {return GetPrivateProfileInt(L"room",key,0,prefs.c_str());};
    sizeIndex=get(L"size")%3;
    leftSide=get(L"left")!=0;
    topSide=get(L"top")!=0;
    output.voice.level=GetPrivateProfileInt(L"room",L"voices",1,prefs.c_str());
    if (output.voice.level<0 || output.voice.level>2) output.voice.level=1;
    view.framed=get(L"frame")!=0;
    GetPrivateProfileString(L"room",L"display",L"",path,MAX_PATH,prefs.c_str());
    monitor=path;
    Gdiplus::GdiplusStartupInput input;
    ULONG_PTR token;
    if (Gdiplus::GdiplusStartup(&token,&input,nullptr)!=Gdiplus::Ok) return 1;
    WNDCLASS wc{};
    wc.lpfnWndProc=editEvents;
    wc.hInstance=instance;
    wc.lpszClassName=L"AphaeSay";
    wc.hbrBackground=creamBrush=CreateSolidBrush(cream);
    RegisterClass(&wc);
    host=createLayer(events);
    if (!host || !player.start(host,L" -logFile \""+dir+L"\\Room.log\""+saveArgs)) return 1;
    WTSRegisterSessionNotification(host,NOTIFY_FOR_THIS_SESSION);
    tray.hWnd=host;
    tray.uID=1;
    tray.uFlags=NIF_MESSAGE|NIF_ICON|NIF_TIP;
    tray.uCallbackMessage=TRAY;
    tray.hIcon=ExtractIcon(instance,player.path.c_str(),0);
    if (UINT_PTR(tray.hIcon)<=1) tray.hIcon=LoadIcon(nullptr,IDI_APPLICATION);
    wcscpy_s(tray.szTip,L"aphae");
    Shell_NotifyIcon(NIM_ADD,&tray);
    if (fullscreen()) visibility(false,true);
    else {
        hidden=true;
        visibility(false,false);
    }
    SetTimer(host,1,300,nullptr);
    MSG msg;
    while (GetMessage(&msg,nullptr,0,0)>0) {
        if (field && !composing && msg.hwnd==field && msg.message==WM_KEYDOWN) {
            if (msg.wParam==VK_TAB) continue;
            if (msg.wParam==VK_RETURN || msg.wParam==VK_ESCAPE) {
                finish(msg.wParam==VK_RETURN);
                continue;
            }
        }
        TranslateMessage(&msg);
        DispatchMessage(&msg);
    }
    Gdiplus::GdiplusShutdown(token);
    return 0;
}
