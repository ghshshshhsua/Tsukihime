using System;
using System.Globalization;
namespace Moonlit.Core
{
 public static class NativeChoiceHistory
 {
  public const int Length=280;
  public static byte[] Copy(byte[] source){var result=new byte[Length];if(source!=null&&source.Length==Length)Array.Copy(source,result,Length);return result;}
  // Original system-load 4ea30 merges all 0x118 bytes by OR.
  public static bool Merge(byte[] target,byte[] source)
  {
   if(target==null||target.Length!=Length)throw new ArgumentException("Expected 280 choice-history bytes",nameof(target));
   if(source==null||source.Length!=Length)return false;
   bool changed=false;for(int i=0;i<Length;i++){byte value=(byte)(target[i]|source[i]);if(target[i]!=value){target[i]=value;changed=true;}}return changed;
  }
 }
 public sealed partial class StoryMachine
 {
  public long NativeChoiceHistoryRevision {get;private set;}
  void RestoreNativeChoiceHistory(){if(State.nativeChoiceHistory==null||State.nativeChoiceHistory.Length!=NativeChoiceHistory.Length)State.nativeChoiceHistory=new byte[NativeChoiceHistory.Length];}
  public byte[] ExportNativeChoiceHistory(){RestoreNativeChoiceHistory();return NativeChoiceHistory.Copy(State.nativeChoiceHistory);}
  public void ImportNativeChoiceHistory(byte[] source){RestoreNativeChoiceHistory();if(NativeChoiceHistory.Merge(State.nativeChoiceHistory,source))NativeChoiceHistoryRevision++;if(State.awaitingChoice&&State.nativeChoiceMode==1&&(uint)State.nativeChoiceHistoryId<NativeChoiceHistory.Length)State.nativeChoiceWasRead=State.nativeChoiceHistory[State.nativeChoiceHistoryId]!=0;}
  void NativeChoiceWorkOr(char bank,int index,int bits){string name=bank+index.ToString("D3",CultureInfo.InvariantCulture);Set(name,(int)Get(name)|bits);}
  void NativeChoiceSecondaryWord(int index,int bits)
  {
   NativeChoiceWorkOr('G',index,bits);
   for(int bit=0;bit<16;bit++)if((bits&(1<<bit))!=0)AddNativeFlag(State.globalSecondaryFlags,564+(index-400)*16+bit);
  }
  void NativeChoiceSecondary(int id)
  {
   if((uint)(id-564)>=704)return;int offset=id-564;NativeChoiceSecondaryWord(400+offset/16,1<<(offset%16));
  }
  void NativeChoiceSpecialNode(int node)
  {
   MarkNativeSpecialNode(node);
   NativeChoiceWorkOr('F',201+node/8,1<<(node%8));
   NativeChoiceWorkOr('G',110+node/16,1<<(node%16));NativeChoiceWorkOr('G',300+node/16,1<<(node%16));
   if(State.nodeReplay||Get("F024")!=0)State.currentNode=node;
  }
  // Original77790 SELD ->92a60. The registration happens when the choice is
  // presented, not when its result is selected. Scan candidates own this state.
  void BeginNativeChoiceHistory(int id)
  {
   RestoreNativeChoiceHistory();State.nativeChoiceHistoryId=id;State.nativeChoiceWasRead=(uint)id<NativeChoiceHistory.Length&&State.nativeChoiceHistory[id]!=0;
   if((uint)(id-1)>=82)return;
   foreach(int flag in nativeChoiceSecondaryTable[id])NativeChoiceSecondary(flag);
   switch(id)
   {
    case 57:NativeChoiceSpecialNode(512);NativeChoiceSecondaryWord(418,0x6000);break;
    case 67:NativeChoiceSpecialNode(513);NativeChoiceSecondaryWord(425,0x6000);NativeChoiceSecondaryWord(420,0x1c);break;
    case 72:NativeChoiceSpecialNode(523);NativeChoiceSecondaryWord(437,State.readNodeFlags.Contains(270)||((int)Get("F234")&64)!=0?0x800:0x1800);break;
    case 73:NativeChoiceSpecialNode(517);NativeChoiceSecondaryWord(434,State.readNodeFlags.Contains(446)||((int)Get("F256")&64)!=0?0x800:0x1800);break;
   }
  }
  void RecordNativeChoiceHistory(int resultSlot)
  {
   int id=State.nativeChoiceHistoryId;if(State.nativeChoiceMode!=1||(uint)id>=NativeChoiceHistory.Length)return;
   RestoreNativeChoiceHistory();byte value=(byte)(State.nativeChoiceHistory[id]|unchecked((byte)(1u<<(resultSlot&31))));if(value!=State.nativeChoiceHistory[id]){State.nativeChoiceHistory[id]=value;NativeChoiceHistoryRevision++;}
  }
 }
}
