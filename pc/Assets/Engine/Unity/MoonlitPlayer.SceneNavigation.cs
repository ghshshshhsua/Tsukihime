using System;
using System.Collections.Generic;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        RectTransform confirmationRoot;CanvasGroup confirmationOpacity;Action confirmationAccepted;bool confirmationPriorMenu;float confirmationAlpha;
        bool ConfirmationOpen=>confirmationRoot!=null&&confirmationRoot.gameObject.activeSelf;
        void ConfirmNativeAction(int message,Action accepted)
        {
            if(ConfirmationOpen)return;confirmationPriorMenu=menuOpen;menuOpen=true;auto=nativeSkip=false;confirmationAccepted=accepted;confirmationAlpha=0;
            confirmationRoot=Rect("Original confirmation",screen,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));var block=confirmationRoot.gameObject.AddComponent<Image>();block.color=new Color(0,0,0,.5f);
            confirmationOpacity=confirmationRoot.gameObject.AddComponent<CanvasGroup>();confirmationOpacity.alpha=0;confirmationOpacity.blocksRaycasts=false;
            Art("Original dialog panel",confirmationRoot,"dialog/00",new Vector2(345,-232.5f),new Vector2(1230,615));var messageLabel=Label("Original dialog message",confirmationRoot,new Vector2(540,-390),new Vector2(840,150),32,nativeUi.Data.messages[message].Replace("^","\n"),Color.white);messageLabel.alignment=TextAnchor.MiddleCenter;
            NativeButton(0,confirmationRoot,654,635,()=>CloseNativeConfirmation(true));NativeButton(1,confirmationRoot,1050,635,()=>CloseNativeConfirmation(false));PlaySystemSound(3);
        }
        void TickNativeConfirmation(int frames){if(!ConfirmationOpen)return;confirmationAlpha=Mathf.Min(1,confirmationAlpha+frames*.04f);confirmationOpacity.alpha=confirmationAlpha;confirmationOpacity.blocksRaycasts=confirmationAlpha>=1;}
        void CloseNativeConfirmation(bool accept)
        {
            if(!ConfirmationOpen)return;var accepted=confirmationAccepted;confirmationAccepted=null;confirmationRoot.gameObject.SetActive(false);Destroy(confirmationRoot.gameObject);confirmationRoot=null;menuOpen=confirmationPriorMenu;
            if(accept)accepted?.Invoke();
        }
        readonly List<RuntimeState> sceneCheckpoints=new List<RuntimeState>();bool sceneJumping;int sceneJumpNode;
        void CaptureSceneCheckpoint()
        {
            var previous=sceneCheckpoints.LastOrDefault();if(previous!=null&&previous.scene==machine.State.scene&&previous.currentNode==machine.State.currentNode)return;
            sceneCheckpoints.Add(JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(machine.State)));if(sceneCheckpoints.Count>128)sceneCheckpoints.RemoveAt(0);
        }
        void PreviousNativeScene()
        {
            if(machine==null||busy||!machine.State.awaitingLine)return;
            var previous=sceneCheckpoints.LastOrDefault(s=>s.scene!=machine.State.scene||s.currentNode!=machine.State.currentNode);if(previous==null)return;
            ConfirmNativeAction(233,()=>{PreserveNativeGlobalProgress();StopExecution();sceneJumping=false;machine.Restore(JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(previous)));ApplyNativeGlobalProgress(machine);int index=sceneCheckpoints.IndexOf(previous);sceneCheckpoints.RemoveRange(index+1,sceneCheckpoints.Count-index-1);SeedNativeHistory();StartCoroutine(Rebuild());});
        }
        void NextNativeScene()
        {
            if(machine==null||busy||!machine.State.awaitingLine)return;
            Action jump=()=>{auto=nativeSkip=false;sceneJumpNode=machine.State.currentNode;sceneJumping=true;Advance();};
            if(settings.values[96]!=0)ConfirmNativeAction(232,jump);else jump();
        }
        void ObserveSceneSkip(RuntimeEvent ev)
        {
            if(ev.command?.op=="RDST")
            {
                if(sceneJumping&&machine.State.currentNode!=sceneJumpNode)sceneJumping=false;
            }
            if(ev.kind==EventKind.Choices||ev.kind==EventKind.End)sceneJumping=false;
        }
    }
}
