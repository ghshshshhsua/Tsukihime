using System;
using System.Collections.Generic;
using System.Text;
namespace Moonlit.Core
{
 // Original bdc2c @c1..5 changes the whole ordinary message object's colour.
 // @g/@h emit20/21; dd334 -> cb74c swaps source priority0/1 in every style
 // group, then restores it. Neither control consumes a glyph/reveal slot.
 public static class NativeBodyControls
 {
  public sealed class Presentation
  {
   public string plain,unsupportedReason;
   public NativeBodyFlow.Reading[] readings;
   public uint[] rgb,edges;public int[] syncSplits,messageStarts,messageCounts;public byte[] families;public bool[] reverse;public int[] messages,emittedOrdinals;
   public int[][] readingOrdinals;
   public bool Qualified=>string.IsNullOrEmpty(unsupportedReason);
  }
  public static uint EdgePalette(int selector)
  {
   switch(selector){case 6:return 0xff0000;case 7:return 0x282828;case 8:return 0;case 9:return 0xffffff;default:throw new ArgumentOutOfRangeException(nameof(selector));}
  }
  // bdc2c stores @t's emitted ordinal; c0684 reveals the two segments
  // together. The terminal writer slot participates in its denominator.
  public static bool SynchronizedAlpha(Presentation p,int character,int readingOrdinal,float visible,float tail,out float alpha)
  {
   alpha=0;if(p==null||character<0||character>=p.messages.Length)return false;
   int message=p.messages[character];if(message<0||message>=p.syncSplits.Length)return false;
   int split=p.syncSplits[message],count=p.messageCounts[message];if(split<1||split>=count)return false;
   float progress=visible-NativePackedText.RevealIndex(p.plain,p.messageStarts[message]);
   int ordinal=readingOrdinal>=0?readingOrdinal:p.emittedOrdinals[character];
   if(float.IsPositiveInfinity(progress)||progress>=split){alpha=1;return true;}
   float divisor=Math.Max(split,count-split),rank=ordinal<split?ordinal*(count-split)/divisor:(ordinal-split)*split/divisor;
   alpha=tail>0?Math.Max(0,Math.Min(1,(progress-rank)/tail)):(progress>rank?1:0);return true;
  }
  public static uint Palette(int selector)
  {
   switch(selector){case 1:return 0xff0000;case 2:return 0x3288ff;case 3:return 0x101010;case 4:return 0xaaaaaa;case 5:return 0x0000ff;default:return 0xffffff;}
  }
  // c5fb4 calculates two running pens, then stores their difference at
  // object880+ordinal*34. The ordinal is emitted glyph order, including ruby;
  // it carries across a ^ hard row and resets at a new native message object.
  public static float ReverseOffset(float width,float requested,float gap,int ordinal)
  {
   float left=0,right=width-(requested+gap+gap);
   for(int i=0;i<ordinal;i++){left=left+requested+gap;right=right-(requested+gap);}
   return right-left;
  }
  public static Presentation Analyze(string raw)
  {
   raw=raw??"";var text=new StringBuilder();var readings=new List<NativeBodyFlow.Reading>();var colors=new List<uint>();var edges=new List<uint>();var syncLocations=new List<int>();var messageStarts=new List<int>();var families=new List<byte>();var reverse=new List<bool>();var messages=new List<int>();var unsupported=new HashSet<string>();
   // A literal PageText LF separates actual native message objects. A source ^
   // is a pen newline inside its object, so it preserves message colour/family.
   int start=0,message=0;
   while(start<=raw.Length)
   {
    int finish=raw.IndexOf('\n',start);if(finish<0)finish=raw.Length;
    uint color=0xffffff,edge=0;int syncLocation=-1;byte family=0;bool mirrored=false;int messagePlainStart=text.Length;
    for(int i=start;i<finish;)
    {
     char c=raw[i];
     if(NativeTextControlBoundary.TryRead(raw,i,finish,out char control,out int end,out bool known))
     {
      if(control=='c'&&end==i+3&&raw[i+2]>='1'&&raw[i+2]<='5')color=Palette(raw[i+2]-'0');
      else if(control=='c'&&end==i+3&&raw[i+2]>='6'&&raw[i+2]<='9')edge=EdgePalette(raw[i+2]-'0')+1;
      else if(control=='t'&&end==i+2)syncLocation=text.Length;
      else if(control=='c'&&end==i+3&&raw[i+2]=='0'){} // Original invalid selector leaves current message colour.
      else if(control=='g'&&end==i+2)family=1;
      else if(control=='h'&&end==i+2)family=0;
      else if(control=='b'&&end==i+2)mirrored=true;
      else if(control=='r'&&end==i+2){} // Original tag11 resets writer charSpace to its ordinary zero value.
      else if((control=='k'||control=='x')&&end==i+2){}
      else unsupported.Add(raw.Substring(i,end-i));
      if(!known)for(int n=i;n<end;n++){text.Append(raw[n]);colors.Add(color);edges.Add(edge);families.Add(family);reverse.Add(mirrored);messages.Add(message);}
      i=end;continue;
     }
     if(c=='<')
     {
      int bar=raw.IndexOf('|',i+1),close=bar>=0?raw.IndexOf('>',bar+1):-1;
      if(bar>=0&&bar<finish&&close>=0&&close<finish)
      {
       int at=text.Length;for(int n=i+1;n<bar;n++){text.Append(raw[n]);colors.Add(color);edges.Add(edge);families.Add(family);reverse.Add(mirrored);messages.Add(message);}
       readings.Add(new NativeBodyFlow.Reading(at,bar-i-1,raw.Substring(bar+1,close-bar-1)));i=close+1;continue;
      }
     }
     text.Append(c=='^'?'\n':c);colors.Add(color);edges.Add(edge);families.Add(family);reverse.Add(mirrored);messages.Add(message);i++;
    }
    // The ordinary parser writes object18970/18974, not a character colour
    // span. A late @cN therefore also colours the earlier glyphs and ruby.
    for(int n=messagePlainStart;n<colors.Count;n++){colors[n]=color;edges[n]=edge;reverse[n]=mirrored;}
    syncLocations.Add(syncLocation);messageStarts.Add(messagePlainStart);
    if(finish==raw.Length)break;
    text.Append('\n');colors.Add(0xffffff);edges.Add(0);families.Add(0);reverse.Add(false);messages.Add(-1);start=finish+1;message++;
   }
   string plain=text.ToString();var messageIds=messages.ToArray();var emitted=new int[plain.Length];var readingOrder=new int[readings.Count][];int ordinal=0,lastMessage=-1;
   for(int i=0;i<plain.Length;)
   {
    if(messageIds[i]!=lastMessage){lastMessage=messageIds[i];ordinal=0;}
    if(plain[i]=='\r'||plain[i]=='\n'){emitted[i]=-1;i++;continue;}
    int length=NativePackedText.IsPacked(plain[i])?NativePackedText.RunLength(plain,i):1;
    for(int n=0;n<length;n++)emitted[i+n]=ordinal;ordinal++;i+=length;
    // The original writer emits an entire ruby base before that span's
    // reading glyphs. Following body glyphs resume after the reading records.
    for(int r=0;r<readings.Count;r++)if(readings[r].start+readings[r].length==i)
    {var order=new int[readings[r].text.Length];for(int n=0;n<order.Length;n++)order[n]=ordinal++;readingOrder[r]=order;}
   }
   for(int r=0;r<readingOrder.Length;r++)if(readingOrder[r]==null)readingOrder[r]=Array.Empty<int>();
   var counts=new int[messageStarts.Count];var splits=new int[counts.Length];
   for(int m=0;m<counts.Length;m++)
   {
    int finish=m+1<counts.Length?messageStarts[m+1]-1:plain.Length;counts[m]=1;splits[m]=-1;
    for(int i=messageStarts[m];i<finish;i++)if(emitted[i]>=0)counts[m]=Math.Max(counts[m],emitted[i]+2);
    for(int r=0;r<readings.Count;r++)if(readings[r].start>=messageStarts[m]&&readings[r].start<finish)
     foreach(int o in readingOrder[r])counts[m]=Math.Max(counts[m],o+2);
    int at=syncLocations[m];if(at>=0){splits[m]=0;for(int i=messageStarts[m];i<at;i++)if(emitted[i]>=0)splits[m]=Math.Max(splits[m],emitted[i]+1);
     for(int r=0;r<readings.Count;r++)if(readings[r].start>=messageStarts[m]&&readings[r].start+readings[r].length<=at)foreach(int o in readingOrder[r])splits[m]=Math.Max(splits[m],o+1);}
   }
   return new Presentation{edges=edges.ToArray(),syncSplits=splits,messageStarts=messageStarts.ToArray(),messageCounts=counts,plain=plain,readings=readings.ToArray(),rgb=colors.ToArray(),families=families.ToArray(),reverse=reverse.ToArray(),messages=messageIds,emittedOrdinals=emitted,readingOrdinals=readingOrder,unsupportedReason=string.Join(", ",unsupported)};
  }
 }
}
