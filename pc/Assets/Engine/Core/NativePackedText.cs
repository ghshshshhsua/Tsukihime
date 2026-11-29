using System;
using System.Collections.Generic;
namespace Moonlit.Core
{
 // Source characters are retained for save/history/ruby. A run owns one native
 // output glyph and one reveal unit, while retaining every original source index.
 public static class NativePackedText
 {
  public static bool IsDash(char c)=>c=='―'||c=='─'||c=='—';
  public static bool IsPacked(char c)=>IsDash(c)||c=='■';
  public static bool Contains(string text){foreach(char c in text??"")if(IsPacked(c))return true;return false;}
  public static int RunLength(string text,int start){int end=start;bool dash=IsDash(text[start]);while(end<text.Length&&(dash?IsDash(text[end]):text[end]==text[start]))end++;return end-start;}
  public static int RevealIndex(string text,int sourceIndex)
  {
   // bd7ec and c0684 count drawable records, not source UTF16 positions.
   // A hard/blank row changes the pen without adding a reveal record, just as
   // an automatic formatter break does. History and ruby retain source indices.
   var skipped=NativePreparedParagraphs.SkippedSourceSlots(text);int rank=0;for(int i=0;i<Math.Min(sourceIndex,text.Length);){if(skipped!=null&&skipped[i]){i++;continue;}if(text[i]=='\r'||text[i]=='\n'){i++;continue;}int count=IsPacked(text[i])?RunLength(text,i):1;if(i+count>sourceIndex)return rank;i+=count;rank++;}return rank;
  }
  public static int RevealLength(string text)=>RevealIndex(text??"",(text??"").Length);
  public static float ReadingAlpha(float visible,int baseStart,int baseLength,int readingLength,int readingIndex,float tail,bool preserved=false)
  {
   if(float.IsPositiveInfinity(visible)||preserved)return 1;float progress=(visible-baseStart)*readingLength/Math.Max(1,baseLength)-readingIndex;return tail>0?Math.Max(0,Math.Min(1,progress/tail)):progress>0?1:0;
  }
  public static int SourceIndex(string text,int revealIndex)
  {
   var skipped=NativePreparedParagraphs.SkippedSourceSlots(text);int source=0,rank=0;while(source<text.Length){if(skipped!=null&&skipped[source]){source++;continue;}if(text[source]=='\r'||text[source]=='\n'){source++;continue;}if(rank>=revealIndex)break;source+=IsPacked(text[source])?RunLength(text,source):1;rank++;}return source;
  }
  // Count original source cells before repeat compression. Half-width ASCII
  // contributes half a cell; the two-cell margin excludes soft-wrap ambiguity.
  static bool UnwrappedRepeat(string text,float requested,float width,float gap)
  {
   return requested>0&&width>0&&gap>=0&&NativeBodyFlow.FitsUnwrappedParagraph(text,requested,width,gap);
  }
  public static bool TryCreate(string text,IReadOnlyList<NativeBodyFlow.Reading> readings,float requested,float width,float gap,float lineAdvance,int outputWidth,out NativeBodyFlow.Plan plan,out string reason,bool usePreparedParagraphs=true)
  {
   plan=null;reason="";readings=readings??Array.Empty<NativeBodyFlow.Reading>();var cuts=new List<int>();var segments=new List<NativeBodyFlow.Reading>();var skipped=new bool[text.Length];int offset=0;
   foreach(var part in text.Split('\n'))
   {
    var localReadings=new List<NativeBodyFlow.Reading>();foreach(var r in readings)if(r.start>=offset&&r.start+r.length<=offset+part.Length)localReadings.Add(new NativeBodyFlow.Reading(r.start-offset,r.length,r.text));
    if(usePreparedParagraphs&&NativePreparedParagraphs.TryOverride(part,localReadings,out var translatedBreaks,out var translatedReadings,out var translatedSkips))
    {
     foreach(int cut in translatedBreaks)cuts.Add(offset+cut);foreach(var r in translatedReadings)segments.Add(new NativeBodyFlow.Reading(offset+r.start,r.length,r.text));foreach(int skip in translatedSkips)skipped[offset+skip]=true;
    }
    else if(Math.Abs(width-1392)<.01f&&NativeAsciiParagraphs.TryGet(part,localReadings,out var original))
    {
     foreach(int cut in original.breaks)cuts.Add(offset+cut);foreach(var r in original.readings)segments.Add(new NativeBodyFlow.Reading(offset+r.start,r.length,r.text));
    }
    else if(Contains(part))
    {
     foreach(var r in localReadings)if(Contains(part.Substring(r.start,r.length))||Contains(r.text)){reason="packed dash inside ruby requires native ruby stretch contract";return false;}
     if(!usePreparedParagraphs&&UnwrappedRepeat(part,requested,width,gap)) { foreach(var r in localReadings)segments.Add(new NativeBodyFlow.Reading(offset+r.start,r.length,r.text));offset+=part.Length+1;continue; }
     if(Math.Abs(width-1392)>.01f||!NativePreparedParagraphs.TryGet(part,out var partBreaks,out var partReadings,out var partSkips)){reason="packed paragraph has no original prepared-break resource";return false;}
     foreach(int cut in partBreaks)cuts.Add(offset+cut);foreach(var r in partReadings)segments.Add(new NativeBodyFlow.Reading(offset+r.start,r.length,r.text));foreach(int skip in partSkips)skipped[offset+skip]=true;
    }
    else
    {
     if(!NativeBodyFlow.TryCreate(part,localReadings,requested,width,gap,lineAdvance,out var regular,out reason,outputWidth,usePreparedParagraphs))return false;
     foreach(int cut in regular.breaks)cuts.Add(offset+cut);foreach(var r in regular.readings)segments.Add(new NativeBodyFlow.Reading(offset+r.start,r.length,r.text));
    }
    offset+=part.Length+1;
   }
   var cells=new NativeBodyFlow.Cell[text.Length];var glyphs=new List<NativeBodyFlow.Glyph>();int row=0,cutIndex=0;float pen=0;bool occupied=false;
   float physicalScale=outputWidth/1920f,physicalSize=requested*physicalScale,physicalGap=gap*physicalScale,maxWidth=(width+5+2*(requested+gap))*physicalScale;
   for(int i=0;i<text.Length;)
   {
    if(cutIndex<cuts.Count&&cuts[cutIndex]==i){row++;pen=0;occupied=false;cutIndex++;}
    if(skipped[i]){cells[i]=new NativeBodyFlow.Cell(pen/physicalScale,-row*lineAdvance,0,0,0,row);i++;continue;}
    char c=text[i];if(c=='\n'||c=='\r'){cells[i]=new NativeBodyFlow.Cell(pen/physicalScale,-row*lineAdvance,0,1,0,row);if(c=='\n'){row++;pen=0;occupied=false;}i++;continue;}
    bool square=c=='■';int length=IsPacked(c)?RunLength(text,i):1;bool ascii=c>=' '&&c<='~';float cell=ascii?physicalSize*.5f:physicalSize,spacing=ascii?physicalGap*.5f:physicalGap,xScale=ascii?.725f:c=='…'?1+gap/requested:1,after=0;
    if(length>1)
    {
     if(length>NativePackedDashMetrics.MaxCount){reason="packed repeat count exceeds current original package";return false;}
     var packed=NativePackedDashMetrics.Ordinary(length,outputWidth,physicalSize/40,40,cell,physicalGap);pen+=packed.shiftBefore;after=packed.shiftAfter;xScale=packed.stretchedScaleX/(physicalSize/40);c=square?'¼':'Œ';
    }
    else if(IsDash(c))c='Œ';
    if(occupied)pen+=spacing;
    // Original145b78 checks the shifted current pen plus fixed cell against the
    // C5 allowance. A wrap resets the pen, including case13's preceding shift.
    if(pen+cell>maxWidth+.0001f&&occupied){row++;pen=0;occupied=false;}
    cells[i]=new NativeBodyFlow.Cell(pen/physicalScale,-row*lineAdvance,cell/physicalScale,xScale,spacing/physicalScale,row);
    glyphs.Add(new NativeBodyFlow.Glyph(i,length,c));pen+=cell+after;
    for(int j=1;j<length;j++)cells[i+j]=new NativeBodyFlow.Cell(pen/physicalScale,-row*lineAdvance,0,0,0,row);
    occupied=true;i+=length;
   }
   plan=new NativeBodyFlow.Plan{cells=cells,readings=segments.ToArray(),breaks=cuts.ToArray(),rows=text.Length==0?0:row+1,glyphs=glyphs.ToArray()};return true;
  }
 }
}


