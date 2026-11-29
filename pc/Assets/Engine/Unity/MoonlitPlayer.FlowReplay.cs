using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        RectTransform flowPreview;int flowPreviewNode=-1;bool flowReplayActive,flowReplayReturning,flowReplayTitle;int flowReplayNode,flowReplayReturnTab=2;
        RuntimeState flowReplayReturn;NativeFlowGroup[] flowDisplayedGroups;
        NativeHistoryRing flowReplayNativeHistory;
        List<string> flowReplayHistory;List<RuntimeState> flowReplayCheckpoints;
        Chapter flowReplayValidationChapter;StoryMachine flowReplayValidationMachine;
        void ShowFlowPreview(NativeFlowNode node)
        {
            var v=node.values;if(v.Length<9||v[0]<=0||v[6]<0)return;if(flowPreviewNode==v[0]&&flowPreview!=null)return;
            if(flowPreview!=null){flowPreview.gameObject.SetActive(false);Destroy(flowPreview.gameObject);}flowPreviewNode=v[0];
            flowPreview=Rect("Original flow node preview "+v[0],galleryPage,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));
            var texture=originalUi.Texture("flow-preview/"+v[6].ToString("D3"));
            var art=Art("Original node preview image",flowPreview,"flow-preview/"+v[6].ToString("D3"),new Vector2(1380,-120),new Vector2(texture.width*2f/3,texture.height*2f/3));art.raycastTarget=false;
            var heading=Label("Original node preview title",flowPreview,new Vector2(1392,-404),new Vector2(400,48),32,nativeUi.Data.messages[v[7]],Color.white);heading.rectTransform.localScale=new Vector3(1.2f,1,1);heading.raycastTarget=false;
            var detail=Label("Original node preview description",flowPreview,new Vector2(1392,-452),new Vector2(400,240),32,nativeUi.Data.messages[v[8]].Replace("^","\n"),Color.white);detail.rectTransform.localScale=new Vector3(1.2f,1,1);detail.raycastTarget=false;
        }
        bool CanReplayFlowNode(NativeFlowNode node)
        {
            var v=node.values;if(v.Length<9||v[0]<=0)return false;
            // Original late-route entries2000..2007 set F069 then jump into
            // their node. Use the same validated entry path as replay startup.
            if(flowReplayValidationChapter!=chapter){flowReplayValidationChapter=chapter;flowReplayValidationMachine=new StoryMachine(chapter);}
            return flowReplayValidationMachine.CanStartNativeNodeReplay(v[3],v[0]);
        }
        void SelectFlowNode(NativeFlowGroup group,NativeFlowNode node)
        {
            ShowFlowPreview(node);if(!CanReplayFlowNode(node))return;
            bool replay=flowReturnsToGallery;ConfirmNativeAction(238,()=>StartFlowNode(group,node,replay));
        }
        void StartFlowNode(NativeFlowGroup group,NativeFlowNode node,bool replay)
        {
            if(!CanReplayFlowNode(node))return;
            if(!replay)ResetNativeTitleInitialization();
            PreserveNativeGlobalProgress();
            var candidate=new StoryMachine(chapter,node.values[3]);
            if(machine!=null)candidate.Restore(JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(machine.State)));
            ApplyNativeGlobalProgress(candidate);
            var groups=(flowDisplayedGroups??Array.Empty<NativeFlowGroup>()).Select(g=>new NativeReplayGroup{index=g.index,phase=g.phase,nodes=g.nodes.Select(n=>n.values).ToArray()}).ToArray();
            candidate.StartNativeNodeReplay(node.values[3],node.values[0],group.index,groups,replay);
            flowReplayReturn=replay&&machine!=null?JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(machine.State)):null;
            flowReplayNativeHistory=replay?CopyNativeHistoryWithAutoSave():null;flowReplayHistory=replay?history.ToList():null;flowReplayCheckpoints=replay?sceneCheckpoints.ToList():null;
            flowReplayReturnTab=2;flowReplayTitle=galleryReturnToTitle;flowReplayActive=replay;flowReplayNode=node.values[0];flowReplayReturning=false;
            StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();StopGalleryMusic();machine=candidate;
            auto=nativeSkip=sceneJumping=false;sceneCheckpoints.Clear();ClearNativeHistory();history.Clear();
            menuOpen=false;menu.gameObject.SetActive(false);titleRoot.gameObject.SetActive(false);choiceRoot.gameObject.SetActive(false);ruby.SetText("");SetTextHidden(false);stage.BeginTransition(machine.State,0);execution=StartCoroutine(Run());
        }
        bool EndFlowReplay(RuntimeEvent ev)
        {
            if(!flowReplayActive||flowReplayReturning)return false;
            bool complete=ev.kind==EventKind.End||flowReplayReturnTab==2&&ev.command?.op=="RDED"&&ev.command.args.FirstOrDefault()==flowReplayNode.ToString();
            if(!complete)return false;flowReplayReturning=true;StartCoroutine(ReturnFlowReplay());return true;
        }
        IEnumerator ReturnFlowReplay()
        {
            // Wait until the Run caller has left its event loop before rebuilding its predecessor.
            yield return null;PreserveNativeGlobalProgress();StopExecution();StopAudio();CloseAuxiliary();menuOpen=true;flowReplayActive=false;sceneJumping=auto=nativeSkip=false;
            history.Clear();if(flowReplayHistory!=null)history.AddRange(flowReplayHistory);sceneCheckpoints.Clear();if(flowReplayCheckpoints!=null)sceneCheckpoints.AddRange(flowReplayCheckpoints);
            nativeHistory=flowReplayNativeHistory??new NativeHistoryRing();flowReplayNativeHistory=null;
            if(flowReplayReturn!=null){machine=new StoryMachine(chapter);machine.Restore(flowReplayReturn);ApplyNativeGlobalProgress(machine);if(flowReplayTitle)ShowTitle();else yield return Rebuild();}
            else {machine=null;ShowTitle();}
            flowReplayHistory=null;flowReplayCheckpoints=null;
            flowReplayReturn=null;flowReplayReturning=false;OpenNativeGallery(flowReplayReturnTab);
        }
        void CancelFlowReplay()=>ConfirmNativeAction(234,()=>{CommitNativeAutoSave();flowReplayReturning=true;StartCoroutine(ReturnFlowReplay());});
    }
}
