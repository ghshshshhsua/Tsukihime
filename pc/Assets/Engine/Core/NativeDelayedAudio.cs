using System;
using System.Collections.Generic;
using System.Linq;
namespace Moonlit.Core
{
 [Serializable] public sealed class NativeDelayedAudioTask
 {
  public short remaining,fadeMs=-1;public int kind;public string asset;public int volume=-1;public bool loop;public int pan,classification;
  public NativeDelayedAudioTask Copy()=>(NativeDelayedAudioTask)MemberwiseClone();
 }
 [Serializable] public sealed class NativeDelayedAudioState
 {
  public NativeDelayedAudioTask[] tasks=Enumerable.Range(0,20).Select(_=>new NativeDelayedAudioTask()).ToArray();
  public NativeDelayedAudioState Copy()=>new NativeDelayedAudioState{tasks=tasks.Select(t=>t.Copy()).ToArray()};
 }
 public readonly struct NativeDelayedAudioAction
 {
  public readonly int channel;public readonly string kind;public readonly float rate;public readonly int target;
  public NativeDelayedAudioAction(int channel,string kind,float rate=0,int target=0){this.channel=channel;this.kind=kind;this.rate=rate;this.target=target;}
 }
 public static class NativeDelayedAudio
 {
  static int Number(Command c,int i,Func<string,double> get,int fallback=0)=>i<c.args.Length&&!string.IsNullOrEmpty(c.args[i])?(short)(int)Expression.Evaluate(c.args[i],get):fallback;
  static int Option(Command c,string key,Func<string,double> get,int fallback=0){string prefix="`"+key+":";foreach(var a in c.args)if(a.StartsWith(prefix,StringComparison.Ordinal))return (short)(int)Expression.Evaluate(a.Substring(prefix.Length),get);return fallback;}
  public static void Clear(NativeScanAudioMetadata requests,NativeDelayedAudioState delayed)
  {delayed.tasks=Enumerable.Range(0,20).Select(_=>new NativeDelayedAudioTask()).ToArray();requests.unresolvedDelayedAudio=false;}
  public static short Frames(int milliseconds)
  {
   int triple=(short)milliseconds*3;
   return (short)(unchecked((uint)(triple+98))<99?1:(triple+49)/50);
  }
  // Root calls before ordinary metadata observer/Step; true intercepts the command.
  public static bool TryExecute(RuntimeState state,NativeScanAudioMetadata requests,NativeDelayedAudioState delayed,Command command,Func<string,double> get,Func<string,bool> hasAsset,List<NativeDelayedAudioAction> output)
  {
   if(command.op!="SEPL"&&command.op!="SEFD"&&command.op!="SEVL")return false;
   int raw=Number(command,0,get)%20;bool timed=command.args.Any(a=>a.StartsWith("`068:",StringComparison.Ordinal));
   if((command.op=="SEPL"||command.op=="SEVL")&&raw<0)throw new InvalidOperationException("Negative channel unsupported for native audio job");
   int first=raw<0?0:raw,last=raw<0?19:raw;
   if(timed)
   {
    for(int channel=first;channel<=last;channel++)
    {
     if(delayed.tasks[channel].kind!=0)Flush(state,requests,delayed,channel,output);
     var job=new NativeDelayedAudioTask{remaining=Frames(Option(command,"068",get)),fadeMs=(short)Option(command,"001",get,-1),kind=command.op=="SEPL"?1:command.op=="SEFD"?2:3,volume=command.op=="SEFD"?-1:unchecked((sbyte)Option(command,"017",get,-1)),pan=Option(command,"018",get,-1)};
     if(command.op=="SEPL")
     {
      string asset=command.args.Length>2?command.args[2].ToUpperInvariant():"";job.asset=hasAsset(asset)?asset:null;job.loop=Number(command,1,get)!=0;
      job.classification=Option(command,"070",get,0);
     }
     delayed.tasks[channel]=job;
    }
    Gate(requests,delayed);return true;
   }
   for(int channel=first;channel<=last;channel++)
   {
    var job=delayed.tasks[channel];
    if(command.op=="SEPL")job.remaining=0;
    else if(command.op=="SEFD"&&job.kind==1&&job.remaining>0){job.remaining=0;job.kind=0;}
    else if(command.op=="SEVL"&&job.kind==1){job.volume=unchecked((sbyte)Math.Max(0,Math.Min(100,Option(command,"017",get))));Gate(requests,delayed);return true;}
   }
   Gate(requests,delayed);return false;
  }
  public static void Tick(RuntimeState state,NativeScanAudioMetadata requests,NativeDelayedAudioState delayed,int elapsedFrames,int pauseGate,List<NativeDelayedAudioAction> output)
  {
   if(pauseGate!=0)return;
   short frames=(short)elapsedFrames;
   for(int channel=0;channel<20;channel++){var job=delayed.tasks[channel];if(job.remaining<=0)continue;job.remaining=(short)(job.remaining-frames);if(job.remaining<=0)Flush(state,requests,delayed,channel,output);}
   Gate(requests,delayed);
  }
  // Conservative until scan/task interaction is wired: even dormant kind1 remains
  // significant (a later068 flushes it, and SEVL may still edit its volume).
  static void Gate(NativeScanAudioMetadata requests,NativeDelayedAudioState delayed)=>requests.unresolvedDelayedAudio=delayed.tasks.Any(t=>t.kind!=0);
  static AudioChannel Channel(RuntimeState state,int channel){var result=state.audio.Find(a=>a.channel==channel);if(result==null){result=new AudioChannel{channel=channel};state.audio.Add(result);}return result;}
  static void Gain(AudioChannel audio,float current,float target,float rate,bool stop=false)
  {
   audio.nativeFade=true;audio.nativeVolume=current;audio.nativeTarget=target;audio.nativeStep=Math.Abs(rate);audio.nativeScriptVolume=(int)target;audio.volume=target*.01;audio.fadeFrames=audio.fadeFrame=0;audio.stopAfterFade=stop;
  }
  public static void Flush(RuntimeState state,NativeScanAudioMetadata requests,NativeDelayedAudioState delayed,int channel,List<NativeDelayedAudioAction> output)
  {
   var job=delayed.tasks[channel];var metadata=requests.se[channel];var existing=state.audio.Find(a=>a.channel==channel);
   if(job.kind==1)
   {
    int duration=job.fadeMs;if(duration>0&&existing!=null&&existing.stopAfterFade)duration+=1000;
    metadata.requestedAsset=job.asset;metadata.lastLoopAsset=job.loop?job.asset:null;metadata.loop=job.loop?1:0;metadata.actorClassification=unchecked((sbyte)job.classification);
    if(job.asset!=null)
    {
     var audio=Channel(state,channel);audio.asset=job.asset;audio.loop=job.loop;audio.sample=0;audio.finished=false;audio.nativeActorClassification=job.classification;
     float target=job.volume<0?100:job.volume;
     if(job.classification>0&&!NativeActorAudio.Enabled(state,job.classification))target=0;
     float initialRate=duration<2?0:((target*1000f)/60f)/duration;
     output?.Add(new NativeDelayedAudioAction(channel,"play",initialRate,(int)target));
     // 65780 follows device Play with9d0b0 based on the *previous stored*
     // volume, overwriting the initial9cbf0 fade rate on the device state.
     float finalRate=job.volume<0?initialRate:(((target-metadata.volume)*1000f)/60f)/Math.Max(1,duration);
     Gain(audio,duration<2?target:0,target,finalRate);metadata.volume=job.volume<0?100:(int)target;
     if(job.volume>=0)output?.Add(new NativeDelayedAudioAction(channel,"gain",finalRate,(int)target));
    }
    else
    {
     // Original65780 also issues Play(-1) when lookup failed; the backend
     // stops its previous handle before rejecting invalid typed resource0.
     state.audio.RemoveAll(a=>a.channel==channel);output?.Add(new NativeDelayedAudioAction(channel,"stop"));
     metadata.volume=job.volume<0?100:job.classification>0&&!NativeActorAudio.Enabled(state,job.classification)?0:job.volume;
    }
    metadata.pan=job.pan<0?0:Math.Max(-1000,Math.Min(1000,(job.pan*1000-64000)/64));
   }
   else if(job.kind==2)
   {
    if(job.fadeMs<1||metadata.volume<1){state.audio.RemoveAll(a=>a.channel==channel);output?.Add(new NativeDelayedAudioAction(channel,"stop"));}
    else if(existing!=null){float rate=((metadata.volume*1000f)/60f)/job.fadeMs;Gain(existing,(float)(existing.CurrentVolume*100),0,rate,true);output?.Add(new NativeDelayedAudioAction(channel,"fade-out",rate));}
    metadata.lastLoopAsset=null;metadata.volume=0;
   }
   else if(job.kind==3&&job.volume>=0)
   {
    float rate=(((job.volume-metadata.volume)*1000f)/60f)/Math.Max(1,(int)job.fadeMs);
    if(existing!=null){float now=(float)(existing.CurrentVolume*100);Gain(existing,Math.Abs(rate)>=BitConverter.Int32BitsToSingle(0x44d05555)?job.volume:now,job.volume,rate,existing.stopAfterFade);}
    metadata.volume=job.volume;output?.Add(new NativeDelayedAudioAction(channel,"gain",rate,job.volume));
   }
   delayed.tasks[channel]=new NativeDelayedAudioTask();Gate(requests,delayed);
  }
 }
}


