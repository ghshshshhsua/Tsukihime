using System;
using System.Collections;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        IEnumerator AuditNativeSaveDecorations()
        {
            if(SaveRoot==Application.persistentDataPath)throw new InvalidOperationException("Save decoration audit requires isolated files");
            string priorRoot=saveSlotAuditRoot;saveSlotAuditRoot=Path.Combine(SaveRoot,"save-decoration-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(saveSlotAuditRoot);
            Texture2D background=null,additive=null;
            try
            {
                byte[] png=stage.CapturePreviewPng(320,180);for(int slot=1;slot<=2;slot++)NativeSaveSlotStore.Write(SlotPath(slot),machine.State,png,"保存装飾検証");
                ShowPause();TickSystemPresentation(18);OpenSlots(true);TickNativeSaveBrowser(42);
                var sprites=saveFooter.GetComponentsInChildren<RawImage>();
                AuditCheckResult("Save footer uses eight original atlas sprites",sprites.Length==8&&sprites.Where((im,i)=>im.texture!=originalUi.Texture(i%2==0?"display/18":"display/19")).Count()==0,"0x4a8f0 group0: B/back, A/confirm, dpad/move, stick/scroll");
                bool geometry=sprites.Length==8;
                for(int i=0;i<sprites.Length&&i<saveDecorationData.footer.Length;i++)
                {
                    var im=sprites[i];var d=saveDecorationData.footer[i];var uv=new Rect(d.left/im.texture.width,1-(d.top+d.height)/im.texture.height,d.width/im.texture.width,d.height/im.texture.height);
                    geometry&=Vector2.Distance(im.rectTransform.anchoredPosition,new Vector2(d.x,-d.y))<.01f&&Vector2.Distance(im.rectTransform.sizeDelta,new Vector2(d.width,d.height))<.01f&&im.uvRect==uv;
                }
                AuditCheckResult("Save footer preserves original Japanese UV and geometry",geometry&&Vector2.Distance(sprites[0].rectTransform.anchoredPosition,new Vector2(55,-1032.76786f))<.01f,"native 640x448 viewport; CONTHELP_TXT_UV through 0x9a710");
                var bar=saveFooter.Find("Original save footer shade").GetComponent<Image>();
                AuditCheckResult("Save footer shade preserves original alpha and RGB",Mathf.Abs(bar.color.r-1f/255)<.00001f&&Mathf.Abs(bar.color.g-60f/255)<.00001f&&Mathf.Abs(bar.color.b-101f/255)<.00001f&&bar.color.a==.5f,"0xb03e0(S0 alpha,S1 red,S2 green,S3 blue), inherited save opacity");
                var back=saveFooter.Find("Original save footer back hit").GetComponent<Button>();
                AuditCheckResult("Save footer clips at viewport and has back action",saveFooter.GetComponent<RectMask2D>()!=null&&back!=null&&saveFooter.Find("Original save footer shade").GetComponent<RectTransform>().anchoredPosition.y< -1023,"source footer extends below native 448 viewport");
                AuditCheckResult("Save initial selection has no invented flash",saveFlash==0&&saveFlashImage!=null&&!saveFlashImage.enabled,"0x50b10 initial flash=0");
                MoveSaveSelection(1);var flash=saveFlashImage;
                AuditCheckResult("Save selection starts original mode30 flash",saveSelection==1&&saveFlash==1&&flash.enabled&&flash.material!=null&&flash.material.shader.name=="Moonlit/NativeTitleCursor"&&flash.texture==originalUi.Texture("save/00"),"0x50fc0 selection writes 1; 0x4f240 uses mode30 / fixed blend1");
                var thumbnail=saveRows.GetComponentsInChildren<RawImage>().Where(im=>im.name=="Saved stage thumbnail").Last();
                AuditCheckResult("Save flash is below selected thumbnail and data",flash.transform.GetSiblingIndex()<thumbnail.transform.GetSiblingIndex()&&flash.rectTransform.sizeDelta==new Vector2(960,272),"0x4f240 selected row, flash, thumbnail, occupied overlay, date");
                TickNativeSaveBrowser(1);AuditCheckResult("Save flash first draw preserves full intensity",Mathf.Approximately(flash.color.a,1)&&Mathf.Approximately(saveFlash,.8f),"source draws then subtracts .2");
                TickNativeSaveBrowser(9);AuditCheckResult("Save flash decays once per draw",Mathf.Approximately(flash.color.a,.8f)&&Mathf.Approximately(saveFlash,.6f),"elapsed frames=9 does not multiply native .2 draw decrement");
                saveFlash=1;ApplyNativeSaveFlash();flash.enabled=false;background=CaptureProductionCanvas();flash.enabled=true;additive=CaptureProductionCanvas();
                var baseline=background.GetPixels32();var pixels=additive.GetPixels32();int changed=0,darkened=0;
                for(int i=0;i<pixels.Length;i++){var a=pixels[i];var b=baseline[i];if(a.r+1<b.r||a.g+1<b.g||a.b+1<b.b)darkened++;if(Math.Abs(a.r-b.r)>1||Math.Abs(a.g-b.g)>1||Math.Abs(a.b-b.b)>1)changed++;}
                AuditCheckResult("Save additive flash brightens without darkening",darkened==0&&changed>0,"production Canvas same-state GPU capture: changed="+changed+", darkened="+darkened);
                File.WriteAllBytes(Path.Combine(SmokeRoot,"native-save-decoration-additive.png"),additive.EncodeToPNG());
                back.onClick.Invoke();TickNativeSaveBrowser(10);
                AuditCheckResult("Save back guide starts native doubled exit fade",saveClosing&&auxiliaryRoot.gameObject.activeSelf&&Mathf.Abs(saveAlpha-.52f)<.00001f&&!saveOpacity.blocksRaycasts,"0x50fc0 case27: alpha + frames*-.024 + frames*-.024");
                TickNativeSaveBrowser(11);
                AuditCheckResult("Save returns to opaque original system menu",!auxiliaryRoot.gameObject.activeSelf&&pauseRoot.gameObject.activeInHierarchy&&systemAlpha==1&&systemOpacity.alpha==1,"0x50fc0 -> 0x4d340 -> system state9 preserves parent opacity");
                yield return null;
            }
            finally{if(background!=null)Destroy(background);if(additive!=null)Destroy(additive);saveSlotAuditRoot=priorRoot;}
        }
    }
}
