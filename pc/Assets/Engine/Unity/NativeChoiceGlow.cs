using System;
using System.Collections.Generic;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    // SELD prepares all @c9 strings on RT5, blurs once, then84e50 crops64px rows.
    public sealed class NativeChoiceGlow:MonoBehaviour
    {
        public RenderTexture Texture {get;private set;}
        public int GlyphCount {get;private set;}
        public int FontStyle {get;private set;}
        public bool ShadowEnabled {get;private set;}
        public Vector2 ShadowOffset=>new Vector2(4.5f,-4.5f);
        public void Initialize(IReadOnlyList<NativeBodyText> rows,int fontStyle=3,int setting20=-1)
        {
            if(setting20<0)setting20=rows[0].SourceStyle==0?0:1;ShadowEnabled=setting20==0;
            var source=NativeFontAtlas.For(rows[0].font,fontStyle);FontStyle=source.Style;
            var draw=new Material(source.material){mainTexture=source.texture};
            // Original RT group2 maps to SDK style3. c5fb4/13c428 yield
            // setting20=0: white edge; setting20=1: black edge. The visible row
            // stores the corresponding SDK body style0/2.
            draw.SetColor("_OutlineColor",setting20==0?Color.white:Color.black);
            var blur=new Material(Resources.Load<Shader>("NativeChoiceBlur"));
            var raw=RenderTexture.GetTemporary(1920,1080,0,RenderTextureFormat.ARGB32);
            var temp=RenderTexture.GetTemporary(1920,1080,0,RenderTextureFormat.ARGB32);
            Texture=new RenderTexture(1920,1080,0,RenderTextureFormat.ARGB32){name="Original SELD RT5 blurred text",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};Texture.Create();
            var mesh=new Mesh();var helper=new VertexHelper();var prior=RenderTexture.active;
            try
            {
                for(int row=0;row<rows.Count;row++)
                {
                    var text=rows[row].text;
                    if(!NativeBodyFlow.TryCreate(text,rows[row].FlowReadings,45.6f,1392,4,62,out var plan,out var reason,1920))throw new InvalidOperationException("Original choice RT5 text unsupported: "+reason);
                    for(int i=0;i<text.Length;i++)
                    {
                        if(text[i]=='\r'||text[i]=='\n'||plan.cells[i].scaleX==0)continue;
                        char c=NativePackedText.IsDash(text[i])?'Œ':text[i];
                        if(!source.TryGlyph(c,out var glyph))throw new InvalidOperationException("Original choice RT5 glyph missing: "+c);
                        int at=helper.currentVertCount;var v=UIVertex.simpleVert;v.color=Color.white;for(int n=0;n<4;n++)helper.AddVert(v);
                        // The source uses a fixed1920x1080 cache; source offsets are16,8.
                        var pen=new Vector2(16+plan.cells[i].x,-8-row*64+plan.cells[i].y);
                        source.ReplaceQuad(helper,at,glyph,pen,plan.cells[i].width,45.6f,plan.cells[i].scaleX,true);
                        helper.AddTriangle(at,at+1,at+2);helper.AddTriangle(at+2,at+3,at);GlyphCount++;
                    }
                }
                helper.FillMesh(mesh);RenderTexture.active=raw;GL.Clear(true,true,Color.clear);GL.PushMatrix();
                try
                {
                    GL.LoadProjectionMatrix(Matrix4x4.Ortho(0,1920,-1080,0,-1,1));GL.modelview=Matrix4x4.identity;
                    // c5fb4/13c5a4 emit the same glyph UVs in black alpha192, then
                    // the main string. SDK positive screen Y becomes negative UI Y.
                    if(ShadowEnabled){draw.SetColor("_Color",new Color(0,0,0,192/255f));draw.SetPass(0);Graphics.DrawMeshNow(mesh,Matrix4x4.Translate(new Vector3(4.5f,-4.5f,0)));}
                    draw.SetColor("_Color",Color.white);draw.SetPass(0);Graphics.DrawMeshNow(mesh,Matrix4x4.identity);
                }
                finally{GL.PopMatrix();}
                // Full a0a90 emits52 draws: H,V,H,V, not just one separable pair.
                blur.SetVector("_Axis",new Vector4(1,0,0,0));Graphics.Blit(raw,temp,blur);blur.SetVector("_Axis",new Vector4(0,1,0,0));Graphics.Blit(temp,raw,blur);
                blur.SetVector("_Axis",new Vector4(1,0,0,0));Graphics.Blit(raw,temp,blur);blur.SetVector("_Axis",new Vector4(0,1,0,0));Graphics.Blit(temp,Texture,blur);
            }
            finally{RenderTexture.active=prior;helper.Dispose();Destroy(mesh);Destroy(draw);Destroy(blur);RenderTexture.ReleaseTemporary(raw);RenderTexture.ReleaseTemporary(temp);}
        }
        void OnDestroy(){if(Texture!=null){Texture.Release();Destroy(Texture);}}
    }
}
