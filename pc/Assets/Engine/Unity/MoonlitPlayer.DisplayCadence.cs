using System;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  double cadenceRefresh,nextCadenceCheck,unreliableCadenceRefresh=double.NaN;bool cadenceConfigured;int cadenceInterval,fastCadenceFrames;
  void ConfigureDisplayCadence()
  {
   // Existing deterministic GPU audits can run without a visible swapchain.
   // The performance fixture explicitly opts into the production policy.
   bool deterministic=IsVerification&&!Environment.GetCommandLineArgs().Contains("--moonlit-perf-display-sync");
   double refresh=Screen.mainWindowDisplayInfo.refreshRate.value;
   if(refresh<=0)refresh=Screen.currentResolution.refreshRateRatio.value;
   // Occluded/background Windows swapchains can bypass vSync entirely.
   // Keep a real60Hz software cap there, including diagnostic windows.
   int interval=deterministic||!Application.isFocused||Math.Abs(refresh-unreliableCadenceRefresh)<.01?0:PcDisplayCadence.SyncInterval(refresh);
   Application.targetFrameRate=60;QualitySettings.vSyncCount=interval;
   cadenceInterval=interval;fastCadenceFrames=0;
   cadenceRefresh=refresh;cadenceConfigured=true;nextCadenceCheck=Time.realtimeSinceStartupAsDouble+1;
   Debug.Log("Display cadence refresh="+refresh+"Hz focused="+Application.isFocused+" syncInterval="+interval+" target=60Hz");
  }
  void OnApplicationFocus(bool focused)
  {
   if(cadenceConfigured)ConfigureDisplayCadence();
  }
  void CheckDisplayCadence()
  {
   if(cadenceConfigured&&cadenceInterval>0)
   {
    fastCadenceFrames=PcDisplayCadence.FastCallbackCount(fastCadenceFrames,Time.unscaledDeltaTime);
    if(fastCadenceFrames>=8)
    {
     // Drivers can also override the foreground swapchain's sync request.
     // Never let that accelerate native per-display animation callbacks.
     unreliableCadenceRefresh=cadenceRefresh;cadenceInterval=0;QualitySettings.vSyncCount=0;Application.targetFrameRate=60;
     Debug.Log("Display sync bypassed; restored60Hz software frame cap.");
    }
   }
   if(!cadenceConfigured||Time.realtimeSinceStartupAsDouble<nextCadenceCheck)return;
   nextCadenceCheck=Time.realtimeSinceStartupAsDouble+1;
   double refresh=Screen.mainWindowDisplayInfo.refreshRate.value;
   if(refresh>0&&Math.Abs(refresh-cadenceRefresh)>.01)ConfigureDisplayCadence();
  }
 }
}
