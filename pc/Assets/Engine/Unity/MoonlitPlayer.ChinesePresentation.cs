using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        [Serializable] sealed class ChinesePresentationData
        {
            public string[] messages;
            public ChineseCaption[] prologue;
        }

        [Serializable] sealed class ChineseCaption
        {
            public float start, end;
            public string text;
        }

        ChinesePresentationData chinesePresentation;
        Text storyChineseCaption;
        bool ChinesePresentation => GameFiles.ActiveModLanguage == "zh-Hans";
        static string ChineseMediaDirectory => Path.Combine(Path.GetDirectoryName(Application.dataPath), "ChineseMedia");

        void LoadChinesePresentation()
        {
            chinesePresentation = null;
            if (GameFiles.ActiveModLanguage != "zh-Hans") return;
            var file = new FileInfo(Path.Combine(ChineseMediaDirectory, "presentation.json"));
            if (!file.Exists) return;
            try
            {
                if (file.Length > 1024 * 1024) throw new InvalidDataException("File exceeds 1 MiB");
                var data = JsonUtility.FromJson<ChinesePresentationData>(File.ReadAllText(file.FullName));
                if (data == null || (data.messages != null && data.messages.Length != nativeUi.Data.messages.Length))
                    throw new InvalidDataException("Message indices do not match this UI catalog");
                float lastEnd = 0;
                foreach (var cue in data.prologue ?? Array.Empty<ChineseCaption>())
                {
                    if (cue == null || !(cue.start >= lastEnd && cue.end > cue.start && cue.end <= 384.5f) || string.IsNullOrWhiteSpace(cue.text))
                        throw new InvalidDataException("Invalid or overlapping prologue subtitle cue");
                    lastEnd = cue.end;
                }
                chinesePresentation = data;
                if (data.messages == null) return;
                for (int i = 0; i < data.messages.Length; i++)
                    if (!string.IsNullOrEmpty(data.messages[i])) nativeUi.Data.messages[i] = data.messages[i];
            }
            catch (Exception error) when (error is IOException || error is InvalidDataException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                Debug.LogWarning("Could not load ChineseMedia/presentation.json: " + error.Message);
            }
        }

        static readonly Dictionary<int,string> ChineseControlLabels = new Dictionary<int,string>
        {
            {0,"确定"},{1,"取消"},
            {232,"继续游戏"},{233,"开始游戏"},{234,"读取数据"},{235,"环境设置"},{237,"欣赏模式"},
            {241,"CG 欣赏"},{242,"音乐欣赏"},{243,"分支图"},{245,"返回标题"},
            {197,"保存数据"},{198,"读取数据"},{199,"环境设置"},{200,"分支图"},{201,"返回标题"},
            {207,"上一场景"},{208,"回退"},{209,"自动播放"},{210,"快进"},{211,"下一场景"},
            {212,"快速保存"},{213,"快速读取"},{214,"重播语音"},
            {379,"CG 欣赏"},{380,"音乐欣赏"},{381,"分支图"},{382,"影片欣赏"},{383,"结局列表"},{384,"返回标题"},
            {51,"文本设置"},{52,"声音设置"},{53,"操作说明"},{54,"恢复默认"},
            {57,"即时显示"},{61,"即时显示"},{69,"开启"},{70,"关闭"},{71,"询问确认"},
            {72,"全部"},{73,"仅已读"},{74,"开启"},{75,"关闭"},{76,"开启"},{77,"关闭"},
            {80,"静音"},{84,"静音"},{85,"试听"},{89,"静音"},{91,"开启"},{92,"关闭"},
            {93,"停止"},{94,"继续播放"}
        };

        Text ChineseLabel(string name,Transform parent,Vector2 position,Vector2 size,int points,string value,TextAnchor alignment)
        {
            var label=Label(name,parent,position,size,points,value,new Color(.91f,.95f,1));
            label.font=originalUi.Font("story");
            label.alignment=alignment;
            label.lineSpacing=1.22f;
            label.resizeTextForBestFit=true;
            label.resizeTextMinSize=18;
            label.resizeTextMaxSize=points;
            return label;
        }

        void ChinesePanel(Transform parent,Vector2 position,Vector2 size,Color color)
        {
            var panel=Rect("Chinese panel",parent,new Vector2(0,1),position,size).gameObject.AddComponent<Image>();
            panel.color=color;
            panel.raycastTarget=false;
        }

        bool DrawChineseControl(NativeUiDefinition control,Transform parent,int state)
        {
            if (!ChinesePresentation) return false;
            if (!ChineseControlLabels.TryGetValue(control.id,out var caption))
            {
                if (control.table!="config"||control.id<97||control.id>188) return false;
                if ((control.id-97)%5==0) caption="静音";
                else if ((control.id-98)%5==0) caption="试听";
                else return false;
            }
            float height=control.table=="mode"?54:control.hitHeight;
            var pos=new Vector2(control.hitX,-control.hitY-(control.hitHeight-height)*.5f);
            var size=new Vector2(control.hitWidth,height);
            bool selected=state==2||state==3;
            var color=selected?new Color(.09f,.31f,.48f,.94f):state==1?new Color(.12f,.25f,.38f,.9f):new Color(.025f,.06f,.13f,.76f);
            ChinesePanel(parent,pos,size,color);
            if (selected) ChinesePanel(parent,pos+new Vector2(0,2-height),new Vector2(size.x,2),new Color(.37f,.78f,.92f,.9f));
            var text=ChineseLabel("Chinese control "+control.id,parent,pos+new Vector2(7,0),size-new Vector2(14,0),control.table=="mode"?24:32,caption,TextAnchor.MiddleCenter);
            if (state==4) text.color=new Color(.66f,.71f,.81f,.7f);
            return true;
        }

        void ChineseHeading(Transform parent,string caption,float x,float y,int points=34)
        {
            ChineseLabel("Chinese heading",parent,new Vector2(x,-y),new Vector2(650,64),points,caption,TextAnchor.MiddleLeft);
        }

        void DrawChineseConfig(Transform parent,int page)
        {
            if (page==2)
            {
                ChineseHeading(parent,"操作说明",455,190,42);
                ChineseLabel("Chinese controls guide",parent,new Vector2(455,-276),new Vector2(1240,360),34,
                    "左键或回车：推进对白\n右键或 Esc：系统菜单／返回\n鼠标滚轮向上或 B：历史记录\nA：自动播放　Ctrl：快进\n空格或鼠标中键：隐藏对白\nF5：快速保存　F9：快速读取",TextAnchor.UpperLeft);
                return;
            }
            var labels=page==0?new[]{"未读文本速度","已读文本速度","自动播放：换页","自动播放：同页","自动跳过场景","快进范围","文字淡入","已读文字淡化"}:
                new[]{"背景音乐音量","音效音量","系统音效音量","角色语音","翻页时的语音"};
            var y=page==0?new[]{236,416,588,733,878,1030,1183,1342}:new[]{246,312,380,565,710};
            for (int i=0;i<labels.Length;i++) ChineseHeading(parent,labels[i],440,y[i],28);
            foreach (var row in nativeUi.Data.pages[page].rows)
                foreach (var option in row.options)
                {
                    if (option.kind!=4||(page==1&&option.id>=95)) continue;
                    var control=nativeUi.Control(option.id);
                    ChinesePanel(parent,new Vector2(option.x+control.hitX,-option.y-control.hitY-control.hitHeight*.5f),
                        new Vector2(508+control.hitWidth,3),new Color(.45f,.67f,.84f,.65f));
                }
        }

        string ChineseMovieFile(string key)
        {
            if (!ChinesePresentation) return null;
            string name=Path.GetFileNameWithoutExtension(resources.Info(key)?.path);
            if (string.IsNullOrEmpty(name)||!(name=="prologue"||name=="op1_arc"||name=="op2_ciel"||name.StartsWith("phasetitle_",StringComparison.Ordinal))) return null;
            var path=Path.Combine(ChineseMediaDirectory,name+"_zc.mp4");
            return File.Exists(path)&&new FileInfo(path).Length>1024?path:null;
        }

        Text BuildChineseMovieCaption(Transform parent,string key,bool localizedVideo)
        {
            if (localizedVideo||Path.GetFileNameWithoutExtension(resources.Info(key)?.path)!="prologue"||chinesePresentation?.prologue==null||chinesePresentation.prologue.Length==0) return null;
            var root=Rect("Prologue Chinese subtitles",parent,new Vector2(.5f,0),new Vector2(0,38),new Vector2(1540,112));
            ChinesePanel(root,Vector2.zero,root.sizeDelta,new Color(0,.015f,.035f,.86f));
            var label=ChineseLabel("Prologue caption",root,new Vector2(36,-5),new Vector2(1468,102),39,"",TextAnchor.MiddleCenter);
            root.gameObject.SetActive(false);
            return label;
        }

        void TickChineseMovieCaption(Text label,double seconds)
        {
            if (label==null) return;
            string caption=null;
            foreach (var cue in chinesePresentation.prologue)
            {
                if (seconds<cue.start) break;
                if (seconds<cue.end){caption=cue.text;break;}
            }
            if (caption!=null&&label.text!=caption) label.text=caption;
            var panel=label.transform.parent.gameObject;
            if (panel.activeSelf!=(caption!=null)) panel.SetActive(caption!=null);
        }

        void ClearChineseStoryCaption()
        {
            if (storyChineseCaption==null) return;
            var panel=storyChineseCaption.transform.parent.gameObject;
            panel.SetActive(false);
            Destroy(panel);
            storyChineseCaption=null;
        }
    }
}
