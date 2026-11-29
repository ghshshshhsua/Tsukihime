using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        // Original 85900/85e40 share controls65bbc0; 848b0/84a90 own the fade.
        bool nativeSystemChoiceActive,nativeSystemChoiceSaving;
        int nativeSystemChoiceMode,nativeSystemChoicePhase,nativeSystemChoiceSelection;
        float nativeSystemChoiceAlpha;
        RectTransform nativeSystemChoicePanel;
        Text nativeSystemChoiceMessage;
        bool NativeSystemChoiceOpen=>nativeSystemChoiceActive&&machine==nativeChoiceOwner&&machine.State.awaitingChoice;
        void CreateNativeSystemChoices()
        {
            ClearChildren(choiceRoot);nativeChoice=null;nativeChoiceOwner=machine;choiceLastFrame=-1;
            nativeSystemChoiceActive=true;nativeSystemChoiceSaving=false;nativeSystemChoiceMode=machine.State.nativeChoiceMode;
            nativeSystemChoicePhase=1;nativeSystemChoiceAlpha=0;nativeSystemChoiceSelection=-1;
            choiceRoot.gameObject.SetActive(true);modeControlsRoot.gameObject.SetActive(false);pageIndicator.gameObject.SetActive(false);ClearPcSelection();
            choiceOpacity=choiceRoot.GetComponent<CanvasGroup>()??choiceRoot.gameObject.AddComponent<CanvasGroup>();
            Art("Original system choice shade",choiceRoot,"dialog/02",Vector2.zero,new Vector2(1920,1080));
            nativeSystemChoicePanel=Art("Original system choice panel",choiceRoot,"dialog/00",new Vector2(963,-540),new Vector2(824,416)).rectTransform;
            nativeSystemChoicePanel.pivot=new Vector2(.5f,.5f);
            int message=nativeSystemChoiceMode==3?216:1445+(int)machine.Get("F027");
            if(message<0||message>=nativeUi.Data.messages.Length)throw new System.IO.InvalidDataException("Original system choice message outside source table: "+message);
            nativeSystemChoiceMessage=Label("Original system choice message",choiceRoot,Vector2.zero,new Vector2(1392,458.0357f),28,nativeUi.Data.messages[message].Replace("^","\n"),Color.white);
            nativeSystemChoiceMessage.font=originalUi.Font("story");
            nativeSystemChoiceMessage.alignment=TextAnchor.UpperCenter;nativeSystemChoiceMessage.lineSpacing=1;
            // Original a7790: width/32 *.37 and *.46044448; ab710 centers at x320.
            nativeSystemChoiceMessage.rectTransform.pivot=new Vector2(.5f,1);
            for(int i=0;i<2;i++)
            {
                int row=i;var b=NativeButton(217+i,choiceRoot,723+258*i,575,()=>ConfirmNativeSystemChoice(row));
                var hover=b.gameObject.AddComponent<NativeGalleryHover>();hover.Enter=()=>SelectNativeSystemChoice(row,false);
            }
            ApplyNativeSystemChoice();
        }
        void SelectNativeSystemChoice(int row,bool sound)
        {
            if(!NativeSystemChoiceOpen||nativeSystemChoicePhase!=3||row==nativeSystemChoiceSelection)return;
            nativeSystemChoiceSelection=row;if(sound)PlaySystemSound(0);ApplyNativeSystemChoice();
        }
        void ConfirmNativeSystemChoice(int row)
        {
            if(!NativeSystemChoiceOpen||nativeSystemChoicePhase!=3||row<0||row>1)return;
            nativeSystemChoiceSelection=row;nativeSystemChoicePhase=nativeSystemChoiceMode==3&&row==1?5:4;ClearPcSelection();ApplyNativeSystemChoice();
        }
        bool HandleNativeSystemChoiceInput(PcInput input)
        {
            if(!NativeSystemChoiceOpen)return false;
            if(nativeSystemChoicePhase!=3)return true;
            if(input.up||input.down||input.navLeft||input.navRight)
            {
                int direction=input.up||input.navLeft?-1:1;
                SelectNativeSystemChoice(nativeSystemChoiceSelection<0?(direction<0?1:0):(nativeSystemChoiceSelection+direction+2)%2,true);
            }
            else if(input.enter&&nativeSystemChoiceSelection>=0){PlaySystemSound(1);ConfirmNativeSystemChoice(nativeSystemChoiceSelection);}
            // Original has no implicit default, cancellation, skip or save shortcut here.
            return true;
        }
        void TickNativeSystemChoice(int frames)
        {
            if(!NativeSystemChoiceOpen||menuOpen||backlog||!choiceRoot.gameObject.activeSelf)return;
            if(nativeSystemChoicePhase==1){nativeSystemChoiceAlpha=Mathf.Min(1,nativeSystemChoiceAlpha+frames*.1f);if(nativeSystemChoiceAlpha>=1)nativeSystemChoicePhase=3;}
            else if(nativeSystemChoicePhase==4||nativeSystemChoicePhase==5)nativeSystemChoiceAlpha=Mathf.Max(0,nativeSystemChoiceAlpha-frames*.1f);
            ApplyNativeSystemChoice();
            if(nativeSystemChoicePhase>=4&&nativeSystemChoiceAlpha<=0)
            {
                bool save=nativeSystemChoicePhase==5;nativeSystemChoiceActive=false;choiceRoot.gameObject.SetActive(false);
                machine.Choose(nativeSystemChoiceSelection);
                if(save){nativeSystemChoiceSaving=true;OpenNativeSaveBrowser(false);}
                else execution=StartCoroutine(Run());
            }
        }
        void ApplyNativeSystemChoice()
        {
            float scale=1+(1-nativeSystemChoiceAlpha)*(nativeSystemChoicePhase==1?.05f:nativeSystemChoicePhase==4?-.05f:0);
            choiceOpacity.alpha=nativeSystemChoiceAlpha;choiceOpacity.blocksRaycasts=nativeSystemChoicePhase==3;
            nativeSystemChoicePanel.localScale=Vector3.one*scale;
            var r=nativeSystemChoiceMessage.rectTransform;
            r.anchoredPosition=new Vector2(960,-(224-42.31111f*scale)*ChoiceY);
            r.localScale=new Vector3(22.2f/28*scale,27.626668f/28*scale,1);
            for(int i=0;i<2;i++){var b=nativeButtons[217+i];b.Marked=nativeSystemChoiceSelection==i;b.Refresh();}
        }
        bool ReturnFromNativeSystemChoiceSave()
        {
            if(!nativeSystemChoiceSaving)return false;nativeSystemChoiceSaving=false;
            CloseAuxiliary();menuOpen=false;menu.gameObject.SetActive(false);SetTextHidden(false);execution=StartCoroutine(Run());return true;
        }
    }
}
