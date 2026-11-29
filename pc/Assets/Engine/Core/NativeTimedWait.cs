using System;
namespace Moonlit.Core
{
 // Original WTTM stores a signed-short frame count (ae04a8) and a
 // nonzero second parameter selects callback timing (ae0a08).
 // 81dc0..81e4c allows advance input only in elapsed-frame mode.
 public sealed class NativeTimedWait
 {
  public int Remaining {get;private set;}
  public bool CallbackClock {get;}
  public bool Complete=>Remaining<=0;
  public NativeTimedWait(double seconds,int mode)
  {Remaining=Math.Max(1,(int)unchecked((short)(int)(seconds*60)));CallbackClock=unchecked((short)mode)!=0;}
  public void Tick(int elapsedFrames,bool fast,bool advance)
  {
   if(Complete)return;
   if(!CallbackClock&&(fast||advance)){Remaining=0;return;}
   Remaining=Math.Max(0,Remaining-(CallbackClock?1:Math.Max(0,elapsedFrames))*(fast?33:1));
  }
 }
}
