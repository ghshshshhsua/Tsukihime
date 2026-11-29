using System;
using System.Collections.Generic;
namespace Moonlit.Core
{
 [Serializable] public sealed class NativeHistoryEntry
 {
  public int scene,sourcePc,nextPc,kind;public string snapshot;
  public bool hasTranscript;public long transcriptSequence;public string transcriptTail;
  public bool hasDisplayMessage;public string displayMessageTokens;
  public int ResumePc=>kind==0?nextPc:sourcePc;
 }
 [Serializable] public sealed class NativeHistoryRing
 {
  public const int Slots=800;
  public NativeHistoryEntry[] entries=new NativeHistoryEntry[Slots];
  public int next,oldest,latest=-1,count;public bool wrapped;
  public long transcriptSequence;
  public NativeHistoryEntry Add(int scene,int sourcePc,int nextPc,int kind,string snapshot)
  {
   if(snapshot==null)throw new ArgumentNullException(nameof(snapshot));
   if(entries==null||entries.Length!=Slots)throw new InvalidOperationException("Invalid native history ring");
   var e=new NativeHistoryEntry{scene=scene,sourcePc=sourcePc,nextPc=nextPc,kind=kind,snapshot=snapshot};
   latest=next;entries[latest]=e;next=latest+1;if(next==Slots){next=0;wrapped=true;}
   if(next==oldest)oldest=(next+1)%Slots;
   entries[next]=null;count=Math.Min(Slots-1,count+1);return e;
  }
  public NativeHistoryEntry FromNewest(int offset)
  {if(offset<0||offset>=count)return null;return entries[(latest-offset+Slots)%Slots];}
  public IEnumerable<NativeHistoryEntry> Ordered()
  {for(int i=count-1;i>=0;i--)yield return FromNewest(i);}
  // Restore5baf0 selects the cursor; the next capture overwrites the abandoned
  // future. Remove it immediately so host history cannot offer a stale branch.
  public bool Rewind(int newestOffset)
  {
   if(newestOffset<0||newestOffset>=count)return false;
   for(int i=0;i<newestOffset;i++)entries[(latest-i+Slots)%Slots]=null;
   latest=(latest-newestOffset+Slots)%Slots;next=(latest+1)%Slots;count-=newestOffset;entries[next]=null;return true;
  }
  public void Clear(){entries=new NativeHistoryEntry[Slots];next=oldest=count=0;latest=-1;wrapped=false;transcriptSequence=0;}
 }
 [Serializable] public sealed class NativeNoticeDeviceState {public float alpha;public int rotation;}
 public readonly struct NativeNoticeDeviceInput
 {
  public readonly bool suppress,modal,auto,accelerated,reverseActive,skipRequest;public readonly uint flags;public readonly int speed,displayFrames;
  public NativeNoticeDeviceInput(bool suppress,bool modal,bool auto,bool accelerated,bool reverseActive,bool skipRequest,uint flags,int speed,int displayFrames)
  {this.suppress=suppress;this.modal=modal;this.auto=auto;this.accelerated=accelerated;this.reverseActive=reverseActive;this.skipRequest=skipRequest;this.flags=flags;this.speed=speed;this.displayFrames=displayFrames;}
 }
 public static class NativeNoticeDevice
 {
  // Original3b5f0; input names identify device fields in the source oracle.
  public static void Tick(NativeNoticeDeviceState state,NativeNoticeDeviceInput input)
  {
   if(input.suppress){state.alpha=0;return;}
   bool visible=false;
   if(!input.modal&&(input.flags&16)==0)
   {
    if(input.auto||input.speed>=2){int delta=unchecked(input.displayFrames*60*input.speed);state.rotation=unchecked(state.rotation+(input.accelerated?-delta:delta));visible=!input.accelerated||input.reverseActive;}
    else visible=input.skipRequest;
   }
   float deltaAlpha=Math.Max(1,input.displayFrames)*.05f*(input.accelerated?5:1);
   state.alpha=Math.Max(0,Math.Min(1,state.alpha+(visible?deltaAlpha:-deltaAlpha)));
  }
 }
}
