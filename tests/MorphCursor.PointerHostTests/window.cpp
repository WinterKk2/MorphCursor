// Uses the real layered-window code on an isolated desktop. Never requests
// UIAccess, installs a pointer, switches desktops or changes system trust.
#include "../../src/MorphCursor.PointerHost/pointer.cpp"
#include <cstdio>
#include <cassert>

int wmain(int argc, wchar_t** argv) {
    assert(!hasUIAccess());
    wchar_t name[100]{};
    swprintf(name, 100, L"MorphCursor.Test.%lu", GetCurrentProcessId());
    HDESK original = GetThreadDesktop(GetCurrentThreadId());
    HDESK desk = CreateDesktopW(name, nullptr, nullptr, 0, GENERIC_ALL, nullptr);
    assert(desk && SetThreadDesktop(desk));
    if (argc == 2) {
        assert(wcslen(argv[1]) == 32);
        swprintf(name, 100, L"Local\\MorphCursor.Pointer.%ls", argv[1]);
        HANDLE mapping = OpenFileMappingW(FILE_MAP_READ | FILE_MAP_WRITE, FALSE, name);
        assert(mapping);
        auto data = static_cast<Channel*>(MapViewOfFile(mapping, FILE_MAP_READ | FILE_MAP_WRITE, 0, 0, sizeof(Channel)));
        assert(data && data->version == magic);
        wcscat(name, L".Wake");
        HANDLE wake = OpenEventW(SYNCHRONIZE, FALSE, name);
        HANDLE parent = OpenProcess(SYNCHRONIZE, FALSE, data->parent);
        assert(wake && parent);
        int code = serve(data, parent, wake, [](POINT& p) { p = {123, 456}; return true; });
        CloseHandle(parent);
        CloseHandle(wake);
        UnmapViewOfFile(data);
        CloseHandle(mapping);
        assert(SetThreadDesktop(original));
        assert(CloseDesktop(desk));
        return code;
    }
    {
        PointerWindow window;
        assert(window.create());
        DWORD pixels[64 * 64]{};
        assert(!window.load(pixels, 0, 0));
        assert(!window.load(pixels, 257, 32));
        assert(!window.load(pixels, 64, 64));
        assert(!window.load(pixels, 64, 24));
        for (int i = 20; i < 52; ++i) pixels[64 * i + i] = 0xffffdd44;
        assert(window.load(pixels, 64, 24));
        auto hwnd = window.handle();
        LONG flags = GetWindowLongW(hwnd, GWL_EXSTYLE);
        LONG required = WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_LAYERED | WS_EX_TOOLWINDOW;
        assert((flags & required) == required);
        for (int i = 0; i < 80; ++i) {
            assert(window.draw({160 + i, 170 + i}, i % 3 == 0));
            RECT r{};
            assert(GetWindowRect(hwnd, &r) && r.left == 136 + i && r.top == 146 + i && r.right - r.left == 64);
            assert(IsWindowVisible(hwnd) && GetForegroundWindow() != hwnd);
        }
        window.hide();
        assert(!IsWindowVisible(hwnd));
        assert(window.draw({150,160}, false) && IsWindowVisible(hwnd));
        window.hide();
        puts("PASS isolated layered window, frame bounds, invisible images, 80 positions, click-through flags, hide and resume");
    }
    assert(SetThreadDesktop(original));
    assert(CloseDesktop(desk));
    return 0;
}
