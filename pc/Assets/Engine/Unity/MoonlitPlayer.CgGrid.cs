using System;
using System.Linq;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  int galleryCgGroup=-1,galleryCgSelection,galleryCgMainSelection;float galleryCgMainScroll=1;
  NativeCgEntry[] galleryCgGridEntries=Array.Empty<NativeCgEntry>();
  static NativeCgEntry[] CgMainEntries(System.Collections.Generic.IEnumerable<NativeCgEntry> eligible)=>eligible.GroupBy(e=>e.group).Select(g=>g.First()).ToArray();
  static NativeCgEntry[] CgGroupEntries(System.Collections.Generic.IEnumerable<NativeCgEntry> eligible,int group)=>eligible.Where(e=>e.group==group).ToArray();
  NativeCgEntry[] NativeCgGroupEntries(int group)=>CgGroupEntries(nativeUi.Data.cgEntries.Where(NativeCgIsUnlocked),group);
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
