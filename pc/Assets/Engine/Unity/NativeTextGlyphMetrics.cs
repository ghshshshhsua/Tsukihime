using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    // Find the glyph cache entry actually used by TextGenerator by its UVs.
    // Unity may truncate the physical font size; no floor/round assumption is made.
    public static class NativeTextGlyphMetrics
    {
        public static bool TryBaseline(Text text,int index,out float baseline,out int rasterSize,out CharacterInfo info)
        {
            baseline=0;rasterSize=0;info=default;
            if(index<0||index>=text.text.Length||char.IsWhiteSpace(text.text[index]))return false;
            var native=text as NativeBodyText;if(native!=null&&native.IsSuppressed(index))return false;
            char character=native!=null?native.GlyphCharacter(index):text.text[index];
            var ruby=text as NativeRubyLabel;var atlas=native!=null?native.SourceAtlas:ruby!=null?ruby.SourceAtlas:null;
            int quad=0;for(int i=0;i<index;i++)if(text.text[i]!='\r'&&text.text[i]!='\n')quad++;
            var mesh=text.canvasRenderer.GetMesh();if(mesh==null)return false;var positions=mesh.vertices;var uvs=mesh.uv;
            var shadow=text.GetComponent<Shadow>();int stride=shadow!=null&&shadow.enabled?6:4,start=shadow!=null&&shadow.enabled?positions.Length/2:0;start+=quad*stride;
            if(start+stride>positions.Length||uvs.Length!=positions.Length)return false;
            if(atlas!=null&&atlas.TryGlyph(character,native!=null?native.SourceFamily(index):ruby!=null?ruby.SourceFamily:0,out var original))
            {
                info=atlas.Info(original);if(!Matches(uvs,start,stride,info))return false;
                float top=float.NegativeInfinity;for(int i=start;i<start+stride;i++)top=Mathf.Max(top,positions[i].y);
                float requested=native!=null?native.RequestedSize:ruby.RequestedSize/Mathf.Max(.0001f,ruby.rectTransform.localScale.y);
                rasterSize=40;baseline=top-info.maxY*requested/40;return true;
            }
            float physical=text.fontSize*text.pixelsPerUnit;int low=Mathf.Max(1,Mathf.FloorToInt(physical)-1),high=Mathf.CeilToInt(physical)+1;
            for(int size=low;size<=high;size++)
            {
                CharacterInfo candidate;if(!text.font.GetCharacterInfo(character,out candidate,size,text.fontStyle))continue;
                if(!Matches(uvs,start,stride,candidate))continue;
                float top=float.NegativeInfinity;for(int i=start;i<start+stride;i++)top=Mathf.Max(top,positions[i].y);
                float scale=text is NativeBodyText body?body.RequestedSize/text.fontSize:1;
                baseline=top-candidate.maxY/Mathf.Max(.0001f,text.pixelsPerUnit)*scale;rasterSize=size;info=candidate;return true;
            }
            return false;
        }
        static bool Matches(Vector2[] uvs,int start,int count,CharacterInfo info)
        {
            var corners=new[]{info.uvTopLeft,info.uvTopRight,info.uvBottomLeft,info.uvBottomRight};
            for(int i=start;i<start+count;i++){bool found=false;foreach(var p in corners)if((uvs[i]-p).sqrMagnitude<1e-12f){found=true;break;}if(!found)return false;}
            foreach(var p in corners){bool found=false;for(int i=start;i<start+count;i++)if((uvs[i]-p).sqrMagnitude<1e-12f){found=true;break;}if(!found)return false;}
            return true;
        }
    }
}
