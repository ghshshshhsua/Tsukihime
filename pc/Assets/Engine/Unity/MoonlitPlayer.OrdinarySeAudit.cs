using System;
using System.Collections;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  IEnumerator AuditNativeOrdinarySe(Action<string,bool,string> check)
  {
   bool previousManual=nativeAudioAuditManual;StopExecution();StopAudio();nativeAudioAuditManual=true;menuOpen=true;menu.gameObject.SetActive(false);smoke=nativeSkip=sceneJumping=false;
   Command C(string op,params string[] args)=>new Command{op=op,args=args,source=op};
   var fixture=new Chapter{format=1,entryScene=1,media=chapter.media,lines=Array.Empty<Line>(),scenes=new[]{new Scene{id=1,name="ordinary native SE device",commands=new[]{C("ZZ","START"),C("SEPL","3","0","MOON_SE03001","`001:4000","`017:50"),C("SEPL","3","0","MOON_SE03001","`017:30"),C("SEFD","3")}}}};
   machine=new StoryMachine(fixture);var ev=machine.Step();yield return SyncAudio(ev);
   bool loaded=channels.TryGetValue(3,out var source)&&source.isPlaying&&source.clip!=null&&source.clip.name=="MOON_SE03001";
   check("Ordinary SEPL001 begins actual source silently",loaded&&Mathf.Abs(source.volume)<.00001f,"original6a340→9cbf0 resets gain0; no068 registration");
   if(!loaded){nativeAudioAuditManual=previousManual;yield break;}
   machine.TickNativeAudioDisplay(120);ApplyNativeAudioSettings();
   check("Ordinary SEPL001 actual source follows native absolute gain",Mathf.Abs(source.volume-.25f*NativeAudioVolume(3))<.00001f,"50 target over240 frames:120-frame native gain25");
   var current=machine.State.audio.Single(a=>a.channel==3);current.nativeFade=true;current.nativeVolume=99;current.nativeTarget=0;current.nativeStep=7;
   ev=machine.Step();yield return SyncAudio(ev);
   check("Immediate SEPL resets stale nativeFade on real source",ReferenceEquals(source,channels[3])&&source.isPlaying&&Mathf.Abs(source.volume-.3f*NativeAudioVolume(3))<.00001f&&machine.State.audio.Single(a=>a.channel==3).nativeVolume==30,"new playback gain30 replaces prior99 rather than inheriting it");
   ev=machine.Step();yield return SyncAudio(ev);
   check("SEFD still stops ordinary native-faded actual source",!source.isPlaying&&!machine.State.audio.Any(a=>a.channel==3),"ordinary immediate stop after native initialization");
   StopAudio();nativeAudioAuditManual=previousManual;
  }
 }
}
