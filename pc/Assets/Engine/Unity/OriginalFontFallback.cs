using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    // Legacy UGUI's embedded fonts do not persist an importer fontNames fallback chain.
    // Reserve one full-width character cell and draw missing glyphs with an embedded source font at the same pen position.
    public sealed class OriginalFontFallback : MonoBehaviour
    {
        sealed class Glyph {public int index;public char character;public Font font;public Text view;}
        Text body;OriginalUiAssets assets;string original="";Font preparedFont;bool dirty;int layoutRevision=-1;
        readonly List<Glyph> glyphs=new List<Glyph>();
        readonly HashSet<int> missingCodepoints=new HashSet<int>();
        public IReadOnlyCollection<int> MissingCodepoints=>missingCodepoints;
        public OriginalUiAssets SourceAssets=>assets;
        public void Initialize(Text body,OriginalUiAssets assets){this.body=body;this.assets=assets;}
        public void RefreshRevealAlpha()
        {
            if(body==null)return;var reveal=body.GetComponent<RubyText>();var reading=body as NativeRubyLabel;foreach(var glyph in glyphs)if(glyph.view!=null&&(reveal!=null||reading!=null)){var color=glyph.view.color;color.a=reading!=null?reading.GlyphAlpha(glyph.index):reveal.CharacterAlpha(glyph.index);glyph.view.color=color;}
        }
        public string Prepare(string value)
        {
            original=value??"";preparedFont=body.font;foreach(var glyph in glyphs)if(glyph.view!=null)Destroy(glyph.view.gameObject);glyphs.Clear();var result=original.ToCharArray();
            Font system=null,caption=null;
            for(int i=0;i<result.Length;i++)
            {
                char c=result[i];if(char.IsWhiteSpace(c)||assets.SourceHasCharacter(body.font,c))continue;
                int style=body is NativeBodyText nativeBody?nativeBody.SourceStyle:body is NativeRubyLabel reading?reading.SourceStyle:0;
                int family=body is NativeBodyText native?native.SourceFamily(i):body is NativeRubyLabel label?label.SourceFamily:0;
                var atlas=body is NativeBodyText||body is NativeRubyLabel?NativeFontAtlas.For(body.font,style):null;
                char character=body is NativeRubyLabel?Moonlit.Core.NativeRubyPacked.Character(c):c;
                if(atlas!=null&&(atlas.TryGlyph(character,family,out _)||Moonlit.Core.NativePackedText.IsDash(c)&&atlas.TryGlyph(NativeBodyText.PackedDashGlyph,family,out _)))continue;
                if(system==null)system=assets.Font("system");if(caption==null)caption=assets.Font("caption");
                var font=assets.SourceHasCharacter(system,c)?system:assets.SourceHasCharacter(caption,c)?caption:null;
                if(font==null)
                {
                    if(!assets.SourceHasCharacter(body.font,'\u25a1'))throw new System.IO.InvalidDataException("Original font has no verified missing-glyph placeholder U+25A1");
                    result[i]='\u25a1';if(missingCodepoints.Add(c))Debug.LogError("No original source font glyph: U+"+((int)c).ToString("X4")+"; rendered original U+25A1 placeholder at source index "+i);continue;
                }
                glyphs.Add(new Glyph{index=i,character=c,font=font});result[i]='\u3000';
            }
            dirty=true;return new string(result);
        }
        void LateUpdate()
        {
            if(body==null)return;if(preparedFont!=body.font){body.text=Prepare(original);}
            var reveal=body.GetComponent<RubyText>();RefreshRevealAlpha();
            int revision=body is NativeBodyText native?native.LayoutRevision:body is NativeRubyLabel label?label.LayoutRevision:0;if(layoutRevision!=revision){dirty=true;layoutRevision=revision;}if(!dirty)return;Canvas.ForceUpdateCanvases();var chars=body.cachedTextGenerator.characters;
            foreach(var glyph in glyphs)if(glyph.view!=null){glyph.view.gameObject.SetActive(false);Destroy(glyph.view.gameObject);glyph.view=null;}
            foreach(var glyph in glyphs)
            {
                if(glyph.index>=chars.Count)continue;
                var rect=new GameObject("Original fallback U+"+((int)glyph.character).ToString("X4"),typeof(RectTransform)).GetComponent<RectTransform>();rect.SetParent(body.transform,false);rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.sizeDelta=new Vector2(body.fontSize*3,body.fontSize*2);
                var view=rect.gameObject.AddComponent<Text>();view.font=glyph.font;view.fontSize=Mathf.CeilToInt(NativeBodyText.Size(body));rect.localScale=Vector3.one*(NativeBodyText.Size(body)/view.fontSize);view.fontStyle=body.fontStyle;view.color=body.color;if(reveal!=null){var color=view.color;color.a=reveal.CharacterAlpha(glyph.index);view.color=color;}view.text=glyph.character.ToString();view.raycastTarget=false;view.supportRichText=false;view.horizontalOverflow=HorizontalWrapMode.Overflow;view.verticalOverflow=VerticalWrapMode.Overflow;view.alignment=TextAnchor.UpperLeft;glyph.view=view;
                // A fallback character is a separate Text, so it does not inherit
                // the inline size and tint of the Japanese history run.
                if(body.supportRichText&&original.LastIndexOf("<size=27>",glyph.index,System.StringComparison.Ordinal)>
                    original.LastIndexOf("</size>",glyph.index,System.StringComparison.Ordinal))
                {
                    var japanese=Resources.Load<Font>("Fonts/ja-story");
                    if(japanese!=null&&japanese.HasCharacter(glyph.character))view.font=japanese;
                    view.fontSize=27;view.color=new Color32(210,234,255,255);
                }
                if(body is NativeBodyText styled){view.color*=styled.SourceTint(glyph.index);if(styled.SourceEdge(glyph.index)!=0)NativeBodyOutline.AddFallbackOutline(view,styled.SourceEdge(glyph.index));}
                
            }
            Canvas.ForceUpdateCanvases();
            RefreshRevealAlpha();
            foreach(var glyph in glyphs)if(glyph.view!=null&&glyph.view.cachedTextGenerator.characters.Count>0)
            {
                var position=NativeBodyText.Pen(body,glyph.index)-glyph.view.cachedTextGenerator.characters[0].cursorPos/glyph.view.pixelsPerUnit*glyph.view.rectTransform.localScale.x;
                if(body is NativeRubyLabel rubyLabel)
                {
                    float baseline;int raster;CharacterInfo info;
                    if(NativeTextGlyphMetrics.TryBaseline(glyph.view,0,out baseline,out raster,out info))position.y=NativeBodyText.Pen(body,glyph.index).y+rubyLabel.SourceBaseline-baseline*glyph.view.rectTransform.localScale.y;
                    else Debug.LogError("Original ruby fallback has no UV-matched source-font baseline for U+"+((int)glyph.character).ToString("X4"));
                }
                if(body is NativeBodyText nativeBody&&nativeBody.FlowQualified)
                {
                    float natural=glyph.view.cachedTextGenerator.characters[0].charWidth/glyph.view.pixelsPerUnit*glyph.view.rectTransform.localScale.x;
                    var scale=glyph.view.rectTransform.localScale;scale.x*=nativeBody.HorizontalScale(glyph.index);glyph.view.rectTransform.localScale=scale;
                    var cursor=glyph.view.cachedTextGenerator.characters[0].cursorPos/glyph.view.pixelsPerUnit;position=NativeBodyText.Pen(body,glyph.index)-new Vector2(cursor.x*scale.x,cursor.y*scale.y);
                    position.x+=nativeBody.FixedCenter(glyph.index,natural);
                }
                glyph.view.rectTransform.anchoredPosition=position;
            }
            dirty=false;
        }
    }
}

