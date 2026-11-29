using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class ChineseModExpected
  {
   public string baseChapterSha256,translatedChapterSha256,noticeSha256;
   public int lines,scenes,translatedRows,preparedParagraphs; public int[] rubyLineIds;
   public bool commandsUnchanged,resourceTableUnchanged;
  }
  [Serializable] sealed class ChineseModDialogue
  {
   public int scene,line;public string sceneName,text;public int meshVertices;public bool qualifiedAtlas;
  }
  [Serializable] sealed class ChineseModReport
  {
   public bool passed,enabled,isolatedSaveDataChecked;public int width,height,lines,scenes,translatedRows,uniqueCodepoints;
   public string chapterSha256,noticeSha256,language;public string[] mods,fontNames,missingCodepoints,missingGlyphLogs;
   public string method="Real encrypted product resources, verified cmap union, normal Run scene entries, and original SELR choice controls. Background production-canvas captures; not a complete route playthrough or frame-by-frame console comparison.";
   public List<AuditCheck> checks=new List<AuditCheck>();public List<ChineseModDialogue> dialogues=new List<ChineseModDialogue>();
  }
  static string ChineseModSha(byte[] bytes)
  {using(var hash=ResourcePackCryptography.CreateHash(false))return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
  IEnumerator ChineseModCapture(string name)
  {
   yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
   var image=CaptureProductionCanvas();try{File.WriteAllBytes(Path.Combine(SmokeRoot,name+".png"),image.EncodeToPNG());}finally{Destroy(image);}
  }
  IEnumerator ChineseModAudit()
  {
   Directory.CreateDirectory(SmokeRoot);var args=Environment.GetCommandLineArgs();bool enabled=!args.Contains("--moonlit-disable-mods");
   string expectedPath=args.FirstOrDefault(a=>a.StartsWith("--moonlit-mod-expected="))?.Substring("--moonlit-mod-expected=".Length);
   if(string.IsNullOrEmpty(expectedPath)||!Path.IsPathRooted(expectedPath))throw new InvalidOperationException("Mod audit requires an absolute --moonlit-mod-expected JSON path");
   var expected=JsonUtility.FromJson<ChineseModExpected>(File.ReadAllText(expectedPath));if(expected==null)throw new InvalidDataException("Missing Chinese Mod expected metadata");
   var report=new ChineseModReport{enabled=enabled,width=Screen.width,height=Screen.height,lines=chapter.lines.Length,scenes=chapter.scenes.Length,translatedRows=expected.translatedRows,language=GameFiles.ActiveModLanguage,mods=GameFiles.MountedModIds,isolatedSaveDataChecked=Path.GetFullPath(SaveRoot)==Path.Combine(Path.GetFullPath(SmokeRoot),"temporary-save-data")&&SaveRoot!=LegacyFullStorySaveRoot};
   void Check(string name,bool passed,string detail=""){report.checks.Add(new AuditCheck{name=name,passed=passed,detail=detail});Debug.Log("CHINESE_MOD_AUDIT "+name+" "+passed+" "+detail);}
   var glyphLogs=new List<string>();Application.LogCallback logger=(message,trace,type)=>{if(message.Contains("No original source font glyph")||message.Contains("font atlas has no qualified glyph")||message.Contains("fallback has no UV-matched source-font baseline"))glyphLogs.Add(message);};
   Application.logMessageReceived+=logger;
   try
   {
    pcInputAuditRunning=uiAuditManual=choiceAuditManual=true;
    Check("isolated temporary saves",report.isolatedSaveDataChecked,SaveRoot);
    Check("expected offline structure checks",expected.commandsUnchanged&&expected.resourceTableUnchanged&&expected.translatedRows>0);
    Check("full chapter counts",chapter.lines.Length==expected.lines&&chapter.scenes.Length==expected.scenes,chapter.lines.Length+" lines / "+chapter.scenes.Length+" scenes");
    report.chapterSha256=ChineseModSha(GameFiles.ReadAllBytes(Path.Combine(ContentRoot,"chapter.json")));
    report.noticeSha256=ChineseModSha(GameFiles.ReadAllBytes(Path.Combine(Application.streamingAssetsPath,"PortUI","StartupNotice.png")));
    Check("selected chapter plaintext SHA256",report.chapterSha256==(enabled?expected.translatedChapterSha256:expected.baseChapterSha256),report.chapterSha256);
    Check("corrected QQ notice SHA256",report.noticeSha256==expected.noticeSha256,report.noticeSha256);
    Check("mounted Mod mode",enabled?GameFiles.MountedModCount==1&&GameFiles.ActiveModLanguage=="zh-Hans":GameFiles.MountedModCount==0&&GameFiles.ActiveModLanguage=="ja",string.Join(",",report.mods)+" / "+report.language);
    Check("matching native prepared paragraph table",enabled?NativePreparedParagraphs.Count==expected.preparedParagraphs:NativePreparedParagraphs.Count==0,"entries="+NativePreparedParagraphs.Count);
    var manifest=JsonUtility.FromJson<OriginalUiManifest>(GameFiles.ReadAllText(Path.Combine(Application.streamingAssetsPath,"OriginalUI","manifest.json")));
    string[] roles={"story","system","caption"};report.fontNames=roles.Select(r=>originalUi.Font(r).name).ToArray();
    Check("font asset source matches enabled mode",roles.All(role=>manifest.fonts.Any(f=>f.role==role&&f.locale=="ja"&&(enabled?!string.IsNullOrEmpty(f.bundle)&&!string.IsNullOrEmpty(f.assetName):string.IsNullOrEmpty(f.bundle)))),string.Join(",",report.fontNames));
    var codepoints=new HashSet<int>();
    foreach(var line in chapter.lines)for(int i=0;i<(line.ja??"").Length;i++)
    {
     char c=line.ja[i];if(char.IsControl(c)||char.IsWhiteSpace(c))continue;
     if(char.IsHighSurrogate(c)&&i+1<line.ja.Length&&char.IsLowSurrogate(line.ja[i+1])){codepoints.Add(char.ConvertToUtf32(c,line.ja[++i]));continue;}
     codepoints.Add(c);
    }
    report.uniqueCodepoints=codepoints.Count;
    report.missingCodepoints=codepoints.Where(c=>!roles.Any(role=>originalUi.SourceHasCharacter(role,c))).OrderBy(c=>c).Select(c=>"U+"+c.ToString("X4")).ToArray();
    Check("source font cmap union covers every chapter character",report.missingCodepoints.Length==0,"codepoints="+report.uniqueCodepoints+" missing="+string.Join(",",report.missingCodepoints));
    ShowTitle();float deadline=Time.realtimeSinceStartup+20;while(!TitlePresentationReady&&Time.realtimeSinceStartup<deadline)yield return null;
    Check("title movie preparation",titleVideo!=null&&titleVideo.isPrepared&&TitlePresentationReady);
    titleProgress=titleLogo=1;TickTitlePresentation(0);yield return ChineseModCapture(enabled?"chs-title":"japanese-title");
    if(enabled)
    {
     OpenConfig();TickConfigPresentation(43);yield return null;
     Check("translated settings page opens",auxiliaryPage=="config"&&configContent!=null&&configOpacity.alpha==1);
     yield return ChineseModCapture("chs-settings");CloseConfig();TickConfigPresentation(43);
    }
    StopTitleMovie();
    // Normal Run entries must tick their actual UI/choice presentation. In
    // particular, Day 02 enters SELA before its first movie or body line.
    uiAuditManual=choiceAuditManual=false;
    var firstDay=chapter.scenes.FirstOrDefault(s=>s.id==chapter.firstDayScene&&s.commands.Any(c=>c.op=="ZM"));
    var prologue=chapter.scenes.FirstOrDefault(s=>s.name=="00_00"&&s.commands.Any(c=>c.op=="ZM"));
    var secondDay=chapter.scenes.Where(s=>s.name.StartsWith("02_00_")&&s.commands.Any(c=>c.op=="ZM")).OrderBy(s=>s.id).FirstOrDefault();
    var entries=enabled?new[]{prologue,firstDay,secondDay}:new[]{firstDay};
    Check("ordinary Run sample entries exist",entries.All(s=>s!=null),string.Join(",",entries.Where(s=>s!=null).Select(s=>s.id+":"+s.name)));
    foreach(var entry in entries.Where(s=>s!=null))
    {
     StopExecution();StopAudio();CloseAuxiliary();titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=backlog=false;
     NewGame(entry.id);deadline=Time.realtimeSinceStartup+180;int count=0,lastLine=-1,target=enabled?3:1;
     while(Time.realtimeSinceStartup<deadline&&machine!=null&&!machine.State.ended&&count<target)
     {
      yield return null;
      if(!busy&&machine.State.awaitingChoice)
      {
       if(NativeSystemChoiceOpen){if(nativeSystemChoicePhase==3){HandlePcInput(new PcInput{navRight=true});HandlePcInput(new PcInput{enter=true});}}
       else if(nativeChoice!=null&&nativeChoice.Ready){HandlePcInput(new PcInput{down=true});HandlePcInput(new PcInput{enter=true});}
      }
      else if(!busy&&machine.State.awaitingLine&&machine.State.lineId!=lastLine)
      {
       lastLine=machine.State.lineId;count++;CompleteTextReveal();for(int frame=0;frame<5;frame++)yield return null;
       Canvas.ForceUpdateCanvases();var native=body as NativeBodyText;var mesh=body.canvasRenderer.GetMesh();
       bool visible=body.gameObject.activeInHierarchy&&!menuOpen&&!backlog&&!auxiliaryRoot.gameObject.activeSelf&&body.text.Length>0&&mesh!=null&&mesh.vertexCount>0&&mesh.colors32.Any(c=>c.a>0);
       bool finite=mesh!=null&&mesh.vertices.All(p=>!float.IsNaN(p.x)&&!float.IsNaN(p.y)&&!float.IsInfinity(p.x)&&!float.IsInfinity(p.y));
       Check("rendered body "+entry.id+" / "+lastLine,visible&&finite,"vertices="+(mesh?.vertexCount??0)+" text="+body.text);
       report.dialogues.Add(new ChineseModDialogue{scene=machine.State.scene,sceneName=entry.name,line=lastLine,text=machine.PageText(),meshVertices=mesh?.vertexCount??0,qualifiedAtlas=native!=null&&native.SourceAtlas!=null});
       if(enabled)Check("qualified translated body layout and atlas "+entry.id+" / "+lastLine,native!=null&&native.FlowQualified&&native.SourceAtlas!=null,native?.FlowUnsupportedReason??"");
       if(count==1)yield return ChineseModCapture((enabled?"chs-":"japanese-")+"scene-"+entry.id+"-line-"+lastLine);
       if(count<target)Advance();
      }
     }
     Check("normal Run dialogue sample "+entry.id,count>=target,"scene="+machine?.State.scene+" pc="+machine?.State.pc+" sampled="+count);
     Check("no scene runtime diagnostics "+entry.id,machine!=null&&machine.State.diagnostics.Count==0,machine==null?"missing VM":string.Join(";",machine.State.diagnostics));
    }
    if(enabled)
    {
     uiAuditManual=choiceAuditManual=true;
     StopExecution();StopAudio();CloseAuxiliary();titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=backlog=false;SetTextHidden(false);ruby.SetText("");
     var originalChoices=firstDay.commands.Where(c=>c.op=="SELR").Take(3).ToArray();
     Check("original SELR references available",originalChoices.Length>=2&&originalChoices.All(c=>c.args.Length>1&&c.args[1].StartsWith("$")));
     var commands=new List<Command>{new Command{op="ZZ",args=new[]{"START"}}};
     for(int i=0;i<originalChoices.Length;i++)commands.Add(new Command{op="SELR",args=new[]{i.ToString(),originalChoices[i].args[1]}});
     commands.Add(new Command{op="SELD",args=new[]{"_D000","-1"}});
     var fixture=new Chapter{format=1,entryScene=1,lines=chapter.lines,media=chapter.media,scenes=new[]{new Scene{id=1,name="Chinese original SELR resource fixture",commands=commands.ToArray()}}};
     machine=new StoryMachine(fixture);for(int steps=0;steps<20&&!machine.State.awaitingChoice;steps++)machine.Step();
     Check("SELR resolves translated table by original line id",machine.State.awaitingChoice&&machine.State.choices.Count==originalChoices.Length&&machine.State.choices.All(c=>c.lineId>=0&&c.text==NativeMessageTokens.Expand("$"+c.lineId,machine.Text)),string.Join(" / ",machine.State.choices.Select(c=>c.lineId+":"+c.text)));
     RenderChoices();for(int frame=0;frame<120&&!nativeChoice.Ready;frame++)TickNativeChoices(1);yield return null;Canvas.ForceUpdateCanvases();yield return new WaitForEndOfFrame();
     bool layout=nativeChoice.Ready&&choiceLabels.Count==originalChoices.Length;
     for(int i=0;i<choiceLabels.Count;i++)
     {
      var label=choiceLabels[i];var origin=choiceRoot.InverseTransformPoint(label.rectTransform.TransformPoint(Vector3.zero));var mesh=label.canvasRenderer.GetMesh();
      layout&=label.gameObject.activeInHierarchy&&Mathf.Abs(origin.x-264)<.01f&&Mathf.Abs(origin.y+(choiceTop+i*choiceLine)*ChoiceY)<.01f&&label.text==Plain(machine.State.choices[i].text)&&mesh!=null&&mesh.vertexCount>0&&label.SourceAtlas!=null;
     }
     Check("translated choices use original live controls and row positions",layout,"rows="+choiceLabels.Count+" top="+choiceTop+" line="+choiceLine);
     yield return ChineseModCapture("chs-story-choices");
     choiceRoot.gameObject.SetActive(false);
     foreach(int id in expected.rubyLineIds)
     {
      var source=chapter.lines.First(l=>l.id==id);ruby.SetText(source.ja);ruby.Reveal(float.PositiveInfinity,0);
      for(int frame=0;frame<4;frame++)yield return null;Canvas.ForceUpdateCanvases();
      var native=body as NativeBodyText;var labels=body.GetComponentsInChildren<NativeRubyLabel>().Where(l=>l.gameObject.activeInHierarchy).ToArray();
      Check("translated ASCII and packed ruby layout "+id,native!=null&&native.FlowQualified&&native.SourceAtlas!=null&&labels.Length>0&&labels.All(l=>l.SourceAtlas!=null&&l.canvasRenderer.GetMesh()!=null&&l.canvasRenderer.GetMesh().vertices.All(v=>!float.IsNaN(v.x)&&!float.IsInfinity(v.x))),native?.FlowUnsupportedReason??"");
      yield return ChineseModCapture("chs-ruby-"+id);
     }
    }
    Check("no missing glyph placeholders",canvas.GetComponentsInChildren<OriginalFontFallback>(true).All(f=>f.MissingCodepoints.Count==0));
    report.missingGlyphLogs=glyphLogs.ToArray();Check("no missing font or atlas fallback logs",glyphLogs.Count==0,string.Join(";",glyphLogs));
   }
   finally{Application.logMessageReceived-=logger;}
   StopExecution();StopAudio();report.passed=report.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"chinese-mod-audit.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}
