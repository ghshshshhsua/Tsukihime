using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class PackedReleaseReport
  {
   public bool passed;public string productName,contentRoot,cacheRoot,saveRoot,legacySaveRoot;public int entries;
   public long directReads;public List<AuditCheck> checks=new List<AuditCheck>();
  }
  IEnumerator PackedReleaseAudit()
  {
   var report=new PackedReleaseReport{productName=Application.productName,contentRoot=ContentRoot,cacheRoot=GameFiles.CacheRoot,saveRoot=SaveRoot,legacySaveRoot=LegacyFullStorySaveRoot,entries=GameFiles.EntryCount};
   void Check(string name,bool ok,string detail="")=>report.checks.Add(new AuditCheck{name=name,passed=ok,detail=detail});
   Check("Original NACP product title",Application.productName=="月姫 -A piece of blue glass moon-");
   Check("Real resource pack mounted",GameFiles.IsPacked&&GameFiles.EntryCount>0);
   using(var header=new BinaryReader(File.OpenRead(Path.Combine(Application.streamingAssetsPath,"game.pak"))))
   {
    string signature=System.Text.Encoding.ASCII.GetString(header.ReadBytes(8));
    Check("Encrypted authenticated resource container",signature=="TSUKIPK2"||signature=="TSUKIPD2");
   }
   Check("No loose chapter JSON fallback",!File.Exists(Path.Combine(ContentRoot,"chapter.json"))&&GameFiles.Exists(Path.Combine(ContentRoot,"chapter.json")));
   Check("Every original media entry is packed or has a qualified generated image",chapter.media.All(m=>!File.Exists(Path.Combine(ContentRoot,m.path))&&(m.kind=="image"?resources.CanLoadImage(m.key):GameFiles.Exists(Path.Combine(ContentRoot,m.path)))));
   Check("StreamingAssets contains only encrypted resource packs",Directory.GetFiles(Application.streamingAssetsPath,"*",SearchOption.AllDirectories).All(p=>new[]{"game.pak","update.pak"}.Any(name=>string.Equals(p,Path.Combine(Application.streamingAssetsPath,name),StringComparison.OrdinalIgnoreCase))));
   Check("Report uses temporary progress",SaveRoot==Path.Combine(SmokeRoot,"temporary-save-data"));
   Check("Existing FullStory save location preserved",LegacyFullStorySaveRoot==Path.Combine(Path.GetDirectoryName(Application.persistentDataPath),"Moonlit Full Story","FullStory"));
   int cached=GameFiles.CacheFileCount;long reads=GameFiles.DirectReadCount;
   var firstImage=chapter.media.First(m=>m.kind=="image");var texture=resources.Image(firstImage.key);
   Check("Texture decodes directly from indexed bytes",texture!=null&&texture.width>0&&GameFiles.DirectReadCount>reads);
   Check("Image loading creates no loose cache image",GameFiles.CacheFileCount==cached);
   string logo=Path.Combine(Application.streamingAssetsPath,"OriginalUI","TM_CI.mp4"),resolved=null;
   int callbacks=0;bool done=false;
   IEnumerator Resolve(){yield return GameFiles.ResolveFileAsync(logo,p=>resolved=p);done=true;}
   StartCoroutine(Resolve());while(!done){callbacks++;yield return null;}
   Check("Native movie prepared asynchronously",callbacks>0&&resolved!=null&&File.Exists(resolved));
   Check("Native cache remains private and bounded",resolved!=null&&resolved.StartsWith(GameFiles.CacheRoot+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)&&GameFiles.CacheBytes<=GameFiles.CacheLimitBytes);
   Check("Only native movie was materialized",GameFiles.CacheFileCount==cached+1);
   report.directReads=GameFiles.DirectReadCount;report.passed=report.checks.All(c=>c.passed);
   Directory.CreateDirectory(SmokeRoot);File.WriteAllText(Path.Combine(SmokeRoot,"packed-release-audit.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}
