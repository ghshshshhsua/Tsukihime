using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class TrainRegressionReport
  {
   public bool passed,isolatedSaveDataChecked;
   public int dialogues,frames;
   public string method="Continuous normal Run from original scene300, then actual third-choice input into scene325 LBL_001; no skip, smoke or snapshot restore. Captures reported dialogue and choice points. Source-PNG alpha-zero probes retain the exact group schedule/geometry and test transparent-texture replacement plus adversarial RGB under unchanged zero alpha.";
   public List<AuditCheck> checks=new List<AuditCheck>();
  }
  [Serializable] sealed class TrainAlphaSample {public int x,y;public Color actual,withoutCharacter,poisonedTransparentRgb;public float error,poisonError;}
  [Serializable] sealed class TrainAlphaReport {public int line,points;public bool sameGroupSchedule;public float maximumError,maximumPoisonError;public List<TrainAlphaSample> samples=new List<TrainAlphaSample>();}
  bool CheckTrainTransparentPixels(RuntimeState state,int basisSlot,int characterSlot,out string detail)
  {
   var layers=state.stageCommitted?state.visibleLayers:state.layers;
   var basis=layers.First(l=>l.slot==basisSlot);var character=layers.First(l=>l.slot==characterSlot);
   var baseView=stage.View(basisSlot);var characterView=stage.View(characterSlot);
   var baseImage=new Texture2D(2,2,TextureFormat.RGBA32,false);
   var characterImage=new Texture2D(2,2,TextureFormat.RGBA32,false);
   Texture originalTexture=characterView.texture;Texture2D transparentControl=null,poisonControl=null;
   var originalPlans=stage.CompositionRt.Plans;int originalGroups=stage.CompositionRt.ActiveGroupCount;
   var evidence=new TrainAlphaReport{line=state.lineId};
   try
   {
    baseImage.LoadImage(GameFiles.ReadAllBytes(resources.VirtualPathFor(basis.asset)));
    characterImage.LoadImage(GameFiles.ReadAllBytes(resources.VirtualPathFor(character.asset)));
    Vector2 Uv(UnityEngine.UI.RawImage view,Vector3 world)
    {
     var r=view.rectTransform;var p=r.InverseTransformPoint(world);
     return new Vector2((p.x-r.rect.xMin)/r.rect.width,(p.y-r.rect.yMin)/r.rect.height);
    }
    var points=new List<Vector2Int>();
    // Source-alpha selection is independent of the runtime blend shader. Avoid
    // texture and crop edges, where filtering or feathering could alter a sample.
    for(int y=48;y<1032&&points.Count<32;y+=16)for(int x=48;x<1872&&points.Count<32;x+=16)
    {
     int top=1080-y;if(x<basis.cropX+32||x>basis.cropX+basis.cropWidth-32||top<basis.cropY+32||top>basis.cropY+basis.cropHeight-32)continue;
     var world=characterView.rectTransform.parent.TransformPoint(new Vector3(x-960,y-540));
     var cu=Uv(characterView,world);var bu=Uv(baseView,world);
     if(cu.x<.02f||cu.x>.98f||cu.y<.02f||cu.y>.98f||bu.x<.02f||bu.x>.98f||bu.y<.02f||bu.y>.98f)continue;
     bool transparent=true;
     for(int dx=-2;dx<=2;dx++)for(int dy=-2;dy<=2;dy++)transparent&=characterImage.GetPixelBilinear(cu.x+dx/(float)characterImage.width,cu.y+dy/(float)characterImage.height).a<.001f;
     var b=baseImage.GetPixelBilinear(bu.x,bu.y);if(!transparent||b.a<.99f||Mathf.Max(b.r,b.g,b.b)<.15f)continue;
     points.Add(new Vector2Int(x,y));
    }
    var actual=stage.CompositePixels(points.ToArray());
    // Do not remove a member: that would turn a two-member RT group into the
    // ordinary layer path and compare different renderers. Change texels only.
    transparentControl=new Texture2D(characterImage.width,characterImage.height,TextureFormat.RGBA32,false,false){filterMode=originalTexture.filterMode,wrapMode=originalTexture.wrapMode};
    transparentControl.SetPixels32(new Color32[characterImage.width*characterImage.height]);transparentControl.Apply(false,false);
    characterView.texture=transparentControl;stage.Render();var expected=stage.CompositePixels(points.ToArray());
    // A noalpha bug can make both the original and transparent control black.
    // Poisoning RGB under alpha=0 must also leave the composite unchanged; this
    // independent invariant rejects that shared-failure false negative.
    var poisoned=characterImage.GetPixels32();for(int i=0;i<poisoned.Length;i++)if(poisoned[i].a==0)poisoned[i]=new Color32(255,0,255,0);
    poisonControl=new Texture2D(characterImage.width,characterImage.height,TextureFormat.RGBA32,false,false){filterMode=originalTexture.filterMode,wrapMode=originalTexture.wrapMode};
    poisonControl.SetPixels32(poisoned);poisonControl.Apply(false,false);
    characterView.texture=poisonControl;stage.Render();var poisonedPixels=stage.CompositePixels(points.ToArray());
    characterView.texture=originalTexture;stage.Render();
    evidence.sameGroupSchedule=ReferenceEquals(originalPlans,stage.CompositionRt.Plans)&&originalGroups==stage.CompositionRt.ActiveGroupCount;
    for(int i=0;i<points.Count;i++)
    {
     float error=Mathf.Max(Mathf.Abs(actual[i].r-expected[i].r),Mathf.Abs(actual[i].g-expected[i].g),Mathf.Abs(actual[i].b-expected[i].b));
     float poisonError=Mathf.Max(Mathf.Abs(actual[i].r-poisonedPixels[i].r),Mathf.Abs(actual[i].g-poisonedPixels[i].g),Mathf.Abs(actual[i].b-poisonedPixels[i].b));
     evidence.samples.Add(new TrainAlphaSample{x=points[i].x,y=points[i].y,actual=actual[i],withoutCharacter=expected[i],poisonedTransparentRgb=poisonedPixels[i],error=error,poisonError=poisonError});evidence.maximumError=Mathf.Max(evidence.maximumError,error);evidence.maximumPoisonError=Mathf.Max(evidence.maximumPoisonError,poisonError);
    }
    evidence.points=points.Count;detail="source-alpha-zero points="+points.Count+" same group="+evidence.sameGroupSchedule+" transparent replacement RGB change="+evidence.maximumError+" poisoned zero-alpha RGB change="+evidence.maximumPoisonError;
    File.WriteAllText(Path.Combine(SmokeRoot,"train-alpha-line-"+state.lineId+".json"),JsonUtility.ToJson(evidence,true));
    return points.Count>=8&&evidence.sameGroupSchedule&&evidence.maximumError<=4/255f&&evidence.maximumPoisonError<=4/255f;
   }
   finally{characterView.texture=originalTexture;stage.Render();Destroy(baseImage);Destroy(characterImage);if(transparentControl!=null)Destroy(transparentControl);if(poisonControl!=null)Destroy(poisonControl);}
  }
  IEnumerator TrainRegressionAudit()
  {
   Directory.CreateDirectory(SmokeRoot);
   var report=new TrainRegressionReport{isolatedSaveDataChecked=SaveRoot!=Application.persistentDataPath};
   void Check(string name,bool passed,string detail=""){report.checks.Add(new AuditCheck{name=name,passed=passed,detail=detail});if(!passed)Debug.LogError("TRAIN REGRESSION "+name+" "+detail);}
   Check("isolated save root",report.isolatedSaveDataChecked);
   pcInputAuditRunning=true;uiAuditManual=false;nativeTransitionManual=nativeGlobalFadeManual=false;
   smoke=nativeSkip=auto=sceneJumping=false;
   var targetLines=new HashSet<int>{1240,1241,530,593,616};var observed=new HashSet<int>();
   foreach(int entry in new[]{300})
   {
    StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();
    titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=backlog=false;
    NewGame(entry);float deadline=Time.realtimeSinceStartup+900;bool completed=false;
    int lastLine=-1,waitingFrames=0;
    while(Time.realtimeSinceStartup<deadline&&machine!=null&&!machine.State.ended)
    {
     yield return new WaitForEndOfFrame();report.frames++;
     var s=machine.State;
     if(s.scene!=300&&s.scene!=325)break;
     if(!busy&&s.awaitingLine)
     {
      if(lastLine!=s.lineId){lastLine=s.lineId;waitingFrames=0;report.dialogues++;}
      CompleteTextReveal();waitingFrames++;
      if(waitingFrames<3||stage.IsTransitioning||pendingNativeStageOwner!=null)continue;
      if(targetLines.Contains(s.lineId)&&observed.Add(s.lineId))
      {
       string key="train-scene-"+s.scene+"-line-"+s.lineId;
       Check("reported source dialogue reached "+s.scene+":"+s.lineId,!Fast&&!smoke&&!sceneJumping,"pc="+s.pc);
       File.WriteAllText(Path.Combine(SmokeRoot,key+"-state.json"),JsonUtility.ToJson(s,true));
       var image=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(SmokeRoot,key+".png"),image.EncodeToPNG());Destroy(image);
       if(s.scene==325)
       {
        int first=s.lineId==530?36:s.lineId==593?39:11;
        int last=s.lineId==530?37:s.lineId==593?2:12;
        var plan=stage.CompositionRt.Plans.FirstOrDefault(p=>p.firstSlot==first&&p.lastSlot==last);
        int characterSlot=s.lineId==530?38:last;
        Check("transparent crop group uses complete RT renderer without fallback "+s.lineId,plan!=null&&stage.CompositionRt.ActiveGroupCount>0&&plan.members.All(m=>stage.View(m.slot)!=null&&!stage.View(m.slot).gameObject.activeSelf),"group="+first+"->"+last);
        Check("alpha-zero character texels preserve underlying background "+s.lineId,CheckTrainTransparentPixels(s,first,characterSlot,out string alphaDetail),alphaDetail);
       }
      }
      if(s.scene==325&&s.lineId==616){completed=true;break;}
      Advance();waitingFrames=0;
     }
     else if(!busy&&s.awaitingChoice)
     {
      if(s.scene==300)
      {
       for(int i=0;i<180&&!nativeChoice.Ready;i++)yield return null;
       Check("reported train choice reached through normal Run",nativeChoice.Ready&&s.choices.Count==3,"pc="+s.pc);
       File.WriteAllText(Path.Combine(SmokeRoot,"train-choice-state.json"),JsonUtility.ToJson(s,true));
       var image=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(SmokeRoot,"train-choice.png"),image.EncodeToPNG());Destroy(image);
       HandlePcInput(new PcInput{down=true});HandlePcInput(new PcInput{down=true});HandlePcInput(new PcInput{down=true});
       Check("third original choice selected",nativeChoice.selection==2);
       HandlePcInput(new PcInput{enter=true});
       for(int i=0;i<180&&machine.State.awaitingChoice;i++)yield return null;
       Check("third original choice resumes source branch",!machine.State.awaitingChoice);
       continue;
      }
      machine.Choose(0);choiceRoot.gameObject.SetActive(false);execution=StartCoroutine(Run());
     }
    }
    Check("reported segment completed "+entry,completed,machine==null?"machine null":"scene="+machine.State.scene+" pc="+machine.State.pc+" line="+machine.State.lineId);
    StopExecution();StopAudio();
   }
   foreach(int id in targetLines)Check("reported dialogue captured "+id,observed.Contains(id));
   report.passed=report.checks.All(c=>c.passed);
   File.WriteAllText(Path.Combine(SmokeRoot,"train-regression-audit-"+Screen.width+"x"+Screen.height+".json"),JsonUtility.ToJson(report,true));
   Application.Quit(report.passed?0:1);
  }
 }
}
