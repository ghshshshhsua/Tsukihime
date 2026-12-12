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
  [Serializable] sealed class PrologueVisualSample {public int step,scene,line;public string text,image,partialImage;public RuntimeState state;public int characters,glyphQuads;public float[] glyphAlpha;public string font;}
  [Serializable] sealed class PrologueVisualReport {public string method="Production stage, font, reveal and Canvas from source-script snapshots; selected dialogue dwell 60 ticks, not console frame identity";public bool passed,isolatedSaveDataChecked;public List<AuditCheck> checks=new List<AuditCheck>();public List<PrologueVisualSample> samples=new List<PrologueVisualSample>();}
  void CheckPrologueGlyphs(PrologueVisualReport report,int dialogue,string phase)
  {
   var mesh=body.canvasRenderer.GetMesh();bool shadow=bodyShadow!=null&&bodyShadow.enabled;int stride=shadow?6:4;var bodyColors=mesh.colors32.Skip(shadow?mesh.vertexCount/2:0).ToArray();int quadIndex=0,mismatches=0,emptyMasks=0,packedReservations=0;var native=body as NativeBodyText;var atlas=native?.SourceAtlas;
   for(int character=0;character<body.text.Length;character++)
   {
    if(body.text[character]=='\n'||body.text[character]=='\r')continue;
    if((quadIndex+1)*stride>bodyColors.Length){mismatches++;break;}
    // Original SDK spaces have an empty bitmap. Packed dashes retain all
    // source positions, but only the first source in a run owns an ink quad.
    // These reservations must stay transparent even after complete reveal.
    bool reservation=native!=null&&native.FlowQualified&&character>0&&NativePackedText.IsDash(body.text[character])&&NativePackedText.IsDash(body.text[character-1]);
    char glyph=native!=null?native.GlyphCharacter(character):body.text[character];
    bool empty=atlas!=null&&atlas.TryGlyph(glyph,out var original)&&(original.width==0||original.height==0);
    if(empty)emptyMasks++;if(reservation)packedReservations++;
    float expected=empty||reservation?0:ruby.CharacterAlpha(character);bool mismatch=false;
    for(int vertex=0;vertex<stride;vertex++)
    {
     var color=bodyColors[quadIndex*stride+vertex];if(Mathf.Abs(color.a/255f-expected)>1.01f/255||color.r!=255||color.g!=255||color.b!=255)mismatch=true;
    }
    if(mismatch)mismatches++;quadIndex++;
   }
   report.checks.Add(new AuditCheck{name="Prologue body glyph colors follow source indices "+dialogue+" "+phase,passed=mismatches==0&&quadIndex*stride==bodyColors.Length,detail="glyphs="+quadIndex+" emptyMasks="+emptyMasks+" packedReservations="+packedReservations+" mismatches="+mismatches});
  }
  IEnumerator PrologueRegression()
  {
   pcInputAuditRunning=uiAuditManual=nativeGlobalFadeManual=true;smoke=true;StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=true;
   var report=new PrologueVisualReport{isolatedSaveDataChecked=SaveRoot!=Application.persistentDataPath};if(!report.isolatedSaveDataChecked)throw new InvalidOperationException("Isolated saves required");
   var oldScene=new RuntimeState();oldScene.layers.Add(new Layer{slot=11,asset="WHITE",priority=110});stage.BeginTransition(oldScene,0);stage.BeginTransition(new RuntimeState(),0);var cleared=stage.CompositePixel(960,540);report.checks.Add(new AuditCheck{name="Removed native layers leave black stage immediately",passed=cleared.r<.01f&&cleared.g<.01f&&cleared.b<.01f,detail=cleared.ToString()});
   var selected=new HashSet<int>{0,1,2,3,10,20,30,50,70,90,110,130,200,300,350,390};var trace=new StoryMachine(chapter,chapter.nativeSceneIds?110:239);int dialogue=0;
   var args=Environment.GetCommandLineArgs();
   bool artAudit=args.Contains("--moonlit-enable-artcnn");
   var artLines=new HashSet<int>{279,332};
   void TickSnapshot(int frames){trace.Tick(frames);for(int f=0;f<frames;f++){trace.TickNativeStraDisplay(1);NativeGlobalFade.Tick(trace.State.globalFade);}}
   for(int budget=0;budget<40000&&trace.State.scene<300&&!trace.State.ended;budget++)
   {
    var ev=trace.Step();if(ev.kind==EventKind.Dialogue)
    {
     if(selected.Contains(dialogue)||(artAudit&&artLines.Contains(trace.State.lineId)))
     {
      machine=new StoryMachine(chapter,chapter.nativeSceneIds?110:239);machine.Restore(JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(trace.State)));stage.BeginTransition(machine.State,0);menuOpen=false;RenderText();CompleteTextReveal();menuOpen=true;yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
      if(artAudit&&artLines.Contains(trace.State.lineId))
      {
       string asset=trace.State.lineId==279?"BOY_A_00_00_N00":"IMG1512";
       yield return CheckArtCnnStage(report,asset);
      }
      CheckPrologueGlyphs(report,dialogue,"complete");
      var capture=CaptureProductionCanvas();string name="prologue-review-"+dialogue.ToString("D3")+".png";File.WriteAllBytes(Path.Combine(SmokeRoot,name),capture.EncodeToPNG());Destroy(capture);
      report.samples.Add(new PrologueVisualSample{step=dialogue,scene=machine.State.scene,line=machine.State.lineId,text=machine.PageText(),image=name,state=machine.State,characters=body.text.Length,glyphQuads=body.cachedTextGenerator.verts.Count/4,glyphAlpha=body.canvasRenderer.GetMesh().colors32.Skip(bodyShadow!=null&&bodyShadow.enabled?body.canvasRenderer.GetMesh().vertexCount/2:0).Where((c,i)=>i%(bodyShadow!=null&&bodyShadow.enabled?6:4)==0).Select(c=>c.a/255f).ToArray(),font=body.font.name});
      var reveal=body.GetComponent<NativeTextReveal>();ruby.Reveal(Mathf.Lerp(reveal.Prefix,body.text.Length,.5f),1.5f);yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
      CheckPrologueGlyphs(report,dialogue,"partial");capture=CaptureProductionCanvas();name="prologue-partial-"+dialogue.ToString("D3")+".png";File.WriteAllBytes(Path.Combine(SmokeRoot,name),capture.EncodeToPNG());Destroy(capture);report.samples[report.samples.Count-1].partialImage=name;
     }
     dialogue++;TickSnapshot(60);trace.Advance();
    }
    else if(ev.kind==EventKind.Choices)trace.Choose(0);
    else if(ev.kind==EventKind.Wait||ev.kind==EventKind.Stage&&ev.seconds>0)TickSnapshot(Math.Max(1,(int)Math.Ceiling(ev.seconds*60)));
   }
   report.checks.Add(new AuditCheck{name="Native NEW GAME110 reaches Day01 through all394 prologue dialogue events",passed=trace.State.scene==300&&!trace.State.ended&&dialogue==394,detail="scene="+trace.State.scene+" dialogue="+dialogue});
   report.checks.Add(new AuditCheck{name="Selected prologue paragraphs are captured",passed=selected.All(step=>report.samples.Any(sample=>sample.step==step))&&(!artAudit||artLines.All(line=>report.samples.Any(sample=>sample.line==line))),detail="samples="+report.samples.Count});
   if(artAudit)
   {
    var art=resources.Info("BOY_A_00_00_N00");
    var state=new RuntimeState();
    var face=new Layer{slot=11,asset=art.key,priority=110,centerX=art.centerX,centerY=art.centerY,x=240,y=136,uniformScale=6};
    state.layers.Add(face);
    machine=new StoryMachine(chapter,chapter.nativeSceneIds?110:239);
    stage.Sync(state);
    var rect=stage.View(face.slot).rectTransform;
    var geometry=(rect.anchoredPosition,rect.rect.size,rect.pivot,rect.localScale,rect.localRotation);
    yield return CheckArtCnnLayer(report,face);
    face.asset="BOY_A_00_00_N01";
    stage.Sync(state);
    bool stableBeforeInference=geometry==(rect.anchoredPosition,rect.rect.size,rect.pivot,rect.localScale,rect.localRotation);
    yield return CheckArtCnnLayer(report,face);
    report.checks.Add(new AuditCheck{name="Magnified expression preserves the same sprite transform before and after inference",
     passed=resources.UsesFaceComposition(face.asset)&&stableBeforeInference&&rect==stage.View(face.slot).rectTransform&&
     geometry==(rect.anchoredPosition,rect.rect.size,rect.pivot,rect.localScale,rect.localRotation)});
   }
   string snapshot=args.FirstOrDefault(arg=>arg.StartsWith("--moonlit-artcnn-story-snapshot=",StringComparison.Ordinal));
   if(artAudit&&snapshot!=null)
   {
    const string assetOption="--moonlit-artcnn-story-asset=";
    string asset=args.Single(arg=>arg.StartsWith(assetOption,StringComparison.Ordinal)).Substring(assetOption.Length);
    var state=JsonUtility.FromJson<RuntimeState>(File.ReadAllText(snapshot.Substring(snapshot.IndexOf('=')+1)));
    machine=new StoryMachine(chapter,state.scene);machine.Restore(state);stage.BeginTransition(machine.State,0);
    yield return CheckArtCnnStage(report,asset);
   }
   report.passed=report.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"prologue-visual-review.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }

  IEnumerator CheckArtCnnStage(PrologueVisualReport report,string asset)
  {
   yield return CheckArtCnnLayer(report,machine.State.visibleLayers.First(l=>l.asset==asset));
  }

  IEnumerator CheckArtCnnLayer(PrologueVisualReport report,Layer layer)
  {
   string asset=layer.asset;
   int original=resources.Info(asset).width;
   float deadline=Time.realtimeSinceStartup+35;
   Texture texture=stage.View(layer.slot)?.texture;
   while(texture!=null&&texture.width==original&&stage.ArtCnnAvailable&&Time.realtimeSinceStartup<deadline)
   {
    yield return null;
    texture=stage.View(layer.slot)?.texture;
   }
   report.checks.Add(new AuditCheck{name="ArtCNN exact asset selected "+asset,passed=texture!=null&&texture.width>original,
    detail="scene="+machine.State.scene+" source="+original+" texture="+texture?.width+" completed="+stage.ArtCnnCompleted});
   var material=stage.View(layer.slot)?.material;
   report.checks.Add(new AuditCheck{name="Original texture controls ArtCNN silhouette "+asset,
    passed=material!=null&&material.GetFloat(StageRenderer.ArtworkUseCoverage)==1&&
    material.GetTexture(StageRenderer.ArtworkSource)==resources.Image(asset)});
  }
 }
}
