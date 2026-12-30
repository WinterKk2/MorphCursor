// This optional UIAccess process displays only the accessible pointer.
// No input injection, hooks, command execution, file IO or plug-ins.
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <dwmapi.h>
#include <cstddef>
#include <cwchar>

namespace {
constexpr int maxSide = 256;
constexpr DWORD magic = 0x3143504d; // MPC1
// Layout shared with PointerChannel.cs. Treat everything in the mapping
// as untrusted; copy into a fixed private buffer before drawing.
struct Channel {
    DWORD version, parent;
    volatile LONG sequence;
    int side, hotspot, epoch;
    volatile LONG ready, presented;
    volatile LONG64 clientBeat, hostBeat;
    LONG64 window;
    DWORD reserved[2];
    DWORD pixels[maxSide * maxSide];
};
static_assert(offsetof(Channel, pixels) == 64);
static_assert(sizeof(Channel) == 64 + 4 * maxSide * maxSide);

bool hasUIAccess() {
    HANDLE token = nullptr;
    DWORD enabled = 0, bytes = 0;
    if (!OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, &token)) return false;
    BOOL ok = GetTokenInformation(token, TokenUIAccess, &enabled, sizeof(enabled), &bytes);
    CloseHandle(token);
    return ok && enabled != 0;
}

class PointerWindow {
    HWND window = nullptr;
    HDC dc = nullptr;
    HBITMAP dib = nullptr;
    HGDIOBJ old = nullptr;
    void* bits = nullptr;
    int side = 0, hotspot = 0;
    POINT previous{};
    bool visible = false;
    bool excludeCapture = false;
    ULONGLONG nextCheck = 0;

    // Only report success for a visible, unobstructed cursor. If another
    // surface covers the hotspot, let the client use the native fallback.
    bool unobstructed(POINT point) const {
        auto other = GetWindow(window, GW_HWNDPREV);
        for (int i = 0; other && i < 128; ++i, other = GetWindow(other, GW_HWNDPREV)) {
            RECT bounds{};
            if (!IsWindowVisible(other) || !GetWindowRect(other, &bounds) ||
                !PtInRect(&bounds, point)) continue;
            DWORD cloaked = 0;
            if (SUCCEEDED(DwmGetWindowAttribute(other, DWMWA_CLOAKED, &cloaked, sizeof(cloaked))) && cloaked)
                continue;
            return false;
        }
        return !other;
    }

public:
    ~PointerWindow() {
        if (window) DestroyWindow(window);
        if (dc && old) SelectObject(dc, old);
        if (dib) DeleteObject(dib);
        if (dc) DeleteDC(dc);
    }

    HWND handle() const { return window; }

    void setExcludeFromCapture(bool exclude) {
        if (exclude == excludeCapture || !window) return;
        excludeCapture = exclude;
        constexpr DWORD wdaNone = 0x00000000;
        constexpr DWORD wdaExcludeFromCapture = 0x00000011;
        SetWindowDisplayAffinity(window, exclude ? wdaExcludeFromCapture : wdaNone);
    }

    bool create() {
        WNDCLASSW cls{};
        cls.hInstance = GetModuleHandleW(nullptr);
        cls.lpszClassName = L"MorphCursor.AccessiblePointer";
        cls.lpfnWndProc = DefWindowProcW;
        if (!RegisterClassW(&cls)) return false;
        window = CreateWindowExW(WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE |
            WS_EX_TOOLWINDOW | WS_EX_TOPMOST, cls.lpszClassName, L"", WS_POPUP,
            0, 0, 1, 1, nullptr, nullptr, cls.hInstance, nullptr);
        if (!window) return false;
        dc = CreateCompatibleDC(nullptr);
        if (!dc) return false;
        BITMAPINFO info{};
        info.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
        info.bmiHeader.biWidth = maxSide;
        info.bmiHeader.biHeight = -maxSide;
        info.bmiHeader.biPlanes = 1;
        info.bmiHeader.biBitCount = 32;
        info.bmiHeader.biCompression = BI_RGB;
        dib = CreateDIBSection(dc, &info, DIB_RGB_COLORS, &bits, nullptr, 0);
        if (!dib || !bits) return false;
        old = SelectObject(dc, dib);
        return old && old != HGDI_ERROR;
    }

    void hide() {
        if (visible) ShowWindow(window, SW_HIDE);
        visible = false;
    }

    bool load(const DWORD* pixels, int width, int tip) {
        if (width < 1 || width > maxSide || tip < 0 || tip >= width) return false;
        bool opaque = false;
        GdiFlush();
        for (int y = 0; y < width; ++y) {
            auto dst = static_cast<DWORD*>(bits) + y * maxSide;
            const auto src = pixels + y * width;
            for (int x = 0; x < width; ++x) {
                DWORD color = src[x];
                if (color >> 31) opaque = true;
                dst[x] = color;
            }
        }
        if (!opaque) return false;
        side = width;
        hotspot = tip;
        return true;
    }

