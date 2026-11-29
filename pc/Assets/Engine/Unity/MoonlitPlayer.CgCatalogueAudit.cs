using System;
using System.IO;
using System.Linq;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class CgCatalogueGolden {public NativeCgEntry[] rows;public CgListCase[] cases;}
  [Serializable] sealed class CgListCase {public string name;public int[] unlocked,shown,counts;public CgSubCase[] subgroups;}
  [Serializable] sealed class CgSubCase {public int group;public int[] shown;}
  void AuditNativeCgCatalogue()
  {
   var golden=UnityEngine.JsonUtility.FromJson<CgCatalogueGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-cg-list-reference-20261024.json")));
   UiCheck("CG catalogue matches all original member records",golden.rows.Length==nativeUi.Data.cgEntries.Length&&golden.rows.Zip(nativeUi.Data.cgEntries,(a,b)=>a.group==b.group&&a.member==b.member&&a.thumbnail==b.thumbnail&&a.file==b.file&&a.left==b.left&&a.top==b.top&&a.width==b.width&&a.height==b.height&&a.flags==b.flags).All(x=>x));
   var absent=nativeUi.Data.cgEntries.Where(e=>!resources.Has(CgAsset(e.file))||!GameFiles.Exists(resources.VirtualPathFor(CgAsset(e.file)))).Select(e=>e.file).ToArray();
   UiCheck("All 1977 original CG member images are packaged",absent.Length==0,string.Join(",",absent.Take(10)));
   var outside=nativeUi.Data.cgEntries.Where(e=>resources.Has(CgAsset(e.file))).Where(e=>{var space=new Moonlit.Core.NativeCgTextureSpace(resources.Info(CgAsset(e.file)));return e.left<0||e.top<0||e.left+e.width>space.Width+.01f||e.top+e.height>space.Height+.01f;}).Select(e=>e.file).ToArray();
   UiCheck("All CG crops stay inside original logical texture bounds",outside.Length==0,string.Join(",",outside.Take(10)));
   // The native list oracle hooks 5118 with explicit eligibility. Test grouping
   // independently from route/alias rules, which have a separate native oracle.
   foreach(var c in golden.cases){var eligible=c.unlocked.Select(i=>nativeUi.Data.cgEntries[i]).ToArray();var actual=CgMainEntries(eligible);UiCheck("Original CG group selection "+c.name,actual.Select(e=>Array.IndexOf(nativeUi.Data.cgEntries,e)).SequenceEqual(c.shown));foreach(var sub in c.subgroups)UiCheck("Original CG subgroup "+c.name+" "+sub.group,CgGroupEntries(eligible,sub.group).Select(e=>Array.IndexOf(nativeUi.Data.cgEntries,e)).SequenceEqual(sub.shown));}
  }
 }
}
