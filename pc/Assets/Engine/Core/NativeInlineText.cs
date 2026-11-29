using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Moonlit.Core
{
 // Original bdc2c reserves one full-width source cell per [ber00], enclosed
 // by tags22/23. The outer c6cf4 renderer draws the reserved run separately.
 public static class NativeInlineText
 {
  public const string Token="[ber00]";
  public const string ZapToken="[zap00]";
  public const char Placeholder='　';
  static readonly Regex Runs=new Regex(@"(?:\[ber00\])+|(?:\[zap00\])+",RegexOptions.CultureInvariant);
  static readonly Regex Ruby=new Regex(@"<([^<>|]+)\|[^<>]*>",RegexOptions.CultureInvariant);
  public readonly struct Span
  {
   public readonly int start,count,messageStart,nativeStart,phase;
   public Span(int start,int count,int messageStart,int nativeStart,int phase=0){this.start=start;this.count=count;this.messageStart=messageStart;this.nativeStart=nativeStart;this.phase=phase;}
  }
  public static string Normalize(string raw,out Span[] spans)
  {
   raw=raw??"";string plain=Ruby.Replace(NativeTextControlBoundary.RemoveKnown(raw),"$1");
   var result=new List<Span>();int removed=0;
   foreach(Match match in Runs.Matches(plain))
   {
    int count=match.Length/Token.Length,message=match.Index>0?plain.LastIndexOf('\n',match.Index-1)+1:0;
    string previous=plain.Substring(0,message);int priorRemoved=0;foreach(Match prior in Runs.Matches(previous))priorRemoved+=prior.Length-prior.Length/Token.Length;
    string prefix=plain.Substring(message,match.Index-message).Replace("^","");prefix=Runs.Replace(prefix,m=>new string(Placeholder,m.Length/Token.Length));
    // Original parser tag25 selects the zap run at atlas row offset21;
    // ber tag22 selects offset0. Both reserve one full-width cell per token.
    int phase=match.Value.StartsWith(ZapToken,StringComparison.Ordinal)?21:0;
    result.Add(new Span(match.Index-removed,count,message-priorRemoved,prefix.Length,phase));removed+=match.Length-count;
   }
   spans=result.ToArray();return Runs.Replace(raw,m=>new string(Placeholder,m.Length/Token.Length));
  }
  public static int ShownCount(string plain,Span span,float visible,int preservedPrefix=0)
  {
   if(span.start+span.count<=preservedPrefix||float.IsPositiveInfinity(visible))return span.count;
   // The special outer draw uses the parser's source counter (474), which
   // deliberately differs from c0684's compressed glyph rank. Source26735's
   // preceding three-dash run gives nativeStart9 although its glyph rank is7.
   int previous=NativePackedText.RevealIndex(plain,span.messageStart);
   return Math.Max(0,Math.Min(span.count,(int)Math.Floor(visible)-previous-span.nativeStart));
  }
  // Original atlas grid is 21 columns by29 rows, with68px cells.
  public static void Uv(int shown,int phase,out float x,out float y,out float width,out float height)
  {x=0;y=(shown+phase-1)*68f/1972;width=shown*68f/1428;height=68f/1972;}
  // The source text writer starts at ascent41*scale; tag22 captures that
  // pen plus quarter-cell. The outer projection uses it as the lower edge.
  public static float TopOffset(float cell)=>41*(cell/40)+cell*.25f-cell;
 }
}
