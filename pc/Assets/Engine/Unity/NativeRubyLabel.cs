using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    // Shared horizontal pens for native ruby distribution and original-source fallback.
    public sealed class NativeRubyLabel : Text
    {
        readonly List<Vector2> pens=new List<Vector2>();readonly List<float> advances=new List<float>();
        float[] glyphAlphas;float maximumAlpha=1;
        float[] glyphOffsets;public void SetGlyphOffsets(float[] offsets){glyphOffsets=offsets;SetVerticesDirty();}
        public float GlyphAlpha(int index)=>glyphAlphas!=null&&index>=0&&index<glyphAlphas.Length?glyphAlphas[index]:color.a;
        public void SetGlyphAlphas(float[] values)
        {
            glyphAlphas=values;maximumAlpha=0;foreach(float value in values)maximumAlpha=Mathf.Max(maximumAlpha,value);var tint=color;tint.a=maximumAlpha;color=tint;SetVerticesDirty();GetComponent<OriginalFontFallback>()?.RefreshRevealAlpha();
        }
        void ApplyGlyphAlphas(VertexHelper mesh)
        {
            if(glyphAlphas==null)return;var vertex=new UIVertex();for(int i=0;i<glyphAlphas.Length;i++)for(int n=i*4;n<Mathf.Min(i*4+4,mesh.currentVertCount);n++){mesh.PopulateUIVertex(ref vertex,n);var tint=vertex.color;tint.a=(byte)Mathf.RoundToInt(tint.a*(maximumAlpha>0?glyphAlphas[i]/maximumAlpha:0));vertex.color=tint;mesh.SetUIVertex(vertex,n);}
        }
        public float RequestedSize{get;private set;} public float GlyphSpacing{get;private set;}
        public float SourceBaseline{get;set;}
        int sourceStyle;public int SourceStyle{get=>sourceStyle;set{if(sourceStyle!=value){sourceStyle=value;SetVerticesDirty();SetMaterialDirty();}}}
        int sourceFamily;public int SourceFamily{get=>sourceFamily;set{if(sourceFamily!=value){sourceFamily=value;SetVerticesDirty();SetMaterialDirty();}}}
        public NativeFontAtlas SourceAtlas{get{var atlas=NativeFontAtlas.For(font,SourceStyle);return atlas!=null&&atlas.Covers(text,true,family:SourceFamily)?atlas:null;}}
        public override Texture mainTexture=>SourceAtlas?.texture??base.mainTexture;
        public override Material defaultMaterial=>SourceAtlas?.material??base.defaultMaterial;
        public int LayoutRevision{get;private set;}int layoutHash=int.MinValue;
        public Vector2 LocalPen(int index)=>Pen(index)/Mathf.Max(.0001f,rectTransform.localScale.x);
        public float LocalAdvance(int index)=>Advance(index)/Mathf.Max(.0001f,rectTransform.localScale.x);
        public Vector2 Pen(int index)=>index>=0&&index<pens.Count?pens[index]:Vector2.zero;
        public float Advance(int index)=>index>=0&&index<advances.Count?advances[index]:RequestedSize;
        public void Configure(float requested,float spacing)
        {
            RequestedSize=requested;GlyphSpacing=spacing;fontSize=Mathf.CeilToInt(requested);rectTransform.localScale=Vector3.one*(requested/fontSize);
            alignment=TextAnchor.UpperLeft;supportRichText=false;raycastTarget=false;horizontalOverflow=HorizontalWrapMode.Overflow;verticalOverflow=VerticalWrapMode.Overflow;SetVerticesDirty();
        }
        public float MeasureWidth()
        {
            cachedTextGenerator.Populate(text,GetGenerationSettings(rectTransform.rect.size));BuildPens();
            return Moonlit.Core.NativeRubyPacked.Measure(text,advances,GlyphSpacing);
        }
        void BuildPens()
        {
            pens.Clear();advances.Clear();float units=Mathf.Max(.0001f,pixelsPerUnit),scale=rectTransform.localScale.x,x=0;var chars=cachedTextGenerator.characters;
            var atlas=SourceAtlas;for(int i=0;i<text.Length;i++)
            {
                char source=text[i],character=Moonlit.Core.NativeRubyPacked.Character(source);float horizontal=Moonlit.Core.NativeRubyPacked.Scale(source);
                var packed=Moonlit.Core.NativePackedText.IsDash(source)?new Moonlit.Core.NativeRubyPacked(RequestedSize,GlyphSpacing,Mathf.Max(1,Screen.width)):default;
                char measured=Moonlit.Core.NativePackedText.IsDash(source)?'Œ':character;
                if(i>0)x+=GlyphSpacing*Moonlit.Core.NativeRubyPacked.Gap(source);x+=packed.before;float a=atlas!=null&&atlas.TryGlyph(measured,SourceFamily,out var glyph)?glyph.advance*RequestedSize/40*horizontal:i<chars.Count?chars[i].charWidth/units*scale*horizontal:RequestedSize;
                pens.Add(new Vector2(x+(glyphOffsets!=null&&i<glyphOffsets.Length?glyphOffsets[i]:0),0));advances.Add(a);x+=a+packed.after;
            }
            int nextHash=text.GetHashCode()^RequestedSize.GetHashCode()^GlyphSpacing.GetHashCode()^fontSize^pixelsPerUnit.GetHashCode()^SourceStyle^(SourceFamily*397);if(nextHash!=layoutHash){layoutHash=nextHash;LayoutRevision++;}
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            base.OnPopulateMesh(mesh);BuildPens();var chars=cachedTextGenerator.characters;float units=Mathf.Max(.0001f,pixelsPerUnit),scale=Mathf.Max(.0001f,rectTransform.localScale.x);var vertex=new UIVertex();
            var atlas=SourceAtlas;if(atlas!=null){
                // Missing space glyphs can make UGUI omit a quad. Source indices
                // still include them, so allocate the atlas mesh independently.
                mesh.Clear();var quad=new UIVertex[4];
                for(int i=0;i<text.Length;i++){for(int n=0;n<4;n++){quad[n]=UIVertex.simpleVert;quad[n].color=color;}mesh.AddUIVertexQuad(quad);}
                for(int i=0;i<pens.Count;i++)if(atlas.TryGlyph(Moonlit.Core.NativeRubyPacked.Character(text[i]),SourceFamily,out var glyph))atlas.ReplaceQuad(mesh,i*4,glyph,pens[i]/scale,advances[i]/scale,RequestedSize/scale,Moonlit.Core.NativeRubyPacked.Scale(text[i]),false);ApplyGlyphAlphas(mesh);return;}
            for(int i=0;i<pens.Count&&i<chars.Count;i++)for(int n=i*4;n<Mathf.Min(i*4+4,mesh.currentVertCount);n++)
            {mesh.PopulateUIVertex(ref vertex,n);var p=vertex.position;p.x+=pens[i].x/scale-chars[i].cursorPos.x/units;vertex.position=p;mesh.SetUIVertex(vertex,n);}
            ApplyGlyphAlphas(mesh);
        }
    }
}
