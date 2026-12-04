using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    [Serializable] public sealed class NativeSettings {public byte[] values;}
    public sealed partial class MoonlitPlayer
    {
        NativeSettings settings;RectTransform configContent,configViewport;CanvasGroup configOpacity,configContentOpacity;ScrollRect configScroll;int configPage,configNextPage=-1;float configFade,configPageFade;bool configClosing;readonly float[] configScrollPositions=new float[3];readonly Dictionary<int,RectTransform> configNumbers=new Dictionary<int,RectTransform>();
        string SettingsPath=>Path.Combine(SaveRoot,"native-settings.json");
        int Setting(int at)=>settings.values[at]|(settings.values[at+1]<<8);
        void PutSetting(int at,int value){settings.values[at]=(byte)value;settings.values[at+1]=(byte)(value>>8);}
        void LoadNativeSettings()
        {
            settings=new NativeSettings{values=(byte[])nativeUi.Data.defaults.Clone()};
            if(File.Exists(SettingsPath))try{var saved=JsonUtility.FromJson<NativeSettings>(File.ReadAllText(SettingsPath));if(saved.values?.Length==104)settings=saved;}catch(Exception ex){Debug.LogWarning("Settings: "+ex.Message);}
        }
        void StoreNativeSettings(){File.WriteAllText(SettingsPath,JsonUtility.ToJson(settings));ApplyNativeAudioSettings();}
        void SyncNativeActorAudioSettings()
        {
            if(machine==null||settings?.values==null)return;
            machine.State.nativeVoiceVolume=Setting(6);machine.State.nativeVoiceActorMask=(uint)(Setting(36)|(Setting(38)<<16));
        }
        float NativeEffectVolume=>settings.values[101]!=0?0:Setting(8)/100f;
        float NativeAudioVolume(int channel)
        {
            if(channel<=-2)return settings.values[100]!=0?0:Setting(4)/100f;
            if(channel==-1)return ActorVoiceVolume(NativeVoiceActor(machine?.State.audio.FirstOrDefault(a=>a.channel==-1)?.asset));
            int classification=machine?.State.audio.FirstOrDefault(a=>a.channel==channel)?.nativeActorClassification??0;
            if(classification<1||classification>19)return NativeEffectVolume;
            return Moonlit.Core.NativeActorAudio.Gain(classification,Setting(6),Setting(52+2*(classification-1)),(uint)(Setting(36)|(Setting(38)<<16)),0);
        }
        void ApplyNativeAudioSettings(){SyncNativeActorAudioSettings();ApplySystemSoundVolume();ApplyNativeMovieAudioSettings();if(titleMusic!=null)titleMusic.volume=NativeAudioVolume(-2);if(configTestSource!=null)configTestSource.volume=configTestEffect?NativeEffectVolume:ActorVoiceVolume(configTestActor);if(machine==null)return;foreach(var state in machine.State.audio)if(channels.TryGetValue(state.channel,out var source))source.volume=(float)state.CurrentVolume*NativeAudioVolume(state.channel);}
        void OpenConfig()
        {
            if(titleRoot.gameObject.activeSelf||pauseRoot.gameObject.activeSelf)pageReturnsToTitle=titleRoot.gameObject.activeSelf;
            RaiseMenuBackdrop(.024f);if(pageReturnsToTitle&&titleVideo!=null)titleVideo.Pause();body.gameObject.SetActive(false);pageShade.gameObject.SetActive(false);menuOpen=true;menu.gameObject.SetActive(true);auxiliaryRoot.gameObject.SetActive(true);auxiliaryPage="config";ClearChildren(auxiliaryRoot);
            var blocker=auxiliaryRoot.GetComponent<Image>()??auxiliaryRoot.gameObject.AddComponent<Image>();blocker.color=Color.clear;
            configOpacity=auxiliaryRoot.GetComponent<CanvasGroup>()??auxiliaryRoot.gameObject.AddComponent<CanvasGroup>();configOpacity.alpha=0;configFade=configPageFade=0;configPage=0;configNextPage=-1;configClosing=false;
            Art("Original configuration inner background",auxiliaryRoot,"conf/03",new Vector2(360,0),new Vector2(1560,1080));
            Art("Original configuration tab bar",auxiliaryRoot,"conf/04",new Vector2(400,-96),new Vector2(1416,72));
            float[] tabX={408,656,888};for(int i=0;i<3;i++){int tab=i;var button=NativeButton(51+i,auxiliaryRoot,tabX[i],96,()=>SwitchConfigPage(tab));button.Marked=i==0;button.Refresh();}
            NativeButton(54,auxiliaryRoot,1536,96,RequestConfigReset);
            configViewport=Rect("Original configuration crop 407 165 1402 858",auxiliaryRoot,new Vector2(0,1),new Vector2(407,-165),new Vector2(1402,858));var im=configViewport.gameObject.AddComponent<Image>();im.color=Color.clear;configViewport.gameObject.AddComponent<RectMask2D>();
            configScroll=configViewport.gameObject.AddComponent<ScrollRect>();configScroll.horizontal=false;configScroll.inertia=false;configScroll.movementType=ScrollRect.MovementType.Clamped;configScroll.scrollSensitivity=48;configScroll.viewport=configViewport;
            BuildConfigPage(0);OriginalBackButton(auxiliaryRoot,CloseConfig);
            if(!pageReturnsToTitle&&nativeButtons.TryGetValue(199,out var configButton)){configButton.Marked=true;configButton.Refresh();}
        }
        void OriginalBackButton(Transform root,Action click)
        {
            if(ChinesePresentation)
            {
                var hit=Hit("Original mouse back",root,new Vector2(1640,-954),new Vector2(246,88),click);
                ChinesePanel(hit.transform,Vector2.zero,new Vector2(246,88),new Color(.04f,.10f,.19f,.9f));
                ChineseLabel("Chinese back",hit.transform,Vector2.zero,new Vector2(246,88),32,"返回",TextAnchor.MiddleCenter);
                return;
            }
            // Mouse back button: 0x4a7a0, target x=1640, y=954, rect 0x590e98.
            var back=VerticalButton("Original mouse back",root,"display/26",new Rect(8,16,280,128),152,new Vector2(1640,-954),new Vector2(280,128),click);
            back.gameObject.name="Original mouse back";
        }
        void CloseConfig(){if(pageReturnsToTitle){LowerMenuBackdrop(.024f);if(titleVideo!=null)titleVideo.Play();}StopConfigTest();configClosing=true;StoreNativeSettings();}
        void SwitchConfigPage(int page){if(page==configPage||configClosing||configNextPage>=0)return;configScrollPositions[configPage]=1-configScroll.verticalNormalizedPosition;configNextPage=page;}
        void TickConfigPresentation(int frames)
        {
            if(configOpacity==null)return;configFade=Mathf.Clamp01(configFade+frames*(configClosing?-.024f:.024f));configOpacity.alpha=configFade;configOpacity.blocksRaycasts=!configClosing&&configFade>=1;
            if(configNextPage>=0){configPageFade=Mathf.Max(0,configPageFade-frames*.05f);if(configPageFade<=0){configPage=configNextPage;configNextPage=-1;BuildConfigPage(configPage);}}
            else configPageFade=Mathf.Clamp01(configPageFade+frames*(configClosing?-.024f:(configFade<1?.024f:.05f)));
            if(configContentOpacity!=null){configContentOpacity.alpha=configPageFade;configContentOpacity.blocksRaycasts=configPageFade>=1;}
            if(configClosing&&configFade<=0){configClosing=false;auxiliaryRoot.gameObject.SetActive(false);configOpacity.blocksRaycasts=true;auxiliaryPage="";if(pageReturnsToTitle||machine==null){ResumeTitleFromPage();}else{foreach(int id in new[]{197,198,199,200,201})if(nativeButtons.TryGetValue(id,out var b))b.Marked=false;ResumeSystemFromPage();}}
        }
        void BuildConfigPage(int page)
        {
            ClearChildren(configViewport);configNumbers.Clear();configPage=page;var actors=EncounteredActors();var data=nativeUi.Data.pages[page];
            configContent=Rect("Original configuration content "+page,configViewport,new Vector2(0,1),Vector2.zero,new Vector2(1402,858+(page==1?Mathf.Max(0,actors.Length*122-113):data.maxScroll)));configContentOpacity=configContent.gameObject.AddComponent<CanvasGroup>();configContentOpacity.alpha=configPageFade;configScroll.content=configContent;
            // Convert original absolute page coordinates to coordinates relative to the original crop.
            var content=Rect("Original configuration coordinate origin",configContent,new Vector2(0,1),new Vector2(-407,165),new Vector2(1920,1080));
            if(ChinesePresentation)DrawChineseConfig(content,page);
            if(page==0)
            {
                if(!ChinesePresentation)Art("Original system settings labels",content,"conf/10",new Vector2(386,-164),new Vector2(1432,1336));
                AttachConfigExample(Label("Original text example",content,new Vector2(757,-306),new Vector2(505,65),24,nativeUi.Data.messages[138],Color.white),false);
                AttachConfigExample(Label("Original read text example",content,new Vector2(757,-485),new Vector2(505,65),24,nativeUi.Data.messages[139],Color.white),true);
            }
            else if(page==1)
            {
                if(!ChinesePresentation)
                {
                    Art("Original sound settings labels",content,"conf/15",new Vector2(386,-164),new Vector2(1432,328));
                    var header=nativeUi.Data.voiceRects[0];SpriteArt("Original voice settings header",content,"conf/16",header.Rect,new Vector2(386,-482),new Vector2(header.width,header.height));
                }
                for(int visible=0;visible<actors.Length;visible++)
                {
                    int i=actors[visible];
                    float top=(360.05927f+visible*50.607407f)*1080/448;
                    var row=nativeUi.Data.voiceRects[1];SpriteArt("Original voice row "+i,content,"conf/16",row.Rect,new Vector2(386,-top),new Vector2(row.width,row.height));
                    var face=nativeUi.Data.voiceFaces[i];SpriteArt("Original voice portrait "+i,content,"conf/13",face.Rect,new Vector2(432,-((365.03705f+visible*50.607407f)*1080/448)),new Vector2(face.width,face.height));
                    var name=nativeUi.Data.voiceNames[i];var namePosition=new Vector2(432,-((394.90372f+visible*50.607407f)*1080/448));
                    var message=nativeUi.Data.messages[27+i*5];const string prefix="设置",suffix="的语音输出";
                    if(ChinesePresentation&&message.StartsWith(prefix,StringComparison.Ordinal)&&message.EndsWith(suffix,StringComparison.Ordinal))
                        ChineseLabel("Chinese voice name "+i,content,namePosition,new Vector2(250,35),23,message.Substring(prefix.Length,message.Length-prefix.Length-suffix.Length),TextAnchor.MiddleLeft);
                    else SpriteArt("Original voice name "+i,content,"conf/14",name.Rect,namePosition,new Vector2(name.width,name.height));
                }
                var footer=nativeUi.Data.voiceRects[2];SpriteArt("Original voice bottom border",content,"conf/16",footer.Rect,new Vector2(386,-((360.05927f+actors.Length*50.607407f)*1080/448)),new Vector2(footer.width,footer.height));
            }
            else if(!ChinesePresentation){var manual=originalUi.Texture("conf/17");Art("Original manual",content,"conf/17",new Vector2(400,-176),new Vector2(manual.width,manual.height));}
            foreach(var row in data.rows)foreach(var option in row.options)
            {
                if(page==1&&option.id>=95&&Array.IndexOf(actors,(option.id-95)/5)<0)continue;
                var opt=option;float optionY=ConfigActorY(opt.id,opt.y);var b=NativeButton(opt.id,content,opt.x,optionY,()=>ChangeConfigOption(page,opt));
                if(opt.kind==4)
                {
                    var d=nativeUi.Control(opt.id);var track=Rect("Original slider drag range "+opt.id,content,new Vector2(0,1),new Vector2(opt.x+d.hitX,-optionY-d.hitY),new Vector2(508+d.hitWidth,d.hitHeight));var hit=track.gameObject.AddComponent<Image>();hit.color=Color.clear;
                    var drag=track.gameObject.AddComponent<NativeUiDrag>();drag.Space=content;drag.Start=opt.x+d.hitX+d.hitWidth*.5f;drag.Range=508;drag.Changed=v=>{SetConfigNumber(page,opt.id,Mathf.RoundToInt(v*row.maximum));UpdateConfigControls(page);StoreNativeSettings();};
                }
            }
            foreach(int tab in new[]{51,52,53})if(nativeButtons.TryGetValue(tab,out var b)){b.Marked=tab==51+page;b.Refresh();}
            UpdateConfigControls(page);Canvas.ForceUpdateCanvases();configScroll.verticalNormalizedPosition=1-configScrollPositions[page];
        }
        int ConfigNumberAddress(int page,int id)
        {
            if(page==0){switch(id){case 58:return 14;case 62:return 16;case 65:return 92;case 68:return 28;}}
            else if(page==1){switch(id){case 81:return 4;case 86:return 8;case 90:return 10;}if(id>=99&&id<=189&&(id-99)%5==0)return 52+(id-99)/5*2;}
            return -1;
        }
        void SetConfigNumber(int page,int id,int value){int at=ConfigNumberAddress(page,id);if(at>=0)PutSetting(at,value);}
        void ChangeConfigOption(int page,NativeConfigOption option)
        {
            var rows=nativeUi.Data.pages[page].rows;var row=rows.First(r=>r.options.Any(o=>o.id==option.id));var number=row.options.FirstOrDefault(o=>o.kind==4);
            if(option.kind==3||option.kind==5){int at=ConfigNumberAddress(page,number.id);if(at>=0)PutSetting(at,Mathf.Clamp(Setting(at)+(option.kind==3?-1:1)*(row.maximum>=1000?50:1),0,row.maximum));}
            else if(option.kind==2)
            {
                int at=page==0?(option.id==57?90:option.id==61?91:96):option.id==80?100:option.id==84?101:option.id==89?102:-1;
                if(at>=0)settings.values[at]=(byte)(1-settings.values[at]);
                else if(option.id>=97&&option.id<=187&&(option.id-97)%5==0){int actor=(option.id-97)/5;uint bits=(uint)(Setting(36)|(Setting(38)<<16));bits^=1u<<actor;PutSetting(36,(int)bits&65535);PutSetting(38,(int)(bits>>16));}
            }
            else if(option.kind>=6)
            {
                if(page==0){if(option.kind==6)PutSetting(94,option.id==69?1:0);if(option.kind==7)PutSetting(30,option.id==72?0:1);if(option.kind==8)settings.values[97]=(byte)(option.id==74?0:1);if(option.kind==9)settings.values[98]=(byte)(option.id==76?0:1);}
                else{if(option.kind==6)PutSetting(6,option.id==91?100:0);if(option.kind==7)PutSetting(46,option.id==93?1:0);}
            }
            else if(option.kind==1)StartCoroutine(PlayNativeConfigTest(option.id));
            UpdateConfigControls(page);StoreNativeSettings();
        }
        bool ConfigMarked(int page,int id)
        {
            if(page==0){switch(id){case 57:return settings.values[90]!=0;case 61:return settings.values[91]!=0;case 69:return Setting(94)!=0;case 70:return Setting(94)==0;case 71:return settings.values[96]!=0;case 72:return Setting(30)==0;case 73:return Setting(30)!=0;case 74:return settings.values[97]==0;case 75:return settings.values[97]!=0;case 76:return settings.values[98]==0;case 77:return settings.values[98]!=0;}}
            if(page==1){switch(id){case 80:return settings.values[100]!=0;case 84:return settings.values[101]!=0;case 89:return settings.values[102]!=0;case 91:return Setting(6)>0;case 92:return Setting(6)==0;case 93:return Setting(46)!=0;case 94:return Setting(46)==0;}if(id>=97&&id<=187&&(id-97)%5==0){int actor=(id-97)/5;uint bits=(uint)(Setting(36)|(Setting(38)<<16));return (bits&(1u<<actor))==0;}}
            return false;
        }
        void UpdateConfigControls(int page)
        {
            foreach(var row in nativeUi.Data.pages[page].rows)foreach(var option in row.options)
            {
                if(!nativeButtons.TryGetValue(option.id,out var button)||button==null)continue;button.Marked=ConfigMarked(page,option.id);button.Refresh();
                if(option.kind==4){int at=ConfigNumberAddress(page,option.id);if(at>=0)PositionNativeButton(option.id,option.x+Setting(at)*508f/row.maximum,ConfigActorY(option.id,option.y),1);}
            }
            if(page==0){DrawConfigNumber(58,1347,317);DrawConfigNumber(62,1347,496);DrawConfigNumber(65,1347,654);DrawConfigNumber(68,1347,797);}
            if(page==1){DrawConfigNumber(81,1616,259);DrawConfigNumber(86,1616,325);DrawConfigNumber(90,1616,393);var actors=EncounteredActors();for(int visible=0;visible<actors.Length;visible++)DrawConfigNumber(99+actors[visible]*5,1615,(372.5037f+visible*50.607407f)*1080/448);}
        }
        void DrawConfigNumber(int id,float x,float y)
        {
            if(configNumbers.TryGetValue(id,out var old)){old.gameObject.SetActive(false);Destroy(old.gameObject);}var origin=configContent.Find("Original configuration coordinate origin");var root=Rect("Original numeric value "+id,origin,new Vector2(0,1),new Vector2(x,-y),Vector2.zero);configNumbers[id]=root;
            int at=ConfigNumberAddress(configPage,id);string digits=Setting(at).ToString();for(int i=0;i<digits.Length;i++){var d=nativeUi.Data.digitRects[digits[digits.Length-1-i]-'0'];SpriteArt("Original digit",root,"conf/18",d.Rect,new Vector2(-24*i,0),new Vector2(d.width,d.height));}
        }
    }
}
