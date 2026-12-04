using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  int galleryCgGroup=-1,galleryCgSelection,galleryCgMainSelection;float galleryCgMainScroll=1;
  NativeCgEntry[] galleryCgGridEntries=Array.Empty<NativeCgEntry>();
  // The original material catalogue also includes backgrounds, effects, props and stand-alone poses.
  // Keep that catalogue and its unlock data intact. These groups have no finished scene illustration.
  static readonly HashSet<int> NonStoryCgGroups=new HashSet<int>
  {
   13,15,21,31,33,35,39,40,42,47,52,57,60,61,62,63,65,66,67,72,73,93,97,98,101,102,103,106,107,109,
   113,119,120,121,123,124,125,127,130,136,137,139,140,141,142,143,144,148,149,150,153,154,
   161,162,163,164,165,172,175,176,177,178,179,182,185,187,191,192,197,198,199
  };
  static bool IsStoryCg(NativeCgEntry entry)
  {
   int group=entry.group;
   if(group<=8||group>=205&&group<=214||group>=231&&group<=456||NonStoryCgGroups.Contains(group))return false;
   if(group==34)return entry.member==1;
   if(group==77)return entry.member!=3;
   if(group==88)return entry.member!=11;
   if(group==166)return entry.member<=1;
   if(group==180)return entry.member!=4;
   return true;
  }
  IEnumerable<NativeCgEntry> GalleryCgCatalogue()=>nativeUi.Data.cgEntries.Where(IsStoryCg);
  IEnumerable<NativeCgEntry> UnlockedGalleryCgs()=>GalleryCgCatalogue().Where(e=>NativeCgIsUnlocked(e)&&resources.Has(CgAsset(e.file)));
  static NativeCgEntry[] CgMainEntries(System.Collections.Generic.IEnumerable<NativeCgEntry> eligible)=>eligible.GroupBy(e=>e.group).Select(g=>g.First()).ToArray();
  static NativeCgEntry[] CgGroupEntries(System.Collections.Generic.IEnumerable<NativeCgEntry> eligible,int group)=>eligible.Where(e=>e.group==group).ToArray();
  NativeCgEntry[] NativeCgGroupEntries(int group)=>CgGroupEntries(UnlockedGalleryCgs(),group);
  void SelectNativeCgGridEntry(int index)
  {
   if(index<0||index>=galleryCgGridEntries.Length)return;galleryCgSelection=index;
   if(galleryCgCursor!=null)galleryCgCursor.anchoredPosition=new Vector2(384+240*(index%6),-103-139*(index/6));
  }
  void ActivateNativeCgGridEntry(NativeCgEntry entry)
  {
   // Original 8d08: a single unlocked member goes straight to the viewer;
   // multiple members construct cGallerySub (d408 / d468) first.
   if(galleryCgGroup<0){galleryCgMainSelection=Array.IndexOf(galleryCgGridEntries,entry);galleryCgMainScroll=galleryScroll.verticalNormalizedPosition;}
   if(galleryCgGroup>=0||NativeCgGroupEntries(entry.group).Length==1){OpenNativeCgEntry(entry);return;}
   galleryCgGroup=entry.group;galleryCgSelection=0;ClearChildren(galleryPage);BuildNativeCgPage();
  }
  bool BackNativeCgGroup()
  {
   if(auxiliaryPage!="native-gallery"||galleryTab!=0||galleryCgGroup<0)return false;
   galleryCgGroup=-1;galleryCgSelection=galleryCgMainSelection;ClearChildren(galleryPage);BuildNativeCgPage();galleryScroll.verticalNormalizedPosition=galleryCgMainScroll;return true;
  }
  void RestoreNativeCgGrid(NativeCgEntry entry,int openedGroup)
  {
   if(auxiliaryPage!="native-gallery"||galleryTab!=0||entry==null)return;
   // Original d228 -> 4c60 -> 7e24 -> 9384 reports the viewed member.
   // A cross-group return chooses the destination's main/sub page by count.
   bool sub=entry.group==openedGroup?galleryCgGroup>=0:NativeCgGroupEntries(entry.group).Length>1;
   float offset=galleryScroll!=null?galleryScroll.content.anchoredPosition.y:0;
   var main=NativeCgPageEntries();galleryCgMainSelection=Array.FindIndex(main,e=>e.group==entry.group);
   galleryCgGroup=sub?entry.group:-1;
   galleryCgSelection=sub?Array.IndexOf(NativeCgGroupEntries(entry.group),entry):galleryCgMainSelection;
   ClearChildren(galleryPage);BuildNativeCgPage();
   if(sub)galleryScroll.content.anchoredPosition=new Vector2(0,Mathf.Clamp(offset,0,Mathf.Max(0,galleryScroll.content.rect.height-905)));
   else galleryScroll.verticalNormalizedPosition=galleryCgMainScroll;
   EnsureNativeCgSelectionVisible();
  }
  void EnsureNativeCgSelectionVisible()
  {
   float top=139*(galleryCgSelection/6),offset=galleryScroll.content.anchoredPosition.y;
   if(top<offset)offset=top;else if(top+130>offset+905)offset=top+130-905;
   var p=galleryScroll.content.anchoredPosition;galleryScroll.content.anchoredPosition=new Vector2(p.x,Mathf.Clamp(offset,0,Mathf.Max(0,galleryScroll.content.rect.height-905)));
  }
  void HandleNativeCgGridInput(PcInput input)
  {
   if(galleryOpacity!=null&&!galleryOpacity.blocksRaycasts)return;
   int next=galleryCgSelection;
   if(input.navLeft&&next%6>0)next--;
   else if(input.navRight&&next%6<5&&next+1<galleryCgGridEntries.Length)next++;
   else if(input.up&&next>=6)next-=6;
   else if(input.down&&next+6<galleryCgGridEntries.Length)next+=6;
   if(next!=galleryCgSelection){SelectNativeCgGridEntry(next);EnsureNativeCgSelectionVisible();}
   if(input.enter&&galleryCgGridEntries.Length>0)ActivateNativeCgGridEntry(galleryCgGridEntries[galleryCgSelection]);
  }
 }
}
