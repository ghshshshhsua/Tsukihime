using System;
using System.Collections.Generic;
namespace Moonlit.Core
{
 // Transcript positions are absolute within one ring session, independent of
 // the 1500-line display window and the ring's 799 retained bookmarks.
 public static class NativeHistoryTranscript
 {
  public static void Append(List<string> text,NativeHistoryRing ring,string value,bool continuation)
  {
   if(continuation&&text.Count>0)text[text.Count-1]=value;
   else {text.Add(value);ring.transcriptSequence++;}
   if(text.Count>1500)text.RemoveRange(0,text.Count-1500);
  }
  public static void Mark(List<string> text,NativeHistoryRing ring,NativeHistoryEntry entry)
  {entry.hasTranscript=true;entry.transcriptSequence=ring.transcriptSequence;entry.transcriptTail=text.Count>0?text[text.Count-1]:null;}
  public static void Restore(List<string> text,NativeHistoryRing ring,NativeHistoryEntry entry,IEnumerable<string> restoredPage)
  {
   long first=ring.transcriptSequence-text.Count+1;
   if(entry.hasTranscript&&entry.transcriptSequence>=first&&entry.transcriptSequence<=ring.transcriptSequence)
   {
    int keep=(int)(entry.transcriptSequence-first+1);
    if(keep<text.Count)text.RemoveRange(keep,text.Count-keep);
    if(text.Count>0)text[text.Count-1]=entry.transcriptTail;
    ring.transcriptSequence=entry.transcriptSequence;
    return;
   }
   // A target may predate the display window, or come from the scan adapter
   // without a transcript mark. Its restored page is the available evidence.
   text.Clear();
   if(entry.hasTranscript&&entry.transcriptSequence==0){ring.transcriptSequence=0;return;}
   text.AddRange(restoredPage);
   if(text.Count>1500)text.RemoveRange(0,text.Count-1500);
   if(entry.hasTranscript)ring.transcriptSequence=entry.transcriptSequence;
   else
   {
    ring.transcriptSequence=text.Count;
    foreach(var prior in ring.Ordered())if(prior!=null)prior.hasTranscript=false;
    Mark(text,ring,entry);
   }
  }
 }
}
