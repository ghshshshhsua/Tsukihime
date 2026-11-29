using System;
using System.Collections.Generic;
using System.Linq;
namespace Moonlit.Core
{
 public sealed class NativeAutoSceneScanOptions
 {
  public bool readOnly=true;
  // Required explicit scope approval. Production must not silently scan an
  // unsupported/adapted opcode and discover the gap after committing progress.
  public Func<Command,bool> supports;
  public Action<RuntimeState> enterAudio,restoreAudio;
  public Action<RuntimeState,Command> finalizeAudio;
  public Action<StoryMachine,Command> beforeCommand,afterCommand;
  public Action<StoryMachine> restorePresentation;
  public int commandLimit=100000;
 }
 public sealed class NativeAutoSceneScanResult
 {
  public bool success;public string blocked;public int commands;
  public NativeAutoScanDisposition disposition;public RuntimeEvent stopEvent;
  public readonly List<RuntimeEvent> events=new List<RuntimeEvent>();
 }
 public static class NativeAutoSceneScan
 {
  // Always pass independently cloned machine/state/progress/cursor. This is a
  // speculative transaction; apply all four only when success is true. No Tick,
  // Unity device calls, waits, yields, resource loads or filesystem writes occur.
  public static NativeAutoSceneScanResult ExecuteCandidate(Chapter chapter,StoryMachine candidate,NativeMessageReadProgress progress,NativeMessageReadCursor cursor,NativeAutoSceneScanOptions options)
  {
   var result=new NativeAutoSceneScanResult();
   if(chapter==null||candidate==null||progress==null||cursor==null||options?.supports==null||options.restorePresentation==null){result.blocked="Missing isolated candidate, explicit scope or stage restoration adapter";return result;}
   candidate.State.nativeReadCursor=cursor;
   if(!candidate.CanRestoreNativeAutoScanPresentation(out string presentationGap)){result.blocked=presentationGap;return result;}
   bool oldShake=candidate.NativeShakeSkipping,oldAudio=candidate.NativeAudioSkipping,oldScan=candidate.NativeScriptScanning;candidate.NativeShakeSkipping=candidate.NativeAudioSkipping=candidate.NativeScriptScanning=true;
   try
   {
    options.enterAudio?.Invoke(candidate.State);
    candidate.BeginNativeAutoScanStage();
    for(int iteration=0;iteration<options.commandLimit;iteration++)
    {
     if(candidate.State.awaitingChoice||candidate.State.ended){result.blocked="Scan must start before an executable command";return result;}
     if(candidate.State.awaitingLine)candidate.Advance();
     // Original802c0 clears all wait masks/flags at every scan iteration.
     // A synthetic restored STCF must never masquerade as the source command.
     candidate.SkipNativeEffectWait();
     if(candidate.State.nativeEffectWaitFlags!=null)Array.Clear(candidate.State.nativeEffectWaitFlags,0,candidate.State.nativeEffectWaitFlags.Length);
     var scene=chapter.scenes.FirstOrDefault(s=>s.id==candidate.State.scene);
     if(scene==null||(uint)candidate.State.pc>=(uint)scene.commands.Length){result.blocked="Scan reached an absent source command";return result;}
     var c=scene.commands[candidate.State.pc];
     if(!options.supports(c)){result.blocked="Unapproved scan opcode "+c.op+" at "+scene.id+"@"+c.offset;return result;}
     bool z=c.op=="ZM"||c.op=="ZZ"||c.op=="ZY";
     if(z&&!NativeMessageReadProgress.TrySource(c.source,out _,out _)){result.blocked="Invalid native Z source "+c.source;return result;}
     candidate.BeforeNativeAutoScanStage(c);options.beforeCommand?.Invoke(candidate,c);int oldScene=candidate.State.scene,oldPc=candidate.State.pc;var ev=candidate.Step();
     if(!ReferenceEquals(ev.command,c)||(candidate.State.scene==oldScene&&candidate.State.pc==oldPc)){result.blocked="Source dispatch did not consume "+c.op;return result;}
     candidate.AfterNativeAutoScanStage(c);options.afterCommand?.Invoke(candidate,c);result.commands++;result.events.Add(ev);
     if(ev.kind==EventKind.Diagnostic){result.blocked="Scan diagnostic "+ev.text;return result;}
     bool sourceRead=false;if(z&&!progress.EnterZ(c.source,cursor,out _,out sourceRead)){result.blocked="Invalid native read table";return result;}
     bool present=c.args!=null&&c.args.Length>0&&!string.IsNullOrEmpty(c.args[0]);int argument=0;
     if((c.op=="ATSV"||c.op=="TOMP")&&present)argument=(int)Expression.Evaluate(c.args[0],candidate.Get);
     var disposition=NativeAutoScanRules.AfterCommand(c.op,argument,present,options.readOnly,sourceRead,candidate.Get("F998")!=0,candidate.State.nodeReplay,ev.nativeNodeCompleted);
     if(disposition.stop==NativeAutoScanStop.None)continue;
     result.disposition=disposition;result.stopEvent=ev;
     if(disposition.restoreAudio)options.restoreAudio?.Invoke(candidate.State);
     options.finalizeAudio?.Invoke(candidate.State,c);
     options.restorePresentation?.Invoke(candidate);result.success=true;return result;
    }
    result.blocked="Scan command limit reached without a proven exit";return result;
   }
   catch(Exception ex){result.blocked=ex.GetType().Name+": "+ex.Message;return result;}
   finally{candidate.NativeShakeSkipping=oldShake;candidate.NativeAudioSkipping=oldAudio;candidate.NativeScriptScanning=oldScan;}
  }
 }

}

