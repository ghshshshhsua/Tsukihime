using System;
using System.Collections.Generic;
namespace Moonlit.Core
{
 // Ordinary JP subset of bd7ec/bf0f8/c471c/c5610. Unsupported branches are
 // explicit, so the adapter may preserve its existing whole-message path.
 public static class NativeBodyFlow
 {
  public const string NoStart=".,-!?:;！？⁉⁈‼⁇．，。、：；」』）】》”’ー～ぁぃぅぇぉっゃゅょゎァィゥェォッャュョヮヵヶ々";
  public const string NoEnd="・「『（【“‘";
  public const string ExtendedStart=NoStart+"…―─—Œœ";
  const string PackedDash="―─—Œœ";
  public sealed class Reading {public int start,length;public string text;public Reading(int start,int length,string text){this.start=start;this.length=length;this.text=text??"";}}
  public readonly struct Cell
  {
   public readonly float x,y,width,scaleX,gap;public readonly int row;
   public Cell(float x,float y,float width,float scaleX,float gap,int row){this.x=x;this.y=y;this.width=width;this.scaleX=scaleX;this.gap=gap;this.row=row;}
  }
  public sealed class Glyph {public int start,length;public char character;public Glyph(int start,int length,char character){this.start=start;this.length=length;this.character=character;}}
  public sealed class Plan {public Cell[] cells;public Reading[] readings;public int[] breaks;public int rows;public Glyph[] glyphs;}
  static bool Ascii(char c)=>c>=' '&&c<='~';
  public static float FixedCellCenter(float cellWidth,float scaledNaturalAdvance)=>(cellWidth-scaledNaturalAdvance)*.5f;
  // Original bd904/bf1a8 counts cells in width plus half of the current cell.
  // Retain the ordinary prepared-paragraph boundary; alternate windows have
  // independent widths and use the executed constructor's half-cell allowance.
  internal static bool FitsUnwrappedParagraph(string text,float requested,float width,float gap)
  {
   float used=2*(requested+gap);
   foreach(char c in text){if(char.IsSurrogate(c)||c<' ')return false;used+=(Ascii(c)?.5f:1)*(requested+gap);}
   return used<=width;
  }
  public static bool TryCreate(string text,IReadOnlyList<Reading> readings,float requested,float width,float glyphGap,float lineAdvance,out Plan plan,out string reason,int outputWidth=1920,bool usePreparedParagraphs=true)
  {
   plan=null;reason="";text=text??"";var segments=new List<Reading>();
   if(!(requested>0&&width>0&&glyphGap>=0&&lineAdvance>0)){reason="invalid ordinary metrics";return false;}
   if(usePreparedParagraphs&&NativePreparedParagraphs.MatchesAny(text,readings)||Math.Abs(width-1392)<.01f&&NativeAsciiParagraphs.MatchesAny(text,readings))return NativePackedText.TryCreate(text,readings,requested,width,glyphGap,lineAdvance,outputWidth,out plan,out reason,usePreparedParagraphs);
   for(int i=0;i<text.Length;i++)if(char.IsSurrogate(text[i])||text[i]<' '&&text[i]!='\r'&&text[i]!='\n'||text[i]=='<'||text[i]=='>'&&usePreparedParagraphs){reason="non-BMP or unsupported native text control/angle syntax";return false;}
   bool asciiReadingWithoutWrap=!usePreparedParagraphs;
   foreach(string paragraph in text.Split('\n'))if(!FitsUnwrappedParagraph(paragraph,requested,width,glyphGap))asciiReadingWithoutWrap=false;
   if(readings!=null)foreach(var reading in readings)
   {
    if(reading.start<0||reading.length<1||reading.start+reading.length>text.Length||reading.text.Length>128){reason="unsupported ruby span";return false;}
    if((reading.length-1)*(requested+glyphGap)>width){reason="ruby base may span more than two rows";return false;}
    for(int i=reading.start;i<reading.start+reading.length;i++)if(Ascii(text[i])&&!asciiReadingWithoutWrap||text[i]=='\r'||text[i]=='\n'){reason="ASCII or hard break inside ruby base";return false;}
    foreach(char c in reading.text)if(Ascii(c)&&!asciiReadingWithoutWrap||char.IsSurrogate(c)||c<' '){reason="ASCII or control inside ruby reading";return false;}
    segments.Add(new Reading(reading.start,reading.length,reading.text));
   }
   if(NativePackedText.Contains(text))return NativePackedText.TryCreate(text,segments,requested,width,glyphGap,lineAdvance,outputWidth,out plan,out reason,usePreparedParagraphs);
   float wrapWidth=usePreparedParagraphs?width:width+requested*.5f;
   var breaks=new List<int>();int start=0;
   while(start<text.Length)
   {
    int cut;
    if(!usePreparedParagraphs&&NativeUnicodeLineBreak.TryFindBreak(text,start,requested,width,glyphGap,out cut))
    {
     int newline=text.IndexOf('\n',start),end=newline<0?text.Length:newline;
     if(cut<0||cut>=end){if(newline<0)break;start=newline+1;continue;}
    }
    else
    {
    float endX=0;bool any=false;int i=start;
    for(;i<text.Length&&text[i]!='\n';i++)
    {
     if(text[i]=='\r')continue;float gap=Ascii(text[i])?glyphGap*.5f:glyphGap,cell=Ascii(text[i])?requested*.5f:requested;
     float x=any?endX+gap:0;if(x+cell>wrapWidth+.0001f&&any)break;endX=x+cell;any=true;
    }
    if(i>=text.Length)break;if(text[i]=='\n'){start=i+1;continue;}
    // Packed ASCII and stretch-alias branches remain explicit. Extended
    // table18db0 is not the hanging table18da0: ellipsis does not hang.
    for(int k=Math.Max(start,i-2);k<Math.Min(text.Length,i+2)&&text[k]!='\n';k++)
    {
     if(Ascii(text[k])){reason="ASCII near original wrap boundary";return false;}
     if(PackedDash.IndexOf(text[k])>=0){reason="packed original dash glyph near boundary needs source alias renderer";return false;}
    }
    cut=i;
    if(NoStart.IndexOf(text[i])>=0)
    {
     if(i+1<text.Length&&NoStart.IndexOf(text[i+1])>=0)
     {
      // c471c18da0/18db0 checks the boundary's three glyphs, not an
      // unbounded run: retreat1, or2 when the previous glyph is also prohibited.
      cut=i-(i>start&&NoStart.IndexOf(text[i-1])>=0?2:1);
     }
     else cut=i+1; // one remaining prohibited-start glyph may hang
    }
    else if(i>start&&NoEnd.IndexOf(text[i-1])>=0)
    {
     while(cut>start&&NoEnd.IndexOf(text[cut-1])>=0)cut--;
    }
    }
    if(cut>=text.Length)break;
    for(int r=0;r<segments.Count;r++)
    {
     var reading=segments[r];int finish=reading.start+reading.length;if(!(reading.start<cut&&cut<finish))continue;
     int leftBase=cut-reading.start,leftReading=reading.text.Length*leftBase/reading.length;
     if(leftReading==0){cut=reading.start;break;} // c5610 moves short reading's entire base
     if(NoStart.IndexOf(reading.text[leftReading])>=0){reason="ruby split needs original reading prohibition correction";return false;}
     segments[r]=new Reading(reading.start,leftBase,reading.text.Substring(0,leftReading));segments.Insert(r+1,new Reading(cut,finish-cut,reading.text.Substring(leftReading)));break;
    }
    if(cut<=start){reason="source token cannot progress in ordinary row";return false;}
    if(text[cut]=='\n'){start=cut+1;continue;} // existing hard newline consumes this row once
    breaks.Add(cut);start=cut;
   }
   var cells=new Cell[text.Length];int row=0,breakIndex=0;float pen=0;bool occupied=false;
   for(int i=0;i<text.Length;i++)
   {
    if(breakIndex<breaks.Count&&breaks[breakIndex]==i){row++;pen=0;occupied=false;breakIndex++;}
    bool ascii=Ascii(text[i]);float gap=ascii?glyphGap*.5f:glyphGap,cell=ascii?requested*.5f:requested;
    if(text[i]=='\r'||text[i]=='\n')
    {
     cells[i]=new Cell(pen,-row*lineAdvance,0,1,0,row);if(text[i]=='\n'){row++;pen=0;occupied=false;}continue;
    }
    if(occupied)pen+=gap;
    // c5's final writer can still wrap a paragraph when c471c returns no
    // soft break. All values here are normalized to the 1920-wide canvas.
    if(!usePreparedParagraphs&&occupied&&pen+cell>width+5+2*(requested+glyphGap)+.0001f){row++;pen=0;occupied=false;}
    cells[i]=new Cell(pen,-row*lineAdvance,cell,ascii?.725f:text[i]=='…'?1+glyphGap/requested:1,gap,row);pen+=cell;occupied=true;
   }
   plan=new Plan{cells=cells,readings=segments.ToArray(),breaks=breaks.ToArray(),rows=text.Length==0?0:row+1};return true;
  }
 }
}



