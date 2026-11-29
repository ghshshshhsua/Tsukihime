using System.Collections;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  NativeTimedWait nativeTimedWait;
  bool nativeTimedWaitAdvance;
  IEnumerator WaitNativeTime(RuntimeEvent ev)
  {
   int mode=ev.command.args.Length>1&&!string.IsNullOrEmpty(ev.command.args[1])?(int)Expression.Evaluate(ev.command.args[1],machine.Get):0;
   var wait=new NativeTimedWait(ev.seconds,mode);nativeTimedWait=wait;nativeTimedWaitAdvance=false;
   try
   {
    while(!wait.Complete)
    {
     yield return null;
     if(menuOpen||backlog){nativeTimedWaitAdvance=false;continue;}
     wait.Tick(NativeStraDisplayClock.FromNanoseconds((long)(Time.unscaledDeltaTime*1000000000.0)),Fast,nativeTimedWaitAdvance);
     nativeTimedWaitAdvance=false;
    }
   }
   finally{if(ReferenceEquals(nativeTimedWait,wait)){nativeTimedWait=null;nativeTimedWaitAdvance=false;}}
  }
 }
}
