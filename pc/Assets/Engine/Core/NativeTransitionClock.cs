using System;
using System.Runtime.CompilerServices;
namespace Moonlit.Core
{
 [Serializable] public sealed class NativeTransitionClockState
 {
  public float remaining,step;
  public int mode,latch,maskIndex=-1;
  public NativeTransitionClockState Copy()=>(NativeTransitionClockState)MemberwiseClone();
 }
 public readonly struct NativeTransitionClockChange
 {
  public readonly bool changed,completed,releaseMask;
  public NativeTransitionClockChange(bool changed,bool completed,bool releaseMask){this.changed=changed;this.completed=completed;this.releaseMask=releaseMask;}
 }
 public readonly struct NativeTransitionClockRequest
 {
  public readonly bool arm,immediate,maskChanged;
  public readonly int returnCode;
  internal NativeTransitionClockRequest(bool arm,bool immediate,bool maskChanged,int returnCode){this.arm=arm;this.immediate=immediate;this.maskChanged=maskChanged;this.returnCode=returnCode;}
 }
 // Original4b740/4a5b0/b0190/48ac0:49550. Scope is the active Switch
 // command modes0/1/2. Clock state belongs to the display device/Stage,
 // separately from the last raw FADS command kept in story/bookmark state.
 public static class NativeTransitionClock
 {
  [MethodImpl(MethodImplOptions.NoInlining)]
  static float F32(float value)=>BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value));
  public static bool SupportsMode(int mode)=>(uint)mode<=2;
  public static bool Active(NativeTransitionClockState state)=>state!=null&&state.step!=0;
  public static float Progress(NativeTransitionClockState state)=>state==null?1:F32(1-state.remaining);
  public static int ControllerMultiplier(int input)=>input<0?0:input>1?(input>>1)+1:input;
  // The input controller flag is not Unity Fast. Preserve the integer result
  // selected by original40ed0; menu frame paths reset the effective value to1.
  public static int FrameMultiplier(int selectedMultiplier,bool gameplayFrame)=>gameplayFrame?selectedMultiplier:1;
  // Numeric parser and field-copy work belong to StoryMachine. This mirrors
  // 60610 mask selection and2e1b0 arm decision only; it does not start4b740.
  public static NativeTransitionClockRequest PrepareRequest(NativeTransitionClockState state,int mode,int milliseconds,int rawMask,bool preservePositiveMask)
  {
   if(state==null)throw new ArgumentNullException(nameof(state));
   if(!SupportsMode(mode))throw new ArgumentOutOfRangeException(nameof(mode));
   if(milliseconds<0)throw new ArgumentOutOfRangeException(nameof(milliseconds),"Negative mode1 request inheritance is outside active script scope");
   int prior=state.maskIndex;int requested=rawMask>0?rawMask-1:-1;
   if(rawMask<=0||!preservePositiveMask)state.maskIndex=requested;
   bool arm=mode!=1||state.maskIndex<0;
   return new NativeTransitionClockRequest(arm,arm&&milliseconds==0,prior!=state.maskIndex,mode==1&&prior>=0?0:-mode);
  }
  public static void StartTimed(NativeTransitionClockState state,int mode,int milliseconds)
  {
   if(state==null)throw new ArgumentNullException(nameof(state));
   if(!SupportsMode(mode))throw new ArgumentOutOfRangeException(nameof(mode));
   if(milliseconds<=0)throw new ArgumentOutOfRangeException(nameof(milliseconds),"Zero-duration FADS uses the original buffer-copy route");
   float units=F32(F32(milliseconds)/BitConverter.Int32BitsToSingle(0x418553f8));
   state.remaining=1;state.step=F32(-1/units);state.mode=mode;state.latch=2;
  }
  // Caller supplies the original controller multiplier, already selected for
  // this frame. Raw device values are capped as b0190 does; production device
  // polling generates1..2. Zero/negative values retain the recorded boundary
  // behavior but must not be invented to represent paused UI.
  public static NativeTransitionClockChange Tick(NativeTransitionClockState state,int deviceFrames,int controllerMultiplier)
  {
   if(state==null)throw new ArgumentNullException(nameof(state));
   if(controllerMultiplier<0)throw new ArgumentOutOfRangeException(nameof(controllerMultiplier));
   if(state.step==0)return new NativeTransitionClockChange(false,false,false);
   float before=state.remaining,oldStep=state.step;int oldMask=state.maskIndex;
   int frames=deviceFrames>1?2:deviceFrames;
   float delta=F32(F32(state.step*F32(controllerMultiplier))*F32(frames));
   state.remaining=F32(state.remaining+delta);bool completed=false;
   if(state.remaining<=0){state.remaining=0;state.step=0;completed=true;if(state.maskIndex!=-1)state.maskIndex=-1;}
   if(state.remaining>=1){state.remaining=1;state.step=-1;if(state.maskIndex!=-1)state.maskIndex=-1;}
   bool release=oldMask!=-1&&state.maskIndex==-1;
   return new NativeTransitionClockChange(before!=state.remaining||oldStep!=state.step||oldMask!=state.maskIndex,completed,release);
  }
 }
}
