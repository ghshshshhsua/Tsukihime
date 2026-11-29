using System;
using System.Collections.Generic;
using System.Linq;
namespace Moonlit.Core
{
 [Serializable] public sealed class NativePreloadEntry
 {
  public string asset;public int filter,brightness,contrast;public uint color=0xffffff;
 }
 public sealed partial class StoryMachine
 {
  // Switch77790 SPFC7e874/SPRD7e214/SPRC7ae54 maintain thirty cache
  // descriptors. They never assign a visible/pending layer or its priority.
  RuntimeEvent ExecuteNativeFullStoryEffect(Command c)
  {
   // Verified original778a8 trace reaches77814 with no callee/state write.
   // STQK is an obsolete spelling on this Switch build; SQK2 is separate.
   if(c.op=="STQK")return RuntimeEvent.Of(EventKind.Continue,c);
   if(c.op=="STTR")
   {
    int slot=(int)N(c,0);if((uint)slot>=40)return RuntimeEvent.Of(EventKind.Continue,c);
    int mode=(int)N(c,1),packed=mode<1?-1:(short)((mode-1)|((short)(int)N(c,2)<<12));GetLayer(slot).nativeTopMask=packed;
    var live=NativeLiveLayer(slot);if(live!=null&&!string.IsNullOrEmpty(live.asset))live.nativeTopMask=packed;
    State.nativeTopMaskResource=mode-1;
    return RuntimeEvent.Of(EventKind.Stage,c);
   }
   if(c.op=="STNS")
   {
    int slot=(int)N(c,0);if((uint)slot>=40)return RuntimeEvent.Of(EventKind.Continue,c);
    int mode=(ushort)(int)N(c,1);if(mode>12)mode=0;var pending=GetLayer(slot);pending.nativeNoiseMode=mode;pending.nativeNoiseClock=mode<=2?3:1;
    var live=NativeLiveLayer(slot);if(live!=null){if(live.nativeNoise==null)live.nativeNoise=new NativeNoiseState();live.nativeNoise.mode=mode;live.nativeNoise.clock=mode<=2?3:1;live.nativeNoiseMode=mode;}
    return RuntimeEvent.Of(EventKind.Stage,c);
   }
   if(c.op=="MSQK")
   {
    int ms=(int)N(c,0,1000);if((uint)ms>10000)ms=1000;
    State.nativeMessageShake=new NativeMessageShakeState{duration=ms,amplitudeX=(float)N(c,2,5)*448/720,amplitudeY=(float)N(c,1,5)*640/1280};
    return RuntimeEvent.Of(EventKind.Stage,c);
   }
   if(c.op=="FCLN"||c.op=="FCSP")
   {
    if(State.nativeFocusLines==null)State.nativeFocusLines=new NativeFocusLineState();
    NativeFocusLines.Configure(State.nativeFocusLines,c.op=="FCLN"?(int)N(c,5):0,c.op=="FCSP"?unchecked((int)N(c,0)*60)/1000:0);
    return RuntimeEvent.Of(EventKind.Stage,c);
   }
   if(c.op=="SPRC"){if(State.nativePreloads==null)State.nativePreloads=new List<NativePreloadEntry>();State.nativePreloads.Clear();return RuntimeEvent.Of(EventKind.Stage,c);}
   if(c.op=="SPFC"||c.op=="SPRD")
   {
    if(NativeScriptScanning)return RuntimeEvent.Of(EventKind.Continue,c);
    if(State.nativePreloads==null)State.nativePreloads=new List<NativePreloadEntry>();
    string asset=A(c,1).ToUpperInvariant();
    // Original56720 performs a name lookup, never a layer-slot conversion.
    // Full23000-name lookup for the source SPFC(26,26) returns short-1.
    if(int.TryParse(asset,out _)&&!imageInfo.ContainsKey(asset))return RuntimeEvent.Of(EventKind.Continue,c);
    void Cache(int x,int y,int filter,int brightness,int contrast,uint color,bool compareParameters)
    {
     string key=x==0&&y==0?asset:asset+"_"+x.ToString("D2")+"_"+y.ToString("D2");
     // Native7e3xx/7e874 drops generated names whose original descriptor is -1.
     // Only source-executed declarations qualify; missing real art stays fatal.
     if(!imageInfo.ContainsKey(key))
     {
      if(chapter.nativeUnmappedPreloads?.Contains(key,StringComparer.OrdinalIgnoreCase)==true)return;
      throw new InvalidOperationException("Preload image missing from pack: "+key);
     }
     if(State.nativePreloads.Any(v=>v.asset==key&&(!compareParameters||(v.filter==filter&&v.brightness==brightness&&v.contrast==contrast&&v.color==color))))return;
     if(State.nativePreloads.Count<30)State.nativePreloads.Add(new NativePreloadEntry{asset=key,filter=filter,brightness=brightness,contrast=contrast,color=color});
    }
    if(c.op=="SPFC")
    {
     string raw=A(c,7);uint color=0xffffff;
     if(raw!=""){if(raw.StartsWith("0x",StringComparison.OrdinalIgnoreCase))color=Convert.ToUInt32(raw.Substring(2),16);else color=uint.Parse(raw,System.Globalization.CultureInfo.InvariantCulture);}
     Cache((int)N(c,4),(int)N(c,5),(int)N(c,6),(int)N(c,2),(int)N(c,3),color,true);
    }
    else
    {
     int x=(int)N(c,2),y=(int)N(c,3),lastX=(int)N(c,4),lastY=(int)N(c,5);var l=State.layers.FirstOrDefault(v=>v.slot==(int)N(c,0,-1));
     int dx=Math.Max(1,lastX-x),dy=Math.Max(1,lastY-y);
     // Native preload visits the end points, not every frame in the range.
     for(int ix=x;ix<=lastX;ix+=dx)for(int iy=y;iy<=lastY;iy+=dy)
      Cache(ix,iy,l?.filter??0,(int)Math.Round(((l?.brightness??1)-1)*255),(int)Math.Round(((l?.contrast??1)-1)*100),l?.filter==1?((uint)(l.red*255)<<16)|((uint)(l.green*255)<<8)|(uint)(l.blue*255):0xffffff,false);
    }
    return RuntimeEvent.Of(EventKind.Stage,c);
   }
   // Remaining commands stay explicit until their renderer has an independent
   // native oracle; accepting them as Continue would conceal missing effects.
   return Diagnostic(c,"Full-story effect renderer has not been qualified: "+c.op);
  }
 }
}
