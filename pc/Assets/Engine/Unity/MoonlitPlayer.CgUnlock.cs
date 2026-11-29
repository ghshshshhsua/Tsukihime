using System;
using System.Collections.Generic;
using System.IO;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  readonly NativeCgPersistenceBatch nativeCgPersistence=new NativeCgPersistenceBatch();
  NativeCgUnlockRules nativeCgUnlockRules;
  List<string> nativeCgSeenImageList;int nativeCgSeenImageCount=-1;HashSet<int> nativeCgSeenBits;
  NativeCgUnlockRules CgUnlockRules=>nativeCgUnlockRules??(nativeCgUnlockRules=new NativeCgUnlockRules(JsonUtility.FromJson<NativeCgUnlockData>(GameFiles.ReadAllText(Path.Combine(Application.streamingAssetsPath,"OriginalUI/native-cg-unlocks.json")))));
  bool NativeCgIsUnlocked(NativeCgEntry entry)
  {
   LoadGalleryProgress();if(entry==null)return false;
   if(nativeCgSeenImageList!=galleryProgress.images||nativeCgSeenImageCount!=galleryProgress.images.Count)
   {nativeCgSeenImageList=galleryProgress.images;nativeCgSeenImageCount=galleryProgress.images.Count;nativeCgSeenBits=CgUnlockRules.SeenBits(galleryProgress.images);}
   return CgUnlockRules.IsUnlocked(entry.group,entry.member,nativeCgSeenBits,galleryProgress.entered.Contains,galleryProgress.nodes.Contains);
  }
  bool MergeNativeCgRegistrations(GalleryProgress target,IEnumerable<NativeCgRegistration> requests)
  {
   bool changed=false;target.images=target.images??new List<string>();
   foreach(var request in requests)if(CgUnlockRules.TryRegister(request,out string key)&&!target.images.Contains(key)){target.images.Add(key);changed=true;}
   return changed;
  }
  void ObserveNativeCgRegistrations()=>MeasureMovieEnd("CG.ObserveRegistrations",ObserveNativeCgRegistrationsMeasured);
  void ObserveNativeCgRegistrationsMeasured()
  {if(machine==null)return;var requests=machine.TakeNativeCgRegistrations();if(requests.Length==0)return;LoadGalleryProgress();if(MergeNativeCgRegistrations(galleryProgress,requests)){var owner=galleryProgress;string path=GalleryPath;nativeCgPersistence.Changed(()=>WriteGalleryProgress(owner,path));}}
 }
}
