using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
namespace Moonlit.Core
{
    // This module owns the program counter and every persistent story/presentation state.
    // Unity and the console verifier use the same Step/Advance/Choose/Restore interface.
    public sealed partial class StoryMachine
    {
        private readonly Chapter chapter;
        private readonly Dictionary<int,Scene> scenes;
        private readonly Dictionary<int,Line> lines;
        private readonly Dictionary<string,Media> imageInfo;
        private readonly Dictionary<int,NativeAnimationData> animations;
        private readonly Dictionary<int,Dictionary<string,int>> labels=new Dictionary<int,Dictionary<string,int>>();
        private Dictionary<string,Variable> variables;
        public RuntimeState State { get; private set; }
        public bool Strict { get; set; }
        public StoryMachine(Chapter chapter,int entry=-1,string language="ja")
        {
            if(chapter==null || chapter.format!=1) throw new ArgumentException("Unsupported chapter format");
            this.chapter=chapter; scenes=chapter.scenes.ToDictionary(s=>s.id); lines=chapter.lines.ToDictionary(s=>s.id);
            imageInfo=chapter.media.Where(m=>m.kind=="image").ToDictionary(m=>m.key,StringComparer.OrdinalIgnoreCase);animations=(chapter.animations??Array.Empty<NativeAnimationData>()).ToDictionary(a=>a.id);
            foreach(var scene in chapter.scenes)
            {
                var table=new Dictionary<string,int>(StringComparer.Ordinal);
                for(int i=0;i<scene.commands.Length;i++) { var c=scene.commands[i]; if((c.op=="ZZ" || c.op=="ZY") && c.args.Length>0 && c.args[0]!="") { if(table.ContainsKey(c.args[0])) throw new ArgumentException("Duplicate label in "+scene.name+": "+c.args[0]); table.Add(c.args[0],i+1); } }
                labels.Add(scene.id,table);
            }
            State=new RuntimeState {contentHash=Fingerprint(chapter),scene=NativeSceneAlias(entry<0?chapter.entryScene:entry),nativeSceneIds=chapter.nativeSceneIds,language="ja",nativeTransitionTypes=new int[40],nativeRetainedLayerFormat=1,nativeRetainedLayers=new List<Layer>(),nativeScanAudioMetadata=NativeScanAudioMetadata.Fresh(),nativeDelayedAudio=new NativeDelayedAudioState()}; InitializeNativeProgress(); Reindex(); Jump(State.scene,"START");
        }
        int NativeSceneAlias(int id)=>!chapter.nativeSceneIds?id:id==239?110:id==241?260:id==242?270:id;
        public static string Fingerprint(Chapter chapter) { return string.Join("|",chapter.scenes.Select(s=>s.sha256??s.name)); }
        private void Reindex()
        {
            variables=State.variables.ToDictionary(v=>v.name,StringComparer.Ordinal);
            // Older PC snapshots stored the pointer spelling used by SELD.
            // Bind that same Variable object to its native work address; retain
            // an explicit F/G entry when both spellings exist in an old save.
            foreach(var v in State.variables){string key=NativeWorkVariable(v.name);if(!variables.ContainsKey(key))variables.Add(key,v);}
        }
        // Old host versions created these resource-less slots from actual FullStory
        // STMA106/STZ4 210/STCP330/STBR1719 commands. Their original handlers
        // reject unsigned slots above39. Do not guess at other imported records.
        static void RecoverKnownInvalidLayerArtifacts(RuntimeState state)
        {
            var all=(state.layers??new List<Layer>()).Concat(state.visibleLayers??new List<Layer>()).Concat(state.nativeRetainedLayers??new List<Layer>()).Where(l=>l!=null).ToArray();
            bool KnownArtifact(Layer l)=>l!=null&&(l.slot==106||l.slot==210||l.slot==330||l.slot==1719)&&string.IsNullOrEmpty(l.asset)&&l.priority==0&&l.parentSlot==-1&&l.cropReference==-1;
            var removable=all.Where(KnownArtifact).Select(l=>l.slot).Distinct()
                .Where(slot=>all.Where(l=>l.slot==slot).All(KnownArtifact)&&!all.Any(l=>l.parentSlot==slot||l.cropReference==slot)).ToArray();
            state.layers?.RemoveAll(l=>l!=null&&removable.Contains(l.slot));
            state.visibleLayers?.RemoveAll(l=>l!=null&&removable.Contains(l.slot));
            state.nativeRetainedLayers?.RemoveAll(l=>l!=null&&removable.Contains(l.slot));
        }
        public void Restore(RuntimeState state)
        {
            int scene=state!=null&&chapter.nativeSceneIds&&!state.nativeSceneIds?NativeSceneAlias(state.scene):state?.scene??-1;
            if(state==null || state.version!=1 || state.contentHash!=Fingerprint(chapter) || !scenes.ContainsKey(scene)) throw new ArgumentException("Save does not match this content pack");
            if(state.pc<0 || state.pc>scenes[scene].commands.Length) throw new ArgumentException("Invalid saved program counter");
            RecoverKnownInvalidLayerArtifacts(state);
            state.scene=scene;state.nativeSceneIds=chapter.nativeSceneIds;
            State=state; if(State.animationOverrides==null)State.animationOverrides=new List<NativeAnimationData>(); RestoreNativeProgress();RestoreNativeMessages(); State.language="ja"; foreach(var choice in State.choices)if(choice.lineId>=0)choice.text=Text(choice.lineId); Reindex();
            nativeDelayedAudioActions.Clear();
            nativeCgRegistrations.Clear();
            RestoreNativeChoiceHistory();NativeChoiceHistoryRevision++;
        }
        public double Get(string name) { name=NativeWorkVariable(name);if(name=="F110")return State.currentNode; return variables.TryGetValue(name,out var v)?v.value:0; }
        private void Set(string name,double value) { value=unchecked((short)(int)value);name=NativeWorkVariable(name);ObserveNativeGlobalWorkWrite(name,value);if(name=="F110"){State.currentNode=(short)(int)value;return;} if(!variables.TryGetValue(name,out var v)) { v=new Variable {name=name}; variables.Add(name,v); State.variables.Add(v); } v.value=value; }
        private double Eval(string value) { return Expression.Evaluate(value,Get); }
        private string A(Command c,int i,string fallback="") { return i<c.args.Length && c.args[i]!=""?c.args[i]:fallback; }
        private double N(Command c,int i,double fallback=0) { return i<c.args.Length && c.args[i]!=""?Eval(c.args[i]):fallback; }
        public void UpdateAudioPosition(int channel,int sample,bool finished) {var state=State.audio.Find(a=>a.channel==channel);if(state!=null){state.sample=Math.Max(0,sample);state.finished=finished;}}
        public string Text(int id) { if(!lines.TryGetValue(id,out var line)) throw new InvalidOperationException("Missing dialogue ID "+id); return line.ja; }
        public string PageText() { return NativePageText(); }
        public void Advance() { if(!State.awaitingLine) return; State.awaitingLine=false; if(State.pageEnds) State.clearNext=true; }
        public void Choose(int visibleIndex)
        {
            if(!State.awaitingChoice || visibleIndex<0 || visibleIndex>=State.choices.Count) throw new ArgumentOutOfRangeException(nameof(visibleIndex));
            if(State.choices[visibleIndex].disabled)return;
            int selected=State.choices[visibleIndex].slot;RecordNativeChoiceHistory(selected);
            if(State.nativeChoiceMode!=3){Set(State.choiceVariable,selected);State.nativeLastChoice=selected;}
            State.awaitingChoice=false;
        }
        private void Jump(int scene,string label)
        {
            if(!scenes.ContainsKey(scene))
            {
                // Legacy Chapter01 has one declared boundary, never hide missing later scenes in a full pack.
                if(scene==331&&chapter.firstDayScene==300&&scenes.Keys.All(id=>id<=330)) { State.ended=true; State.ending="第一日テスト終了 · 第二日へ"; return; }
                throw new InvalidOperationException("Unresolved scene "+scene+":"+label);
            }
            if(string.IsNullOrEmpty(label)) label="START";
            if(!labels[scene].TryGetValue(label,out int pc)) throw new InvalidOperationException("Missing target label "+scene+":"+label);
            State.scene=scene; State.pc=pc;
        }
        private bool Compare(double x,string op,double y)
        {
            // Original77790 compares the signed16 work values and immediates.
            x=(short)(int)x;y=(short)(int)y;
            switch(op) { case "eq": return x==y; case "ne":return x!=y; case "gt":return x>y;case "ge":return x>=y;case "lt":return x<y;case "le":return x<=y;case "and":return ((long)x&(long)y)!=0;default:throw new InvalidOperationException("Unknown comparison "+op); }
        }
        private Layer GetLayer(int slot) { var l=State.layers.Find(v=>v.slot==slot); if(l==null) { l=new Layer {slot=slot}; State.layers.Add(l); } return l; }
        private AudioChannel Channel(int id) { var a=State.audio.Find(v=>v.channel==id); if(a==null) { a=new AudioChannel {channel=id}; State.audio.Add(a); } return a; }
        private double Option(Command c,string name,double fallback)
        {
            foreach(var a in c.args) if(a.StartsWith("`"+name+":",StringComparison.Ordinal)) return Eval(a.Substring(name.Length+2));
            return fallback;
        }
        private RuntimeEvent Diagnostic(Command c,string reason)
        {
            var text=scenes[State.scene].name+" @"+c.offset+" "+c.source+": "+reason;
            if(!State.diagnostics.Any(d=>d.EndsWith(c.op+": "+reason,StringComparison.Ordinal))) { if(State.diagnostics.Count<256) State.diagnostics.Add(text); }
            if(Strict) throw new NotSupportedException(text);
            return RuntimeEvent.Of(EventKind.Diagnostic,c,text);
        }
        public RuntimeEvent Step()
        {
            if(State.ended) return RuntimeEvent.Of(EventKind.End,text:State.ending);
            if(NativeEffectWaitActive)return RuntimeEvent.Of(EventKind.Wait,new Command{op="STCF",args=Array.Empty<string>(),source="restored native effect wait"});
            if(State.awaitingChoice) return RuntimeEvent.Of(EventKind.Choices);
            if(State.awaitingLine){var message=RuntimeEvent.Of(EventKind.Dialogue,text:PageText());message.nativeTextAutoContinue=State.nativeTextAutoContinue;return message;}
            var scene=scenes[State.scene];
            if(State.pc>=scene.commands.Length) { State.ended=true;State.ending="シナリオ終了";return RuntimeEvent.Of(EventKind.End,text:State.ending); }
            var c=scene.commands[State.pc++]; var op=c.op;
            if(!NativeScriptScanning&&NativeScanAudioSession.IsTrackedCommand(op)&&
                NativeAudioRequestAdapter.BeforeNormalCommand(State,c,Get,HasNativeAudioAsset,
                    ref State.nativeScanAudioMetadata,ref State.nativeDelayedAudio,nativeDelayedAudioActions))
                return RuntimeEvent.Of(EventKind.Continue,c);
            switch(op)
            {
                case "ZZ": case "ZY":return RuntimeEvent.Of(EventKind.Continue,c);
                case "SHK2":ConfigureNativeOtherShake(c,2);return RuntimeEvent.Of(EventKind.Stage,c);
                case "SSW2":ConfigureNativeOtherShake(c,3);return RuntimeEvent.Of(EventKind.Stage,c);
                case "SQK2":ConfigureNativeShake(c);return RuntimeEvent.Of(EventKind.Stage,c);
                case "SQS2":StopNativeShake(c,1);return RuntimeEvent.Of(EventKind.Stage,c);
                case "SHS2":StopNativeShake(c,2);return RuntimeEvent.Of(EventKind.Stage,c);
                case "SSS2":StopNativeShake(c,3);return RuntimeEvent.Of(EventKind.Stage,c);
                case "SHOK":return ConfigureNativeGlobalShake(c);
                case "SHAF":return StopNativeGlobalShake(c);
                case "SBAS":case "SACL":return ExecuteNativeRemainingLayer(c);
                case "STTR":case "STNS":case "SPRD":case "SPRC":case "FCLN":case "FCSP":case "SPFC":case "MSQK":case "STQK":return ExecuteNativeFullStoryEffect(c);
                case "SESP":return StopNativeEffect(c);
                case "SOXY":return ConfigureNativeLayerOffset(c);
                case "FADE":return ConfigureNativeGlobalFade(c);
                case "STRA":return ConfigureNativeStra(c);
                case "WTSV":return RuntimeEvent.Of(EventKind.Continue,c); // Switch dispatcher has no handler.
                case "WKST":
                    var name=A(c,0); var value=N(c,2); var assign=A(c,1);
                    switch(assign) {case "eq":Set(name,value);break;case "add":Set(name,Get(name)+value);break;case "sub":Set(name,Get(name)-value);break;default:throw new InvalidOperationException("Unknown assignment "+assign);}
                    return RuntimeEvent.Of(EventKind.Continue,c);
                case "WKAD":Set(A(c,0),Get(A(c,0))+N(c,1));return RuntimeEvent.Of(EventKind.Continue,c);
                case "WKOR":Set(A(c,0),(long)Get(A(c,0))|(long)N(c,1));return RuntimeEvent.Of(EventKind.Continue,c);
                // IF__ is the conditional block's failure edge: false jumps.
                case "IF__":if(!Compare(N(c,0),A(c,1),N(c,2))) Jump(State.scene,A(c,3));return RuntimeEvent.Of(EventKind.Continue,c);
                case "IFSC":case "IFUR":case "SELA":case "SELS":case "NOP_":case "TRPY":case "XSTP":case "XRSM":return ExecuteNativeFullStoryControl(c);
                case "GOTO":Jump(State.scene,A(c,0));return RuntimeEvent.Of(EventKind.Continue,c);
                case "JUMP":int targetScene=(int)N(c,0);AdvanceNativeProgress(State.scene,targetScene);Jump(targetScene,A(c,1,"START"));return RuntimeEvent.Of(EventKind.Continue,c);
                case "PGST":State.page=(int)N(c,0);return RuntimeEvent.Of(EventKind.Continue,c);
                case "WNTY":State.pageEnds=N(c,0)!=0;return RuntimeEvent.Of(EventKind.Continue,c);
                case "ZM":return ExecuteNativeMessage(c);
                case "MSAD":return ExecuteNativeMessage(c,true);
                case "CLO2":case "CLO3":case "CLO4":case "CLO5":ClearNativeMessages();return RuntimeEvent.Of(EventKind.ClearText,c,seconds:op=="CLO4"||op=="CLO5"?N(c,0)/1000:0);
                case "SELR":
                    int slot=(int)N(c,0);if(slot==0) State.choices.Clear();
                    var reference=Regex.Match(A(c,1),@"^\$(\d+)$");
                    int lineId=reference.Success?int.Parse(reference.Groups[1].Value,CultureInfo.InvariantCulture):-1;
                    State.choices.Add(new Choice {slot=slot,lineId=lineId,text=NativeMessageTokens.Expand(A(c,1),Text),disabled=(short)(int)N(c,2,-1)==1});return RuntimeEvent.Of(EventKind.Continue,c);
                case "SELD":State.nativeChoiceMode=1;BeginNativeChoiceHistory((short)(int)N(c,1,-1));State.choiceVariable=A(c,0);State.awaitingChoice=true;return RuntimeEvent.Of(EventKind.Choices,c);
                case "GOTS":
                    int selected=(int)Get(A(c,0));if(selected+1>=c.args.Length || selected<0) throw new InvalidOperationException("Choice branch outside jump table");
                    Jump(State.scene,A(c,selected+1));State.choices.Clear();return RuntimeEvent.Of(EventKind.Continue,c);
                case "STCH":case "SCH2":
                    int layerSlot=(int)N(c,0);var layer=GetLayer(layerSlot);
                    int inheritedSlot=A(c,18)==""?-1:(int)N(c,18);
                    bool inheritsImage=(uint)inheritedSlot<40;
                    if(inheritsImage)
                    {
                        // 60840 resets destination scale before the source copy;
                        // copying a slot to itself therefore reads that reset.
                        if(inheritedSlot==layerSlot){layer.scaleX=layer.scaleY=1;var rawScale=CaptureState(layer);rawScale.scaleMilliX=rawScale.scaleMilliY=1000;rawScale.scaleResidualX=rawScale.scaleResidualY=0;rawScale.scaleFromAnimation=false;rawScale.known|=(1<<9)|(1<<10);}
                        var inherited=State.layers.Find(l=>l.slot==inheritedSlot);
                        // Original62140 initializes all40 permanent pending records,
                        // even when no image has ever occupied the source slot.
                        if(inherited==null&&(uint)inheritedSlot<40)inherited=new Layer{slot=inheritedSlot,x=0,y=0,priority=0};
                        if(inherited==null)return Diagnostic(c,"Referenced source layer is outside original storage");
                        var replacement=inherited.Copy();replacement.slot=layerSlot;
                        // Original SCH2 keeps the target's saved noise pair;
                        // its argument18 copy does not include13b4/13dc.
                        replacement.nativeNoiseMode=layer.nativeNoiseMode;replacement.nativeNoiseClock=layer.nativeNoiseClock;
                        State.layers[State.layers.IndexOf(layer)]=replacement;layer=replacement;
                        // Original60840 redirects all pending crop and parent
                        // links after copying, before explicit argument overrides.
                        // The committed display retains its old links until FADS.
                        foreach(var dependent in State.layers)
                        {
                            if(dependent.cropReference==inheritedSlot)dependent.cropReference=layerSlot;
                            if(dependent.parentSlot==inheritedSlot)dependent.parentSlot=layerSlot;
                        }
                    }
                    else {layer.scaleX=layer.scaleY=1;var rawScale=CaptureState(layer);rawScale.scaleMilliX=rawScale.scaleMilliY=1000;rawScale.scaleResidualX=rawScale.scaleResidualY=0;rawScale.scaleFromAnimation=false;rawScale.known|=(1<<9)|(1<<10);}
                    layer.animation=layer.animationFrame=0;layer.animationPaused=false;
                    if(op=="STCH"&&!inheritsImage){layer.animation=layer.animationFrame=0;layer.animationPaused=false;layer.shakePosition=layer.shakeOther=null;layer.cropTween=null;layer.parentSlot=-1;layer.cropIndependent=false;layer.tweens.Clear();layer.rotation=0;layer.scaleX=layer.scaleY=1;layer.uniformScale=1;layer.blend=layer.filter=0;layer.cropX=layer.cropY=layer.cropWidth=layer.cropHeight=layer.cropMode=layer.cropMargin=layer.deformRotation=0;layer.cropReference=-1;layer.red=layer.green=layer.blue=layer.brightness=layer.contrast=1;}
                    InitializeNativeLayerOffset(c,layer);
                    InitializeNativeStra(c,layer);
                    InitializeNativeScaleMode(c,layer);
                    layer.asset=A(c,1,layer.asset).ToUpperInvariant();layer.x=N(c,2,layer.x);layer.y=N(c,3,layer.y);
                    layer.uniformScale=N(c,4,layer.uniformScale*1000)/1000;
                    layer.alpha=Math.Max(0,Math.Min(1,N(c,5,op=="STCH"&&!inheritsImage?255:layer.alpha*255)/255));layer.priority=(int)N(c,6,op=="STCH"&&!inheritsImage?layerSlot*10:layer.priority);
                    if(imageInfo.TryGetValue(layer.asset,out var image))
                    {
                        layer.centerX=image.centerX;layer.centerY=image.centerY;
                        layer.gridX=string.IsNullOrEmpty(image.variantBase)?0:int.Parse(image.key.Substring(image.key.Length-5,2),CultureInfo.InvariantCulture);
                        layer.gridY=string.IsNullOrEmpty(image.variantBase)?0:int.Parse(image.key.Substring(image.key.Length-2),CultureInfo.InvariantCulture);
                        SetGrid(layer,(int)N(c,9,layer.gridX),(int)N(c,10,layer.gridY),true);
                    }
                    ConfigureNativeCrop(layer,c);
                    InitializePendingCapture(layer,op=="STCH"&&!inheritsImage);
                    ResetNativeRetainedImage(c,layer.slot);
                    return RuntimeEvent.Of(EventKind.Stage,c);
                case "STPV":
                    var pivot=GetLayer((int)N(c,0));imageInfo.TryGetValue(pivot.asset??"",out var pivotImage);
                    Media pivotBasis=null;if(pivotImage!=null&&!string.IsNullOrEmpty(pivotImage.variantBase))imageInfo.TryGetValue(pivotImage.variantBase,out pivotBasis);
                    if(A(c,1)!="")
                    {
                        pivot.centerX=(((float)(short)(int)N(c,1)*1.875f)/.46875f)*.33333334f;
                        if(pivotBasis!=null)pivot.centerX+=pivotImage.centerX-pivotBasis.centerX;
                    }
                    if(A(c,2)!="")
                    {
                        pivot.centerY=((((float)(short)(int)N(c,2)*1.875f*576)/272)*362)/1080;
                        if(pivotBasis!=null)pivot.centerY+=pivotImage.centerY-pivotBasis.centerY;
                    }
                    var livePivot=State.visibleLayers.Find(l=>l.slot==pivot.slot);if(livePivot!=null){livePivot.centerX=pivot.centerX;livePivot.centerY=pivot.centerY;}
                    if(A(c,3)!=""){pivot.rotation=(short)(int)N(c,3)/100.0;{var rawPivot=CaptureState(pivot);rawPivot.rotationCenti=(short)(int)N(c,3);rawPivot.known|=1<<8;}}
                    return RuntimeEvent.Of(EventKind.Stage,c);
                case "STCC":int remove=(int)N(c,0);if(remove<0) State.layers.Clear();else State.layers.RemoveAll(l=>l.slot==remove);return RuntimeEvent.Of(EventKind.Stage,c);
                case "STCP":
                    // Original62ac4/62ac8 ignores unsigned slot values above39.
                    int prioritySlot=(int)N(c,0);if((uint)prioritySlot>=40)return RuntimeEvent.Of(EventKind.Continue,c);
                    GetLayer(prioritySlot).priority=(int)N(c,1);return RuntimeEvent.Of(EventKind.Stage,c);
                case "STCL":return TranslateNativeLayer(c);
                case "STRC":return CropNativeLayer(c);
                case "STZ4":
                    // Original62d6c/62d70 rejects unsigned slot values above39.
                    int scaleSlot=(int)N(c,0);if((uint)scaleSlot>=40)return RuntimeEvent.Of(EventKind.Continue,c);
                    var scale=GetLayer(scaleSlot);
                    scale.nativeScaleMode=unchecked((byte)(int)N(c,7,scale.nativeScaleMode));
                    var scaleLive=State.visibleLayers.Find(l=>l.slot==scale.slot);if(scaleLive!=null)scaleLive.nativeScaleMode=scale.nativeScaleMode;
                    int nativeScaleX=(short)(int)N(c,3,NativeIntegerTarget(scale,9)),nativeScaleY=(short)(int)N(c,4,NativeIntegerTarget(scale,10));
                    int nativeStartX=(short)(int)N(c,1,NativeIntegerTarget(scale,9)),nativeStartY=(short)(int)N(c,2,NativeIntegerTarget(scale,10));
                    Tween(scale,9,nativeStartX/1000f,nativeScaleX/1000f,(int)N(c,5),(int)N(c,6));
                    Tween(scale,10,nativeStartY/1000f,nativeScaleY/1000f,(int)N(c,5),(int)N(c,6));
                    bool scaleInstant=(long)(int)N(c,5)*60/1000==0;
                    CaptureIntegerTarget(scale,9,nativeScaleX,scaleInstant?0:nativeStartX*.001f-nativeScaleX*.001f);CaptureIntegerTarget(scale,10,nativeScaleY,scaleInstant?0:nativeStartY*.001f-nativeScaleY*.001f);
                    return RuntimeEvent.Of(EventKind.Stage,c);
                case "STRT":
                    var rotate=GetLayer((int)N(c,0));int rotateStart=(int)N(c,1,NativeIntegerTarget(rotate,8)),rotateEnd=(int)N(c,2);Tween(rotate,8,rotateStart/100f,rotateEnd/100f,(int)N(c,3),(int)N(c,4));CaptureIntegerTarget(rotate,8,rotateEnd,(long)(int)N(c,3)*60/1000==0?0:(short)(rotateStart-rotateEnd));return RuntimeEvent.Of(EventKind.Stage,c);
                case "STGS":
                    var opacity=GetLayer((int)N(c,0));Tween(opacity,5,(float)(Math.Max(0,Math.Min(255,N(c,1,Target(opacity,5)*255)))/255),(float)(Math.Max(0,Math.Min(255,N(c,2)))/255),(int)N(c,3),(int)N(c,4));return RuntimeEvent.Of(EventKind.Stage,c);
                // Original77790 consumes all51 active FANX literals without a
                // handler, state write, display submission or frame yield.
                case "FANX":return RuntimeEvent.Of(EventKind.Continue,c);
                case "FADS":
                    if(NativeScriptScanning)return RuntimeEvent.Of(EventKind.Continue,c);
                    State.nativeTransitionMode=(int)N(c,0);State.nativeTransitionMask=(int)N(c,2);State.nativeTransitionDurationMs=(int)N(c,1);
                    // Original60610 binds4b4c0 globally, shared with STTR.
                    State.nativeTopMaskResource=State.nativeTransitionMask>0?State.nativeTransitionMask-1:-1;
                    if(!DeferNativeStageCommit)CommitPendingNativeStage();
                    return RuntimeEvent.Of(EventKind.Stage,c,seconds:State.nativeTransitionDurationMs/1000.0);
                case "SGMA":
                    if(NativeScriptScanning)return CaptureNativeAutoScanAnimation(c);
                    int captureSlot=(int)N(c,0),captureId=(int)N(c,1),captureRow=(int)N(c,2);
                    if((uint)captureSlot>=40||captureId<=0)return RuntimeEvent.Of(EventKind.Continue,c);
                    if(!CaptureAnimationKey(captureSlot,captureId,captureRow))return Diagnostic(c,"Original animation capture key is absent");
                    return RuntimeEvent.Of(EventKind.Continue,c);
                case "STMA":
                    // Original996e4/996e8 rejects the slot before reading animation data.
                    int animationSlot=(int)N(c,0);if((uint)animationSlot>=40)return RuntimeEvent.Of(EventKind.Continue,c);
                    var animated=GetLayer(animationSlot);animated.animation=(int)N(c,1);animated.animationFrame=0;animated.animationOption=(int)N(c,3);
                    if(animated.animation>0&&!animations.ContainsKey(animated.animation))return Diagnostic(c,"Original animation table entry is absent");
                    SampleAnimation(animated);
                    var live=NativeLiveLayer(animated.slot);if(live!=null){var previous=live.Copy();live.animation=animated.animation;live.animationFrame=0;live.animationOption=animated.animationOption;SampleAnimation(live,true);if(!NativeScriptScanning)MirrorNativeOrdinaryAnimation(animated,live,previous,true);}
                    return RuntimeEvent.Of(EventKind.Stage,c);
                case "SNX2":case "SNX3":
                    // Original 0x4030 / 0x4120 writes the active layer and saved stage together.
                    int toneSlot=(int)N(c,0,-1);if(toneSlot<0)return RuntimeEvent.Of(EventKind.Continue,c);
                    var tone=GetLayer(toneSlot);float toneValue=op=="SNX2"?(float)(int)N(c,1)/255f+1f:(float)(int)N(c,1)*.01f+1f;
                    if(op=="SNX2")tone.brightness=toneValue;else tone.contrast=toneValue;
                    var visibleTone=State.visibleLayers.Find(l=>l.slot==toneSlot);if(visibleTone!=null){if(op=="SNX2")visibleTone.brightness=toneValue;else visibleTone.contrast=toneValue;}
                    return RuntimeEvent.Of(EventKind.Stage,c);
                case "STBR":
                    // Original62518/6251c ignores invalid slots, including negatives.
                    int blendSlot=(int)N(c,0);if((uint)blendSlot>=40)return RuntimeEvent.Of(EventKind.Continue,c);
                    GetLayer(blendSlot).blend=(int)N(c,1);return RuntimeEvent.Of(EventKind.Stage,c);
                case "STRR":RotateNativeCrop(c);return RuntimeEvent.Of(EventKind.Stage,c);
                case "SPMA":PauseNativeAnimations(c);return RuntimeEvent.Of(EventKind.Continue,c);
                case "STCF":return ConfigureNativeEffectWait(c);
                // Original Switch dispatcher has no SNX4 handler (0x77814).
                case "SNX4":return RuntimeEvent.Of(EventKind.Continue,c);
                case "IFP4":case "IFNX":return ExecuteNativeExtraConditional(c);
                case "STEC":
                    var filtered=GetLayer((int)N(c,0));filtered.filter=(int)N(c,1);
                    if(filtered.filter==1){uint color=ParseColor(A(c,2));filtered.red=((color>>16)&255)/255.0;filtered.green=((color>>8)&255)/255.0;filtered.blue=(color&255)/255.0;}
                    else filtered.red=filtered.green=filtered.blue=1;
                    return RuntimeEvent.Of(EventKind.Stage,c);
                case "WTTM":return RuntimeEvent.Of(EventKind.Wait,c,seconds:N(c,0)/1000);
                case "VPLY":case "VPL2":var voice=Channel(-1);voice.asset=A(c,0).ToUpperInvariant();voice.loop=false;voice.sample=0;voice.finished=false;voice.fadeFrames=voice.fadeFrame=0;voice.stopAfterFade=false;return RuntimeEvent.Of(EventKind.Audio,c);
                case "MPLY":return PlayNativeMusic(c);
                case "SEPL":return PlayNativeEffect(c);
                case "SEFD":int ac=(int)N(c,0);foreach(var a in State.audio.Where(a=>ac<0?a.channel>=0:a.channel==ac).ToArray())FadeAudio(a,0,Option(c,"001",0),true);return RuntimeEvent.Of(EventKind.Audio,c,seconds:Option(c,"001",0)/1000);
                case "SEVL":var volume=Channel((int)N(c,0));FadeAudio(volume,Option(c,"017",100)/100,Option(c,"001",0));return RuntimeEvent.Of(EventKind.Audio,c,seconds:Option(c,"001",0)/1000);
                case "MVOL":return VolumeNativeMusic(c);
                case "MFAD":return FadeNativeMusic(c);
                case "VCWT":return RuntimeEvent.Of(EventKind.Wait,c);
                case "TOMP":return RuntimeEvent.Of(EventKind.Movie,c,text:"MOVIE:"+A(c,0));
                case "TOMW":return RuntimeEvent.Of(EventKind.Wait,c);
                case "ATSV":return RuntimeEvent.Of(EventKind.Continue,c);
                case "RDST":if(A(c,0)=="")return RuntimeEvent.Of(EventKind.Continue,c);int enteredNode=(int)N(c,0);if((uint)enteredNode<576)AddNativeFlag(State.globalEnteredNodeFlags,enteredNode);return RuntimeEvent.Of(EventKind.Continue,c);
                case "RTST":if(A(c,0)=="")return RuntimeEvent.Of(EventKind.Continue,c);ReadNativeNode((int)N(c,0));return RuntimeEvent.Of(EventKind.Continue,c);
                case "RDED":if(A(c,0)=="")return RuntimeEvent.Of(EventKind.Continue,c);int completedNode=(int)N(c,0);var completion=RuntimeEvent.Of(EventKind.Continue,c);completion.nativeNodeCompleted=(uint)completedNode<576&&completedNode==State.currentNode&&State.readNodeFlags.Contains(completedNode);if(completion.nativeNodeCompleted)AddNativeFlag(State.globalCompletedNodeFlags,completedNode);return completion;
                case "STCG":RegisterNativeCgCommand(c);return RuntimeEvent.Of(EventKind.Continue,c);
                case "RDAS":return RuntimeEvent.Of(EventKind.Continue,c);
                // Original dispatcher only sets the one-shot music carry flag;
                // the audio request observer owns that write before this branch.
                case "RTM2":return RuntimeEvent.Of(EventKind.Continue,c);
                case "RTMN":case "RTM_":case "END_":
                    State.ended=true;State.ending="シナリオ終了";
                    var sceneExit=RuntimeEvent.Of(EventKind.End,c,State.ending);sceneExit.nativeSceneExitCode=c.op=="END_"?1:2;return sceneExit;
                default:return Diagnostic(c,"演出参数尚未还原；预览保留静态画面");
            }
        }
    }
}
