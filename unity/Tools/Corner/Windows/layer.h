#pragma once
#define UNICODE
#define _UNICODE
#define NOMINMAX
#include <windows.h>
#include <gdiplus.h>
#include <algorithm>
#include <cmath>
#include <vector>

struct Surface {
    HDC dc = CreateCompatibleDC(nullptr);
    HBITMAP dib = nullptr;
    HGDIOBJ original = nullptr;
    DWORD *pixels = nullptr;
    int w = 0, h = 0;

    bool resize(int width, int height) {
        if (dib && width == w && height == h) return true;
        BITMAPINFO info{};
        info.bmiHeader = {sizeof(BITMAPINFOHEADER), width, -height, 1, 32, BI_RGB};
        auto next = CreateDIBSection(dc, &info, DIB_RGB_COLORS, (void**)&pixels, nullptr, 0);
        if (!next) return false;
        auto prev = SelectObject(dc, next);
        if (dib) DeleteObject(dib);
        else original = prev;
        dib = next;
        w = width;
        h = height;
        return true;
    }

    bool present(HWND window, POINT at) {
        SIZE size{w,h};
        POINT zero{};
        BLENDFUNCTION blend{AC_SRC_OVER, 0, 255, AC_SRC_ALPHA};
        return UpdateLayeredWindow(window, nullptr, &at, &size, dc, &zero, 0, &blend, ULW_ALPHA);
    }

    ~Surface() {
        if (dib) {
            SelectObject(dc, original);
            DeleteObject(dib);
        }
        DeleteDC(dc);
    }
};

inline HWND createLayer(WNDPROC events) {
    WNDCLASS wc{};
    wc.lpfnWndProc = events;
    wc.hInstance = GetModuleHandle(nullptr);
    wc.hCursor = LoadCursor(nullptr, IDC_ARROW);
    wc.lpszClassName = L"AphaeCorner";
    RegisterClass(&wc);
    return CreateWindowEx(WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST,
        wc.lpszClassName, L"Aphae Corner", WS_POPUP, 0,0,0,0, nullptr,nullptr,wc.hInstance,nullptr);
}

inline LRESULT layerEvents(HWND w, UINT m, WPARAM a, LPARAM b) {
    if (m == WM_MOUSEACTIVATE) return MA_NOACTIVATE;
    return DefWindowProc(w,m,a,b);
}
