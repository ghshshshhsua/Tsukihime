using System;
using System.Collections.Generic;
using System.Linq;
namespace Moonlit.Core
{
    [Serializable] public sealed class Chapter { public int format; public bool nativeSceneIds; public int entryScene; public int firstDayScene; public string title; public Scene[] scenes; public Line[] lines; public Media[] media; public NativeAnimationData[] animations; public NativeFilter[] filters; public NativeStoryProgressData progress; public string[] nativeUnmappedAudio,nativeUnmappedPreloads; }
    [Serializable] public sealed class Scene { public int id; public string name; public Command[] commands; public string sha256; public string[] labels; }
    [Serializable] public sealed class Command { public string op; public string[] args; public int offset; public string source; }
    [Serializable] public sealed class Line { public int id; public string ja; }
    [Serializable] public sealed class Media { public string key; public string path; public string kind; public int width; public int height; public float logicalWidth; public float logicalHeight; public string source; public string variantBase; public float centerX,centerY; public int nativeIndex,nativeQuality,nativeFlags; public int cgSourceWidth,cgSourceHeight; }
    [Serializable] public sealed class Variable { public string name; public double value; }
    [Serializable] public sealed class Choice { public int slot; public int lineId; public string text; public bool disabled; }
    [Serializable] public sealed class NativeKeyframe { public int[] values; }
    [Serializable] public sealed class NativeAnimationData { public int id,duration,loopStart; public long propertyMask; public NativeKeyframe[] keys; }
    [Serializable] public sealed class NativeFilter { public int id; public float[] values; }
    [Serializable] public sealed class NativeStoryProgressData { public int[] sceneNodes,jumpNodes; public NativeStoryTransition[] transitions; }
    [Serializable] public sealed class NativeStoryTransition { public int fromNode,toNode; public int[] globalFlags,runtimeFlags; }
    [Serializable] public sealed class NativeTween { public int property,frames,frame,curve; public float start,target; }
    [Serializable] public sealed class Layer
    {
        public int slot; public string asset; public double x=240,y=136,scaleX=1,scaleY=1,uniformScale=1,alpha=1,rotation;
        public int priority,blend,filter,gridX,gridY,cropX,cropY,cropWidth,cropHeight,cropMode,cropMargin,deformRotation; public double red=1,green=1,blue=1,brightness=1,contrast=1;
        public int cropReference=-1; public float centerX,centerY; public int animation,animationFrame,animationOption; public bool animationPaused; public List<NativeTween> tweens=new List<NativeTween>();
        public NativeShakeState shakePosition,shakeOther; public NativeCropTween cropTween;
        public NativeCaptureState nativeCapture;
        public int parentSlot=-1;public bool cropIndependent;
        // SOXY: signed-short pending/live offsets, applied after hierarchy transforms.
        public int nativeOffsetX,nativeOffsetY;
        public int nativeScaleMode;
        public int nativeStraMode;public NativeStraState nativeStra;
        public int nativeTopMask=-1,nativeNoiseMode,nativeNoiseClock;public NativeNoiseState nativeNoise;
        public Layer Copy() { var copy=(Layer)MemberwiseClone();copy.tweens=tweens.Select(t=>new NativeTween{property=t.property,frames=t.frames,frame=t.frame,curve=t.curve,start=t.start,target=t.target}).ToList();copy.cropTween=cropTween?.Copy();copy.shakePosition=shakePosition?.Copy();copy.shakeOther=shakeOther?.Copy();copy.nativeStra=nativeStra?.Copy();copy.nativeNoise=nativeNoise?.Copy();copy.nativeCapture=nativeCapture?.Copy();return copy; }
    }
    [Serializable] public sealed class AudioChannel { public int channel; public string asset; public bool loop; public double volume=1; public int sample; public bool finished; public int fadeFrames,fadeFrame; public double fadeStart; public bool stopAfterFade; public bool nativeFade; public float nativeVolume,nativeTarget,nativeStep; public int nativeScriptVolume=100,nativeActorClassification; public double CurrentVolume=>nativeFade?nativeVolume*.01:fadeFrames>0?fadeStart+(volume-fadeStart)*Math.Min(1,(double)fadeFrame/fadeFrames):volume; }
    // Explicit provenance survives Unity serialization: null strings alone cannot distinguish an unknown legacy source from a known empty literal.
    [Serializable] public struct NativeMessageSource { public bool known; public string tokens; }
    [Serializable] public sealed class RuntimeState
    {
        public NativeMessageReadCursor nativeReadCursor;
        public NativeScanAudioMetadata nativeScanAudioMetadata;
        public NativeDelayedAudioState nativeDelayedAudio;
        public int version=1; public bool nativeSceneIds; public string contentHash; public int scene; public int pc; public int page; public int lineId=-1;
        public string language="ja"; public bool awaitingLine; public bool awaitingChoice; public bool ended; public bool clearNext;
        public bool pageEnds; public string choiceVariable; public List<Variable> variables=new List<Variable>();
        // Native ae0aa0 stores the confirmed choice independently of the destination variable.
        public int nativeLastChoice;
        // 1=story SELD, 2=SELS system prompt, 3=SELA day-start prompt (ae09e8).
        public int nativeChoiceMode;
        public int nativeChoiceHistoryId=-1;public bool nativeChoiceWasRead;public byte[] nativeChoiceHistory=new byte[NativeChoiceHistory.Length];
        public bool nativeSceneSelectActive;
        public bool nativeScriptInputLock;
        // Current host settings, refreshed before ordinary commands and the delayed audio clock.
        public int nativeVoiceVolume=100;
        public uint nativeVoiceActorMask=uint.MaxValue;
        public List<int> pageLines=new List<int>(); public List<Choice> choices=new List<Choice>();
        public string nativeMessageTokens="";public List<string> pageTextOverrides=new List<string>();public List<NativeMessageSource> pageMessageSources=new List<NativeMessageSource>();public List<int> pageReadLineIds=new List<int>();
        public bool nativeTextAutoContinue,nativeTextNoBookmark;
        public List<Layer> layers=new List<Layer>(); public List<Layer> visibleLayers=new List<Layer>(); public bool stageCommitted; public List<AudioChannel> audio=new List<AudioChannel>();
        // Null means an older snapshot has no provenance for unloaded native slots.
        public int nativeRetainedLayerFormat;public List<Layer> nativeRetainedLayers;
        // SGMA overrides belong to the save/branch, never to the shared chapter.
        public List<NativeAnimationData> animationOverrides=new List<NativeAnimationData>();
        public long nativeEffectWaitMask;public int[] nativeEffectWaitFlags=new int[40];
        public NativeGlobalShakeState globalShake;
        public NativeGlobalFadeState globalFade;
        // Null means imported/unknown transition provenance. A fresh script device
        // initializes all forty pending types to zero (original 3c550).
        public int[] nativeTransitionTypes;
        public int nativeTransitionMode,nativeTransitionMask,nativeTransitionDurationMs;
        // Original4b4c0 binds one shared RULE texture (handle0x1c09).
        public int nativeTopMaskResource=-1;
        public ulong nativeSdkRandState;
        public uint nativeShakeRandomState;
        public NativeTinyMtState nativeShakeTinyMt;
        public int currentNode; public bool nodeReplay; public List<int> readNodeFlags=new List<int>(),secondaryNodeFlags=new List<int>(),globalSecondaryFlags=new List<int>(),globalEnteredNodeFlags=new List<int>(),globalCompletedNodeFlags=new List<int>();
        public List<NativePreloadEntry> nativePreloads=new List<NativePreloadEntry>();
        public NativeMessageShakeState nativeMessageShake;
        public NativeFocusLineState nativeFocusLines;
        public List<string> diagnostics=new List<string>(); public string ending;
    }
    public enum EventKind { Continue, Dialogue, Choices, Stage, Audio, Wait, ClearText, Movie, Diagnostic, End }
    public sealed class RuntimeEvent
    {
        public EventKind kind; public Command command; public string text; public double seconds; public bool nativeNodeCompleted,nativeTextAutoContinue;
        // Original77790 exit result: END_=1, RTM_/RTMN=2. The host owns
        // the subsequent title/save lifecycle; script exit is never a JUMP.
        public int nativeSceneExitCode;
        public static RuntimeEvent Of(EventKind kind,Command command=null,string text=null,double seconds=0) { return new RuntimeEvent {kind=kind,command=command,text=text,seconds=seconds}; }
    }
}

