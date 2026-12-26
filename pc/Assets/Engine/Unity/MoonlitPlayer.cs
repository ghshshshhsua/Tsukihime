using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer : MonoBehaviour
    {
        Chapter chapter;StoryMachine machine;ResourceStore resources;StageRenderer stage;
        Canvas canvas;RectTransform screen,stageRoot,menu,choiceRoot,backlogRoot;Text body,status,errorText,debugText;
        Font font;RubyText ruby;Coroutine execution;bool smoke;bool menuOpen=true,busy,auto,backlog,diagnostics;float revealedAt;string restoredSignature;
        const string language="ja";List<string> history=new List<string>();
        readonly Dictionary<int,AudioSource> channels=new Dictionary<int,AudioSource>();readonly Dictionary<int,string> playing=new Dictionary<int,string>();
        VideoPlayer video;RawImage movieImage;RenderTexture movieTexture;
        bool IsVerification=>Environment.GetCommandLineArgs().Any(a=>a=="--moonlit-bilingual-audit"||a=="--moonlit-mod-audit"||a=="--moonlit-package-audit"||a=="--moonlit-branding-audit"||a=="--moonlit-resolution-audit"||a=="--moonlit-startup-performance"||a=="--moonlit-story-effects-gpu-audit"||a=="--moonlit-full-story-audit"||a=="--moonlit-composition-mode2-audit"||a=="--moonlit-composition-representative-audit"||a=="--moonlit-train-regression-audit"||a=="--moonlit-startup-audit"||a=="--moonlit-actual-scene-audit"||a=="--moonlit-automatic-scan-audit"||a=="--ruby-metrics-probe"||a=="--body-layout-audit"||a=="--moonlit-media-audit"||a=="--moonlit-title-lifecycle-audit"||a=="--moonlit-flow-replay-audit"||a=="--moonlit-prologue-audit"||a=="--moonlit-settings-audit"||a=="--moonlit-smoke"||a=="--moonlit-audit"||a=="--moonlit-ui-audit"||a=="--moonlit-motion-audit"||a=="--moonlit-input-audit"||a=="--moonlit-crop-audit");
        string ContentRootOverride
        {
            get
            {
                if(GameFiles.IsPacked)return GameFiles.ContentRoot;
                var requested=Environment.GetCommandLineArgs().FirstOrDefault(a=>a.StartsWith("--moonlit-content="))?.Substring("--moonlit-content=".Length);
                if(!string.IsNullOrEmpty(requested))return requested;
                var executableDirectory=Path.GetDirectoryName(Application.dataPath);
                var configuration=Path.Combine(executableDirectory,"Moonlit-Content.txt");
                return File.Exists(configuration)?Path.GetFullPath(Path.Combine(executableDirectory,File.ReadAllText(configuration).Trim())):null;
            }
        }
        bool IsFullStoryContent=>!string.IsNullOrEmpty(ContentRootOverride);
        string ContentRoot=>IsFullStoryContent?Path.GetFullPath(ContentRootOverride):Path.Combine(Application.streamingAssetsPath,"Chapter01");
        // Product branding changes the Unity product folder. Keep the established
        // FullStory storage sibling so existing saves/settings are not orphaned.
        string LegacyFullStorySaveRoot=>Path.Combine(Path.GetDirectoryName(Application.persistentDataPath),"Moonlit Full Story","FullStory");
        string SaveRoot=>IsVerification?Path.Combine(SmokeRoot,"temporary-save-data"):IsFullStoryContent?LegacyFullStorySaveRoot:Application.persistentDataPath;
        string SavePath=>Path.Combine(SaveRoot,"chapter01-save.json");
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            var args=Environment.GetCommandLineArgs();
            if(args.Any(a=>a.StartsWith("--blur-audit="))){new GameObject("Runtime blur audit").AddComponent<RuntimeBlurAudit>();return;}
            if(args.Any(a=>a.StartsWith("--face-audit="))){new GameObject("Face composition audit").AddComponent<FaceCompositionAudit>();return;}
            if(FindFirstObjectByType<MoonlitPlayer>()==null)new GameObject("Moonlit Player").AddComponent<MoonlitPlayer>();
        }
        void InitializePlayerUi()
        {
            GameFiles.Initialize(Application.streamingAssetsPath);
            LoadPreparedParagraphs();
            ConfigureDisplayCadence();AudioListener.volume=IsVerification?1:PlayerPrefs.GetFloat("Volume",1);
            if(FindFirstObjectByType<AudioListener>()==null)new GameObject("Audio Listener").AddComponent<AudioListener>();
            originalUi=new OriginalUiAssets(Path.Combine(Application.streamingAssetsPath,"OriginalUI"));font=originalUi.Font("system");
            Directory.CreateDirectory(SaveRoot);nativeUi=new NativeUiCatalog(Path.Combine(Application.streamingAssetsPath,"OriginalUI"));LoadChinesePresentation();LoadNativeSettings();BuildUI();
        }
        IEnumerator Start()
        {
            try{InitializePlayerUi();}
            catch(Exception ex)
            {
                // No UI exists to show a pause dialog here. Do not let
                // Update/LateUpdate repeatedly access partially built views.
                enabled=false;
                Debug.LogException(ex);
                Application.Quit(1);
                yield break;
            }
            try {var root=ContentRoot;chapter=JsonUtility.FromJson<Chapter>(GameFiles.ReadAllText(Path.Combine(root,"chapter.json")));resources=new ResourceStore(chapter,root);stage=new StageRenderer(stageRoot,resources);LoadParallelScript();status.text="";Debug.Log("Content mode: "+(GameFiles.IsPacked?"indexed resource pack":"development files"));}
            catch(Exception e) {ShowError(e);yield break;}
            // The opening performance fixture enters the fresh native script
            // itself. Do not prewarm the title decoder before its movie.
            if(Environment.GetCommandLineArgs().Contains("--moonlit-bilingual-audit")){Application.runInBackground=true;yield return VerificationGuard(BilingualAudit());yield break;}
            if(Environment.GetCommandLineArgs().Contains("--moonlit-package-audit")){Application.runInBackground=true;yield return VerificationGuard(PackedReleaseAudit());yield break;}
            if(Environment.GetCommandLineArgs().Contains("--moonlit-branding-audit")){Application.runInBackground=true;yield return VerificationGuard(BrandingAudit());yield break;}
            if(IsVerification&&Environment.GetCommandLineArgs().Contains("--moonlit-zh-presentation-probe")){Application.runInBackground=true;yield return VerificationGuard(ChinesePresentationAudit());yield break;}
            if(Environment.GetCommandLineArgs().Contains("--moonlit-mod-audit")){Application.runInBackground=true;yield return VerificationGuard(ChineseModAudit());yield break;}
            if(IsVerification&&Environment.GetCommandLineArgs().Contains("--moonlit-background-probe")){yield return VerificationGuard(BackgroundPlaybackAudit());yield break;}
            if(IsVerification){if(!Environment.GetCommandLineArgs().Contains("--moonlit-startup-performance"))ShowTitle();}else {yield return PlayPortStartupNotice();yield return PlayOriginalBoot();yield return PlayOriginalBootNotice();EnterNativeStartup();}
            var args=Environment.GetCommandLineArgs();if(IsVerification)Application.runInBackground=true;if(args.Contains("--moonlit-resolution-audit"))StartCoroutine(VerificationGuard(ResolutionAudit()));else if(args.Contains("--moonlit-startup-performance"))StartCoroutine(VerificationGuard(StartupPerformanceAudit()));else if(args.Contains("--moonlit-story-effects-gpu-audit"))StartCoroutine(VerificationGuard(StoryEffectsGpuAudit()));else if(args.Contains("--moonlit-full-story-audit"))StartCoroutine(VerificationGuard(args.Contains("--moonlit-ending-regression")?EndingRegressionAudit():FullStoryContentAudit()));else if(args.Contains("--moonlit-composition-mode2-audit"))StartCoroutine(VerificationGuard(CompositionMode2Audit()));else if(args.Contains("--moonlit-composition-representative-audit"))StartCoroutine(VerificationGuard(CompositionRepresentativeAudit()));else if(args.Contains("--moonlit-train-regression-audit"))StartCoroutine(VerificationGuard(TrainRegressionAudit()));else if(args.Contains("--moonlit-startup-audit"))StartCoroutine(VerificationGuard(StartupAudit()));else if(args.Contains("--moonlit-actual-scene-audit"))StartCoroutine(VerificationGuard(ActualSceneReplayAudit()));else if(args.Contains("--moonlit-automatic-scan-audit"))StartCoroutine(VerificationGuard(NativeAutomaticScanAudit()));else if(args.Contains("--ruby-metrics-probe"))StartCoroutine(VerificationGuard(RubyMetricsProbe()));else if(args.Contains("--body-layout-audit"))StartCoroutine(VerificationGuard(BodyLayoutAudit()));else if(args.Contains("--moonlit-media-audit"))StartCoroutine(VerificationGuard(MediaPlaybackAudit()));else if(args.Contains("--moonlit-title-lifecycle-audit"))StartCoroutine(VerificationGuard(TitleLifecycleAudit()));else if(args.Contains("--moonlit-flow-replay-audit"))StartCoroutine(VerificationGuard(FlowReplayAudit()));else if(args.Contains("--moonlit-prologue-audit"))StartCoroutine(VerificationGuard(PrologueRegression()));else if(args.Contains("--moonlit-settings-audit"))StartCoroutine(VerificationGuard(SettingsAudit()));else if(args.Contains("--moonlit-input-audit"))StartCoroutine(VerificationGuard(PcInputAudit()));else if(args.Contains("--moonlit-crop-audit"))StartCoroutine(VerificationGuard(CropAudit()));else if(args.Contains("--moonlit-motion-audit"))StartCoroutine(VerificationGuard(MotionAudit()));else if(args.Contains("--moonlit-ui-audit"))StartCoroutine(VerificationGuard(UiFoundationAudit()));else if(args.Contains("--moonlit-audit"))StartCoroutine(VerificationGuard(LayoutPerformanceAudit()));else if(args.Contains("--moonlit-smoke")){smoke=true;StartCoroutine(VerificationGuard(SmokeTest()));}
        }
        void NewGame(int scene)
        {
            if(chapter==null)return;PreserveNativeGlobalProgress();ResetNativeTitleInitialization();StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();auto=nativeSkip=sceneJumping=false;sceneCheckpoints.Clear();ClearNativeHistory();history.Clear();machine=new StoryMachine(chapter,scene,language);ApplyNativeGlobalProgress(machine);stage.BeginTransition(machine.State,0);menuOpen=false;menu.gameObject.SetActive(false);SetTextHidden(false);choiceRoot.gameObject.SetActive(false);ruby.SetText("");execution=StartCoroutine(Run());
        }
        void StopExecution(){nativeTimedWait=null;nativeTimedWaitAdvance=false;nativeCgPersistence.End();ClearNativeStageSubmission();ResetNativeAutomaticScan();if(execution!=null)StopCoroutine(execution);execution=null;busy=false;nativeSceneReturning=false;if(nativeSceneReturnCover!=null)nativeSceneReturnCover.gameObject.SetActive(false);}
        void Update()
        {
            bool focused=Application.isFocused;
            if(nativeBootActive){if(focused&&(Input.anyKeyDown||Input.touchCount>0))RequestOriginalBootSkip();return;}
            stage?.UpdateOutputSize();
            CheckDisplayCadence();
            TickNativeAudioHostDisplay(NativeAutoScanPresentationFrozen);
            // Auto advance shares the input handler and still needs to tick in the background.
            if(!pcInputAuditRunning)HandlePcInput(focused?PcInput.Read():default);
            UpdateNativeUi();
            TickNativeAutomaticScanRequest();
            if(!NativeAutoScanPresentationFrozen){TickNativeMoviePresentation();TickNativeGlobalFadePresentation();}
            if(focused&&Input.GetKeyDown(KeyCode.F11))Screen.fullScreen=!Screen.fullScreen;
            if(focused&&Input.GetKeyDown(KeyCode.F2)&&(Debug.isDebugBuild||IsVerification||Array.IndexOf(Environment.GetCommandLineArgs(),"--moonlit-diagnostics")>=0)){diagnostics=!diagnostics;debugText.gameObject.SetActive(diagnostics);}
            if(machine==null||NativeAutoScanPresentationFrozen)return;
            if(!menuOpen&&!backlog)
            {
                TickRuntimeAudio();TickTextReveal();
            }
            if(diagnostics)debugText.text=machine.State.scene+":"+machine.State.pc+"  页面 "+machine.State.page+"\n演出还原记录 "+machine.State.diagnostics.Count+"\n"+string.Join("\n",machine.State.diagnostics.Skip(Math.Max(0,machine.State.diagnostics.Count-4)));
        }
        void ToggleMenu()=>BackOrMenu();
        void Advance(){CompleteTextReveal();if(Setting(46)!=0&&channels.TryGetValue(-1,out var voice)){int voiceSample=voice.clip!=null?voice.timeSamples:0;voice.Stop();machine.UpdateAudioPosition(-1,voiceSample,true);}machine.Advance();execution=StartCoroutine(Run());}
        IEnumerator Run()
        {
            if(machine!=null)machine.DeferNativeStageCommit=true;
            busy=true;int count=0;nativeCgPersistence.Begin();
            try
            {
            while(machine!=null&&(!machine.State.ended||NativeAutoScanHasResumeEvent))
            {
                while(menuOpen||backlog)yield return null;
                RuntimeEvent ev=null;bool resumed=TryTakeNativeAutoScanResume(out ev);
                if(!resumed)
                {
                    try{SyncNativeActorAudioSettings();machine.NativeShakeSkipping=Fast;machine.NativeAudioSkipping=Fast;ev=machine.Step();}catch(Exception ex){ShowError(ex);busy=false;yield break;}
                    nativeCgPersistence.BeforeCommand(ev.command?.op);
                    var delayedActions=machine.TakeNativeDelayedAudioActions();if(delayedActions.Length>0)yield return SyncNativeDelayedAudioActions(delayedActions);
                    ObserveNativeMessageReadProgress(ev);
                    ObserveNativeGalleryProgress(ev);ObserveSceneSkip(ev);if(EndFlowReplay(ev)){busy=false;yield break;}
                    if(TryRequestNativeAutomaticScan(ev)){busy=false;yield break;}
                    CaptureNativeBookmark(ev.command);
                }
                ObserveNaturalRouteTarget(ev);
                bool appendText=ev.command?.op=="MSAD";
                if(ev.command?.op=="SPFC"||ev.command?.op=="SPRD"||ev.command?.op=="SPRC")resources.SyncNativePreloads(machine.State);
                if(ev.kind==EventKind.Dialogue)
                {
                    RenderText(appendText);CaptureCheckpoint(appendText);
                    if(sceneJumping){machine.Advance();continue;}
                    if(ev.nativeTextAutoContinue)
                    {
                        while(TextRevealing||menuOpen||backlog)yield return null;
                        CompleteTextReveal(false);machine.Advance();continue;
                    }
                    revealedAt=Time.unscaledTime;busy=false;yield break;
                }
                if(ev.kind==EventKind.Choices){RenderChoices();CaptureCheckpoint();busy=false;yield break;}
                if(ev.kind==EventKind.Stage)
                {
                    if(ev.command.op=="FADS")
                    {
                        try{
                            // Smoke/scene navigation deliberately settles presentation;
                            // ordinary skip retains the native clock and mask request.
                            if(smoke||sceneJumping){machine.CommitPendingNativeStage();RequestStageRedraw(true);}
                            else QueueNativeStageSubmission();
                        }catch(Exception ex){Record(ex.Message);}
                        // Original77790 holds every normal FADS at its source
                        // PC for the first display callback, including modes0/2.
                        if(!smoke&&!sceneJumping){yield return null;yield return null;}
                    }
                    else if(machine.State.stageCommitted&&ImmediateDisplayUpdate(ev.command.op))RequestStageRedraw();
                }
                else if(ev.kind==EventKind.Audio){yield return SyncAudio(ev);yield return WaitNativeAudioEvent(ev);}
                else if(ev.kind==EventKind.Wait)
                {
                    if(ev.command.op=="NOP_")yield return null;
                    else if(ev.command.op=="STCF"){while(machine.NativeEffectWaitActive&&!Fast)yield return null;if(Fast)machine.SkipNativeEffectWait();}
                    else if(ev.command.op=="VCWT") {while(StoryVoiceIsPlaying()&&!Fast)yield return null;}
                    else if(ev.command.op=="TOMW")yield return WaitNativeMovie();
                    else if(ev.command.op=="WTTM")yield return WaitNativeTime(ev);
                    else {if(Fast){machine.SettleNativeAudioFades();TickRuntimeAudio();}float left=(float)ev.seconds;while(left>0){if(!menuOpen&&!backlog)left-=Fast?left:Time.unscaledDeltaTime;yield return null;}}
                }
                else if(ev.kind==EventKind.ClearText){ruby.SetText("");}
                else if(ev.kind==EventKind.Movie)yield return Movie(ev.text);
                else if(ev.kind==EventKind.End&&ev.nativeSceneExitCode!=0){yield return ReturnFromNativeScene(ev.nativeSceneExitCode);yield break;}
                if(++count%256==0){nativeCgPersistence.Flush();yield return null;}
            }
            sceneJumping=false;HideParallelPage();ruby.SetText(machine?.State.ending??"");status.text=IsFullStoryContent?"シナリオ終了 · Esc：メニュー":"第一日テスト終了 · Esc：メニュー";busy=false;
            }
            finally{nativeCgPersistence.End();}
        }
        bool Fast=>smoke||sceneJumping||(!textHidden&&!menuOpen&&!backlog&&machine?.NativeScriptInputLocked!=true&&(nativeSkip||Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl))&&CanSkipCurrentText);
        public static string NormalizeGlyphs(string text)=>text??"";
        public static string Plain(string text)
        {
            text=NativeInlineText.Normalize(text,out _);
            return NativeBodyControls.Analyze(NormalizeGlyphs(text)).plain;
        }
        void RenderText(bool continuation=false){if(machine==null)return;ApplyBodyWindow();int previousLength=body.text.Length;SetTextHidden(false);body.font=originalUi.Font("story");ruby.SetText(machine.PageText());BeginTextReveal(continuation,previousLength);BuildParallelPage(continuation);status.text=auto?"AUTO":"";status.gameObject.SetActive(auto);}
        void RenderChoices(){SetTextHidden(false);auto=nativeSkip=false;BuildOriginalChoices();}
        IEnumerator SyncAudio(RuntimeEvent ev)
        {yield return SyncNativeAudio(ev);}
        IEnumerator Movie(string key)
        {yield return PlayNativeMovie(key);}
        void CaptureAudioPositions()
        {
            foreach(var pair in channels)if(pair.Value.clip!=null&&playing.TryGetValue(pair.Key,out var asset)&&machine.State.audio.Any(a=>a.channel==pair.Key&&a.asset==asset))machine.UpdateAudioPosition(pair.Key,pair.Value.timeSamples,!pair.Value.isPlaying&&!pair.Value.loop);
        }
        void CaptureCheckpoint(bool continuation=false)
        {
            CaptureAudioPositions();CaptureSceneCheckpoint();
            if(machine.State.awaitingLine)
            {
                var text=TranscriptLine(machine.State.pageLines.Count-1);
                if(!continuation)NativeHistoryTranscript.Append(history,nativeHistory,text,false);
                else
                {
                    // Original MSAD writes latest, which may be a non-body ATSV.
                    var latest=nativeHistory.FromNewest(0);
                    if(latest!=null)
                    {
                        latest.hasDisplayMessage=true;latest.displayMessageTokens=machine.State.nativeMessageTokens;
                        if(latest.kind==0||latest.kind==12)NativeHistoryTranscript.Append(history,nativeHistory,text,true);
                    }
                }
            }
            // ZM captures before @n suppresses intervening bookmarks. MSAD
            // preserves the original state and PCs for replay after rollback.
            if(!continuation&&(machine.State.awaitingLine||!machine.State.nativeTextNoBookmark))CaptureNativeHistory(machine.State.awaitingLine?0:3,Math.Max(0,machine.State.pc-1));
        }
        void Save(){if(machine!=null&&!busy&&!NativeStoryMovieActive&&!NativeAutoScanRequestPending)StartNativeAutoScanNotice(1);SaveTo(SavePath);}
        void SaveTo(string path)
        {
            if(machine==null||busy||NativeStoryMovieActive){Toast("演出終了後に保存できます");return;}
            try{CaptureAudioPositions();NativeSaveSlotStore.Write(path,NativeTitleKnownSlot(path)?NativeManualSaveSnapshot(machine.State):machine.State,stage.CapturePreviewPng(320,180),machine.State.pageLines.Count>0?Plain(machine.MessageAt(machine.State.pageLines.Count-1)):"");if(NativeTitleKnownSlot(path))SelectLatestNativeContinue();Toast("保存しました");}catch(Exception ex){Record(ex.Message);Toast("保存に失敗しました");}
        }
        void Load()=>LoadFrom(SavePath);
        void LoadFrom(string path)
        {
            if(chapter==null)return;
            try{if(!File.Exists(path)){status.text="セーブデータがありません";errorText.text="セーブデータがありません。タイトル画面からゲームを開始してください。";return;}var state=JsonUtility.FromJson<RuntimeState>(File.ReadAllText(path));var candidate=new StoryMachine(chapter);candidate.Restore(state);PreserveNativeGlobalProgress();ApplyNativeGlobalProgress(candidate);candidate.RestoreNativeStraBookmark(machine?.State.visibleLayers,true);NativeGlobalFade.RestoreRequest(candidate.State.globalFade,machine?.State.globalFade?.alpha??0);restoredSignature=StateSignature(candidate.State);ResetNativeTitleInitialization();RememberNativeTitleSlot(path);StopExecution();StopTitleMovie();CloseAuxiliary();machine=candidate;sceneJumping=false;sceneCheckpoints.Clear();CaptureSceneCheckpoint();menuOpen=false;menu.gameObject.SetActive(false);SeedNativeHistory();RestoreNativeAutoSaveCandidate(path);StartCoroutine(Rebuild());}
            catch(Exception ex){ShowError(ex);}
        }
        IEnumerator Rebuild(){SetTextHidden(false);busy=true;StopAudio();stage.BeginTransition(machine.State,0);yield return SyncAudio(null);RestoreNativeMessageReadSnapshot();RenderText();CompleteTextReveal();if(machine.State.awaitingChoice)RenderChoices();else choiceRoot.gameObject.SetActive(false);busy=false;if(machine.State.awaitingLine&&machine.State.nativeTextAutoContinue)machine.Advance();if(!machine.State.awaitingChoice&&!machine.State.awaitingLine&&!machine.State.ended)execution=StartCoroutine(Run());}
        void Rollback()=>RollbackNativeHistory();
        void StopAudio(){StopNativeAudioPlayback();}
        void ShowHistory(){ToggleOriginalHistory();}
        void Record(string message){Debug.LogWarning(message);if(machine!=null&&!machine.State.diagnostics.Contains(message)&&machine.State.diagnostics.Count<256)machine.State.diagnostics.Add(message);}
        void ShowError(Exception ex){Debug.LogException(ex);ShowPause();errorText.text="エンジン停止："+ex.Message;errorText.gameObject.SetActive(true);}

        [Serializable] sealed class SmokeReport {public bool passed;public string reason;public int firstLine,nextLine,choiceCount;public string scene;public int diagnosticCount;public int fullChapterDialogueSteps,fullChapterChoiceVisits;public string ending;public string storyFont,systemFont;public int originalUiTextures;public bool japaneseOnlyChecked,slotSaveChecked,isolatedSaveDataChecked;}
        int smokeDialogueSteps,smokeChoiceVisits;bool smokeLanguageChecked,smokeSlotChecked;
        IEnumerator CaptureFrame(string path)
        {
            if(Environment.GetCommandLineArgs().Contains("--moonlit-no-screenshots"))yield break;
            // Let the UI consume the current story state and capture that rendered frame synchronously.
            yield return null;yield return new WaitForEndOfFrame();bool offscreen=IsVerification&&Environment.GetCommandLineArgs().Contains("--moonlit-offscreen-capture");var capture=offscreen?CaptureProductionCanvas():ScreenCapture.CaptureScreenshotAsTexture();if(offscreen)File.WriteAllText(Path.Combine(SmokeRoot,"capture-mode.txt"),"Production canvas rendered offscreen in ScreenSpaceCamera mode. These PNGs are UI rendering evidence, not desktop screenshots.");File.WriteAllBytes(path,capture.EncodeToPNG());Destroy(capture);
        }
        string SmokeRoot=>Environment.GetCommandLineArgs().FirstOrDefault(a=>a.StartsWith("--moonlit-report="))?.Substring("--moonlit-report=".Length)??Application.persistentDataPath;
        void FinishSmoke(bool passed,string reason,int first=-1,int next=-1,int choices=0)
        {
            var report=new SmokeReport{passed=passed,reason=reason,firstLine=first,nextLine=next,choiceCount=choices,scene=machine?.State.scene.ToString(),diagnosticCount=machine?.State.diagnostics.Count??0,fullChapterDialogueSteps=smokeDialogueSteps,fullChapterChoiceVisits=smokeChoiceVisits,ending=machine?.State.ending,storyFont=body.font.name,systemFont=originalUi.Font("system").name,originalUiTextures=originalUi.TextureCount,japaneseOnlyChecked=smokeLanguageChecked,slotSaveChecked=smokeSlotChecked,isolatedSaveDataChecked=SaveRoot!=Application.persistentDataPath};Directory.CreateDirectory(SmokeRoot);File.WriteAllText(Path.Combine(SmokeRoot,"unity-player-smoke.json"),JsonUtility.ToJson(report,true));Debug.Log("MOONLIT_SMOKE "+JsonUtility.ToJson(report));Application.Quit(passed?0:1);
        }
        static string StateSignature(RuntimeState state)
        {
            // Presentation values need numeric equality, not identical decimal rounding by JsonUtility.
            var copy=JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(state));
            foreach(var l in copy.layers){l.x=Math.Round(l.x,10);l.y=Math.Round(l.y,10);l.scaleX=Math.Round(l.scaleX,10);l.scaleY=Math.Round(l.scaleY,10);l.alpha=Math.Round(l.alpha,10);l.rotation=Math.Round(l.rotation,10);}
            foreach(var a in copy.audio)a.volume=Math.Round(a.volume,10);
            return JsonUtility.ToJson(copy);
        }
        IEnumerator SmokeTest()
        {
            yield return new WaitForSecondsRealtime(3.2f);yield return new WaitForEndOfFrame();Directory.CreateDirectory(SmokeRoot);yield return CaptureFrame(Path.Combine(SmokeRoot,"original-title.png"));NewGame(300);float timeout=0;
            while(busy&&timeout<90){timeout+=Time.unscaledDeltaTime;yield return null;}
            if(machine==null||!machine.State.awaitingLine){FinishSmoke(false,"Opening dialogue did not appear");yield break;}
            int first=machine.State.lineId;RenderText();yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"original-japanese-font.png"));
            smokeLanguageChecked=body.font.name=="ja-story"&&machine.State.language=="ja"&&originalUi.TextureCount==176&&chapter.lines.All(l=>!string.IsNullOrEmpty(l.ja));if(!smokeLanguageChecked){FinishSmoke(false,"Japanese original resources were not selected");yield break;}
            yield return new WaitForEndOfFrame();Directory.CreateDirectory(SmokeRoot);yield return CaptureFrame(Path.Combine(SmokeRoot,"firstday-opening.png"));
            ruby.SetText("日本語の字形確認：―・ー辻　月姫　遠野志貴。");yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"original-font-fallback.png"));RenderText();
            ShowPause();yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"original-system-menu.png"));OpenSlots(false);yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"original-save-menu.png"));OpenConfig();yield return new WaitForSecondsRealtime(.8f);yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"original-config-menu.png"));ResumeGame();
            string testSlot=Path.Combine(SaveRoot,"ui-smoke-slot.json");SaveTo(testSlot);smokeSlotChecked=File.Exists(testSlot);LoadFrom(testSlot);while(busy)yield return null;
            if(!smokeSlotChecked||machine.State.lineId!=first){FinishSmoke(false,"Manual slot save/load did not restore the opening");yield break;}
            Save();string saved=JsonUtility.ToJson(machine.State);Advance();while(busy)yield return null;int next=machine.State.lineId;
            Load();while(busy)yield return null;
            if(restoredSignature!=StateSignature(JsonUtility.FromJson<RuntimeState>(saved))){File.WriteAllText(Path.Combine(SmokeRoot,"save-before.json"),saved);File.WriteAllText(Path.Combine(SmokeRoot,"save-after.json"),JsonUtility.ToJson(machine.State));FinishSmoke(false,"Unity save/load changed runtime state",first,next);yield break;}
            Advance();while(busy)yield return null;
            if(machine.State.lineId!=next){FinishSmoke(false,"Unity save/load resumed at a different dialogue",first,next);yield break;}
            for(int i=0;i<220&&!machine.State.awaitingChoice&&!machine.State.ended;i++){Advance();while(busy)yield return null;}
            if(!machine.State.awaitingChoice){FinishSmoke(false,"First actual story choice did not appear",first,next);yield break;}
            int count=machine.State.choices.Count;yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"firstday-choice.png"));
            string choiceSlot=Path.Combine(SaveRoot,"ui-smoke-choice.json");SaveTo(choiceSlot);LoadFrom(choiceSlot);while(busy)yield return null;
            if(!machine.State.awaitingChoice||machine.State.choices.Count!=count){FinishSmoke(false,"Original choice UI was lost after loading a slot",first,next,count);yield break;}
            machine.Choose(0);choiceRoot.gameObject.SetActive(false);execution=StartCoroutine(Run());while(busy)yield return null;
            if(machine.State.scene==300){FinishSmoke(false,"Choice did not jump to its destination",first,next,count);yield break;}
            yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"firstday-branch.png"));
            smokeChoiceVisits=1;float fullDeadline=Time.realtimeSinceStartup+240;
            while(!machine.State.ended&&smokeDialogueSteps<10000&&Time.realtimeSinceStartup<fullDeadline)
            {
                if(menuOpen){FinishSmoke(false,"Runtime paused before chapter ending",first,next,count);yield break;}
                if(machine.State.awaitingChoice){smokeChoiceVisits++;machine.Choose(0);choiceRoot.gameObject.SetActive(false);execution=StartCoroutine(Run());}
                else if(machine.State.awaitingLine){smokeDialogueSteps++;Advance();}
                else {FinishSmoke(false,"Runtime did not stop at dialogue or choice",first,next,count);yield break;}
                while(busy&&Time.realtimeSinceStartup<fullDeadline)yield return null;
                if(smokeDialogueSteps==150){yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"firstday-later-scene.png"));ShowHistory();yield return new WaitForEndOfFrame();
                    var historyText=backlogRoot.GetComponentInChildren<ScrollRect>().content.GetComponentInChildren<Text>();var historyChars=historyText.cachedTextGenerator.characters;
                    int last=Math.Min(historyText.text.Length-1,historyChars.Count-1);var lastWorld=historyText.transform.TransformPoint(historyChars[last].cursorPos/historyText.pixelsPerUnit);var inViewport=historyText.transform.parent.parent.InverseTransformPoint(lastWorld);
                    if(last<0||inViewport.y>0||inViewport.y < -780){FinishSmoke(false,"Backlog latest entry is outside its viewport",first,next,count);yield break;}
                    yield return CaptureFrame(Path.Combine(SmokeRoot,"original-backlog.png"));ShowHistory();}
            }
            yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"firstday-ending.png"));yield return new WaitForSecondsRealtime(.5f);
            bool complete=machine.State.ended&&machine.State.ending.Contains("第一日テスト終了");
            FinishSmoke(complete,complete?"Actual Windows player: save/load, first choice, branch and a complete first-day route checked":"First-day route did not reach chapter boundary",first,next,count);
        }

        void OnDestroy()
        {
            try{StopNativeMovie();if(bootVideo!=null)bootVideo.Stop();nativeCgPersistence.End();ReleaseSavePreviews();StopGalleryMovie();if(galleryMovieTexture!=null){galleryMovieTexture.Release();Destroy(galleryMovieTexture);}StopAudio();stage?.Dispose();resources?.Dispose();originalUi?.Dispose();StopTitleMovie();if(titleTexture!=null)titleTexture.Release();if(movieTexture!=null)movieTexture.Release();}
            finally{try{NativeAudioDecoder.Shutdown();}finally{GameFiles.Shutdown();}}
        }
    }
}
