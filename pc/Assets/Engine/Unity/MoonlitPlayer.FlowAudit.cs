using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    [Serializable] public sealed class FlowReadGoldenSample {public string name;public int[] read,readSecondary,shapeCounts;public int knownCount,unknownCount;}
    [Serializable] public sealed class FlowLabelGoldenSample {public string name;public NativeFlowLabel[] labels;public float end,scrollExtent;}
    public sealed partial class MoonlitPlayer
    {
        IEnumerator AuditNativeFlowConnections()
        {
            if(!uiAudit.isolatedSaveDataChecked)throw new InvalidOperationException("Flow audit requires isolated saves");
            var previousNodes=galleryProgress.nodes;var previousSecondary=galleryProgress.secondaryNodes;var previousEntered=galleryProgress.entered;var previousRead=galleryProgress.readNodes;
            bool previousReturn=galleryReturnToTitle;var previousMachine=machine;if(machine==null)machine=new StoryMachine(chapter,chapter.entryScene);
            var previousRuntimeRead=machine.State.readNodeFlags;var previousRuntimeSecondary=machine.State.secondaryNodeFlags;
            try
            {
                // Original ARM64 walk fixture first-day-choices / entered=completed, not a whole-scene image oracle.
                galleryProgress.nodes=new List<int>{1,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,64,65,66,67,68,69,311,312,333,334,335,361,493,494};
                galleryProgress.entered=new List<int>(galleryProgress.nodes);galleryProgress.secondaryNodes=Enumerable.Range(564,704).ToList();galleryProgress.readNodes=new List<int>();
                machine.State.readNodeFlags=new List<int>();machine.State.secondaryNodeFlags=new List<int>();
                OpenNativeGallery(2);TickGalleryPresentation(31);yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
                var lines=galleryPage.GetComponentsInChildren<RawImage>().Where(a=>a.name.StartsWith("Original flow connection ")).ToArray();
                int[] shapes={3,4,5,6,7,8,9,11},counts={212,165,13,81,51,7,97,31};
                for(int i=0;i<shapes.Length;i++){int shape=shapes[i];UiCheck("Original flow connector shape "+shape,lines.Count(a=>a.name.EndsWith(" shape "+shape))==counts[i],"original sequential draw count "+counts[i]);}
                UiCheck("Original complex flow crop mapping",lines.All(a=>{int shape=int.Parse(a.name.Substring(a.name.LastIndexOf(' ')+1));var r=nativeUi.Data.flowConnectionRects[shape];return a.rectTransform.sizeDelta==new Vector2(r.width,r.height)&&Mathf.Abs(a.uvRect.x-r.x/a.texture.width)<.00001f&&Mathf.Abs(a.uvRect.y-(1-(r.y+r.height)/a.texture.height))<.00001f;}),"atlas513 source rectangles");
                var unknown=galleryPage.GetComponentsInChildren<RawImage>().Where(a=>a.name.StartsWith("Original flow tile ")&&a.texture==originalUi.Texture(FlowTexture(519))).ToArray();
                UiCheck("Uncompleted transition node uses unknown art",unknown.Length>0,"original519 tiles "+unknown.Length);
                var scroll=galleryPage.GetComponentInChildren<ScrollRect>();UiCheck("Complex flow remains clipped and scrollable",scroll!=null&&scroll.viewport.GetComponent<RectMask2D>()!=null&&scroll.content.sizeDelta.y>scroll.viewport.rect.height,"long original fixture");
                yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-native-flow-complex-top.png"));scroll.verticalNormalizedPosition=0;Canvas.ForceUpdateCanvases();yield return new WaitForEndOfFrame();
                UiCheck("Complex flow scroll reaches bottom",Mathf.Abs(scroll.verticalNormalizedPosition)<.0001f,"bottom of source fixture");yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-native-flow-complex-bottom.png"));
                UiCheck("Original gallery flow suppresses local read overlay",!galleryPage.GetComponentsInChildren<RawImage>().Any(a=>a.name.StartsWith("Original read flow connection ")));
                UiCheck("Original fullscreen flow hides gallery sidebar",Enumerable.Range(379,6).All(id=>!nativeButtons[id].gameObject.activeInHierarchy)&&!galleryCursor.gameObject.activeInHierarchy);
                CloseNativeGallery();TickGalleryPresentation(31);UiCheck("Original gallery flow returns to gallery parent",galleryTab==0&&Enumerable.Range(379,6).All(id=>nativeButtons[id].gameObject.activeInHierarchy));
                var readGolden=NativeFlowAuditGolden.ReadSamples;
                var labelGolden=NativeFlowAuditGolden.Labels;
                foreach(string mode in new[]{"partial","all"})
                {
                    var sample=readGolden.First(s=>s.name=="first-day-choices-"+mode);
                    machine.State.readNodeFlags=new List<int>(sample.read);machine.State.secondaryNodeFlags=new List<int>(sample.readSecondary);
                    galleryReturnToTitle=false;OpenNativeStoryFlow();TickGalleryPresentation(31);yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
                    var readLines=galleryPage.GetComponentsInChildren<RawImage>().Where(a=>a.name.StartsWith("Original read flow connection ")).ToArray();
                    for(int shape=0;shape<12;shape++){int selected=shape;UiCheck("Original "+mode+" read connector shape "+shape,readLines.Count(a=>a.name.EndsWith(" shape "+selected))==sample.shapeCounts[selected]);}
                    UiCheck("Original "+mode+" read connector crop mapping",readLines.All(a=>{int shape=int.Parse(a.name.Substring(a.name.LastIndexOf(' ')+1));var r=nativeUi.Data.flowConnectionRects[shape+13];return a.rectTransform.sizeDelta==new Vector2(r.width,r.height)&&Mathf.Abs(a.uvRect.x-r.x/a.texture.width)<.00001f&&Mathf.Abs(a.uvRect.y-(1-(r.y+r.height)/a.texture.height))<.00001f;}));
                    var labelArts=galleryPage.GetComponentsInChildren<RawImage>().Where(a=>a.name.StartsWith("Original flow label ")).ToArray();
                    UiCheck("Original "+mode+" phase label selection and positions",labelArts.Length==labelGolden.labels.Length&&labelArts.Select((a,i)=>a.name=="Original flow label "+labelGolden.labels[i].index&&a.rectTransform.anchoredPosition==new Vector2(labelGolden.labels[i].x,-labelGolden.labels[i].y)).All(v=>v));
                    UiCheck("Original "+mode+" phase label atlas crops",labelArts.All(a=>{int index=int.Parse(a.name.Substring(a.name.LastIndexOf(' ')+1));Rect r=index==28?new Rect(8,8,200,32):nativeUi.Data.flowLabelRects[index].Rect;return a.texture==originalUi.Texture(FlowTexture(515))&&a.rectTransform.sizeDelta==r.size&&Mathf.Abs(a.uvRect.x-r.x/a.texture.width)<.00001f&&Mathf.Abs(a.uvRect.y-(1-(r.y+r.height)/a.texture.height))<.00001f;}));
                    scroll=galleryPage.GetComponentInChildren<ScrollRect>();UiCheck("Original "+mode+" flow extent includes label cursor",scroll.content.sizeDelta.y==1022+labelGolden.scrollExtent);
                    var tiles=galleryPage.GetComponentsInChildren<RawImage>().Where(a=>a.name.StartsWith("Original flow tile ")).ToArray();
                    UiCheck("Original "+mode+" unknown tiles follow global completion",tiles.Count(a=>a.texture==originalUi.Texture(FlowTexture(519)))==sample.unknownCount&&tiles.Count(a=>a.texture==originalUi.Texture(FlowTexture(520)))==sample.knownCount);
                    UiCheck("Original "+mode+" read flags remain local",galleryProgress.readNodes.Count==0&&machine.State.readNodeFlags.SequenceEqual(sample.read)&&machine.State.secondaryNodeFlags.SequenceEqual(sample.readSecondary));
                    yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-native-flow-read-"+mode+"-top.png"));
                    scroll.verticalNormalizedPosition=.95f;Canvas.ForceUpdateCanvases();yield return new WaitForEndOfFrame();
                    var heading=galleryPage.GetComponentsInChildren<RawImage>().First(a=>a.name=="Original flow label 1");UiCheck("Original "+mode+" heading pins at8 during scroll",Mathf.Abs(heading.rectTransform.anchoredPosition.y+scroll.content.anchoredPosition.y+8)<.001f);
                    yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-native-flow-read-"+mode+"-detail.png"));
                }
                CloseNativeGallery();UiCheck("Original runtime flow returns to paused story",pauseRoot.gameObject.activeSelf&&auxiliaryPage==""&&machine.State.readNodeFlags.SequenceEqual(NativeFlowAuditGolden.ReadSamples.First(s=>s.name=="first-day-choices-all").read));
                TickSystemPresentation(18);yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
                UiCheck("System flow entry mouse hit",RaycastNativeButton(200,true)==200);TickGalleryPresentation(31);yield return new WaitForEndOfFrame();
                UiCheck("System flow entry uses current runtime route",flowFullscreen&&!flowReturnsToGallery&&galleryPage.GetComponentsInChildren<RawImage>().Count(a=>a.name.StartsWith("Original read flow connection "))==657);
                HandlePcInput(new PcInput{escape=true});UiCheck("System flow Escape restores paused story",pauseRoot.gameObject.activeSelf&&auxiliaryPage==""&&!flowFullscreen);
            }
            finally {galleryProgress.nodes=previousNodes;galleryProgress.secondaryNodes=previousSecondary;galleryProgress.entered=previousEntered;galleryProgress.readNodes=previousRead;machine.State.readNodeFlags=previousRuntimeRead;machine.State.secondaryNodeFlags=previousRuntimeSecondary;machine=previousMachine;galleryReturnToTitle=previousReturn;}
            // The production pause return stops the title video; restore the audit's title media fixture before its next reference frame loop.
            if(previousReturn&&titleVideo!=null&&!titleVideo.isPrepared)
            {
                titleVideo.Prepare();float deadline=Time.realtimeSinceStartup+15;while(!titleVideo.isPrepared&&Time.realtimeSinceStartup<deadline)yield return null;titleVideo.Pause();
            }
            OpenNativeGallery(0);TickGalleryPresentation(31);yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
        }
    }
}
