using System.Runtime.InteropServices;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
  [DllImport("MoonlitWindowsShutdown",ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
  static extern int MoonlitPrepareWindowsShutdown();
  [DllImport("MoonlitWindowsShutdown",ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
  static extern int MoonlitShutdownGuardWindowCount();
  void OnApplicationQuit()
  {
   // UUM-146676: prevent late root-provider acquisition, then disconnect
   // existing UIA references before Unity destroys its window manager.
   int result=MoonlitPrepareWindowsShutdown();
   if(result<0)Debug.LogWarning("UI Automation shutdown preparation failed: 0x"+result.ToString("X8"));
   else if(IsVerification)Debug.Log("UI Automation shutdown prepared; guarded windows="+MoonlitShutdownGuardWindowCount());
  }
#endif
 }
}
