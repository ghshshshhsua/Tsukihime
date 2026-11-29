using System;
using System.Collections;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        IEnumerator SettingsAudit()
        {
            pcInputAuditRunning=uiAuditManual=true;
            audit=new AuditReport{width=Screen.width,height=Screen.height,isolatedSaveDataChecked=SaveRoot!=Application.persistentDataPath};
            StopTitleMovie();yield return null;if(!audit.isolatedSaveDataChecked)throw new InvalidOperationException("Settings audit requires isolated saves");galleryProgress=new GalleryProgress{progressFormat=2};StoreGalleryProgress();var defaults=(byte[])settings.values.Clone();
            if(titleMusic==null)titleMusic=gameObject.AddComponent<AudioSource>();
            PutSetting(4,68);ApplyNativeAudioSettings();AuditCheckResult("title volume without story machine",Mathf.Approximately(titleMusic.volume,.68f),titleMusic.volume.ToString());
            settings.values[100]=1;ApplyNativeAudioSettings();AuditCheckResult("title mute applies immediately",titleMusic.volume==0,titleMusic.volume.ToString());settings.values[100]=0;
            AuditCheckResult("native voice aliases",NativeVoiceActor("A12_00_01_0000_0")==1&&NativeVoiceActor("B90_00_00_0000_0")==0&&NativeVoiceActor("C80_00_00_0000_0")==18,"0x2360 and 0x29390");
            PutSetting(6,50);PutSetting(54,40);AuditCheckResult("global times actor volume",Mathf.Approximately(ActorVoiceVolume(1),.2f),ActorVoiceVolume(1).ToString());
            PutSetting(36,Setting(36)&~2);AuditCheckResult("actor mute bit",ActorVoiceVolume(1)==0,"actor 1 disabled");PutSetting(36,Setting(36)|2);
            settings.values[101]=1;AuditCheckResult("SE mute gain",NativeAudioVolume(0)==0,"offset 101");settings.values[101]=0;
            ObserveVoice("A12_00_01_0000_0");ObserveVoice("C80_00_00_0000_0");
            OpenConfig();TickConfigPresentation(43);SwitchConfigPage(1);for(int frame=0;frame<41;frame++)TickConfigPresentation(1);yield return null;
            AuditCheckResult("encountered actor rows only",configContent.Find("Original configuration coordinate origin/Original voice row 1")!=null&&configContent.Find("Original configuration coordinate origin/Original voice row 18")!=null&&configContent.Find("Original configuration coordinate origin/Original voice row 0")==null,"actors 1 and 18");
            AuditCheckResult("compressed actor scroll extent",Mathf.Approximately(configContent.sizeDelta.y,989),configContent.sizeDelta.ToString());
            var second=(RectTransform)nativeButtons[187].transform;AuditCheckResult("compressed final actor control",Mathf.Abs(-second.anchoredPosition.y-1002)<.05f,second.anchoredPosition.ToString());
            configScroll.verticalNormalizedPosition=0;Canvas.ForceUpdateCanvases();yield return CaptureFrame(Path.Combine(SmokeRoot,"settings-encountered-actors.png"));
            AuditCheckResult("effect test resolves native SE",nativeAudio.effectTests.Any(resources.Has),string.Join(",",nativeAudio.effectTests.Where(resources.Has)));
            yield return PlayNativeConfigTest(103);AuditCheckResult("actor test uses last heard sample and voice gain",configTestSource!=null&&configTestSource.clip!=null&&configTestSource.clip.name=="A12_00_01_0000_0"&&Mathf.Approximately(configTestSource.volume,.2f),configTestSource?.clip?.name??"missing");
            PutSetting(8,41);yield return PlayNativeConfigTest(85);AuditCheckResult("effect test uses effect master gain",configTestEffect&&Mathf.Approximately(configTestSource.volume,.41f),configTestSource.volume.ToString());
            PutSetting(10,12);yield return LoadSystemSound(1);AuditCheckResult("original system clip has independent gain",systemSounds.Any(a=>a!=null&&a.clip!=null&&a.clip.name=="SYS_SE:1"&&Mathf.Approximately(a.volume,.12f)),"SYS_SE:1 / 12 percent");settings.values[102]=1;ApplyNativeAudioSettings();AuditCheckResult("system mute updates active sources",systemSounds.Where(a=>a!=null).All(a=>a.volume==0),"offset 102");settings.values[102]=0;
            AuditCheckResult("all nine original system sounds imported",nativeAudio.systemSounds.Length==9&&nativeAudio.systemSounds.All(resources.Has),"native 0x710 / 0xacef0");
            PutSetting(4,37);StoreNativeSettings();PutSetting(4,1);LoadNativeSettings();AuditCheckResult("settings persisted",Setting(4)==37,Setting(4).ToString());
            SwitchConfigPage(0);TickConfigPresentation(41);PutSetting(28,2200);var delayRow=nativeUi.Data.pages[0].rows.First(r=>r.options.Any(o=>o.id==68));ChangeConfigOption(0,delayRow.options.First(o=>o.kind==5));AuditCheckResult("delay arrows use 50 ms",Setting(28)==2250,Setting(28).ToString());PutSetting(28,450);var nativeExamples=configContent.GetComponentsInChildren<NativeTextExample>();AuditCheckResult("settings examples use native page wait",nativeExamples.Length==2&&nativeExamples.All(e=>e.Wait()==450),"offset 28 / 450 ms");PutSetting(28,2250);
            CloseConfig();TickConfigPresentation(43);smoke=true;NewGame(300);float deadline=Time.realtimeSinceStartup+40;while(busy&&Time.realtimeSinceStartup<deadline)yield return null;smoke=false;
            AuditCheckResult("real opening ready",machine.State.awaitingLine&&!busy,machine.State.lineId.ToString());
            currentLineWasRead=false;PutSetting(14,10);settings.values[90]=0;RenderText();AuditCheckResult("unread speed starts incomplete",TextRevealing&&Mathf.Approximately(textRate,100),textVisible+"/"+body.text.Length);
            UpdateNativeUi();AuditCheckResult("advance marker waits for reveal",!pageIndicator.gameObject.activeSelf,"partial text hides marker");
            AuditCheckResult("reveal preserves full layout",body.text==Plain(machine.PageText()),body.text.Length.ToString());AuditCheckResult("future glyph alpha",ruby.CharacterAlpha(body.text.Length-1)==0,ruby.CharacterAlpha(body.text.Length-1).ToString());
            int line=machine.State.lineId;HandlePcInput(new PcInput{enter=true});AuditCheckResult("first input reveals without advancing",!TextRevealing&&machine.State.lineId==line,line.ToString());AuditCheckResult("completion marks read",galleryProgress.lines.Contains(line),line.ToString());
            currentLineWasRead=false;PutSetting(30,1);AuditCheckResult("read-only skip blocks unread",!CanSkipCurrentText,"offset 30");currentLineWasRead=true;AuditCheckResult("read-only skip allows read",CanSkipCurrentText,"read snapshot");currentLineWasRead=false;PutSetting(30,0);AuditCheckResult("all-text skip allows unread",CanSkipCurrentText,"offset 30");PutSetting(30,1);
            PutSetting(14,0);RenderText();AuditCheckResult("zero speed is instant",!TextRevealing,"offset 14");PutSetting(14,35);settings.values[90]=1;RenderText();AuditCheckResult("unread instant toggle",!TextRevealing,"offset 90");settings.values[90]=0;
            currentLineWasRead=true;PutSetting(16,15);RenderText();AuditCheckResult("separate read speed",Mathf.Approximately(textRate,1000f/15),textRate.ToString());settings.values[91]=1;RenderText();AuditCheckResult("read instant toggle",!TextRevealing,"offset 91");settings.values[91]=0;
            currentLineWasRead=false;settings.values[97]=1;RenderText();AuditCheckResult("fade off has no tail",body.GetComponent<NativeTextReveal>().Tail==0,"offset 97");settings.values[97]=0;BeginTextReveal();AuditCheckResult("fade on has native tail",body.GetComponent<NativeTextReveal>().Tail>0,body.GetComponent<NativeTextReveal>().Tail.ToString());currentLineWasRead=true;settings.values[97]=1;settings.values[98]=0;RenderText();AuditCheckResult("read text uses display fade setting",body.GetComponent<NativeTextReveal>().Tail==0,"offset 97 controls display, 98 is prior text removal");settings.values[97]=0;settings.values[98]=1;RenderText();AuditCheckResult("removal setting does not alter read reveal",body.GetComponent<NativeTextReveal>().Tail>0,"offset 98 must not control incoming text");settings.values[98]=0;CompleteTextReveal();
            var savedTextState=JsonUtility.ToJson(machine.State);var rubyFixture=chapter.lines.First(l=>l.ja.Contains("|")&&!l.ja.EndsWith("@k"));var newFixture=chapter.lines.First(l=>l.id!=rubyFixture.id&&!l.ja.Contains("|")&&Plain(l.ja).Length>8);
            currentLineWasRead=false;PutSetting(14,35);settings.values[90]=settings.values[97]=settings.values[98]=0;
            machine.State.pageLines.Clear();machine.State.pageTextOverrides.Clear();machine.State.pageMessageSources.Clear();machine.State.pageReadLineIds.Clear();machine.State.nativeMessageTokens="";machine.State.pageLines.Add(rubyFixture.id);machine.State.lineId=rubyFixture.id;RenderText();CompleteTextReveal();machine.State.pageLines.Add(newFixture.id);machine.State.lineId=newFixture.id;RenderText();
            int newestStart=Plain(machine.Text(rubyFixture.id)).Length+1;
            AuditCheckResult("old NVL message begins bright",Mathf.Approximately(ruby.CharacterAlpha(0),1),"native age zero");
            textHistory.Tick(.35f,true,false);float expectedOld=NativeTextTiming.HistoryAlpha(21,35);
            AuditCheckResult("old NVL message dims at native speed",Mathf.Abs(ruby.CharacterAlpha(0)-expectedOld)<.0001f,ruby.CharacterAlpha(0).ToString());
            AuditCheckResult("new NVL message still reveals separately",ruby.CharacterAlpha(newestStart)==0,"history alpha must not reveal future glyphs");
            SetTextHidden(true);float beforeHidden=ruby.CharacterAlpha(0);TickTextReveal();AuditCheckResult("hidden NVL pauses dimming",ruby.CharacterAlpha(0)==beforeHidden,"visibility guard");SetTextHidden(false);
            CompleteTextReveal(false);Canvas.ForceUpdateCanvases();yield return new WaitForEndOfFrame();
            var rubyViews=body.GetComponentsInChildren<UnityEngine.UI.Text>().Where(t=>t!=body&&t.name=="Ruby").ToArray();
            AuditCheckResult("ruby follows old message alpha",rubyViews.Length>0&&rubyViews.All(t=>Mathf.Abs(t.color.a-ruby.CharacterAlpha(0))<.0001f),rubyViews.Length+" ruby labels");
            var textMesh=body.canvasRenderer.GetMesh();var alphaMesh=textMesh!=null?textMesh.colors32:new Color32[0];
            // Original cache spaces have empty masks and deliberately zero-alpha
            // quads. Verify dimming on the first actual ink glyph, not indentation.
            int inkCharacter=Enumerable.Range(0,newestStart-1).First(i=>!char.IsWhiteSpace(body.text[i]));
            int inkQuad=body.text.Take(inkCharacter).Count(c=>c!='\r'&&c!='\n');
            int bodyVertex=(bodyShadow!=null&&bodyShadow.enabled?alphaMesh.Length/2+inkQuad*6:inkQuad*4);
            AuditCheckResult("old message dimming reaches body mesh",alphaMesh.Length>bodyVertex&&Mathf.Abs(alphaMesh[bodyVertex].a/255f-ruby.CharacterAlpha(inkCharacter))<.006f,alphaMesh.Length>bodyVertex?alphaMesh[bodyVertex].a+" body, source index "+inkCharacter:"no ink vertices");
            int priorShadowSetting=Setting(20);PutSetting(20,0);ApplyBodyWindow();body.SetVerticesDirty();Canvas.ForceUpdateCanvases();yield return new WaitForEndOfFrame();
            var shadowMesh=body.canvasRenderer.GetMesh();var shadowColors=shadowMesh!=null?shadowMesh.colors32:new Color32[0];
            int shadowVertex=inkQuad*6;
            AuditCheckResult("shadow inherits old message dimming",bodyShadow.enabled&&shadowColors.Length>shadowVertex&&Mathf.Abs(shadowColors[shadowVertex].a/255f-ruby.CharacterAlpha(inkCharacter)*bodyShadow.effectColor.a)<.006f,"original setting20=0 enables shadow; first actual ink glyph, reveal precedes shadow expansion");
            PutSetting(20,priorShadowSetting);ApplyBodyWindow();
            AuditCheckResult("new message stays bright after completion",Mathf.Approximately(ruby.CharacterAlpha(newestStart),1),"separate history and incoming alpha");
            yield return CaptureFrame(Path.Combine(SmokeRoot,"settings-native-old-text-dimming.png"));
            settings.values[98]=1;TickTextReveal();AuditCheckResult("98 immediately settles old message dimming",Mathf.Abs(ruby.CharacterAlpha(0)-100/255f)<.0001f,ruby.CharacterAlpha(0).ToString());settings.values[98]=0;
            machine.State.pageLines.Clear();machine.State.pageTextOverrides.Clear();machine.State.pageMessageSources.Clear();machine.State.pageLines.Add(newFixture.id);RenderText();AuditCheckResult("new page clears old message dimming",body.GetComponent<NativeTextReveal>().History.Alpha(0)==1,"fresh page");
            machine.Restore(JsonUtility.FromJson<RuntimeState>(savedTextState));RenderText();CompleteTextReveal();yield return AuditSaveConfigConfirmations();yield return AuditNativeSaveBrowser();yield return AuditNativeSaveDecorations();
            string reloadFixture=Path.Combine(SaveRoot,"scene-history-fixture.json");SaveTo(reloadFixture);sceneCheckpoints.Add(new RuntimeState{scene=-1,currentNode=-1});sceneJumping=true;LoadFrom(reloadFixture);while(busy)yield return null;AuditCheckResult("load replaces scene history and cancels jump",!sceneJumping&&sceneCheckpoints.Count==1&&sceneCheckpoints[0].scene==machine.State.scene,"fresh scene checkpoint");
            int node=machine.State.currentNode;bool wasComplete=galleryProgress.nodes.Contains(node);if(!wasComplete)galleryProgress.nodes.Add(node);PutSetting(94,1);ObserveSceneSkip(RuntimeEvent.Of(EventKind.Continue,new Command{op="RDST",args=new[]{node.ToString()}}));AuditCheckResult("RDST alone never starts automatic scene scan",!sceneJumping,"original automatic request is RDAS, not entered node");sceneJumping=true;ObserveSceneSkip(RuntimeEvent.Of(EventKind.Choices));AuditCheckResult("scene skip stops at choices",!sceneJumping,"choices require input");PutSetting(94,0);if(!wasComplete)galleryProgress.nodes.Remove(node);
            bool accepted=false;ConfirmNativeAction(232,()=>accepted=true);TickNativeConfirmation(25);yield return CaptureFrame(Path.Combine(SmokeRoot,"settings-native-confirmation.png"));HandlePcInput(new PcInput{escape=true});AuditCheckResult("confirmation cancel consumes navigation",!accepted&&!ConfirmationOpen&&!menuOpen,"Esc cancels");ConfirmNativeAction(232,()=>accepted=true);TickNativeConfirmation(25);HandlePcInput(new PcInput{enter=true});AuditCheckResult("confirmation enter invokes accepted action",accepted&&!ConfirmationOpen&&!menuOpen,"Enter after original fade");
            settings.values[96]=1;NextNativeScene();AuditCheckResult("next scene respects confirmation setting",ConfirmationOpen&&!sceneJumping,"offset 96");CloseNativeConfirmation(false);
            if(!channels.TryGetValue(-1,out var voice)){voice=gameObject.AddComponent<AudioSource>();channels[-1]=voice;}voice.clip=AudioClip.Create("isolated voice fixture",48000,1,48000,false);voice.Play();PutSetting(46,1);Advance();AuditCheckResult("advance stops real voice source",!voice.isPlaying,"offset 46");StopExecution();StopAudio();
            var originalChapter=chapter;
            Command Nav(string op,params string[] args)=>new Command{op=op,args=args};
            chapter=new Chapter{format=1,entryScene=1,media=originalChapter.media,lines=new[]{new Line{id=1,ja="First scene"},new Line{id=2,ja="Skipped line"},new Line{id=3,ja="Second scene"}},scenes=new[]{new Scene{id=1,name="Isolated navigation",sha256="navigation-fixture",commands=new[]{Nav("ZZ","START"),Nav("WKST","F110","eq","1"),Nav("RDST","1"),Nav("ZM","$1"),Nav("ZM","$2"),Nav("WKST","F110","eq","2"),Nav("RDST","2"),Nav("ZM","$3")}}}};
            smoke=true;NewGame(1);while(busy)yield return null;smoke=false;settings.values[96]=0;NextNativeScene();deadline=Time.realtimeSinceStartup+10;while(busy&&Time.realtimeSinceStartup<deadline)yield return null;
            AuditCheckResult("next scene runs to next native node",!busy&&machine.State.awaitingLine&&machine.State.currentNode==2&&machine.State.lineId==3&&!sceneJumping,"production Run / RDST boundary");
            PreviousNativeScene();TickNativeConfirmation(25);HandlePcInput(new PcInput{enter=true});while(busy)yield return null;AuditCheckResult("previous scene restores prior node checkpoint",machine.State.currentNode==1&&machine.State.lineId==1,"production confirmation / restore");chapter=originalChapter;StopExecution();
            var raceKeys=originalChapter.media.Where(m=>m.kind=="audio"&&!m.key.StartsWith("SYS_SE:")).Skip(100).Take(2).Select(m=>m.key).ToArray();
            var expiring=new AudioChannel{channel=10,asset=raceKeys[0],volume=0,fadeStart=1,fadeFrames=1,stopAfterFade=true};var remaining=new AudioChannel{channel=11,asset=raceKeys[1],volume=1};machine.State.audio.Add(expiring);machine.State.audio.Add(remaining);
            var retainedResources=resources;resources=new ResourceStore(originalChapter,ContentRoot);
            try
            {
                var audioSync=SyncAudio(null);int asyncYields=0;
                while(audioSync.MoveNext()){asyncYields++;yield return audioSync.Current;machine.Tick(1);}
                AuditCheckResult("audio loading survives fade channel removal",asyncYields>0&&!machine.State.audio.Contains(expiring)&&channels.TryGetValue(11,out var loaded)&&loaded.clip!=null,"fresh cache / "+asyncYields+" async yields / expired="+!machine.State.audio.Contains(expiring));
            }
            finally {StopAudio();machine.State.audio.Remove(expiring);machine.State.audio.Remove(remaining);foreach(int id in new[]{10,11})if(channels.TryGetValue(id,out var source))source.clip=null;resources.Dispose();resources=retainedResources;}
            var cgGroup=nativeUi.Data.cgEntries.Where(e=>resources.Has(CgAsset(e.file))).GroupBy(e=>e.group).FirstOrDefault(g=>g.Select(e=>CgAsset(e.file)).Distinct().Count()>1);
            if(cgGroup!=null)
            {
                var keys=cgGroup.Select(e=>CgAsset(e.file)).Distinct().Take(2).ToArray();foreach(var key in keys)if(!galleryProgress.images.Contains(key))galleryProgress.images.Add(key);
                OpenNativeGallery(0);TickGalleryPresentation(31);OpenNativeCgImage(keys[0]);yield return WaitNativeCgAuditTransition();
                var expectedEntries=nativeUi.Data.cgEntries.Where(e=>NativeCgIsUnlocked(e)&&resources.Has(CgAsset(e.file))).ToArray();
                AuditCheckResult("CG viewer preserves global unlocked member sequence",nativeCgEntries.SequenceEqual(expectedEntries)&&nativeCgVariants.Contains(keys[1]),nativeCgEntries.Length+" records, including distinct crops of same image");
                var nextEntry=expectedEntries[(nativeCgVariant+1)%expectedEntries.Length];CycleNativeCg(1);yield return WaitNativeCgAuditTransition();
                AuditCheckResult("CG next selects actual global member and crop",nativeCgEntries[nativeCgVariant]==nextEntry&&nativeCgImage.name==CgAsset(nextEntry.file)&&nativeCgImage.texture!=null&&nativeCgImage.rectTransform.sizeDelta==new Vector2(nextEntry.width,nextEntry.height),nativeCgImage.name);
                float expectedZoom=Mathf.Clamp(nativeCgZoom+.25f,nativeCgGeometry.Minimum,nativeCgGeometry.Maximum);ZoomNativeCg(1);
                AuditCheckResult("CG zoom obeys native fit to actual-size limits",Mathf.Approximately(nativeCgZoom,expectedZoom)&&Mathf.Approximately(Mathf.Abs(nativeCgImage.rectTransform.localScale.x),nativeCgZoom),nativeCgZoom+" in ["+nativeCgGeometry.Minimum+","+nativeCgGeometry.Maximum+"]");
                HandlePcInput(new PcInput{escape=true});yield return WaitNativeCgAuditTransition();AuditCheckResult("CG viewer back keeps gallery open",!CgViewerOpen&&auxiliaryPage=="native-gallery","Esc closes viewer only");
            }
            yield return AuditAllConfigControls();
            yield return AuditNativeMessageReadProgress();
            yield return AuditNativeDelayedAudio(manual=>nativeAudioAuditManual=manual,frozen=>nativeAutoScanLoading=frozen);
            settings.values=defaults;StoreNativeSettings();
            audit.passed=audit.isolatedSaveDataChecked&&audit.checks.All(c=>c.passed);Directory.CreateDirectory(SmokeRoot);File.WriteAllText(Path.Combine(SmokeRoot,"settings-audit-"+Screen.width+"x"+Screen.height+".json"),JsonUtility.ToJson(audit,true));Debug.Log("SETTINGS_AUDIT "+audit.passed+" "+audit.checks.Count+" checks");Application.Quit(audit.passed?0:1);
        }
    }
}

