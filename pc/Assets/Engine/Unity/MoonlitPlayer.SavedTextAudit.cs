using System;
using System.Collections;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  IEnumerator SavedTextAudit()
  {
   var report=new FullStoryHostReport{isolatedSaveDataChecked=Path.GetFullPath(SaveRoot)==Path.Combine(Path.GetFullPath(SmokeRoot),"temporary-save-data")&&SaveRoot!=LegacyFullStorySaveRoot,method="Legacy temporary source-generated snapshot through production LoadFrom/Rebuild/SaveTo; Unity JSON and slot-store round trips for multilingual paragraph provenance. No user saves or arbitrary legacy-history reconstruction."};
   if(!report.isolatedSaveDataChecked)throw new InvalidOperationException("Saved text audit requires isolated saves");
   void Check(string name,bool passed,string detail=""){report.checks.Add(new AuditCheck{name=name,passed=passed,detail=detail});Debug.Log("SAVED TEXT "+name+" "+passed+" "+detail);}
   Check("isolated save directory",true);
   string fixture=Environment.GetCommandLineArgs().First(a=>a.StartsWith("--moonlit-save-text-fixture=")).Substring("--moonlit-save-text-fixture=".Length);
   string raw=File.ReadAllText(fixture);Check("fixture uses actual old schema",!raw.Contains("pageMessageSources")&&raw.Contains("$043537^$043538"));
   Directory.CreateDirectory(SaveRoot);string legacyPath=Path.Combine(SaveRoot,"legacy-text.json");File.WriteAllText(legacyPath,raw);
   pcInputAuditRunning=true;smoke=nativeSkip=auto=sceneJumping=false;StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();
   string expected="像这种世界的规则？　之类的？\n还是别轻易打破比较好吧？";
   LoadFrom(legacyPath);float deadline=Time.realtimeSinceStartup+30;while(busy&&Time.realtimeSinceStartup<deadline)yield return null;
   yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
   Check("production load preserves scene and PC",machine!=null&&!busy&&machine.State.scene==1017&&machine.State.pc==643);
   Check("legacy displayed paragraph uses corrected translation",body.text==expected,body.text);
   var native=(NativeBodyText)body;Check("loaded paragraph uses qualified source font and layout",native.FlowQualified&&native.SourceAtlas!=null,native.FlowUnsupportedReason);
   var reading=body.GetComponentsInChildren<NativeRubyLabel>().SingleOrDefault(t=>t.text=="rule");
   int vertices=reading!=null?reading.canvasRenderer.GetMesh()?.vertexCount??0:0;
   Check("corrected reading has visible glyph mesh",reading!=null&&vertices>=16,"vertices="+vertices);
   var image=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(SmokeRoot,"save-text-corrected.png"),image.EncodeToPNG());Destroy(image);
   string roundtrip=Path.Combine(SaveRoot,"roundtrip-text.json");SaveTo(roundtrip);
   var slot=NativeSaveSlotStore.Read(roundtrip,1);
   Check("production save retains exact current raw provenance",slot.state!=null&&slot.state.pageMessageSources.Last().known&&slot.state.pageMessageSources.Last().tokens=="$043537^$043538");
   Check("new save caption reflects repaired text",slot.preview!=null&&slot.preview.caption==expected,slot.preview?.caption);
   LoadFrom(roundtrip);deadline=Time.realtimeSinceStartup+30;while(busy&&Time.realtimeSinceStartup<deadline)yield return null;
   yield return new WaitForEndOfFrame();Check("second production load retains corrected visible paragraph",!busy&&body.text==expected);
   var oldCaptionState=JsonUtility.FromJson<RuntimeState>(raw);
   NativeSaveSlotStore.Write(SlotPath(1),oldCaptionState,null,"像这种世界的规则|rule>？　之类的？\n还是别轻易打破比较好吧？");
   OpenNativeSaveBrowser(true);yield return new WaitForEndOfFrame();
   var caption=saveDetails.GetComponentsInChildren<Text>().Single(t=>t.name=="Original saved dialogue");
   Check("save browser refreshes legacy cached caption from exact source",caption.text==expected,caption.text);
   var invalid=JsonUtility.FromJson<RuntimeState>(raw);invalid.contentHash="unrelated-script";
   Check("save browser preserves unrelated script caption",SaveBrowserCaption(new NativeSaveSlot{state=invalid,preview=new NativeSavePreview{caption="cached caption"}})=="cached caption");
   var emptyCaption=JsonUtility.FromJson<RuntimeState>(raw);emptyCaption.pageLines=new System.Collections.Generic.List<int>{-1};emptyCaption.nativeMessageTokens="";
   emptyCaption.pageMessageSources=new System.Collections.Generic.List<NativeMessageSource>{new NativeMessageSource{known=true,tokens=""}};
   Check("save browser preserves an intentionally empty known caption",SaveBrowserCaption(new NativeSaveSlot{state=emptyCaption,preview=new NativeSavePreview{caption="stale caption"}})=="");
   emptyCaption.pageMessageSources[0]=new NativeMessageSource{known=true,tokens="$99999999"};
   Check("save browser keeps cached caption for unresolved source",SaveBrowserCaption(new NativeSaveSlot{state=emptyCaption,preview=new NativeSavePreview{caption="cached caption"}})=="cached caption");
   emptyCaption.pageMessageSources[0]=default;emptyCaption.nativeMessageTokens="$043537^$043538";
   Check("save browser respects explicit unknown source provenance",SaveBrowserCaption(new NativeSaveSlot{state=emptyCaption,preview=new NativeSavePreview{caption="cached caption"}})=="cached caption");
   CloseAuxiliary();menuOpen=false;menu.gameObject.SetActive(false);
   Command C(string op,params string[] args)=>new Command{op=op,args=args,source=op};
   Chapter Pack(string language)=>new Chapter{format=1,entryScene=1,media=Array.Empty<Media>(),lines=new[]{new Line{id=1,ja=language+" first"},new Line{id=2,ja=language+" second"}},scenes=new[]{new Scene{id=1,name="saved-text",sha256="unchanged-script",commands=new[]{C("ZZ","START"),C("ZM","$1"),C("ZM","$2"),C("MSAD","^$1"),C("ZM",""),C("END_")}}}};
   void Next(StoryMachine vm){for(int i=0;i<20;i++){if(vm.Step().kind==EventKind.Dialogue)return;}throw new InvalidOperationException("No fixture message");}
   var before=Pack("old");var after=Pack("new");var original=new StoryMachine(before);Next(original);original.Advance();Next(original);original.Advance();Next(original);
   string testPath=Path.Combine(SaveRoot,"paragraph-serialization.json");NativeSaveSlotStore.Write(testPath,original.State,null,"");
   var restored=new StoryMachine(after);restored.Restore(NativeSaveSlotStore.Read(testPath,1).state);
   Check("Unity slot roundtrip refreshes earlier and appended paragraphs",restored.PageText()=="new first\nnew second^new first",restored.PageText());
   var legacy=JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(original.State));legacy.pageMessageSources.Clear();var migrated=new StoryMachine(after);migrated.Restore(legacy);
   NativeSaveSlotStore.Write(testPath,migrated.State,null,"");var migratedAgain=new StoryMachine(after);migratedAgain.Restore(NativeSaveSlotStore.Read(testPath,1).state);
   Check("Unity slot roundtrip preserves unknown legacy history",migratedAgain.MessageAt(0)=="old first"&&!migratedAgain.State.pageMessageSources[0].known);
   Check("Unity slot roundtrip refreshes known legacy current paragraph",migratedAgain.MessageAt(1)=="new second^new first");
   var ancient=JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(original.State));ancient.pageMessageSources.Clear();ancient.pageTextOverrides.Clear();ancient.nativeMessageTokens="";
   var ancientVm=new StoryMachine(after);ancientVm.Restore(ancient);
   Check("pre-append legacy reconstruction does not claim exact source",ancientVm.State.pageMessageSources.All(s=>!s.known)&&ancientVm.PageText()=="new first\nnew second");
   NativeSaveSlotStore.Write(testPath,ancientVm.State,null,"");var ancientAgain=new StoryMachine(after);ancientAgain.Restore(NativeSaveSlotStore.Read(testPath,1).state);
   Check("Unity preserves reconstructed legacy source as unknown",ancientAgain.State.pageMessageSources.All(s=>!s.known)&&ancientAgain.PageText()=="new first\nnew second");
   restored.Advance();Next(restored);NativeSaveSlotStore.Write(testPath,restored.State,null,"");var empty=new StoryMachine(after);empty.Restore(NativeSaveSlotStore.Read(testPath,1).state);
   Check("Unity slot roundtrip distinguishes known empty literal",empty.State.pageMessageSources.Last().known&&empty.MessageAt(empty.State.pageLines.Count-1)=="");
   StopExecution();StopAudio();report.passed=report.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"saved-text-audit.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}
