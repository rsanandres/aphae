#include <tlhelp32.h>
#include <psapi.h>
#include <shlobj.h>

static HANDLE child(DWORD hostPID) {
    HANDLE snapshot=CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS,0);
    PROCESSENTRY32 e{sizeof e};
    HANDLE result=nullptr;
    if (Process32First(snapshot,&e)) do {
        if (e.th32ParentProcessID==hostPID && !wcscmp(e.szExeFile,L"Aphae.exe")) {
            result=OpenProcess(SYNCHRONIZE|PROCESS_TERMINATE|PROCESS_QUERY_LIMITED_INFORMATION,FALSE,e.th32ProcessID);
            break;
        }
    } while (Process32Next(snapshot,&e));
    CloseHandle(snapshot);
    return result;
}

static PROCESS_INFORMATION launch() {
    STARTUPINFO si{sizeof si};
    PROCESS_INFORMATION pi{};
    assert(CreateProcess(L"Corner.exe",nullptr,nullptr,nullptr,FALSE,0,nullptr,nullptr,&si,&pi));
    CloseHandle(pi.hThread);
    return pi;
}

static void openField(HWND room,HWND behind) {
    // Leave the double-click guard from the preceding choice.
    Sleep(GetDoubleClickTime()+50);
    RECT r;
    assert(GetWindowRect(room,&r));
    assert(SetCursorPos(r.left+176,r.top+110));
    mouse_event(MOUSEEVENTF_LEFTDOWN,0,0,0,0);
    for (int i=0;i<8;++i) pump();
    mouse_event(MOUSEEVENTF_LEFTUP,0,0,0,0);
    pump();
    assert(GetForegroundWindow()==behind);
    click({r.left+264,r.top+143},room);
    HWND editing=FindWindow(L"AphaeSay",nullptr);
    assert(editing && GetForegroundWindow()==editing);
    assert(FindWindowEx(editing,nullptr,L"EDIT",nullptr));
}

static void integration(HWND behind) {
    HANDLE answer=CreateEvent(nullptr,TRUE,FALSE,L"CornerTestAnswer");
    for (int scenario=0;scenario<3;++scenario) {
        auto pi=launch();
        HANDLE renderer=nullptr;
        for (int i=0;i<40 && !renderer;++i) {
            pump();
            renderer=child(pi.dwProcessId);
        }
        assert(renderer);
        HWND room=FindWindow(L"AphaeCorner",nullptr);
        assert(room);
        for (int i=0;i<30 && !IsWindowVisible(room);++i) pump();
        assert(IsWindowVisible(room));
        if (scenario==0) {
            assert(AreDpiAwarenessContextsEqual(GetWindowDpiAwarenessContext(room),
                                                  DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2));
            // Drive the same Hide/Show command as the tray without opening Explorer.
            SendMessage(room,WM_COMMAND,7,0);
            assert(!IsWindowVisible(room));
            SendMessage(room,WM_COMMAND,7,0);
            assert(IsWindowVisible(room));
            SendMessage(room,WM_COMMAND,7,0);
            assert(!IsWindowVisible(room));
            auto duplicate=launch();
            assert(WaitForSingleObject(duplicate.hProcess,3000)==WAIT_OBJECT_0);
            CloseHandle(duplicate.hProcess);
            pump();
            assert(IsWindowVisible(room) && FindWindow(L"AphaeCorner",nullptr)==room);
            SetWindowPos(behind,nullptr,40,40,0,0,SWP_NOSIZE|SWP_NOZORDER);
            SetForegroundWindow(behind);
            pump();

            openField(room,behind);
            keybd_event(VK_ESCAPE,0,0,0);
            keybd_event(VK_ESCAPE,0,KEYEVENTF_KEYUP,0);
            pump();
            assert(!FindWindow(L"AphaeSay",nullptr) && GetForegroundWindow()==behind);

            openField(room,behind);
            click({90,90},behind);
            assert(!FindWindow(L"AphaeSay",nullptr) && GetForegroundWindow()==behind);

            wchar_t local[MAX_PATH]{};
            assert(SUCCEEDED(SHGetFolderPath(nullptr,CSIDL_LOCAL_APPDATA,nullptr,0,local)));
            auto log=std::wstring(local)+L"\\Aphae Corner\\AphaeQuestions.txt";
            assert(GetFileAttributes(log.c_str())==INVALID_FILE_ATTRIBUTES);
            openField(room,behind);
            for (BYTE key : {'H','I','\r'}) {
                keybd_event(key,0,0,0);
                keybd_event(key,0,KEYEVENTF_KEYUP,0);
            }
            pump();
            assert(WaitForSingleObject(answer,2000)==WAIT_OBJECT_0);
            assert(GetForegroundWindow()==behind);
            assert(GetFileAttributes(log.c_str())==INVALID_FILE_ATTRIBUTES);
            PROCESS_MEMORY_COUNTERS counters{sizeof counters};
            FILETIME created,exited;
            ULARGE_INTEGER kernel{},user{};
            if (GetProcessMemoryInfo(pi.hProcess,&counters,sizeof counters) &&
                GetProcessTimes(pi.hProcess,&created,&exited,(FILETIME*)&kernel,(FILETIME*)&user))
                printf("Host working set %llu KiB, CPU %llu ms during synthetic interaction\n",
                       counters.WorkingSetSize/1024,(kernel.QuadPart+user.QuadPart)/10000);
            PostMessage(room,WM_CLOSE,0,0);
        } else if (scenario==1) assert(TerminateProcess(pi.hProcess,1));
        else assert(TerminateProcess(renderer,1));
        assert(WaitForSingleObject(pi.hProcess,6000)==WAIT_OBJECT_0);
        assert(WaitForSingleObject(renderer,3000)==WAIT_OBJECT_0);
        DWORD code;
        assert(GetExitCodeProcess(scenario==1 ? renderer : pi.hProcess,&code));
        if (scenario!=1) assert(code==0);
        if (!scenario) assert(GetExitCodeProcess(renderer,&code) && code==0);
        CloseHandle(renderer);
        CloseHandle(pi.hProcess);
    }
    CloseHandle(answer);
}
