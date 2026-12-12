using System.Collections.Generic;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    // Ordinary Japanese NVL only: original 0x391f4/0x39254, 0x3af84 and 0xa7790.
    // Qualified glyphs use the original SDK's40px cache; fallback is explicit.
    public sealed class NativeBodyText : Text
    {
        readonly List<Vector2> pens=new List<Vector2>();
        readonly List<float> advances=new List<float>();
        readonly HashSet<string> reportedLegacy=new HashSet<string>();
        readonly TextGenerator aliasGenerator=new TextGenerator();
        NativeBodyOutline sourceOutline;
        int sourceStyle;
        public int SourceStyle {get=>sourceStyle;set{if(sourceStyle==value)return;sourceStyle=value;SetVerticesDirty();SetMaterialDirty();}}
        public NativeFontAtlas SourceAtlas {get{var atlas=NativeFontAtlas.For(font,SourceStyle);return atlas!=null&&atlas.Covers(text,flow?.glyphs!=null,sourceFamilies)?atlas:null;}}
        public override Texture mainTexture=>SourceAtlas?.texture??base.mainTexture;
        public override Material defaultMaterial=>SourceAtlas?.material??base.defaultMaterial;
        NativeBodyFlow.Plan flow;NativeBodyFlow.Reading[] flowReadings=System.Array.Empty<NativeBodyFlow.Reading>();string flowSource="",flowSyntax="";
        byte[] sourceFamilies;uint[] sourceColors;NativeBodyControls.Presentation sourcePresentation;int[] emittedOrdinals=System.Array.Empty<int>();char[] outputCharacters=System.Array.Empty<char>();
        public uint SourceEdge(int index)=>sourcePresentation!=null&&index>=0&&index<sourcePresentation.edges.Length?sourcePresentation.edges[index]:0;
        public bool SynchronizedAlpha(int index,int ordinal,float visible,float tail,out float alpha)=>NativeBodyControls.SynchronizedAlpha(sourcePresentation,index,ordinal,visible,tail,out alpha);
        public int ReadingOrdinal(int start,int ordinal){if(sourcePresentation!=null)for(int i=0;i<sourcePresentation.readings.Length;i++)if(sourcePresentation.readings[i].start==start&&ordinal<sourcePresentation.readingOrdinals[i].Length)return sourcePresentation.readingOrdinals[i][ordinal];return -1;}
        public int SourceFamily(int index)=>sourceFamilies!=null&&index>=0&&index<sourceFamilies.Length?sourceFamilies[index]:0;
        public Color SourceTint(int index)
        {
            uint rgb=sourceColors!=null&&index>=0&&index<sourceColors.Length?sourceColors[index]:0xffffff;
            return new Color((rgb>>16&255)/255f,(rgb>>8&255)/255f,(rgb&255)/255f,1);
        }
        public void SetSourcePresentation(NativeBodyControls.Presentation presentation)
        {
            sourcePresentation=presentation;
            bool outlined=false;if(presentation!=null)foreach(uint edge in presentation.edges)if(edge!=0){outlined=true;break;}
            if(outlined&&sourceOutline==null)sourceOutline=NativeBodyOutline.Create(this);
            if(sourceOutline!=null)sourceOutline.gameObject.SetActive(outlined&&isActiveAndEnabled);
            sourceFamilies=presentation?.families;sourceColors=presentation?.rgb;SetVerticesDirty();SetMaterialDirty();
        }
        public float SourceReverseOffset(int index,int ordinal=-1)=>sourcePresentation!=null&&index>=0&&index<sourcePresentation.reverse.Length&&sourcePresentation.reverse[index]?NativeBodyControls.ReverseOffset(rectTransform.rect.width,requested,GlyphSpacing,ordinal>=0?ordinal:index<emittedOrdinals.Length?emittedOrdinals[index]:0):0;
        public int EmittedOrdinal(int index)=>index>=0&&index<emittedOrdinals.Length?emittedOrdinals[index]:-1;
        public Vector2 LayoutPen(int index)=>index>=0&&index<pens.Count?pens[index]-new Vector2(SourceReverseOffset(index),0):Vector2.zero;
        void ApplySourceEffects()
        {
            outputCharacters=text.ToCharArray();if(flow?.glyphs!=null)foreach(var glyph in flow.glyphs)outputCharacters[glyph.start]=NativePackedText.IsDash(text[glyph.start])?PackedDashGlyph:glyph.character;
            emittedOrdinals=new int[pens.Count];int currentMessage=-2,ordinal=0;
            for(int i=0;i<pens.Count;i++)
            {
                int message=sourcePresentation!=null&&i<sourcePresentation.messages.Length?sourcePresentation.messages[i]:0;
                if(message<0||text[i]=='\n'||text[i]=='\r'){emittedOrdinals[i]=-1;continue;}
                if(message!=currentMessage){currentMessage=message;ordinal=0;}
                emittedOrdinals[i]=ordinal;if(IsSuppressed(i))continue;ordinal++;
                foreach(var reading in FlowReadings)if(reading.start+reading.length==i+1)ordinal+=reading.text.Length;
            }
            for(int i=0;i<pens.Count;i++)if(emittedOrdinals[i]>=0)pens[i]+=new Vector2(SourceReverseOffset(i),0);
        }
        public bool FlowQualified=>flow!=null;
        public string FlowUnsupportedReason{get;private set;}="";
        public IReadOnlyList<NativeBodyFlow.Reading> FlowReadings=>flow!=null?flow.readings:(text==flowSource?flowReadings:System.Array.Empty<NativeBodyFlow.Reading>());
        public float HorizontalScale(int index)=>flow!=null&&index>=0&&index<flow.cells.Length?flow.cells[index].scaleX:1;
        public bool IsSuppressed(int index)=>flow?.glyphs!=null&&index>=0&&index<flow.cells.Length&&flow.cells[index].scaleX==0;
        // The formatter's Œ token is an internal repeat marker, not the Latin
        // ligature in the source TTF. Keep its measured pen/reveal contract but
        // draw the source Japanese horizontal bar (including mixed dash runs).
        public const char PackedDashGlyph='―';
        public char GlyphCharacter(int index)
        {
            if(index<0||index>=text.Length)return '\0';
            if(flow?.glyphs!=null)
            {
                if(NativePackedText.IsDash(text[index]))return PackedDashGlyph;
                if(index<outputCharacters.Length)return outputCharacters[index];
            }
            return text[index];
        }
        // dda1c measures ASCII ruby bases with proportional source advances,
        // while the body is drawn in fixed half cells. Its reading is anchored
        // back from the completed base pen using that measured width.
        public bool TryMeasureAsciiRubyBase(int start,int length,out float width)
        {
            width=0;var atlas=SourceAtlas;if(flow==null||atlas==null||start<0||length<1||start+length>text.Length)return false;
            bool ascii=false;
            for(int i=start;i<start+length;i++)
            {
                char c=text[i];if(c=='\r'||c=='\n'||IsSuppressed(i))return false;
                if(i>start)width+=GapBefore(i);
                if(c>=' '&&c<='~'){if(!atlas.TryGlyph(c,SourceFamily(i),out var glyph))return false;width+=glyph.advance*requested/40*HorizontalScale(i);ascii=true;}
                else width+=flow.cells[i].width;
            }
            return ascii;
        }
        public float GapBefore(int index)=>flow!=null&&index>=0&&index<flow.cells.Length?flow.cells[index].gap:GlyphSpacing;
        public float FixedCenter(int index,float naturalAdvance)=>flow!=null&&index>=0&&index<flow.cells.Length?NativeBodyFlow.FixedCellCenter(flow.cells[index].width,naturalAdvance*flow.cells[index].scaleX):0;
        public void SetFlowSource(string plain,NativeBodyFlow.Reading[] readings,string unsupportedSyntax=""){flowSource=plain??"";flowReadings=readings??System.Array.Empty<NativeBodyFlow.Reading>();flowSyntax=unsupportedSyntax;SetVerticesDirty();}
        // Original Japanese break tables installed by 0xa7790 / c3a3c / c3a4c.
        const string NoLineStart=".,-!?:;！？⁉⁈‼⁇．，。、：；」』）】》”’ー～ぁぃぅぇぉっゃゅょゎァィゥェォッャュョヮヵヶ々";
        const string NoLineEnd="・「『（【“‘";
        float requested=45.6f;int outputWidth,layoutHash=int.MinValue,mode,xadjust,yadjust;
        public int WindowMode=>mode;
        public float RequestedSize=>requested;
        internal float ParallelWidth;
        public float GlyphSpacing=>4;
        public float ExtraLineSpacing=>24;
        // Ordinary Japanese cache: base40, Height50 and LineFeed50. Native
        // 13bd28 reads Height; 140f58/145170 reads the separate LineFeed field.
        public float SourceFontHeight=>requested*50f/40;
        public float LineAdvance=>SourceFontHeight+ExtraLineSpacing;
        public float UsedHeight{get;private set;}
        public int LayoutRevision{get;private set;}
        public IReadOnlyList<Vector2> Pens=>pens;
        public IReadOnlyList<float> Advances=>advances;
        public static readonly Vector2 OrdinaryOrigin=new Vector2(264,-65*1080f/448);
        public static readonly Vector2 SourceObjectExtent=new Vector2(1392,190*1080f/448);
        // The native renderer stacks separate message objects; this port combines the page.
        public static readonly Vector2 OrdinarySize=new Vector2(1392,1080-65*1080f/448);
        Vector2 messageShake;
        public void SetMessageShake(NativeMessageShakeState state)
        {
            var next=state==null?Vector2.zero:new Vector2(state.x*3,-state.y*1080/448);
            if(next==messageShake)return;messageShake=next;ApplyWindowGeometry();
        }
        protected override void OnEnable(){base.OnEnable();ApplySourceMetrics();}
        protected override void OnDisable(){base.OnDisable();if(sourceOutline!=null)sourceOutline.gameObject.SetActive(false);}
        protected override void OnDestroy(){if(sourceOutline!=null)Destroy(sourceOutline.gameObject);base.OnDestroy();}
        void Update(){if(sourceOutline!=null)sourceOutline.gameObject.SetActive(sourcePresentation!=null&&System.Array.Exists(sourcePresentation.edges,e=>e!=0));if(outputWidth!=Screen.width)ApplySourceMetrics();}
        public void ApplySourceMetrics()
        {
            outputWidth=Mathf.Max(1,Screen.width);
            // Native truncates the physical output width before applying its .76 scale.
            requested=(outputWidth>>5)*.76f*1920/outputWidth;
            fontSize=Mathf.CeilToInt(requested);lineSpacing=1;
            horizontalOverflow=HorizontalWrapMode.Overflow;verticalOverflow=VerticalWrapMode.Overflow;
            ApplyWindowGeometry();
            SetVerticesDirty();
        }
        public void SetWindow(int mode,int xadjust,int yadjust)
        {
            if(this.mode==mode&&this.xadjust==xadjust&&this.yadjust==yadjust)return;
            this.mode=mode;this.xadjust=xadjust;this.yadjust=yadjust;ApplyWindowGeometry();SetVerticesDirty();
        }
        void ApplyWindowGeometry()
        {
            int index=mode>=0&&mode<NativeBodyWindowTable.Windows.Length?mode:0;var window=NativeBodyWindowTable.Windows[index];
            float x=window.x,y=window.y;
            if(mode>=3)
            {
                if(xadjust>=0&&xadjust<NativeBodyWindowTable.XAdjust.Length)x+=NativeBodyWindowTable.XAdjust[xadjust]*.5f;
                if(yadjust>=0&&yadjust<NativeBodyWindowTable.YAdjust.Length)y+=NativeBodyWindowTable.YAdjust[yadjust]*448/720;
            }
            float physicalWidth=(int)(Mathf.Max(1,Screen.width)*window.z/640);
            rectTransform.anchoredPosition=new Vector2(x*3,-y*1080/448)+messageShake;
            rectTransform.sizeDelta=new Vector2(ParallelWidth>0?ParallelWidth:physicalWidth*1920/Mathf.Max(1,Screen.width),Mathf.Max(requested,1080-y*1080/448));
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            base.OnPopulateMesh(mesh);BuildPens();
            var chars=cachedTextGenerator.characters;float units=Mathf.Max(.0001f,pixelsPerUnit),scale=requested/Mathf.Max(1,fontSize);
            var atlas=SourceAtlas;
            if(flow!=null&&atlas!=null&&PopulateSourceMesh(mesh,atlas))return;
            var vertex=new UIVertex();int source=0;
            for(int quad=0;quad<mesh.currentVertCount;quad+=4)
            {
                while(source<text.Length&&(text[source]=='\r'||text[source]=='\n'))source++;
                if(source>=pens.Count||source>=chars.Count)break;
                int index=source;var from=chars[index].cursorPos/units;var to=pens[source++];float xScale=HorizontalScale(index),natural=chars[index].charWidth/units*scale,center=FixedCenter(index,natural);
                var tint=SourceTint(index);for(int n=quad;n<Mathf.Min(quad+4,mesh.currentVertCount);n++){mesh.PopulateUIVertex(ref vertex,n);vertex.color=(Color)vertex.color*tint;mesh.SetUIVertex(vertex,n);}
                if(atlas!=null&&!IsSuppressed(index)&&atlas.TryGlyph(GlyphCharacter(index),SourceFamily(index),out var sourceGlyph)){atlas.ReplaceQuad(mesh,quad,sourceGlyph,to,advances[index],requested,xScale,flow!=null);continue;}
                bool alias=flow?.glyphs!=null&&GlyphCharacter(index)!=text[index]&&!IsSuppressed(index);
                if(alias){aliasGenerator.Populate(GlyphCharacter(index).ToString(),GetGenerationSettings(rectTransform.rect.size));alias=aliasGenerator.verts.Count>=4&&aliasGenerator.characters.Count>0;}
                if(alias){from=aliasGenerator.characters[0].cursorPos/units;natural=aliasGenerator.characters[0].charWidth/units*scale;center=FixedCenter(index,natural);}
                for(int n=quad;n<Mathf.Min(quad+4,mesh.currentVertCount);n++)
                {
                    mesh.PopulateUIVertex(ref vertex,n);var v=vertex.position;
                    if(IsSuppressed(index)){vertex.position=to;var hidden=vertex.color;hidden.a=0;vertex.color=hidden;mesh.SetUIVertex(vertex,n);continue;}
                    if(alias){var glyph=aliasGenerator.verts[n-quad];v=glyph.position/units;vertex.uv0=glyph.uv0;vertex.uv1=glyph.uv1;}
                    vertex.position=new Vector3((v.x-from.x)*scale*xScale+to.x+center,(v.y-from.y)*scale+to.y,v.z);mesh.SetUIVertex(vertex,n);
                }
            }
        }
        // UGUI can omit quads for spaces absent from the selected font cmap.
        // Reveal, ruby and the native atlas use original character indices, so
        // allocate one slot per source character, including invisible spaces.
        bool PopulateSourceMesh(VertexHelper mesh,NativeFontAtlas atlas)
        {
            for(int i=0;i<text.Length;i++)
                if(text[i]!='\r'&&text[i]!='\n'&&!IsSuppressed(i)&&!atlas.TryGlyph(GlyphCharacter(i),SourceFamily(i),out _))return false;
            mesh.Clear();var quad=new UIVertex[4];
            for(int i=0;i<text.Length;i++)
            {
                if(text[i]=='\r'||text[i]=='\n')continue;
                var tint=color*SourceTint(i);if(IsSuppressed(i))tint.a=0;
                for(int corner=0;corner<4;corner++){quad[corner]=UIVertex.simpleVert;quad[corner].color=tint;}
                int start=mesh.currentVertCount;mesh.AddUIVertexQuad(quad);
                if(!IsSuppressed(i)&&atlas.TryGlyph(GlyphCharacter(i),SourceFamily(i),out var glyph))
                    atlas.ReplaceQuad(mesh,start,glyph,pens[i],advances[i],requested,HorizontalScale(i),true);
            }
            return true;
        }
        public float MeasureSourceLayout()
        {
            cachedTextGenerator.Populate(text,GetGenerationSettings(rectTransform.rect.size));BuildPens();return UsedHeight;
        }
        void BuildPens()
        {
            pens.Clear();advances.Clear();
            var chars=cachedTextGenerator.characters;float units=Mathf.Max(.0001f,pixelsPerUnit),scale=requested/Mathf.Max(1,fontSize);
            float x=0,y=chars.Count>0?chars[0].cursorPos.y/units*scale:0;
            float initialY=y;int line=0,lineStart=0;
            string unsupported=text==flowSource?flowSyntax:"";
            // Prepared ordinary-window line breaks do not apply to narrower speech windows.
            flow=null;FlowUnsupportedReason=unsupported;string reason="";
            if(unsupported.Length==0&&NativeBodyFlow.TryCreate(text,text==flowSource?flowReadings:System.Array.Empty<NativeBodyFlow.Reading>(),requested,rectTransform.rect.width,GlyphSpacing,LineAdvance,out flow,out reason,Mathf.Max(1,Screen.width),ParallelWidth==0&&mode>=0&&mode<=2))
            {
                foreach(var cell in flow.cells){pens.Add(new Vector2(cell.x,initialY+cell.y));advances.Add(cell.width);}
                UsedHeight=flow.rows==0?0:SourceFontHeight+(flow.rows-1)*LineAdvance;ApplySourceEffects();UpdateRevision();return;
            }
            else if(unsupported.Length==0)FlowUnsupportedReason=reason;
            if(reportedLegacy.Add(FlowUnsupportedReason))Debug.LogWarning("Original ordinary body flow retained previous layout: "+FlowUnsupportedReason);

            for(int i=0;i<text.Length;i++)
            {
                char character=text[i];float advance=i<chars.Count?chars[i].charWidth/units*scale:requested;
                if(character=='\r'){pens.Add(new Vector2(x,y));advances.Add(0);continue;}
                if(character=='\n'){pens.Add(new Vector2(x,y));advances.Add(0);x=0;y=initialY-(++line)*LineAdvance;lineStart=i+1;continue;}
                if(x>0&&x+advance>rectTransform.rect.width+.001f)
                {
                    int start=i;
                    if(start>lineStart&&NoLineStart.IndexOf(character)>=0)start--;
                    while(start>lineStart&&NoLineEnd.IndexOf(text[start-1])>=0)start--;
                    x=0;y=initialY-(++line)*LineAdvance;lineStart=start;
                    for(int moved=start;moved<i;moved++){pens[moved]=new Vector2(x,y);x+=advances[moved]+GlyphSpacing;}
                }
                pens.Add(new Vector2(x,y));advances.Add(advance);x+=advance+GlyphSpacing;
            }
            UsedHeight=text.Length==0?0:SourceFontHeight+line*LineAdvance;
            ApplySourceEffects();UpdateRevision();
        }
        void UpdateRevision()
        {
            int nextHash=text.GetHashCode()^(font!=null?font.GetInstanceID():0)^requested.GetHashCode()^rectTransform.rect.width.GetHashCode()^Screen.width^Screen.height^pixelsPerUnit.GetHashCode()^mode^xadjust^yadjust^FlowUnsupportedReason.GetHashCode()^(SourceStyle*1237);
            if(sourceFamilies!=null)foreach(byte family in sourceFamilies)nextHash=nextHash*31+family;
            if(sourceColors!=null)foreach(uint rgb in sourceColors)nextHash=nextHash*31+(int)rgb;
            if(sourcePresentation?.reverse!=null)foreach(bool reverse in sourcePresentation.reverse)nextHash=nextHash*31+(reverse?1:0);
            if(flow!=null){nextHash=nextHash*31+1;foreach(int cut in flow.breaks)nextHash=nextHash*31+cut;foreach(var reading in flow.readings)nextHash=nextHash*31+reading.start*397+reading.length*17+reading.text.GetHashCode();}
            if(nextHash!=layoutHash){layoutHash=nextHash;LayoutRevision++;}
        }
        public static Vector2 Pen(Text text,int index)
        {
            if(text is NativeRubyLabel ruby)return ruby.LocalPen(index);
            if(text is NativeBodyText native&&index>=0&&index<native.pens.Count)return native.pens[index];
            var chars=text.cachedTextGenerator.characters;return index>=0&&index<chars.Count?chars[index].cursorPos/text.pixelsPerUnit:Vector2.zero;
        }
        public static float Advance(Text text,int index)
        {
            if(text is NativeRubyLabel ruby)return ruby.LocalAdvance(index);
            if(text is NativeBodyText native&&index>=0&&index<native.advances.Count)return native.advances[index];
            var chars=text.cachedTextGenerator.characters;return index>=0&&index<chars.Count?chars[index].charWidth/text.pixelsPerUnit:text.fontSize;
        }
        public static float Size(Text text)=>text is NativeBodyText native?native.RequestedSize:text.fontSize;
    }
}

