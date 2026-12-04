using UnityEngine;
using UnityEngine.EventSystems;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        bool textHidden,pcInputAuditRunning;
        // The Player audit feeds this same handler; normal play captures Unity input once per frame.
        struct PcInput
        {
            public bool space,middle,right,escape,left,enter,overUi,history,rollback,automatic,save,load,control,up,down,navLeft,navRight;
            public float wheel;
            public static PcInput Read()=>new PcInput {
                space=Input.GetKeyDown(KeyCode.Space),middle=Input.GetMouseButtonDown(2),up=Input.GetKeyDown(KeyCode.UpArrow),down=Input.GetKeyDown(KeyCode.DownArrow),
                navLeft=Input.GetKeyDown(KeyCode.LeftArrow),navRight=Input.GetKeyDown(KeyCode.RightArrow),
                right=Input.GetMouseButtonDown(1),escape=Input.GetKeyDown(KeyCode.Escape),
                left=Input.GetMouseButtonDown(0),enter=Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter),
                overUi=EventSystem.current!=null&&EventSystem.current.IsPointerOverGameObject(),
                history=Input.GetKeyDown(KeyCode.B),rollback=Input.GetKeyDown(KeyCode.R),automatic=Input.GetKeyDown(KeyCode.A),
                save=Input.GetKeyDown(KeyCode.F5),load=Input.GetKeyDown(KeyCode.F9),wheel=Input.mouseScrollDelta.y,
                control=Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl)
            };
        }
        void ClearPcSelection(){if(EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(null);}
        void SetTextHidden(bool hidden)
        {
            textHidden=hidden;if(hidden){auto=nativeSkip=false;toastUntil=0;ClearPcSelection();}
            body.gameObject.SetActive(!hidden&&!menuOpen&&!backlog);pageShade.gameObject.SetActive(!hidden&&!menuOpen&&!backlog);
            if(hidden){pageIndicator.gameObject.SetActive(false);modeControlsRoot.gameObject.SetActive(false);status.gameObject.SetActive(false);}
            revealedAt=Time.unscaledTime;
        }
        void CloseHistory()
        {
            backlog=false;historyOpacity.blocksRaycasts=false;SetTextHidden(false);ClearPcSelection();
        }
        void BackOrMenu()
        {
            if(CgTransitionActive)return;
            if(!menuOpen&&machine?.NativeScriptInputLocked==true)return;
            if(NativeSystemChoiceOpen)return;
            if(nativeSceneReturning||NativeAutoScanRequestPending||NativeAutoScanPresentationFrozen)return;
            if(GalleryMovieOpen){RequestGalleryMovieStop();return;}
            if(NativeStoryMovieActive)return;
            ClearPcSelection();
            if(backlog){CloseHistory();return;}
            if(flowReplayActive&&!menuOpen){CancelFlowReplay();return;}
            if(menuOpen)
            {
                if(auxiliaryPage=="config"){if(!configClosing)CloseConfig();return;}
                if(auxiliaryPage=="save"||auxiliaryPage=="load"){CloseNativeSaveBrowser();return;}
                if(auxiliaryPage=="native-gallery"){if(!BackNativeCgGroup())CloseNativeGallery();return;}
                if(auxiliaryPage=="extra"){CloseExtra();return;}
                if(auxiliaryRoot.gameObject.activeSelf){ReturnFromPage();return;}
                if(titleRoot.gameObject.activeSelf)return;
                ResumeGame();return;
            }
            if(machine==null)return;
            sceneJumping=false;auto=nativeSkip=false;SetTextHidden(false);ShowPause();
        }
        void HandlePcInput(PcInput input)
        {
            if(HandleFirstLaunchInput(input))return;
            if(!menuOpen&&machine?.NativeScriptInputLocked==true)return;
            if(nativeSceneReturning||NativeAutoScanPresentationFrozen)return;
            if(NativeStoryMovieActive){if(input.enter||input.space||input.left||input.escape||input.right)RequestNativeMovieSkip();return;}
            if(GalleryMovieOpen){if(input.enter||input.space||input.left||input.escape||input.right)RequestGalleryMovieStop();return;}
            if(CgTransitionActive)return;
            if(CgViewerOpen){if(input.right||input.escape)RequestNativeCgExit();else if(input.navLeft)CycleNativeCg(-1);else if(input.navRight)CycleNativeCg(1);else if(input.wheel!=0)ZoomNativeCg(input.wheel);else if(input.enter)ToggleNativeCgFit();else if(input.rollback)ResetNativeCg();return;}
            if(ConfirmationOpen){if(input.right||input.escape){CloseNativeConfirmation(false);return;}if(input.enter&&confirmationAlpha>=1)CloseNativeConfirmation(true);return;}
            if(NativeAutoScanRequestPending)return;
            if(HandleNativeSystemChoiceInput(input))return;
            // Navigation consumes the frame, including any simultaneous advance/skip input.
            if(input.right||input.escape){BackOrMenu();return;}
            if(menuOpen&&(auxiliaryPage=="save"||auxiliaryPage=="load"))
            {
                if(saveOpacity!=null&&!saveOpacity.blocksRaycasts)return;
                if(input.wheel!=0)MoveSaveSelection(input.wheel>0?-1:1);
                if(input.up)MoveSaveSelection(-1);else if(input.down)MoveSaveSelection(1);
                if(input.enter&&saveOrder!=null&&saveOrder.Length>0)ActivateSaveRow(saveSelection);
                return;
            }
            if(menuOpen&&auxiliaryPage=="native-gallery"&&galleryTab==0){HandleNativeCgGridInput(input);return;}
            if(machine==null)return;
            if(!busy&&auxiliaryPage==""&&!backlog){if(input.load){Load();return;}if(input.save){Save();return;}}
            if(menuOpen)return;
            if(backlog){if(input.history)CloseHistory();return;}
            if(HandleNativeChoiceInput(input))return;
            if((input.space||input.middle)&&!busy&&machine.State.awaitingLine&&!machine.State.awaitingChoice){SetTextHidden(!textHidden);return;}
            if(textHidden)
            {
                if(input.history||input.wheel>0){SetTextHidden(false);ShowHistory();}
                else if(input.left||input.enter||input.wheel<0)SetTextHidden(false);
                return;
            }
            if(busy){if(nativeTimedWait!=null&&((input.left&&!input.overUi)||input.enter||(input.wheel<0&&!input.overUi)))nativeTimedWaitAdvance=true;if(machine.State.awaitingLine&&machine.State.nativeTextAutoContinue&&((input.left&&!input.overUi)||input.enter))CompleteTextReveal();return;}
            if(input.history||input.wheel>0){auto=nativeSkip=false;ShowHistory();return;}
            if(input.rollback&&!machine.State.awaitingChoice){auto=nativeSkip=false;ClearPcSelection();Rollback();return;}
            if(input.automatic&&machine.State.awaitingLine){auto=!auto;if(auto)StartNativeAutoScanNotice(3);nativeSkip=false;revealedAt=Time.unscaledTime;return;}
            if(!machine.State.awaitingLine||machine.State.awaitingChoice)return;
            if((input.left&&!input.overUi)||input.enter||(input.wheel<0&&!input.overUi))
            {
                auto=nativeSkip=false;ClearPcSelection();if(TextRevealing){CompleteTextReveal();return;}Advance();return;
            }
            if((input.control||nativeSkip)&&CanSkipCurrentText){Advance();return;}
            if(auto&&!TextRevealing&&!StoryVoiceIsPlaying(audibleOnly:true)&&
                Time.unscaledTime-revealedAt>(machine.State.pageEnds?Setting(92):Setting(28))/1000f)Advance();
        }
    }
}

