#pragma once
#include <array>
#include <deque>
#include <mutex>
#include <string>
#include <thread>
#include <vector>
#include "../Voice.h"

constexpr UINT FRAME = WM_APP+1;
constexpr int pictureBytes = 64+192*144*4;
struct Frame {
    BYTE header[256], room[640*400*4], pictures[2][pictureBytes];
    std::vector<BYTE> voice;
};

struct Player {
    HWND host{};
    HANDLE controls{}, frames{}, process{}, job{}, ready{};
    std::mutex lock;
    std::deque<std::array<BYTE,3>> queue;
    std::thread reader,writer;
    std::wstring path;

    bool read(void *dest, DWORD size) {
        auto p=static_cast<BYTE*>(dest);
        DWORD n;
        while (size) {
            if (!ReadFile(frames,p,size,&n,nullptr) || !n) return false;
            p+=n;
            size-=n;
        }
        return true;
    }

    void receive() {
        auto packet=std::make_unique<Frame>();
        while (read(packet->header,256) && read(packet->room,sizeof packet->room)) {
            int count=packet->header[240];
            if (count>2 || !read(packet->pictures,count*pictureBytes)) break;
            packet->voice.clear();
            if (packet->header[238]==2) {
                DWORD bytes;
                if (!read(&bytes,4) || bytes>voiceLimit || bytes%2) break;
                packet->voice.resize(bytes);
                if (!read(packet->voice.data(),bytes)) break;
            }
            // At most one frame waiting for the UI, even during menu tracking.
            SendMessage(host,FRAME,0,reinterpret_cast<LPARAM>(packet.get()));
        }
        PostMessage(host,WM_CLOSE,0,0);
    }

    void send(char action, int x=0, int y=0) {
        std::lock_guard guard(lock);
        if (action=='m' && !queue.empty() && queue.back()[0]=='m') queue.pop_back();
        queue.push_back({BYTE(action),BYTE(x),BYTE(y)});
        SetEvent(ready);
    }

    void transmit() {
        for (;;) {
            WaitForSingleObject(ready,INFINITE);
            for (;;) {
                std::array<BYTE,3> msg;
                {
                    std::lock_guard guard(lock);
                    if (queue.empty()) break;
                    msg=queue.front();
                    queue.pop_front();
                }
                DWORD n;
                if (!msg[0] || !WriteFile(controls,msg.data(),3,&n,nullptr) || n!=3) {
                    CloseHandle(controls); // EOF lets OnApplicationQuit save before the deadline.
                    return;
                }
            }
        }
    }

    bool start(HWND window, std::wstring args) {
        host=window;
        job=CreateJobObject(nullptr,nullptr);
        JOBOBJECT_EXTENDED_LIMIT_INFORMATION limits{};
        limits.BasicLimitInformation.LimitFlags=JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
        if (!SetInformationJobObject(job,JobObjectExtendedLimitInformation,&limits,sizeof limits)) return false;
        SECURITY_ATTRIBUTES sa{sizeof sa,nullptr,TRUE};
        HANDLE input,output;
        ready=CreateEvent(nullptr,FALSE,FALSE,nullptr);
        if (!ready || !CreatePipe(&input,&controls,&sa,65536) || !CreatePipe(&frames,&output,&sa,65536) ||
            !SetHandleInformation(controls,HANDLE_FLAG_INHERIT,0) ||
            !SetHandleInformation(frames,HANDLE_FLAG_INHERIT,0)) return false;

        // Attach at creation, leaving no interval for an orphaned suspended player.
        SIZE_T bytes=0;
        InitializeProcThreadAttributeList(nullptr,1,0,&bytes);
        std::vector<BYTE> buffer(bytes);
        STARTUPINFOEX si{};
        si.StartupInfo.cb=sizeof si;
        si.StartupInfo.dwFlags=STARTF_USESHOWWINDOW;
        si.StartupInfo.wShowWindow=SW_HIDE;
        si.lpAttributeList=reinterpret_cast<LPPROC_THREAD_ATTRIBUTE_LIST>(buffer.data());
        if (!InitializeProcThreadAttributeList(si.lpAttributeList,1,0,&bytes) ||
            !UpdateProcThreadAttribute(si.lpAttributeList,0,PROC_THREAD_ATTRIBUTE_JOB_LIST,&job,sizeof job,nullptr,nullptr)) return false;
        auto cmd=L"\""+path+L"\" -batchmode -noaudio --corner --corner-pipes "+
            std::to_wstring(UINT_PTR(input))+L" "+std::to_wstring(UINT_PTR(output))+args;
        PROCESS_INFORMATION pi{};
        BOOL ok=CreateProcess(path.c_str(),cmd.data(),nullptr,nullptr,TRUE,EXTENDED_STARTUPINFO_PRESENT,
                              nullptr,nullptr,&si.StartupInfo,&pi);
        DeleteProcThreadAttributeList(si.lpAttributeList);
        CloseHandle(input);
        CloseHandle(output);
        if (!ok) return false;
        CloseHandle(pi.hThread);
        process=pi.hProcess;
        reader=std::thread(&Player::receive,this);
        writer=std::thread(&Player::transmit,this);
        return true;
    }

    void stop() {
        send(0);
        // Keep draining frames while the renderer exits. Destruction of the
        // window before stop() also releases a reader blocked in SendMessage.
        WaitForSingleObject(process,3000);
        CloseHandle(job);
        writer.join();
        reader.join();
        CloseHandle(process);
        CloseHandle(frames);
        CloseHandle(ready);
    }
};
