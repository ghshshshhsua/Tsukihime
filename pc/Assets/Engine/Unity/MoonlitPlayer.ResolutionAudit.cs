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
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class ResolutionAuditReport
  {
   public bool passed,isolatedSaveDataChecked,requestedSizeHonored,fullscreen,possibleDisplayLimit;
   public string saveRoot,fullScreenMode,graphicsDevice,captureMode="Production canvas offscreen rendering; not desktop visibility evidence",screenshot;
   public int requestedWidth,requestedHeight,actualWidth,actualHeight,desktopWidth,desktopHeight,displayRenderingWidth,displayRenderingHeight,maxTextureSize,stageWidth,stageHeight,captureWidth,captureHeight,scene,lineId;
   public string font,atlas;public float canvasScale,bodyDesignSize,bodyPhysicalSize,sourceAtlasScale;public Vector3[] screenCorners;
   public List<AuditCheck> checks=new List<AuditCheck>();
  }
  static int ResolutionAuditArgument(string name)
  {
   var args=Environment.GetCommandLineArgs();int at=Array.IndexOf(args,name),value;
   return at>=0&&at+1<args.Length&&int.TryParse(args[at+1],out value)?value:0;
  }
  IEnumerator ResolutionAudit()
  {
   var report=new ResolutionAuditReport{requestedWidth=ResolutionAuditArgument("-screen-width"),requestedHeight=ResolutionAuditArgument("-screen-height"),saveRoot=Path.GetFullPath(SaveRoot)};
   void Check(string name,bool passed,string detail=""){report.checks.Add(new AuditCheck{name=name,passed=passed,detail=detail});}
   string expectedSave=Path.GetFullPath(Path.Combine(SmokeRoot,"temporary-save-data"));
   report.isolatedSaveDataChecked=IsVerification&&string.Equals(report.saveRoot,expectedSave,StringComparison.OrdinalIgnoreCase)&&!report.saveRoot.StartsWith(Path.GetFullPath(Application.persistentDataPath)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
   Check("Only isolated verification save directory is used",report.isolatedSaveDataChecked,report.saveRoot);
   Check("Explicit valid 16:9 window request",report.requestedWidth>0&&report.requestedHeight>0&&report.requestedWidth*9==report.requestedHeight*16&&ResolutionAuditArgument("-screen-fullscreen")==0);
   Directory.CreateDirectory(SmokeRoot);
   if(!report.isolatedSaveDataChecked){WriteResolutionAudit(report);yield break;}
   pcInputAuditRunning=uiAuditManual=true;Application.runInBackground=true;
   float deadline=Time.realtimeSinceStartup+10;int stable=0;
   while(Time.realtimeSinceStartup<deadline&&stable<6){if(Screen.width==report.requestedWidth&&Screen.height==report.requestedHeight)stable++;else stable=0;yield return null;}
   report.actualWidth=Screen.width;report.actualHeight=Screen.height;report.requestedSizeHonored=stable>=6&&report.actualWidth==report.requestedWidth&&report.actualHeight==report.requestedHeight;
   report.desktopWidth=Display.main.systemWidth;report.desktopHeight=Display.main.systemHeight;report.displayRenderingWidth=Display.main.renderingWidth;report.displayRenderingHeight=Display.main.renderingHeight;
   report.maxTextureSize=SystemInfo.maxTextureSize;report.graphicsDevice=SystemInfo.graphicsDeviceName;report.fullscreen=Screen.fullScreen;report.fullScreenMode=Screen.fullScreenMode.ToString();
   report.possibleDisplayLimit=!report.requestedSizeHonored&&(report.requestedWidth>report.desktopWidth||report.requestedHeight>report.desktopHeight||report.requestedWidth>report.maxTextureSize||report.requestedHeight>report.maxTextureSize);
   Check("Actual Screen size exactly matches requested size",report.requestedSizeHonored,"requested="+report.requestedWidth+"x"+report.requestedHeight+" actual="+report.actualWidth+"x"+report.actualHeight+" desktop="+report.desktopWidth+"x"+report.desktopHeight);
   Check("Window test never changes display fullscreen mode",!report.fullscreen&&Screen.fullScreenMode==FullScreenMode.Windowed,report.fullScreenMode);
   Canvas.ForceUpdateCanvases();var scaler=canvas.GetComponent<CanvasScaler>();report.canvasScale=canvas.scaleFactor;report.screenCorners=new Vector3[4];screen.GetWorldCorners(report.screenCorners);
   Check("Production canvas retains 1920x1080 design reference",scaler!=null&&scaler.referenceResolution==new Vector2(1920,1080)&&screen.rect.size==new Vector2(1920,1080));
   float expectedScale=Mathf.Min(report.actualWidth/1920f,report.actualHeight/1080f);Check("Canvas scale follows actual output",Mathf.Abs(report.canvasScale-expectedScale)<.001f,"scale="+report.canvasScale+" expected="+expectedScale);
   Vector2[] expectedCorners={new Vector2(0,0),new Vector2(0,report.actualHeight),new Vector2(report.actualWidth,report.actualHeight),new Vector2(report.actualWidth,0)};
   bool corners=true;for(int i=0;i<4;i++)corners&=Vector2.Distance(report.screenCorners[i],expectedCorners[i])<1;
   Check("All four stage corners exactly fit actual 16:9 output",corners,string.Join(";",report.screenCorners.Select(p=>p.ToString())));
   // Execute the real packaged entry to its first waiting page. Fast mode only
   // avoids waiting for transitions; no dialogue or font fixture replaces it.
   smoke=true;NewGame(chapter.entryScene);deadline=Time.realtimeSinceStartup+75;
   while((busy||machine==null||!machine.State.awaitingLine)&&Time.realtimeSinceStartup<deadline)yield return null;
   bool page=machine!=null&&machine.State.awaitingLine&&!busy;Check("Packaged NEW GAME reaches its first dialogue page",page);
   if(page)
   {
    CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
    report.scene=machine.State.scene;report.lineId=machine.State.lineId;var native=body as NativeBodyText;var atlas=native?.SourceAtlas;
    report.font=body.font!=null?body.font.name:"";report.atlas=atlas!=null?atlas.texture.name:"";report.bodyDesignSize=native?.RequestedSize??0;report.bodyPhysicalSize=report.bodyDesignSize*canvas.scaleFactor;report.sourceAtlasScale=report.bodyPhysicalSize/40;
    Check("Actual Japanese first-page font and original atlas are available",machine.State.language=="ja"&&!string.IsNullOrEmpty(body.text)&&body.font==originalUi.Font("story")&&atlas!=null&&body.mainTexture==atlas.texture,report.font+" / "+report.atlas);
    Check("Actual body font size follows original physical-width formula",Mathf.Abs(report.bodyPhysicalSize-(report.actualWidth>>5)*.76f)<.01f,"actual="+report.bodyPhysicalSize+" source atlas scale="+report.sourceAtlasScale);
    Check("Actual body mesh contains rendered glyphs",body.canvasRenderer.GetMesh()!=null&&body.canvasRenderer.GetMesh().vertexCount>0);
   }
   var stageImage=stageRoot.GetComponentsInChildren<RawImage>(true).FirstOrDefault(i=>i.name=="Native stage composite");var target=stageImage!=null?stageImage.texture as RenderTexture:null;
   report.stageWidth=target!=null?target.width:0;report.stageHeight=target!=null?target.height:0;
   var expectedStage=StageRenderer.OutputRenderSize();
   Check("Production stage raster follows output with 1080p minimum",target!=null&&target.IsCreated()&&report.stageWidth==expectedStage.x&&report.stageHeight==expectedStage.y,report.stageWidth+"x"+report.stageHeight);
   Check("Composition intermediates use the same raster dimensions",stage.CompositionRt.Width==report.stageWidth&&stage.CompositionRt.Height==report.stageHeight);
   var stageCanvas=GameObject.Find("Native stage canvas").GetComponent<RectTransform>();
   Check("Higher resolution preserves original logical stage geometry",Mathf.Abs(stageCanvas.rect.width-1920)<.1f&&Mathf.Abs(stageCanvas.rect.height-1080)<.1f,stageCanvas.rect.ToString());
   var capture=CaptureProductionCanvas();try
   {
    report.captureWidth=capture.width;report.captureHeight=capture.height;report.screenshot="resolution-"+report.requestedWidth+"x"+report.requestedHeight+".png";
    File.WriteAllBytes(Path.Combine(SmokeRoot,report.screenshot),capture.EncodeToPNG());
    Check("Production capture dimensions match actual Screen",capture.width==report.actualWidth&&capture.height==report.actualHeight);
    Check("Production capture dimensions also match requested output",capture.width==report.requestedWidth&&capture.height==report.requestedHeight);
   }finally{Destroy(capture);}
   // A one-output-pixel pattern catches an unnoticed 1080p intermediate even
   // when the final RT and screenshot advertise a larger size.
   var stripe=new Texture2D(report.stageWidth,1,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
   var stripePixels=new Color32[report.stageWidth];for(int i=0;i<stripePixels.Length;i++)stripePixels[i]=i%2==0?new Color32(0,0,0,255):new Color32(255,255,255,255);stripe.SetPixels32(stripePixels);stripe.Apply();
   var readback=new Texture2D(64,1,TextureFormat.RGBA32,false);var previousTarget=RenderTexture.active;
   try
   {
    var info=resources.Info("WHITE");
    Layer TestLayer(int slot,int priority)=>new Layer{slot=slot,priority=priority,asset="WHITE",centerX=info.centerX,centerY=info.centerY};
    var first=TestLayer(11,110);var second=TestLayer(12,120);second.cropReference=11;second.alpha=.001;
    foreach(var l in new[]{first,second}){l.cropWidth=1920;l.cropHeight=1080;}
    foreach(bool group in new[]{false,true})
    {
     var state=new RuntimeState{stageCommitted=true,visibleLayers=group?new List<Layer>{first,second}:new List<Layer>{first}};
     stage.BeginTransition(state,0);stage.View(11).texture=stripe;if(group)stage.View(12).texture=stripe;stage.Render();
     RenderTexture.active=target;readback.ReadPixels(new Rect(report.stageWidth/2,report.stageHeight/2,64,1),0,0);readback.Apply();
     var values=readback.GetPixels();float minContrast=1;for(int i=1;i<values.Length;i++)minContrast=Mathf.Min(minContrast,Mathf.Abs(values[i].r-values[i-1].r));
     Check((group?"Grouped":"Direct")+" composition preserves one-output-pixel stripes",minContrast>.9f&&(!group||stage.CompositionRt.ActiveGroupCount==1),"minimum adjacent contrast="+minContrast+" groups="+stage.CompositionRt.ActiveGroupCount);
    }
   }
   finally{RenderTexture.active=previousTarget;stage.BeginTransition(new RuntimeState(),0);Destroy(readback);Destroy(stripe);}
   WriteResolutionAudit(report);
  }
  void WriteResolutionAudit(ResolutionAuditReport report)
  {
   report.passed=report.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"resolution-audit-"+report.requestedWidth+"x"+report.requestedHeight+".json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}
