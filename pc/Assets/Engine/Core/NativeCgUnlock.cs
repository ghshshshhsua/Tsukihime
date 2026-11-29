using System;
using System.Collections.Generic;
namespace Moonlit.Core
{
 [Serializable] public sealed class NativeCgUnlockData {public int format;public NativeCgSeenResource[] resources;public NativeCgUnlockEntry[] entries;}
 [Serializable] public sealed class NativeCgSeenResource {public string key;public int index,bit;}
 [Serializable] public sealed class NativeCgUnlockEntry {public string file;public int group,member,category,directBit;public int[] entered,aliasBits;}
 public sealed class NativeCgRegistration {public string asset;public bool explicitCommand;}
 public sealed class NativeCgUnlockRules
 {
  readonly Dictionary<string,NativeCgSeenResource> resources=new Dictionary<string,NativeCgSeenResource>(StringComparer.Ordinal);
  readonly Dictionary<long,NativeCgUnlockEntry> entries=new Dictionary<long,NativeCgUnlockEntry>();
  static long Pair(int group,int member)=>((long)group<<32)|(uint)member;
  public static string ResourceKey(string key)=>string.IsNullOrEmpty(key)?"":key.Split('.')[0].ToUpperInvariant();
  public NativeCgUnlockRules(NativeCgUnlockData data)
  {
   if(data==null||data.format!=1||data.resources==null||data.entries==null)throw new ArgumentException("Missing original CG unlock catalogue");
   foreach(var r in data.resources)resources.Add(r.key,r);
   foreach(var e in data.entries)entries.Add(Pair(e.group,e.member),e);
  }
  public int SeenBit(string asset)=>resources.TryGetValue(ResourceKey(asset),out var r)?r.bit:-1;
  public HashSet<int> SeenBits(IEnumerable<string> assets)
  {var result=new HashSet<int>();if(assets!=null)foreach(string asset in assets){int bit=SeenBit(asset);if(bit>=0)result.Add(bit);}return result;}
  public bool TryRegister(NativeCgRegistration request,out string key)
  {
   key=ResourceKey(request?.asset);
   // Original77790 STCG narrows the lookup to short and rejects indices>2700.
   return request!=null&&resources.TryGetValue(key,out var r)&&(!request.explicitCommand||r.index<=2700);
  }
  public bool IsUnlocked(int group,int member,ISet<int> seen,Func<int,bool> entered,Func<int,bool> completed)
  {
   if(!entries.TryGetValue(Pair(group,member),out var e))return false;
   bool route=e.entered==null||e.entered.Length==0;
   if(!route)foreach(int node in e.entered)if(entered(node)){route=true;break;}
   if(!route)return false;
   if(e.aliasBits!=null)foreach(int bit in e.aliasBits)if(seen.Contains(bit))return true;
   return e.directBit>=0&&seen.Contains(e.directBit)||completed(557);
  }
 }
 public sealed partial class StoryMachine
 {
  // A speculative scan owns a separate machine and queue. The host consumes
  // requests only on the accepted machine, alongside its global progress.
  readonly List<NativeCgRegistration> nativeCgRegistrations=new List<NativeCgRegistration>();
  void RegisterNativeCgCommand(Command command)=>nativeCgRegistrations.Add(new NativeCgRegistration{asset=A(command,0),explicitCommand=true});
  void RegisterNativeCgStage()
  {foreach(var layer in State.layers)if(layer.slot>=-1&&layer.slot<40&&!string.IsNullOrEmpty(layer.asset))nativeCgRegistrations.Add(new NativeCgRegistration{asset=layer.asset});}
  public NativeCgRegistration[] PendingNativeCgRegistrations()=>nativeCgRegistrations.ToArray();
  public NativeCgRegistration[] TakeNativeCgRegistrations(){var result=nativeCgRegistrations.ToArray();nativeCgRegistrations.Clear();return result;}
 }
}
