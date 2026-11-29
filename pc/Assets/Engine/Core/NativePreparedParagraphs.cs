using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace Moonlit.Core
{
 public static class NativePreparedParagraphs
 {
  [Serializable] public sealed class Reading {public int start,length;public string text;}
  [Serializable] public sealed class Entry {public string text;public int[] breaks,skips;public Reading[] readings,sourceReadings;}
  [Serializable] public sealed class Data {public int format;public string chapterSha256;public Entry[] entries;}
  static readonly Dictionary<string,List<Entry>> translated=new Dictionary<string,List<Entry>>(StringComparer.Ordinal);
  static readonly Dictionary<string,bool[]> skippedCache=new Dictionary<string,bool[]>(StringComparer.Ordinal);
  public static int Count{get;private set;}
  public static void Clear(){translated.Clear();skippedCache.Clear();Count=0;}
  public static void Configure(Data data,string chapterSha256)
  {
   Clear();
   if(data==null||data.format!=1||data.entries==null||!string.Equals(data.chapterSha256,chapterSha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Prepared paragraphs do not match the selected chapter");
   var next=new Dictionary<string,List<Entry>>(StringComparer.Ordinal);
   foreach(var item in data.entries)
   {
    if(item==null||item.text==null||item.text.Length>4096||item.text.IndexOf('\n')>=0||item.breaks==null||item.skips==null||item.readings==null||item.sourceReadings==null)throw new InvalidDataException("Invalid prepared paragraph");
    int previous=-1;foreach(int cut in item.breaks){if(cut<0||cut>=item.text.Length||cut<=previous)throw new InvalidDataException("Invalid prepared break");previous=cut;}
    previous=-1;foreach(int skip in item.skips){if(skip<0||skip>=item.text.Length||skip<=previous||!char.IsWhiteSpace(item.text[skip]))throw new InvalidDataException("Invalid prepared skipped space");previous=skip;}
    foreach(var reading in item.readings.Concat(item.sourceReadings))if(reading==null||reading.start<0||reading.length<1||reading.start>item.text.Length-reading.length||reading.text==null||reading.text.Any(c=>char.IsControl(c)))throw new InvalidDataException("Invalid prepared reading");
    if(!next.TryGetValue(item.text,out var list))next.Add(item.text,list=new List<Entry>());
    if(list.Count>0&&!list[0].skips.SequenceEqual(item.skips))throw new InvalidDataException("Ambiguous prepared source spaces");
    list.Add(item);
   }
   foreach(var pair in next)translated.Add(pair.Key,pair.Value);Count=data.entries.Length;
  }
  static bool Same(Reading[] expected,IReadOnlyList<NativeBodyFlow.Reading> actual)
  {
   if(expected.Length!=(actual?.Count??0))return false;
   for(int i=0;i<expected.Length;i++)if(expected[i].start!=actual[i].start||expected[i].length!=actual[i].length||expected[i].text!=actual[i].text)return false;
   return true;
  }
  public static bool TryOverride(string text,IReadOnlyList<NativeBodyFlow.Reading> source,out int[] breaks,out NativeBodyFlow.Reading[] readings,out int[] skips)
  {
   if(translated.TryGetValue(text,out var entries))foreach(var entry in entries)if(Same(entry.sourceReadings,source))
   {breaks=entry.breaks;readings=entry.readings.Select(r=>new NativeBodyFlow.Reading(r.start,r.length,r.text)).ToArray();skips=entry.skips;return true;}
   breaks=skips=null;readings=null;return false;
  }
  public static bool TryGet(string text,out int[] breaks,out NativeBodyFlow.Reading[] readings,out int[] skips)
  {
   if(NativePackedParagraphs.Source.TryGetValue(text,out var source)){breaks=source.breaks;readings=source.readings;skips=Array.Empty<int>();return true;}
   breaks=skips=null;readings=null;return false;
  }
  public static bool MatchesAny(string text,IReadOnlyList<NativeBodyFlow.Reading> source)
  {
   int offset=0;foreach(var part in text.Split('\n'))
   {
    var local=new List<NativeBodyFlow.Reading>();if(source!=null)foreach(var reading in source)if(reading.start>=offset&&reading.start+reading.length<=offset+part.Length)local.Add(new NativeBodyFlow.Reading(reading.start-offset,reading.length,reading.text));
    if(TryOverride(part,local,out _,out _,out _))return true;offset+=part.Length+1;
   }
   return false;
  }
  public static bool[] SkippedSourceSlots(string text)
  {
   if(translated.Count==0)return null;if(skippedCache.TryGetValue(text,out var cached))return cached;
   bool[] result=null;int offset=0;
   foreach(var part in text.Split('\n')){if(translated.TryGetValue(part,out var entries))foreach(int skip in entries[0].skips){if(result==null)result=new bool[text.Length];result[offset+skip]=true;}offset+=part.Length+1;}
   if(skippedCache.Count>=1024)skippedCache.Clear();skippedCache[text]=result;return result;
  }
 }
}
