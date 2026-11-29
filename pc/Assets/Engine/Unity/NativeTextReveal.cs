using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    // Leave the full string in the generator so wrapping, ruby and cursor placement stay stable.
    public sealed class NativeTextReveal : BaseMeshEffect
    {
        public float Visible=float.PositiveInfinity,Tail;public int Prefix;public NativeTextHistory History;
        public float Alpha(int character)
        {
            int rank=graphic is NativeBodyText body?Moonlit.Core.NativePackedText.RevealIndex(body.text,character):character;
            float incoming=float.IsPositiveInfinity(Visible)||character<Prefix?1:Tail>0?Mathf.Clamp01((Visible-rank)/Tail):(rank<Visible?1:0);
            if(character>=Prefix&&graphic is NativeBodyText synced&&synced.SynchronizedAlpha(character,-1,Visible,Tail,out float simultaneous))incoming=simultaneous;
            return incoming*(History?.Alpha(character)??1);
        }
        public override void ModifyMesh(VertexHelper mesh)
        {
            if(!IsActive())return;var vertex=new UIVertex();var text=(graphic as Text)?.text??"";int character=0;
            // UGUI emits no quad for explicit line breaks; history/ruby use source character indices.
            for(int quad=0;quad<mesh.currentVertCount;quad+=4)
            {
                while(character<text.Length&&(text[character]=='\n'||text[character]=='\r'))character++;
                float alpha=Alpha(character++);
                for(int i=quad;i<Mathf.Min(quad+4,mesh.currentVertCount);i++){mesh.PopulateUIVertex(ref vertex,i);var c=vertex.color;c.a=(byte)Mathf.RoundToInt(c.a*alpha);vertex.color=c;mesh.SetUIVertex(vertex,i);}
            }
        }
        public void Set(float visible,float tail){Visible=visible;Tail=tail;graphic.SetVerticesDirty();}
    }
}
