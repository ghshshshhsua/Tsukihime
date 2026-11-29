using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        // Exercise actual generated controls, not only the settings accessors.
        // Addresses are the original configuration structure, independently
        // specified here so a wrong ConfigNumberAddress cannot validate itself.
        IEnumerator AuditAllConfigControls()
        {
            var savedValues=(byte[])settings.values.Clone();
            var savedVoices=galleryProgress.voices.ToArray();
            try
            {
                galleryProgress.voices.Clear();
                for(int actor=0;actor<19;actor++)galleryProgress.voices.Add(new NativeVoiceSample{actor=actor,key="audit-only"});
                OpenConfig();TickConfigPresentation(100);
                for(int page=0;page<2;page++)
                {
                    BuildConfigPage(page);configPageFade=1;TickConfigPresentation(1);
                    Canvas.ForceUpdateCanvases();yield return null;
                    foreach(var row in nativeUi.Data.pages[page].rows)
                    {
                        var slider=row.options.FirstOrDefault(o=>o.kind==4);if(slider==null)continue;
                        int at=page==0?(slider.id==58?14:slider.id==62?16:slider.id==65?92:28)
                            :slider.id==81?4:slider.id==86?8:slider.id==90?10:52+2*((slider.id-99)/5);
                        int step=row.maximum>=1000?50:1;
                        var down=row.options.Single(o=>o.kind==3);var up=row.options.Single(o=>o.kind==5);
                        PutSetting(at,0);var before=(byte[])settings.values.Clone();
                        nativeButtons[down.id].Click();bool lower=Setting(at)==0;
                        nativeButtons[up.id].Click();bool increment=Setting(at)==step;
                        PutSetting(at,row.maximum);nativeButtons[up.id].Click();bool upper=Setting(at)==row.maximum;
                        nativeButtons[down.id].Click();bool decrement=Setting(at)==row.maximum-step;
                        var drag=configContent.GetComponentsInChildren<NativeUiDrag>().Single(d=>d.name=="Original slider drag range "+slider.id);
                        var canvas=drag.GetComponentInParent<Canvas>();var camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
                        void Pointer(float fraction,PointerEventData.InputButton button=PointerEventData.InputButton.Left)
                        {
                            var point=drag.Space.TransformPoint(new Vector3(drag.Start+drag.Range*fraction,0));
                            drag.OnPointerDown(new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(camera,point),button=button});
                        }
                        Pointer(-.5f);bool dragMin=Setting(at)==0;Pointer(1.5f);bool dragMax=Setting(at)==row.maximum;
                        Pointer(.25f);bool dragQuarter=Math.Abs(Setting(at)-Mathf.RoundToInt(row.maximum*.25f))<=1;
                        int quarter=Setting(at);Pointer(.8f,PointerEventData.InputButton.Right);bool rightIgnored=Setting(at)==quarter;
                        bool isolated=Enumerable.Range(0,before.Length).All(i=>i==at||i==at+1||before[i]==settings.values[i]);
                        AuditCheckResult("configuration numeric control "+slider.id,lower&&increment&&upper&&decrement&&dragMin&&dragMax&&dragQuarter&&rightIgnored&&isolated,
                            "offset "+at+" / maximum "+row.maximum+" / arrows="+lower+increment+upper+decrement+" / pointer="+dragMin+dragMax+dragQuarter+rightIgnored+" / isolated="+isolated);
                    }
                    var byteToggles=page==0?new[]{57,90,61,91,71,96}:new[]{80,100,84,101,89,102};
                    for(int i=0;i<byteToggles.Length;i+=2)
                    {
                        int id=byteToggles[i],at=byteToggles[i+1];settings.values[at]=0;nativeButtons[id].Click();
                        bool on=settings.values[at]==1&&nativeButtons[id].Marked;nativeButtons[id].Click();
                        AuditCheckResult("configuration toggle "+id,on&&settings.values[at]==0&&!nativeButtons[id].Marked,"byte "+at+" on/off");
                    }
                    var radios=page==0?new[]{69,70,94,1,72,73,30,0,74,75,97,0,76,77,98,0}:new[]{91,92,6,100,93,94,46,1};
                    for(int i=0;i<radios.Length;i+=4)
                    {
                        int first=radios[i],second=radios[i+1],at=radios[i+2],value=radios[i+3];
                        int Read()=>at>=90&&at!=94?settings.values[at]:Setting(at);
                        nativeButtons[first].Click();bool a=Read()==value&&nativeButtons[first].Marked&&!nativeButtons[second].Marked;
                        nativeButtons[second].Click();int opposite=first==91?0:1-value;
                        AuditCheckResult("configuration radio pair "+first+"/"+second,a&&Read()==opposite&&!nativeButtons[first].Marked&&nativeButtons[second].Marked,"offset "+at+" mutually exclusive");
                    }
                    if(page==1)
                    {
                        for(int actor=0;actor<19;actor++)
                        {
                            PutSetting(36,65535);PutSetting(38,7);int id=97+5*actor;
                            nativeButtons[id].Click();uint muted=(uint)(Setting(36)|(Setting(38)<<16));bool marked=nativeButtons[id].Marked;
                            nativeButtons[id].Click();uint enabled=(uint)(Setting(36)|(Setting(38)<<16));
                            AuditCheckResult("configuration actor mute "+actor,muted==(0x7ffffu^(1u<<actor))&&marked&&enabled==0x7ffffu&&!nativeButtons[id].Marked,"isolated bit "+actor+" with all 19 enabled");
                        }
                        AuditCheckResult("configuration all nineteen portrait and name rows",configContent.GetComponentsInChildren<Image>().Count(i=>i.name.StartsWith("Original voice portrait ")&&i.sprite!=null)==19&&configContent.GetComponentsInChildren<Image>().Count(i=>i.name.StartsWith("Original voice name ")&&i.sprite!=null)==19,"source conf/13 and conf/14");
                    }
                    AuditCheckResult("configuration artwork resolves page "+page,configContent.GetComponentsInChildren<RawImage>(true).All(i=>i.texture!=null)&&configContent.GetComponentsInChildren<Image>(true).Where(i=>i.name.StartsWith("Original digit")||i.name.StartsWith("Original voice ")).All(i=>i.sprite!=null),"actual generated textures and sprite crops");
                }
                BuildConfigPage(2);Canvas.ForceUpdateCanvases();
                var manual=configContent.GetComponentsInChildren<RawImage>().Single(i=>i.name=="Original manual");
                var sourceManual=originalUi.Texture("conf/17");AuditCheckResult("configuration manual uses original full art",manual.texture==sourceManual&&manual.rectTransform.sizeDelta==new Vector2(sourceManual.width,sourceManual.height),"selected conf/17 at its source dimensions");
            }
            finally
            {
                settings.values=savedValues;galleryProgress.voices.Clear();galleryProgress.voices.AddRange(savedVoices);
                StoreNativeSettings();StoreGalleryProgress();CloseConfig();TickConfigPresentation(100);
            }
        }
    }
}
