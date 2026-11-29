using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    [Serializable] sealed class NativeSaveUiData {public NativeUiRectangle[] rows,digits,phases;public NativeUiPoint[] datePositions;public int[] cards;}
    public sealed partial class MoonlitPlayer
    {
        NativeSaveUiData saveUi;NativeSaveSlot[] saveSlots;int[] saveOrder;int saveTop,saveSelection;bool saveReading;RectTransform saveRows,saveDetails;Text saveEmpty;readonly List<Texture2D> savePreviewTextures=new List<Texture2D>();
        CanvasGroup saveOpacity;float saveAlpha;bool saveClosing;
        void ReleaseSavePreviews(){foreach(var t in savePreviewTextures)if(t!=null)Destroy(t);savePreviewTextures.Clear();}
        void OpenNativeSaveBrowser(bool reading,bool retainPosition=false)
        {
            if(NativeStoryMovieActive)return;
            OpenPage(reading?"load":"save","");ClearChildren(auxiliaryRoot);ReleaseSavePreviews();saveReading=reading;
            saveOpacity=auxiliaryRoot.GetComponent<CanvasGroup>();if(saveOpacity==null)saveOpacity=auxiliaryRoot.gameObject.AddComponent<CanvasGroup>();if(!retainPosition)saveAlpha=0;saveClosing=false;TickNativeSaveBrowser(0);
            if(saveUi==null)saveUi=JsonUtility.FromJson<NativeSaveUiData>(GameFiles.ReadAllText(Path.Combine(Application.streamingAssetsPath,"OriginalUI/native-save-ui.json")));
            
            if(!pageReturnsToTitle&&!nativeSystemChoiceSaving){pauseRoot.gameObject.SetActive(true);systemOpacity.alpha=1;systemOpacity.blocksRaycasts=true;}
            Art("Original save panel",auxiliaryRoot,"save/09",new Vector2(360,0),new Vector2(1560,1080));
            saveRows=Rect("Original four save rows",auxiliaryRoot,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));
            saveDetails=Rect("Original selected save detail",auxiliaryRoot,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));
            BuildNativeSaveDecorations();
            saveSlots=Enumerable.Range(0,NativeSaveBrowser.Capacity).Select(i=>NativeSaveSlotStore.Read(SlotPath(i+1),i)).ToArray();
            saveOrder=NativeSaveBrowser.List(saveSlots.Select(s=>new NativeSaveEntry{slot=s.slot,occupied=s.Occupied,timestamp=s.modified.Ticks/TimeSpan.TicksPerSecond}),reading);
            if(!retainPosition){saveTop=saveSelection=0;saveFlash=0;}saveSelection=Mathf.Clamp(saveSelection,0,Math.Max(0,saveOrder.Length-1));saveTop=NativeSaveBrowser.ClampTop(saveTop,saveOrder.Length);
            RebuildSaveRows();
        }
        void MoveSaveSelection(int delta)
        {
            if(ConfirmationOpen||(auxiliaryPage!="save"&&auxiliaryPage!="load")||saveOrder.Length==0)return;
            int next=Mathf.Clamp(saveSelection+delta,0,saveOrder.Length-1);if(next!=saveSelection)saveFlash=1;saveSelection=next;
            if(saveSelection<saveTop)saveTop=saveSelection;if(saveSelection>=saveTop+4)saveTop=saveSelection-3;
            saveTop=NativeSaveBrowser.ClampTop(saveTop,saveOrder.Length);RebuildSaveRows();
        }
        void CloseNativeSaveBrowser(){if(pageReturnsToTitle){LowerMenuBackdrop(.024f);if(titleVideo!=null)titleVideo.Play();}saveClosing=true;if(saveOpacity!=null)saveOpacity.blocksRaycasts=false;ClearPcSelection();}
        void TickNativeSaveBrowser(int frames)
        {
            if(saveOpacity==null)return;
            // Original 0x50fc0 cases 1 / 27: +.024 on entry, -.048 on exit per native frame.
            saveAlpha=saveClosing?Mathf.Clamp01(saveAlpha+frames*-.024f+frames*-.024f):Mathf.Clamp01(saveAlpha+frames*.024f);saveOpacity.alpha=saveAlpha;saveOpacity.blocksRaycasts=saveAlpha>=1&&!saveClosing;
            if(saveClosing&&saveAlpha<=0){saveClosing=false;ReturnFromNativeSaveBrowser();return;}TickNativeSaveDecorations();
        }
        void ActivateSaveRow(int index)
        {
            if(index!=saveSelection){saveSelection=index;saveFlash=1;RebuildSaveRows();return;}
            var item=saveSlots[saveOrder[index]];if(saveReading)RequestSlotLoad(item.path);else RequestSlotSave(item.path);
        }
        void RebuildSaveRows()
        {
            saveFlashImage=null;ClearChildren(saveRows);ClearChildren(saveDetails);ReleaseSavePreviews();
            if(saveOrder.Length==0){saveEmpty=Label("Original no save data",saveRows,new Vector2(480,-420),new Vector2(800,100),36,nativeUi.Data.messages[193],Color.white);return;}
            for(int row=0;row<4&&saveTop+row<saveOrder.Length;row++)
            {
                int index=saveTop+row;var item=saveSlots[saveOrder[index]];float y=(36.918518f+row*93.748146f)*1080/448;var pos=new Vector2(401,-y);
                var atlas=saveUi.rows[index==saveSelection?1:0];SpriteArt("Original save row "+index,saveRows,"save/00",atlas.Rect,pos,new Vector2(atlas.width,atlas.height));
                if(index==saveSelection)CreateNativeSaveFlash(pos,saveUi.rows[1]);
                if(item.state!=null)
                {
                    DrawSaveThumbnail(item,new Vector2(453,-y-56));
                    var overlay=saveUi.rows[0];SpriteArt("Original occupied overlay "+index,saveRows,"save/10",overlay.Rect,pos,new Vector2(overlay.width,overlay.height));
                    string digits=item.modified.ToString("yyyyMMddHHmm");for(int i=0;i<digits.Length;i++){var r=saveUi.digits[digits[i]-'0'];var p=saveUi.datePositions[i];SpriteArt("Original save date digit "+i,saveRows,"save/02",r.Rect,new Vector2(401+p.x,-y-p.y),new Vector2(r.width,r.height));}
                    int phase=SavePhase(item.state);var phaseRect=saveUi.phases[phase];SpriteArt("Original saved phase",saveRows,"save/08",phaseRect.Rect,new Vector2(760,-y-121),new Vector2(phaseRect.width,phaseRect.height));
                    string title=SaveSceneTitle(item.state);var label=Label("Original save scene caption",saveRows,new Vector2(824,-y-192),new Vector2(489,40),25,title,new Color(.12f,.18f,.22f));label.lineSpacing=1;
                }
                else if(item.Occupied)Label("Unreadable slot",saveRows,pos+new Vector2(90,-100),new Vector2(800,55),28,nativeUi.Data.messages[208],Color.white);
                var hit=Hit("Save row "+index,saveRows,pos,new Vector2(960,226),()=>ActivateSaveRow(index));
            }
            var selected=saveSlots[saveOrder[saveSelection]];
            if(selected.state!=null)
            {
                int phase=SavePhase(selected.state),card=phase>=11&&phase<37?saveUi.cards[phase-11]:5;
                Art("Original save route card",saveDetails,"save/"+card.ToString("00"),new Vector2(1360,-95),new Vector2(472,712));
                var text=SaveBrowserCaption(selected);var label=Label("Original saved dialogue",saveDetails,new Vector2(1390,-625),new Vector2(390,111),28,text,new Color(.10f,.13f,.17f));label.lineSpacing=1.1f;
            }
        }
        int SavePhase(RuntimeState state)=>Mathf.Clamp(unchecked((sbyte)(int)(state.variables.FirstOrDefault(v=>v.name=="F023")?.value??0)),0,37);
        string SaveSceneTitle(RuntimeState state)
        {
            int id=unchecked((short)(int)(state.variables.FirstOrDefault(v=>v.name=="F022")?.value??0))+395;return id>395&&id<nativeUi.Data.messages.Length?nativeUi.Data.messages[id]:"";
        }
        string SaveBrowserCaption(NativeSaveSlot slot)
        {
            // Captions are optional cached text. Resolve exact paragraph tokens
            // against the currently mounted translation without rebuilding a VM
            // (and all scene indexes) every time the selection moves.
            var state=slot.state;
            try
            {
                if(state!=null&&state.contentHash==StoryMachine.Fingerprint(chapter)&&state.pageLines.Count>0)
                {
                    // Optional display tokens are accepted only through the
                    // state-hash-bound preview read by NativeSaveSlotStore.
                    if(slot.preview?.hasMessageTokens==true)return Plain(NativeMessageTokens.Expand(slot.preview.messageTokens??"",id=>chapter.lines.First(line=>line.id==id).ja));
                    int last=state.pageLines.Count-1;string tokens=null;
                    if(state.pageMessageSources!=null&&last<state.pageMessageSources.Count&&state.pageMessageSources[last].known)tokens=state.pageMessageSources[last].tokens??"";
                    else if((state.pageMessageSources==null||last>=state.pageMessageSources.Count)&&!string.IsNullOrEmpty(state.nativeMessageTokens))tokens=state.nativeMessageTokens;
                    if(tokens!=null)return Plain(NativeMessageTokens.Expand(tokens,id=>chapter.lines.First(line=>line.id==id).ja));
                }
            }
            catch { /* Keep the original caption when its source cannot be resolved. */ }
            return slot.preview?.caption??SavePreviewText(state);
        }
        string SavePreviewText(RuntimeState state)
        {
            var vm=new StoryMachine(chapter);try{vm.Restore(state);return Plain(vm.MessageAt(vm.State.pageLines.Count-1));}catch{return "";}
        }
        void DrawSaveThumbnail(NativeSaveSlot item,Vector2 position)
        {
            if(string.IsNullOrEmpty(item.preview?.thumbnail))return;Texture2D texture=null;
            try{texture=new Texture2D(2,2,TextureFormat.RGBA32,false);if(!texture.LoadImage(Convert.FromBase64String(item.preview.thumbnail)))throw new InvalidDataException("Invalid preview");texture.wrapMode=TextureWrapMode.Clamp;var rect=Rect("Saved stage thumbnail",saveRows,new Vector2(0,1),position,new Vector2(285.2f,159.85f));var image=rect.gameObject.AddComponent<RawImage>();image.texture=texture;image.raycastTarget=false;savePreviewTextures.Add(texture);}
            catch{if(texture!=null)Destroy(texture);}
        }
    }
}