    bool draw(POINT cursor, bool changed) {
        if (!side || !IsWindow(window)) return false;
        POINT target{cursor.x - hotspot, cursor.y - hotspot};
        if (changed || !visible) {
            SIZE size{side, side};
            POINT origin{};
            BLENDFUNCTION blend{AC_SRC_OVER, 0, 255, AC_SRC_ALPHA};
            if (!UpdateLayeredWindow(window, nullptr, &target, &size, dc, &origin, 0, &blend, ULW_ALPHA))
                return false;
        }
        const auto now = GetTickCount64();
        bool check = !visible || now >= nextCheck;
        if (check || previous.x != target.x || previous.y != target.y) {
            if (!SetWindowPos(window, HWND_TOPMOST, target.x, target.y, 0, 0,
                SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_SHOWWINDOW)) return false;
            visible = true;
            previous = target;
        }
        if (!IsWindowVisible(window)) return false;
        if (check) {
            nextCheck = now + 65;
            if (!unobstructed(cursor)) return false;
        }
        return true;
    }
};

bool cursorPoint(POINT& point) {
    CURSORINFO cursor{};
    cursor.cbSize = sizeof(cursor);
    if (!GetCursorInfo(&cursor) || !(cursor.flags & CURSOR_SHOWING)) return false;
    point = cursor.ptScreenPos;
    return true;
}

int serve(Channel* data, HANDLE parent, HANDLE wake, bool (*position)(POINT&)) {
    PointerWindow pointer;
    if (!pointer.create()) return 5;
    HANDLE waitFor[] = { parent, wake };
    int epoch = 0;
    LONG read = 0;
    static DWORD pixels[maxSide * maxSide];
    pointer.setExcludeFromCapture(data->reserved[0] != 0);
    InterlockedExchange64(&data->window, reinterpret_cast<LONG64>(pointer.handle()));
    InterlockedExchange64(&data->hostBeat, GetTickCount64());
    InterlockedExchange(&data->ready, 1);
    for (;;) {
        DWORD wait = MsgWaitForMultipleObjects(2, waitFor, FALSE, epoch ? 8 : 150, QS_ALLINPUT);
        if (wait == WAIT_OBJECT_0 || wait == WAIT_FAILED) break;
        MSG msg;
        while (PeekMessageW(&msg, nullptr, 0, 0, PM_REMOVE)) {
            if (msg.message == WM_QUIT) return 0;
            DispatchMessageW(&msg);
        }
        auto now = GetTickCount64();
        if (data->version != magic || static_cast<LONG64>(now) - data->clientBeat > 1200) break;
        pointer.setExcludeFromCapture(data->reserved[0] != 0);
        bool changed = false;
        LONG seq = InterlockedCompareExchange(&data->sequence, 0, 0);
        if (read != seq && !(seq & 1)) {
            const int width = data->side, tip = data->hotspot, id = data->epoch;
            if (width < 0 || width > maxSide) break;
            if (width) CopyMemory(pixels, data->pixels, width * width * sizeof(DWORD));
            if (InterlockedCompareExchange(&data->sequence, 0, 0) != seq) continue;
            if (width && (id <= 0 || !pointer.load(pixels, width, tip))) break;
            read = seq;
            epoch = width ? id : 0;
            changed = true;
        }
        if (epoch) {
            POINT point{};
            if (!position(point) || !pointer.draw(point, changed)) {
                pointer.hide();
                InterlockedExchange(&data->presented, -epoch);
                epoch = 0;
            } else InterlockedExchange(&data->presented, epoch);
        } else if (changed) {
            pointer.hide();
            InterlockedExchange(&data->presented, 0);
        }
        InterlockedExchange64(&data->hostBeat, now);
    }
    return 0;
}
}

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR id, int) {
    if (!hasUIAccess()) return 2;
    if (!id || wcslen(id) != 32 || wcsspn(id, L"0123456789abcdef") != 32) return 3;
    wchar_t name[96]{};
    swprintf(name, 96, L"Local\\MorphCursor.Pointer.%ls", id);
    HANDLE mapping = OpenFileMappingW(FILE_MAP_READ | FILE_MAP_WRITE, FALSE, name);
    if (!mapping) return 4;
    auto data = static_cast<Channel*>(MapViewOfFile(mapping, FILE_MAP_READ | FILE_MAP_WRITE, 0, 0, sizeof(Channel)));
    wcscat(name, L".Wake");
    HANDLE wake = OpenEventW(SYNCHRONIZE, FALSE, name);
    int result = 4;
    if (data && wake && data->version == magic) {
        HANDLE parent = OpenProcess(SYNCHRONIZE, FALSE, data->parent);
        if (parent) {
            result = serve(data, parent, wake, cursorPoint);
            InterlockedExchange(&data->presented, 0);
            InterlockedExchange(&data->ready, 0);
            CloseHandle(parent);
        }
    }
    if (wake) CloseHandle(wake);
    if (data) UnmapViewOfFile(data);
    CloseHandle(mapping);
    return result;
}
