using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
 // Source cache 8-bit masks produced by the original bundled SDK at its actual
 // 40px cache size. Font importers and Unity's physical-size hinting are bypassed.
 public sealed class NativeFontAtlas
 {
  [Serializable] public sealed class Glyph {public int codepoint,family,width,height,bearing,top,advance,x,y,cellWidth,cellHeight,sourceBaseline;public string bitmapSha256;}
  [Serializable] sealed class Data {public int style,baseSize,groupBaseline,sourceBaseline,width,height;public Glyph[] glyphs;}
  static readonly Dictionary<int,NativeFontAtlas> atlases=new Dictionary<int,NativeFontAtlas>();
  static readonly HashSet<string> missing=new HashSet<string>();
  readonly Dictionary<int,Glyph> glyphs=new Dictionary<int,Glyph>();readonly Data data;
  public readonly Texture2D texture;public readonly Material material;public int Style=>data.style;public int GlyphCount{get;private set;}
  public int FamilyGlyphCount(int family){int count=0;foreach(var glyph in glyphs.Values)if(glyph.family==family)count++;return count;}
  static int GlyphKey(int family,int codepoint)=>codepoint|(family<<16);
  NativeFontAtlas(int style)
  {
   string path=Path.Combine(Application.streamingAssetsPath,"OriginalUI","NativeFont","story-"+style);data=JsonUtility.FromJson<Data>(GameFiles.ReadAllText(path+".json"));
   if(data.baseSize!=40||data.groupBaseline!=41||data.style!=style)throw new InvalidDataException("Native font atlas does not match original cache contract");
   texture=new Texture2D(2,2,TextureFormat.RGBA32,false);texture.name="Original SDK story style"+style+" 40px";if(!texture.LoadImage(GameFiles.ReadAllBytes(path+".png"),false))throw new InvalidDataException("Native font atlas PNG decode failed");texture.filterMode=FilterMode.Bilinear;texture.wrapMode=TextureWrapMode.Clamp;
   foreach(var glyph in data.glyphs){glyphs.Add(GlyphKey(glyph.family,glyph.codepoint),glyph);if(glyph.family==0)GlyphCount++;}
   var shader=Resources.Load<Shader>("NativeFont");if(shader==null)throw new InvalidDataException("Original font cache shader missing");material=new Material(shader);material.name="Original font style"+style;material.SetFloat("_Outline",style==0?0:1);
  }
  public static NativeFontAtlas For(Font font,int style)
  {
   if(font==null||font.name.IndexOf("story",StringComparison.OrdinalIgnoreCase)<0)return null;
   if(style!=0&&style!=2&&style!=3)throw new ArgumentOutOfRangeException(nameof(style));
   if(!atlases.TryGetValue(style,out var result)){result=new NativeFontAtlas(style);atlases.Add(style,result);}return result;
  }
  public bool TryGlyph(char c,out Glyph glyph)=>TryGlyph(c,0,out glyph);
  public bool TryGlyph(char c,int family,out Glyph glyph)=>glyphs.TryGetValue(GlyphKey(family,c),out glyph);
  public bool Covers(string text,bool packed=false,byte[] families=null,int family=0)
  {
   text=text??"";for(int i=0;i<text.Length;i++){char source=text[i],c=packed&&Moonlit.Core.NativePackedText.IsDash(source)?NativeBodyText.PackedDashGlyph:source;int selected=families!=null&&i<families.Length?families[i]:family;if(c!='\n'&&c!='\r'&&!glyphs.ContainsKey(GlyphKey(selected,c)))
   {string key=Style+":"+selected+":"+(int)c;if(missing.Add(key))Debug.LogWarning("Original SDK font atlas has no qualified glyph U+"+((int)c).ToString("X4")+" style="+Style+" family="+selected+"; retaining explicit source-font fallback for this label");return false;}}return true;
  }
  public CharacterInfo Info(Glyph g)
  {
   return new CharacterInfo{index=g.codepoint,size=40,advance=g.advance,minX=g.bearing,maxX=g.bearing+g.cellWidth,minY=g.sourceBaseline-g.cellHeight,maxY=g.sourceBaseline,uvTopLeft=new Vector2((float)g.x/data.width,1-(float)g.y/data.height),uvTopRight=new Vector2((float)(g.x+g.cellWidth)/data.width,1-(float)g.y/data.height),uvBottomLeft=new Vector2((float)g.x/data.width,1-(float)(g.y+g.cellHeight)/data.height),uvBottomRight=new Vector2((float)(g.x+g.cellWidth)/data.width,1-(float)(g.y+g.cellHeight)/data.height)};
  }
  public void ReplaceQuad(VertexHelper mesh,int start,Glyph g,Vector2 pen,float cell,float requested,float horizontalScale,bool fixedCell)
  {
   float scale=requested/40,center=fixedCell?(cell-g.advance*scale*horizontalScale)*.5f:0,left=pen.x+center+g.bearing*scale*horizontalScale,top=pen.y-(41-g.sourceBaseline)*scale,right=left+g.cellWidth*scale*horizontalScale,bottom=top-g.cellHeight*scale;
   var info=Info(g);var vertex=new UIVertex();for(int corner=0;corner<4&&start+corner<mesh.currentVertCount;corner++)
   {
    mesh.PopulateUIVertex(ref vertex,start+corner);vertex.position=new Vector3(corner==0||corner==3?left:right,corner<2?top:bottom,vertex.position.z);vertex.uv0=corner==0?info.uvTopLeft:corner==1?info.uvTopRight:corner==2?info.uvBottomRight:info.uvBottomLeft;
    if(g.width==0||g.height==0){var color=vertex.color;color.a=0;vertex.color=color;}mesh.SetUIVertex(vertex,start+corner);
   }
  }
 }
}
