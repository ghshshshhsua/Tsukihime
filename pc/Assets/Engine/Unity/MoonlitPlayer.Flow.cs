using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        bool flowRuntimeMode,flowFullscreen,flowReturnsToGallery;
        void OpenNativeStoryFlow()
        {
            flowRuntimeMode=true;try{OpenNativeGallery(2);}finally{flowRuntimeMode=false;}
        }
        void LeaveNativeFlow()
        {
            bool parent=flowReturnsToGallery;flowFullscreen=false;
            if(parent)OpenNativeGallery(0);else if(galleryReturnToTitle)ShowTitle();else ShowPause();
        }
        string FlowTexture(int id)=>nativeUi.Data.flowTextures.First(t=>t.id==id).key;
        RawImage FlowArt(string name,Transform parent,int texture,float x,float y,float width,float height,Rect? crop=null)
        {
            var art=Art(name,parent,FlowTexture(texture),new Vector2(x,-y),new Vector2(width,height));
            if(crop.HasValue){var r=crop.Value;art.uvRect=new Rect(r.x/art.texture.width,1-(r.y+r.height)/art.texture.height,r.width/art.texture.width,r.height/art.texture.height);}return art;
        }
        NativeFlowGroup[] SelectNativeFlowGroups(IEnumerable<int> completed,IEnumerable<int> secondary)
        {
            var done=new HashSet<int>(completed);var flags=new HashSet<int>(secondary);var source=nativeUi.Data.flowGroups;var selected=new List<NativeFlowGroup>();
            for(int gi=0;gi<source.Length;gi++)
            {
                var group=source[gi];int present=0,novel=0;
                for(int i=0;i<group.nodes.Length;i++)
                {
                    var v=group.nodes[i].values;int id=v[0];if(!(id>0&&done.Contains(id)||v[2]>0&&flags.Contains(v[2])))continue;
                    present++;if(id==0)continue;if(id>0||gi==0){novel++;continue;}
                    var previous=source[gi-1].nodes;if(i>=previous.Length){novel++;continue;}int prior=previous[i].values[0];
                    if(!done.Contains(-id)){if(prior+id!=0)novel++;continue;}if(Math.Abs(prior)!=Math.Abs(id)){novel++;continue;}
                    for(int next=gi+1;next<source.Length;next++)
                    {
                        var future=source[next];if(future.nodes.Length<i){novel++;break;}if(future.phase>group.phase)break;
                        if(i>=future.nodes.Length||future.nodes[i].values[0]!=id||future.nodes[i].values[2]!=v[2]){novel++;break;}
                    }
                }
                if(novel!=0&&present>1||present==1&&(novel==1||group.nodes.Length==1))selected.Add(group);
            }
            return selected.ToArray();
        }
        void BuildNativeFlowPage()
        {
            bool galleryMode=!flowRuntimeMode;flowFullscreen=true;flowReturnsToGallery=galleryMode;
            // Original gallery0x07328 tab2 fades out gallery art; standalone flow keeps its source coordinates.
            foreach(Transform child in auxiliaryRoot)
                if(child!=galleryPage)child.gameObject.SetActive(false);
            OriginalBackButton(auxiliaryRoot,LeaveNativeFlow);
            // 0x591748..0x591850 maps 509..520 to MENU_PARTS indices 8..19.
            // Type 4 in 0x227f0 selects the quad renderer; it does not generate node images.
            var background=GallerySprite(0x466b00,auxiliaryRoot);background.transform.SetSiblingIndex(galleryReturnToTitle?1:0);
            var viewport=Rect("Original flow clipping region",galleryPage,new Vector2(0,1),Vector2.zero,new Vector2(1920,1022));viewport.gameObject.AddComponent<RectMask2D>();
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();var ray=viewport.gameObject.AddComponent<Image>();ray.color=Color.clear;ray.canvasRenderer.cullTransparentMesh=false;scroll.horizontal=false;scroll.inertia=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=300;scroll.viewport=viewport;
            var groups=SelectNativeFlowGroups(galleryProgress.nodes,galleryProgress.secondaryNodes);flowDisplayedGroups=groups;flowPreview=null;flowPreviewNode=-1;
            var content=Rect("Original flow data coordinate origin",viewport,new Vector2(0,1),Vector2.zero,new Vector2(1920,1022));scroll.content=content;
            var bands=Rect("Original flow phase backgrounds",content,new Vector2(0,1),Vector2.zero,Vector2.zero);
            var connections=Rect("Original flow connections",content,new Vector2(0,1),Vector2.zero,Vector2.zero);
            var labels=Rect("Original flow phase labels",content,new Vector2(0,1),Vector2.zero,Vector2.zero);
            var nodes=Rect("Original flow nodes",content,new Vector2(0,1),Vector2.zero,Vector2.zero);
            var rows=groups.Select(g=>g.nodes.Select(n=>n.values).ToArray()).ToArray();
            var rules=new NativeFlowConnections(rows,galleryProgress.nodes,galleryProgress.secondaryNodes,galleryProgress.entered,machine?.State.readNodeFlags,machine?.State.secondaryNodeFlags,galleryMode);
            var layout=new NativeFlowLayout(groups.Select(g=>g.phase).ToArray(),rows,galleryProgress.secondaryNodes,groups.Length==0?-1:groups[groups.Length-1].index);
            var labelArts=new List<RectTransform>();
            foreach(var label in layout.labels)
            {
                // Original extra label at0x34b8f0 follows the 28 exported label rectangles.
                Rect r=label.index==28?new Rect(8,8,200,32):nativeUi.Data.flowLabelRects[label.index].Rect;
                labelArts.Add(FlowArt("Original flow label "+label.index,labels,515,label.x,label.y,r.width,r.height,r).rectTransform);
            }
            var sticky=labels.gameObject.AddComponent<NativeFlowLabels>();sticky.Content=content;sticky.Arts=labelArts.ToArray();sticky.Layout=layout;
            float y=0,sectionStart=0;int phase=0;
            for(int gi=0;gi<groups.Length;gi++)
            {
                var group=groups[gi];bool changed=group.phase!=phase;
                if(changed)
                {
                    y+=8;FlowArt("Original phase band "+phase,bands,516,0,sectionStart,1440,y-sectionStart+3);
                    FlowArt("Original phase border "+phase,bands,517,0,y,1440,5);FlowArt("Original phase highlight "+phase,bands,518,0,y+8,1440,5);
                    sectionStart=y+10;y+=5;phase=group.phase;
                }
                float nodeY=y+4;
                for(int i=0;i<group.nodes.Length;i++)
                {
                    var v=group.nodes[i].values;float x=438+96*i;
                    int texture=rules.Tile(gi,i);
                    int shape=rules.Shape(gi,i);
                    if(shape>=0)
                    {
                        int rectIndex=shape<26?shape:12;var r=nativeUi.Data.flowConnectionRects[rectIndex];
                        FlowArt("Original flow connection "+group.index+" "+i+" shape "+shape,connections,513,x,nodeY-5,r.width,r.height,r.Rect);
                        if(shape==3&&changed){r=nativeUi.Data.flowConnectionRects[0];FlowArt("Original section connection "+group.index+" "+i,connections,513,x,nodeY-18,r.width,r.height,r.Rect);}
                        else if(rules.Tail(gi,i,shape)){r=nativeUi.Data.flowConnectionRects[1];FlowArt("Original continued connection "+group.index+" "+i,connections,513,x,nodeY+9,r.width,r.height,r.Rect);}
                        rules.MarkDrawn(gi,i);
                    }
                    bool readEligible=rules.ReadEligible(gi,i);int readShape=rules.ReadShape(gi,i);
                    if(readShape>=0)
                    {
                        int rectIndex=(readShape<26?readShape:12)+13;var r=nativeUi.Data.flowConnectionRects[rectIndex];
                        FlowArt("Original read flow connection "+group.index+" "+i+" shape "+readShape,connections,513,x,nodeY-5,r.width,r.height,r.Rect);
                        if(readShape==3&&changed){r=nativeUi.Data.flowConnectionRects[13];FlowArt("Original read section connection "+group.index+" "+i,connections,513,x,nodeY-18,r.width,r.height,r.Rect);}
                        else if(rules.ReadTail(gi,i,readShape)){r=nativeUi.Data.flowConnectionRects[14];FlowArt("Original read continued connection "+group.index+" "+i,connections,513,x,nodeY+9,r.width,r.height,r.Rect);}
                    }
                    if(readEligible)rules.MarkRead(gi,i);
                    if(texture==0)continue;
                    Rect crop=texture==520?new Rect(((v[5]%20)*104)|1,((v[5]/20)*64)|1,104,64):new Rect(0,0,104,64);
                    var tile=FlowArt("Original flow tile "+v[0],nodes,texture,x,nodeY,104,64,crop);
                    if(v[0]>0)
                    {
                        var selectedNode=group.nodes[i];var selectedGroup=group;
                        var button=Hit("Original flow node action "+v[0],nodes,new Vector2(x,-nodeY),new Vector2(104,64),()=>SelectFlowNode(selectedGroup,selectedNode));
                        button.interactable=CanReplayFlowNode(selectedNode);
                        button.gameObject.AddComponent<NativeGalleryHover>().Enter=()=>ShowFlowPreview(selectedNode);
                        var hover=tile.gameObject.AddComponent<NativeGalleryHover>();hover.Enter=()=>ShowFlowPreview(selectedNode);
                    }
                }
                y+=56;
            }
            float end=layout.end;FlowArt("Original final phase band",bands,516,0,sectionStart,1440,end-sectionStart+3);FlowArt("Original final phase border",bands,517,0,end,1440,5);
            content.sizeDelta=new Vector2(1920,1022+layout.scrollExtent);scroll.verticalNormalizedPosition=1;sticky.Refresh();
        }
    }
}
