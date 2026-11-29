Windows shutdown lifetime adapter

Reason: Unity6000.3.10 leaves a UI Automation root provider callable after its native window manager is destroyed. Captured native exception: read at null+0xe0 in UnityPlayer RVA0xb2e6e0, immediately before UiaHostProviderFromHwnd. UUM-146676 is fixed upstream in6000.3.21.

MoonlitPlayer.OnApplicationQuit calls this adapter only at final shutdown. It subclasses only this process's UnityWndClass windows, returns0 for late WM_GETOBJECT, forwards every other message, and calls UiaDisconnectAllProviders. It does not alter accessibility during gameplay or any other process/system settings. The native callback module is pinned until process termination so it outlives Mono/plugin unloading. A managed delegate cannot safely serve this callback after Mono unloads.

Build with Tools/WindowsShutdownGuard/Build.ps1 -Compiler <path-to-tcc.exe> -Test. The checked build used official TinyCC0.9.27 x86_64 Windows; archive SHA25634a721949a2583fdff725312da092fa0f5f1f284b702e6f811c6954714faabb2. Compiler source: https://download.savannah.gnu.org/releases/tinycc/tcc-0.9.27-win64-bin.zip

The16 native fixture assertions check active accessibility, shutdown-only suppression, unrelated-message forwarding, repeated preparation, destruction forwarding and DLL lifetime after FreeLibrary. Real-player regression includes the formerly failing quick exits at three resolutions, a live UIA client and full scene playback. Repeated rendering in the UIA fixture holds the window open; it is not counted as additional glyph coverage.

References:
https://unity.com/releases/editor/whats-new/6000.3.21f1
https://learn.microsoft.com/en-us/windows/win32/api/uiautomationcoreapi/nf-uiautomationcoreapi-uiadisconnectallproviders
https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowlongptrw
https://learn.microsoft.com/en-us/windows/win32/api/libloaderapi/nf-libloaderapi-getmodulehandleexw
