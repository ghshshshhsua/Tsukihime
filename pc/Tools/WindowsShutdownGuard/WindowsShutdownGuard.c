/* Windows shutdown lifetime adapter for Unity6000.3.10 (UUM-146676).
 * The game remains accessible while running. Only final application shutdown
 * stops new WM_GETOBJECT requests, then disconnects this process's providers.
 * Native code must remain callable after Mono and Unity start unloading.
 * See Microsoft UiaDisconnectAllProviders and GetModuleHandleEx documentation.
 */
#define UNICODE
#define _UNICODE
#define _WIN32_WINNT 0x0602
#include <windows.h>

static const WCHAR previous_property[] = L"Moonlit.Shutdown.PreviousProc.2194419d";
static LONG guarded_windows;
static LONG blocked_requests;
static DWORD install_error;

static LRESULT CALLBACK shutdown_window_proc(HWND window, UINT message, WPARAM wparam, LPARAM lparam)
{
    WNDPROC previous = (WNDPROC)GetPropW(window, previous_property);
    if (message == WM_GETOBJECT) {
        InterlockedIncrement(&blocked_requests);
        return 0;
    }
    if (message == WM_NCDESTROY) RemovePropW(window, previous_property);
    return previous ? CallWindowProcW(previous, window, message, wparam, lparam)
                    : DefWindowProcW(window, message, wparam, lparam);
}

static BOOL CALLBACK guard_window(HWND window, LPARAM unused)
{
    DWORD process;
    WCHAR class_name[64];
    WNDPROC previous, replaced;
    GetWindowThreadProcessId(window, &process);
    if (process != GetCurrentProcessId()) return TRUE;
    if (!GetClassNameW(window, class_name, 64) || lstrcmpW(class_name, L"UnityWndClass") != 0) return TRUE;
    if (GetPropW(window, previous_property)) return TRUE;
    previous = (WNDPROC)GetWindowLongPtrW(window, GWLP_WNDPROC);
    if (!previous || !SetPropW(window, previous_property, (HANDLE)previous)) {
        install_error = GetLastError(); return TRUE;
    }
    SetLastError(0);
    replaced = (WNDPROC)SetWindowLongPtrW(window, GWLP_WNDPROC, (LONG_PTR)shutdown_window_proc);
    if (!replaced && GetLastError()) {
        install_error = GetLastError(); RemovePropW(window, previous_property); return TRUE;
    }
    if (replaced && replaced != previous) SetPropW(window, previous_property, (HANDLE)replaced);
    InterlockedIncrement(&guarded_windows);
    return TRUE;
}

__declspec(dllexport) LONG MoonlitPrepareWindowsShutdown(void)
{
    HMODULE pinned, automation;
    typedef LONG (WINAPI *DisconnectProviders)(void);
    DisconnectProviders disconnect;
    /* Pin the native callback for the remaining process lifetime, even after
       Unity unloads its native plugins. No managed delegate survives shutdown. */
    if (!GetModuleHandleExW(5, (LPCWSTR)(void *)shutdown_window_proc, &pinned))
        return (LONG)(0x80070000u | (GetLastError() & 0xffffu));
    install_error = 0;
    EnumWindows(guard_window, 0);
    if (install_error) return (LONG)(0x80070000u | (install_error & 0xffffu));
    automation = GetModuleHandleW(L"UIAutomationCore.dll");
    if (!automation) return 0;
    disconnect = (DisconnectProviders)GetProcAddress(automation, "UiaDisconnectAllProviders");
    if (!disconnect) return (LONG)0x8007007fu;
    return disconnect();
}

__declspec(dllexport) LONG MoonlitShutdownGuardWindowCount(void) { return guarded_windows; }
__declspec(dllexport) LONG MoonlitShutdownBlockedRequests(void) { return blocked_requests; }
