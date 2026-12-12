using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        [Serializable] sealed class ChinesePresentationData
        {
            public ChineseMessage[] messages;
            public PrologueCue[] prologue;
        }
        [Serializable] sealed class ChineseMessage
        {
            public int index;
            public string text;
        }
        [Serializable] sealed class PrologueCue
        {
            public double start, end;
            public string text;
        }

        PrologueCue[] prologueCues=Array.Empty<PrologueCue>();
        Text storyPrologueSubtitle;
        bool ChinesePresentation => GameFiles.ActiveModLanguage == "zh-Hans";

        void LoadChinesePresentation()
        {
            if (!ChinesePresentation) return;
            try
            {
                string json;
                if(Application.platform==RuntimePlatform.Android)
                {
                    var embedded=Resources.Load<TextAsset>("ChinesePresentation/zh-Hans");
                    if(embedded==null)return;
                    json=embedded.text;
                }
                else
                {
                    var file=new FileInfo(Path.Combine(Path.GetDirectoryName(Application.dataPath),"ChineseMedia","presentation.json"));
                    if(!file.Exists)return;
                    if(file.Length>1024*1024)throw new InvalidDataException("Chinese presentation is larger than 1 MiB");
                    json=File.ReadAllText(file.FullName);
                }
                var data=JsonUtility.FromJson<ChinesePresentationData>(json);
                if(data==null)throw new InvalidDataException("Missing Chinese presentation data");
                double previousEnd=0;
                foreach(var cue in data.prologue??Array.Empty<PrologueCue>())
                {
                    if(cue==null||!(cue.start>=previousEnd&&cue.end>cue.start&&cue.end<=384.5)||string.IsNullOrWhiteSpace(cue.text))
                        throw new InvalidDataException("Invalid prologue subtitle timing");
                    previousEnd=cue.end;
                }
                foreach(var message in data.messages??Array.Empty<ChineseMessage>())
                    if(message==null||message.index<0||message.index>=nativeUi.Data.messages.Length||string.IsNullOrWhiteSpace(message.text))
                        throw new InvalidDataException("Invalid localized message");
                foreach(var message in data.messages??Array.Empty<ChineseMessage>())
                    nativeUi.Data.messages[message.index]=message.text;
                prologueCues=data.prologue??Array.Empty<PrologueCue>();
            }
            catch(Exception error) when(error is IOException||error is InvalidDataException||error is ArgumentException||error is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not load Chinese presentation: "+error.Message);
            }
        }

        string ChineseMovieFile(string key)
        {
            if (!ChinesePresentation||Application.platform==RuntimePlatform.Android) return null;
            string name = Path.GetFileNameWithoutExtension(resources.Info(key)?.path);
            if (string.IsNullOrEmpty(name) || !(name == "prologue" || name == "op1_arc" || name == "op2_ciel" ||
                name.StartsWith("phasetitle_", StringComparison.Ordinal))) return null;
            var path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "ChineseMedia", name + "_zc.mp4");
            return File.Exists(path) && new FileInfo(path).Length > 1024 ? path : null;
        }

        Text BuildPrologueSubtitle(Transform parent,string key,bool hasChineseMovie)
        {
            if(!ChinesePresentation||hasChineseMovie||key!="MOVIE:4"||prologueCues.Length==0)return null;
            var rect=Rect("Official Chinese prologue subtitle",parent,new Vector2(0,1),new Vector2(228,-931),new Vector2(1464,92));
            var label=rect.gameObject.AddComponent<Text>();
            label.font=originalUi.Font("story");
            label.fontSize=37;label.alignment=TextAnchor.MiddleCenter;
            label.color=new Color(.96f,.98f,1);
            label.supportRichText=false;label.raycastTarget=false;
            label.resizeTextForBestFit=true;label.resizeTextMinSize=29;label.resizeTextMaxSize=37;
            label.lineSpacing=1.14f;
            var edge=rect.gameObject.AddComponent<Outline>();
            edge.effectColor=new Color(0,.014f,.028f,.96f);
            edge.effectDistance=new Vector2(2,-2);
            rect.gameObject.SetActive(false);
            return label;
        }

        void UpdatePrologueSubtitle(Text label,double videoTime)
        {
            if(label==null)return;
            foreach(var cue in prologueCues)
            {
                if(videoTime<cue.start)break;
                if(videoTime>=cue.end)continue;
                if(label.text!=cue.text)label.text=cue.text;
                if(!label.gameObject.activeSelf)label.gameObject.SetActive(true);
                return;
            }
            if(label.gameObject.activeSelf)label.gameObject.SetActive(false);
        }
    }
}
