using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        [Serializable] sealed class OriginalScript { public Line[] lines; }
        Dictionary<int,string> originalLines;
        const float JapaneseScale=.64f,ChineseScale=.76f;
        bool parallelEnabled=>originalLines!=null;
        CanvasGroup singleLanguage;
        RectTransform parallelRoot;
        Vector2 parallelMarker;
        int parallelWidth,parallelHeight,parallelStyle;
        float parallelBottom;
        bool ParallelVisible=>parallelRoot!=null&&parallelRoot.gameObject.activeSelf;

        void LoadParallelScript()
        {
            if(!ChinesePresentation)return;
            try
            {
#if UNITY_ANDROID
                if(Application.identifier!="local.moonlit.bilingual")return;
                var asset=Resources.Load<TextAsset>("ParallelScript");
                if(asset==null)throw new InvalidOperationException("Missing Japanese script");
                OriginalScript table;
                try{table=JsonUtility.FromJson<OriginalScript>(asset.text);}
                finally{Resources.UnloadAsset(asset);}
#else
                if(!GameFiles.MountedModIds.Contains("tsukihime.bilingual"))return;
                var table=JsonUtility.FromJson<OriginalScript>(GameFiles.ReadOriginalChapter());
#endif
                var lines=table.lines.ToDictionary(l=>l.id,l=>l.ja);
                if(lines.Count!=chapter.lines.Length||!chapter.lines.All(l=>lines.ContainsKey(l.id)))
                    throw new InvalidOperationException("Dialogue IDs differ");
                originalLines=lines;
            }
            catch(Exception error){Debug.LogWarning("Japanese dialogue unavailable: "+error.Message);}
        }

        string JapaneseMessage(int index)
        {
            var s=machine.State;
            if(originalLines==null)return "";
            if(s.pageMessageSources!=null&&index<s.pageMessageSources.Count&&s.pageMessageSources[index].known)
            {
                var tokens=s.pageMessageSources[index].tokens;
                if(string.IsNullOrEmpty(tokens)||!tokens.Contains("$"))return "";
                return NativeMessageTokens.Expand(tokens,id=>originalLines[id]);
            }
            // Old saves can lack the source tokens. Never guess from a repeated translation.
            int line=s.pageLines[index];
            return originalLines.TryGetValue(line,out var original)&&machine.MessageAt(index)==machine.Text(line)?original:"";
        }

        // History already owns each string's lifetime, including rollback and flow replay.
        // Keep the original next to that occurrence without changing serialized checkpoints.
        sealed class HistoryOriginal {public string text;}
        readonly ConditionalWeakTable<string,HistoryOriginal> historyOriginals=new ConditionalWeakTable<string,HistoryOriginal>();
        string TranscriptLine(int index)
        {
            var cn=Plain(machine.MessageAt(index));
            if(originalLines==null||cn.Length==0)return cn;
            var jp=Plain(JapaneseMessage(index));
            if(!string.IsNullOrWhiteSpace(jp))
            {
                if(historyOriginals.TryGetValue(cn,out _))cn=new string(cn.ToCharArray());
                historyOriginals.Add(cn,new HistoryOriginal{text=jp});
            }
            return cn;
        }
        string TranscriptDisplay(string cn)=>parallelEnabled&&cn!=null&&historyOriginals.TryGetValue(cn,out var jp)?HistoryJapanese(jp.text)+"\n"+cn.Replace("<","＜").Replace(">","＞"):cn;
        string HistoryJapanese(string jp)=>"<size=27><color=#D2EAFF>"+jp.Replace("<","＜").Replace(">","＞")+"</color></size>";

        sealed class ParallelLine
        {
            public RectTransform host;
            public NativeBodyText label;
            public RubyText ruby;
            public Shadow shadow;
            public CanvasGroup opacity;
            public string source;
            public int length,preserved;
            public float height,scale;
            public void Place(float x,float y,float fit)
            {
                float size=scale*fit;
                host.localScale=new Vector3(size,size,1);
                host.anchoredPosition=new Vector2(x,-y)-label.rectTransform.anchoredPosition*size;
            }
        }
        sealed class ParallelPair
        {
            public ParallelLine ja,zh;
            public int start;
            public float Height=>ja.height+zh.height+18;
        }
        readonly List<ParallelPair> parallelRows=new List<ParallelPair>();
        int parallelCount,parallelStart;
        float previousVisible;
        static readonly char[] FixedWidthControls={'@','―','─','—','■'};
        ParallelLine NewParallelLine(string name,Transform parent,bool japanese)
        {
            var anchor=new Vector2(0,1);
            var host=Rect(name,parent,anchor,Vector2.zero,new Vector2(1920,1080));
            var box=Rect(name+" glyphs",host,anchor,NativeBodyText.OrdinaryOrigin,NativeBodyText.OrdinarySize);
            var label=box.gameObject.AddComponent<NativeBodyText>();
            label.font=originalUi.Font("story");label.raycastTarget=false;label.supportRichText=false;
            label.color=japanese?new Color32(210,234,255,255):Color.white;
            label.alignment=TextAnchor.UpperLeft;
            box.gameObject.AddComponent<OriginalFontFallback>().Initialize(label,originalUi);
            var reading=box.gameObject.AddComponent<RubyText>();reading.Initialize(label);
            var shadow=box.gameObject.AddComponent<Shadow>();shadow.effectDistance=new Vector2(4,-4);shadow.effectColor=new Color32(0,0,0,210);
            return new ParallelLine{host=host,label=label,ruby=reading,shadow=shadow,opacity=host.gameObject.AddComponent<CanvasGroup>()};
        }

        void SetParallelLine(ParallelLine line,string source,float scale,bool append)
        {
            line.host.gameObject.SetActive(true);
            var label=line.label;
            line.shadow.enabled=Setting(20)==0;
            label.SourceStyle=line.shadow.enabled?0:2;
            // Allow more characters per row at the smaller size. Packed runs
            // and custom script controls retain the original formatter width.
            label.ParallelWidth=source.IndexOfAny(FixedWidthControls)<0?1340/scale:0;
            label.ApplySourceMetrics();
            bool extending=append&&line.source!=null&&source.StartsWith(line.source,StringComparison.Ordinal);
            line.preserved=extending?line.length:0;
            if(line.source!=source){line.source=source;line.ruby.SetText(source);}
            line.ruby.PreservePrefix(extending?NativePackedText.SourceIndex(label.text,line.preserved):0);
            line.length=NativePackedText.RevealLength(label.text);
            line.scale=scale;
            line.height=string.IsNullOrEmpty(source)?0:(label.MeasureSourceLayout()+16)*scale;
            line.ruby.Reveal(float.PositiveInfinity,0);
        }

        void HideParallelPage()
        {
            if(parallelRoot!=null)parallelRoot.gameObject.SetActive(false);
            if(singleLanguage!=null)singleLanguage.alpha=1;
            parallelCount=0;
        }
        void BuildParallelPage(bool continuation)
        {
            if(!parallelEnabled||machine==null||machine.State.pageLines.Count==0||body.text.Length==0){HideParallelPage();return;}
            if(parallelRoot==null)
            {
                parallelRoot=Rect("Japanese and Chinese",screen,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));
                parallelRoot.SetSiblingIndex(singleLanguage.transform.GetSiblingIndex()+1);
            }
            parallelRoot.gameObject.SetActive(true);
            int offset=0;
            parallelCount=machine.State.pageLines.Count;
            for(int i=0;i<parallelCount;i++)
            {
                if(i==parallelRows.Count)parallelRows.Add(new ParallelPair{ja=NewParallelLine("Japanese",parallelRoot,true),zh=NewParallelLine("Chinese",parallelRoot,false)});
                var row=parallelRows[i];row.start=offset;
                var jp=JapaneseMessage(i);var cn=machine.MessageAt(i);
                bool append=continuation&&i==parallelCount-1;
                SetParallelLine(row.ja,jp,JapaneseScale,append);
                SetParallelLine(row.zh,cn,ChineseScale,append);
                offset+=row.zh.label.text.Length+1;
            }
            parallelWidth=Screen.width;parallelHeight=Screen.height;parallelStyle=Setting(20);
            var current=parallelRows[parallelCount-1];
            parallelStart=NativePackedText.RevealIndex(body.text,current.start);
            previousVisible=float.NaN;
            singleLanguage.alpha=0;
            LayoutParallelPage(920);
            TickParallelPage();
        }
        void LayoutParallelPage(float limit)
        {
            if(!ParallelVisible)return;
            Vector2 origin=body.rectTransform.anchoredPosition;
            float top=Mathf.Clamp(-origin.y,98,limit-155);
            float available=limit-top;
            var last=parallelRows[parallelCount-1];
            if(last.Height>available){top=Mathf.Max(88,limit-last.Height);available=limit-top;}
            float fit=Mathf.Min(1,available/last.Height);
            int first=parallelCount-1;
            float total=last.Height*fit;
            while(first>0&&total+parallelRows[first-1].Height<=available){first--;total+=parallelRows[first].Height;}
            float x=Mathf.Clamp(origin.x,80,1920-80-1410);
            for(int i=0;i<parallelRows.Count;i++)
            {
                var row=parallelRows[i];bool show=i>=first&&i<parallelCount;
                row.ja.host.gameObject.SetActive(show&&row.ja.height>0);
                row.zh.host.gameObject.SetActive(show&&row.zh.height>0);
                if(!show)continue;
                row.ja.Place(x,top,fit);top+=row.ja.height*fit;
                row.zh.Place(x,top,fit);top+=(row.zh.height+18)*fit;
            }
            parallelBottom=top;
            var tail=last.zh.height>0?last.zh:last.ja;
            var label=tail.label;
            int n=label.Pens.Count-1;
            Vector2 pen=n<0?Vector2.zero:label.Pens[n]+new Vector2(label.Advances[n],0);
            parallelMarker=tail.host.anchoredPosition+(label.rectTransform.anchoredPosition+pen)*tail.scale*fit+new Vector2(19,-3);
            parallelMarker.x=Mathf.Min(1835,parallelMarker.x);
        }
        void TickParallelPage()
        {
            if(parallelCount==0)return;
            if(machine==null||body.text.Length==0){HideParallelPage();return;}
            bool visible=body.gameObject.activeInHierarchy&&!textHidden;
            if(ParallelVisible!=visible)parallelRoot.gameObject.SetActive(visible);
            if(!visible)return;
            if(parallelWidth!=Screen.width||parallelHeight!=Screen.height||parallelStyle!=Setting(20))
            {
                BuildParallelPage(false);
                if(machine.State.awaitingChoice&&choiceRoot.gameObject.activeSelf)LayoutParallelPage(choiceTop*ChoiceY-58);
                return;
            }
            var shake=machine.State.nativeMessageShake;
            parallelRoot.anchoredPosition=shake==null?Vector2.zero:new Vector2(shake.x*3,-shake.y*1080/448);
            for(int i=0;i<parallelCount;i++)
            {
                var row=parallelRows[i];
                float alpha=i==parallelCount-1?1:Mathf.Max(.56f,textHistory.Alpha(row.start));
                if(row.ja.opacity.alpha!=alpha)row.ja.opacity.alpha=row.zh.opacity.alpha=alpha;
            }
            float visibleUnits=TextRevealing?Mathf.Max(0,textVisible-parallelStart):float.PositiveInfinity;
            if(visibleUnits==previousVisible)return;
            previousVisible=visibleUnits;
            var pair=parallelRows[parallelCount-1];
            float fraction=Mathf.Clamp01((visibleUnits-pair.zh.preserved)/Mathf.Max(1,pair.zh.length-pair.zh.preserved));
            float fade=settings.values[97]==0?textRate*textFade:0;
            pair.zh.ruby.Reveal(visibleUnits,fade);
            pair.ja.ruby.Reveal(fraction>=1?float.PositiveInfinity:Mathf.Lerp(pair.ja.preserved,pair.ja.length,fraction),fade);
        }
    }
}
