using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Moonlit.Core;
namespace Moonlit.Unity
{
    // Render the original <base|reading> tokens as separate small labels above the base glyphs.
    public sealed class RubyText : MonoBehaviour
    {
        sealed class Reading {public int start,length;public string text;public NativeRubyLabel view;}
        Text body;readonly List<Reading> readings=new List<Reading>();bool dirty;NativeTextReveal reveal;NativeInlineOverlay inline;System.Func<int,float> sourceAlpha;int layoutRevision=-1,presentationWidth=-1,presentationHeight=-1;float presentationPixelsPerUnit=-1;
        public void Initialize(Text body)
        {
            this.body=body;
            // Reveal must run on glyph quads before Shadow expands them into triangle copies.
            var shadow=body.GetComponent<Shadow>();bool shadowEnabled=shadow!=null&&shadow.enabled;if(shadow!=null)shadow.enabled=false;
            reveal=body.gameObject.AddComponent<NativeTextReveal>();
            sourceAlpha=reveal.Alpha;if(body is NativeBodyText native){inline=body.gameObject.AddComponent<NativeInlineOverlay>();inline.Initialize(native);}
            if(shadow!=null){var replacement=body.gameObject.AddComponent<Shadow>();replacement.effectColor=shadow.effectColor;replacement.effectDistance=shadow.effectDistance;replacement.useGraphicAlpha=shadow.useGraphicAlpha;replacement.enabled=shadowEnabled;Destroy(shadow);}
        }
        public void SetHistory(NativeTextHistory history){reveal.History=history;}
        public void PreservePrefix(int count){reveal.Prefix=count;}
        public float CharacterAlpha(int index)=>reveal.Alpha(index);
        public void Reveal(float visible,float tail)
        {
            reveal.Set(visible,tail);foreach(var item in readings)if(item.view!=null)
            {
                int first=NativePackedText.RevealIndex(body.text,item.start),last=NativePackedText.RevealIndex(body.text,item.start+item.length);float history=reveal.History?.Alpha(item.start)??1;var values=new float[item.text.Length];
                for(int i=0;i<values.Length;i++)values[i]=NativePackedText.ReadingAlpha(visible,first,last-first,values.Length,i,tail,item.start+item.length<=reveal.Prefix)*history;
                if(body is NativeBodyText synced&&item.start+item.length>reveal.Prefix)for(int i=0;i<values.Length;i++)if(synced.SynchronizedAlpha(item.start,synced.ReadingOrdinal(item.start,i),visible,tail,out float alpha))values[i]=alpha*history;
                item.view.SetGlyphAlphas(values);
            }
            inline?.RefreshReveal(visible,sourceAlpha,reveal.Prefix);
        }
        public void SetText(string raw)
        {
            foreach(var item in readings) if(item.view!=null)Destroy(item.view.gameObject);readings.Clear();
            string original=MoonlitPlayer.NormalizeGlyphs(raw);inline?.SetSource(original);var presentation=NativeBodyControls.Analyze(NativeInlineText.Normalize(original,out _));reveal.History=null;reveal.Prefix=0;reveal.Set(float.PositiveInfinity,0);
            foreach(var item in presentation.readings)readings.Add(new Reading{start=item.start,length=item.length,text=item.text});
            var fallback=body.GetComponent<OriginalFontFallback>();body.text=fallback!=null?fallback.Prepare(presentation.plain):presentation.plain;if(body is NativeBodyText native)
            {
                native.SetSourcePresentation(presentation);native.SetFlowSource(body.text,presentation.readings,presentation.Qualified?"":"native source formatting controls need original handler: "+presentation.unsupportedReason);
            }
            dirty=true;
        }
        void LateUpdate()
        {
            if(body==null)return;var native=body as NativeBodyText;if(native!=null&&layoutRevision!=native.LayoutRevision){dirty=true;layoutRevision=native.LayoutRevision;}
            if(presentationWidth!=Screen.width||presentationHeight!=Screen.height||presentationPixelsPerUnit!=body.pixelsPerUnit)
            {dirty=true;presentationWidth=Screen.width;presentationHeight=Screen.height;presentationPixelsPerUnit=body.pixelsPerUnit;}
            if(!dirty)return;Canvas.ForceUpdateCanvases();var chars=body.cachedTextGenerator.characters;
            foreach(var item in readings)if(item.view!=null){item.view.gameObject.SetActive(false);Destroy(item.view.gameObject);item.view=null;}
            if(native!=null)
            {
                readings.Clear();foreach(var source in native.FlowReadings)readings.Add(new Reading{start=source.start,length=source.length,text=source.text});
            }
            foreach(var item in readings)
            {
                if(item.start>=chars.Count||item.text.Length==0)continue;
                var rect=new GameObject("Ruby",typeof(RectTransform)).GetComponent<RectTransform>();rect.SetParent(body.transform,false);rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);
                float size=NativeBodyText.Size(body);var a=native!=null?native.LayoutPen(item.start):NativeBodyText.Pen(body,item.start);float width=0;for(int n=item.start;n<item.start+item.length;n++)width+=NativeBodyText.Advance(body,n)+(n+1<item.start+item.length?(native!=null?native.GapBefore(n+1):0):0);
                // TextGenerator includes a terminal cursor which is not a
                // transformed shared glyph pen. Only use a real successor.
                var successor=native!=null?native.LayoutPen(item.start+item.length):NativeBodyText.Pen(body,item.start+item.length);if(item.start+item.length<body.text.Length&&Mathf.Abs(successor.y-a.y)<1)width=successor.x-a.x-(native!=null?native.GapBefore(item.start+item.length):0);
                if(native!=null&&native.TryMeasureAsciiRubyBase(item.start,item.length,out var measuredBase)){a.x+=width-measuredBase;width=measuredBase;}
                rect.anchoredPosition=Vector2.zero;rect.sizeDelta=new Vector2(Mathf.Max(width,size)*3,size*3);
                var text=rect.gameObject.AddComponent<NativeRubyLabel>();text.font=body.font;text.SourceStyle=native!=null?native.SourceStyle:0;text.SourceFamily=native!=null?native.SourceFamily(item.start):0;text.color=body.color*(native!=null?native.SourceTint(item.start):Color.white);text.Configure(size*.52f,(native!=null?native.GlyphSpacing:0)*.52f);
                // The source index chooses style groups, each with all original fonts.
                // Apply the same verified source-cmap fallback policy as the body.
                var source=body.GetComponent<OriginalFontFallback>();var fallback=text.gameObject.AddComponent<OriginalFontFallback>();fallback.Initialize(text,source.SourceAssets);text.text=fallback.Prepare(item.text);item.view=text;
                // a7790 creates body objects with source gap -2 and preserves it
                // on updates. The generic bcdb0 default -2.4 is not body style.
                float measuredRubyWidth=text.MeasureWidth();bool ordinaryCentered=native!=null&&native.FlowQualified;var layout=NativeRubyLayout.FromMeasurements(size,width,measuredRubyWidth,item.text.Length,native!=null?native.GlyphSpacing:0,-2f,!ordinaryCentered);text.Configure(layout.requestedSize,layout.glyphSpacing);
                if(native!=null){int first=native.EmittedOrdinal(item.start+item.length-1)+1;text.SetGlyphOffsets(Enumerable.Range(0,item.text.Length).Select(i=>native.SourceReverseOffset(item.start,first+i)).ToArray());}
                Canvas.ForceUpdateCanvases();
                float bodyBaseline=0,rubyBaseline=0;int bodyRaster=0,rubyRaster=0;CharacterInfo unused;bool haveBody=false,haveRuby=false;
                // Baselines come from glyphs actually emitted by Unity, matched by UV.
                // A fallback reservation is skipped; it has no source-font ink quad.
                for(int n=item.start;n<body.text.Length;n++)if(NativeTextGlyphMetrics.TryBaseline(body,n,out bodyBaseline,out bodyRaster,out unused)){bodyBaseline+=a.y-NativeBodyText.Pen(body,n).y;haveBody=true;break;}
                if(!haveBody)for(int n=0;n<item.start;n++)if(NativeTextGlyphMetrics.TryBaseline(body,n,out bodyBaseline,out bodyRaster,out unused)){bodyBaseline+=a.y-NativeBodyText.Pen(body,n).y;haveBody=true;break;}
                for(int n=0;n<text.text.Length;n++)if(NativeTextGlyphMetrics.TryBaseline(text,n,out rubyBaseline,out rubyRaster,out unused)){haveRuby=true;break;}
                // An all-fallback reading reserves source-font spaces. Calibrate with
                // verified source U+25A1 instead of allowing an invisible reservation
                // or implicit system glyph to define the baseline.
                if(!haveBody){haveBody=TryCalibrationBaseline(body,size,true,out bodyBaseline);bodyBaseline+=a.y;}
                if(!haveRuby)haveRuby=TryCalibrationBaseline(text,layout.requestedSize,false,out rubyBaseline);
                if(!haveBody||!haveRuby){Debug.LogError("Original ruby baseline has no UV-matched source-font calibration; body="+haveBody+" reading="+haveRuby);text.gameObject.SetActive(false);continue;}
                text.SourceBaseline=rubyBaseline;rect.anchoredPosition=new Vector2(a.x+layout.x,bodyBaseline+layout.baselineUp-rubyBaseline*rect.localScale.y);
            }
            dirty=false;Reveal(reveal.Visible,reveal.Tail);
        }
        static bool TryCalibrationBaseline(Text reference,float requested,bool transformed,out float baseline)
        {
            var go=new GameObject("Ruby source baseline calibration",typeof(RectTransform));var rect=(RectTransform)go.transform;rect.SetParent(reference.transform,false);rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.sizeDelta=new Vector2(1000,200);
            var label=go.AddComponent<NativeRubyLabel>();label.font=reference.font;label.fontStyle=reference.fontStyle;label.Configure(requested,0);label.color=Color.clear;label.text="\u25a1";Canvas.ForceUpdateCanvases();int raster;CharacterInfo info;bool ok=NativeTextGlyphMetrics.TryBaseline(label,0,out baseline,out raster,out info);if(transformed)baseline*=rect.localScale.y;go.SetActive(false);Destroy(go);return ok;
        }
    }
}


