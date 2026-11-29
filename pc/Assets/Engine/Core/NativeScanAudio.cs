using System;
using System.Linq;
namespace Moonlit.Core
{
    [Serializable] public sealed class NativeScanAudioMetadata
    {
        public int format;
        public static NativeScanAudioMetadata Fresh()=>new NativeScanAudioMetadata{format=1};
        public int music=-1,musicVolume=100;
        public bool unresolvedDelayedAudio,preserveMusicOnEnd;
        public string pendingVoice,historyVoice;
        public NativeScanSeMetadata[] se=Enumerable.Range(0,20).Select(_=>new NativeScanSeMetadata()).ToArray();
        public NativeScanAudioMetadata Copy()=>new NativeScanAudioMetadata{format=format,music=music,musicVolume=musicVolume,unresolvedDelayedAudio=unresolvedDelayedAudio,preserveMusicOnEnd=preserveMusicOnEnd,pendingVoice=pendingVoice,historyVoice=historyVoice,se=se.Select(x=>x.Copy()).ToArray()};
        public void ClearSceneEnd(bool preserveMusic=false)
        {
            if(!preserveMusic&&!preserveMusicOnEnd)music=-1;
            preserveMusicOnEnd=false;pendingVoice=historyVoice=null;unresolvedDelayedAudio=false;
            se=Enumerable.Range(0,20).Select(_=>new NativeScanSeMetadata{volume=-1}).ToArray();
        }
        // PC-state import, not an assertion that AudioChannel represents all native device metadata.
        public static NativeScanAudioMetadata Import(RuntimeState state)
        {
            var result=new NativeScanAudioMetadata();
            foreach(var a in state.audio)
            {
                if(a.channel==-2){if(a.asset!=null&&a.asset.StartsWith("BGM:",StringComparison.Ordinal)&&int.TryParse(a.asset.Substring(4),out var id))result.music=a.stopAfterFade?-1:id;result.musicVolume=a.nativeFade?a.nativeScriptVolume:(int)(a.volume*100);}
                else if(a.channel>=0&&a.channel<20){var s=result.se[a.channel];s.requestedAsset=a.asset;s.lastLoopAsset=a.loop&&!a.stopAfterFade?a.asset:null;s.loop=a.loop?1:0;s.volume=(int)(a.volume*100);s.actorClassification=a.nativeActorClassification;}
            }
            return result;
        }
    }
    [Serializable] public sealed class NativeScanSeMetadata
    {
        public string requestedAsset,lastLoopAsset;
        public int loop,volume=100,pan,extra,actorClassification;
        public NativeScanSeMetadata Copy()=>(NativeScanSeMetadata)MemberwiseClone();
    }
    // Isolated synchronous scan adapter. This never ticks, loads, yields or plays audio.
    public sealed class NativeScanAudioSession
    {
        public NativeScanAudioMetadata Metadata {get;private set;}
        readonly Func<string,double> get;readonly Func<string,bool> hasAsset;
        Command prepared;Action commit;bool completed;bool nativeScan=true;
        NativeScanAudioSession(RuntimeState state,Func<string,double> get,Func<string,bool> hasAsset,NativeScanAudioMetadata saved)
        {
            this.get=get??(_=>0);this.hasAsset=hasAsset??throw new ArgumentNullException(nameof(hasAsset));Metadata=(saved??NativeScanAudioMetadata.Import(state)).Copy();
            if(Metadata.se==null||Metadata.se.Length!=20||Metadata.se.Any(s=>s==null))throw new ArgumentException("Invalid scan audio metadata");
            if(Metadata.format!=1)throw new InvalidOperationException("Legacy or incomplete native audio requests forbid scan");
            if(Metadata.unresolvedDelayedAudio)throw new InvalidOperationException("Unresolved original068 audio task forbids scan");
            state.audio.Clear(); // Original5ef10(0): stop devices, retain requested metadata.
        }
        public static NativeScanAudioSession Enter(RuntimeState state,Func<string,double> get,Func<string,bool> hasAsset,NativeScanAudioMetadata saved=null)=>new NativeScanAudioSession(state,get,hasAsset,saved);
        NativeScanAudioSession(Func<string,double> get,Func<string,bool> hasAsset,NativeScanAudioMetadata saved)
        {this.get=get??(_=>0);this.hasAsset=hasAsset??throw new ArgumentNullException(nameof(hasAsset));Metadata=saved.Copy();nativeScan=false;}
        public static NativeScanAudioMetadata ObserveNormal(RuntimeState state,Command c,Func<string,double> get,Func<string,bool> hasAsset,NativeScanAudioMetadata saved,bool replayScript=false)
        {
            var session=new NativeScanAudioSession(get,hasAsset,saved??NativeScanAudioMetadata.Import(state));
            if(replayScript&&(c.op=="VPLY"||c.op=="VPL2"))return session.Metadata;
            session.nativeScan=replayScript;
            // Ordinary068 registers66200 and returns before requested arrays change.
            // Its task clock is deliberately unimplemented; retaining this flag prevents
            // a later scan from silently overwriting deferred native state.
            if(!replayScript&&(c.op=="SEPL"||c.op=="SEFD"||c.op=="SEVL")&&c.args.Any(a=>a.StartsWith("`068:",StringComparison.Ordinal)))session.Metadata.unresolvedDelayedAudio=true;
            else {session.BeforeCommand(state,c);session.commit?.Invoke();}
            return session.Metadata;
        }
        public static bool IsTrackedCommand(string op)
        {
            switch(op){case "MPLY":case "MFAD":case "MVOL":case "SEPL":case "SEFD":case "SEVL":case "SESP":case "VPLY":case "VPL2":case "VCLR":case "RTM2":case "RTMN":case "RTM_":case "END_":return true;default:return false;}
        }
        double Number(Command c,int i,double fallback=0)=>i<c.args.Length&&!string.IsNullOrEmpty(c.args[i])?Expression.Evaluate(c.args[i],get):fallback;
        int Short(Command c,int i,int fallback=0)=>(short)(int)Number(c,i,fallback);
        int Option(Command c,string key,int fallback)
        {
            string prefix="`"+key+":";foreach(var a in c.args)if(a.StartsWith(prefix,StringComparison.Ordinal))return (short)(int)Expression.Evaluate(a.Substring(prefix.Length),get);return fallback;
        }
        string Asset(Command c,int i)=>i<c.args.Length?c.args[i].ToUpperInvariant():"";
        public void BeforeCommand(RuntimeState state,Command c)
        {
            if(completed||prepared!=null)throw new InvalidOperationException("Unbalanced scan audio command");
            prepared=c;commit=null;
            switch(c.op)
            {
                case "RTM2":commit=()=>Metadata.preserveMusicOnEnd=true;break;
                case "END_":case "RTM_":if(!nativeScan)commit=()=>Metadata.ClearSceneEnd();break;
                case "RTMN":if(!nativeScan)commit=()=>Metadata.ClearSceneEnd(true);break;
                case "MPLY":int music=Short(c,0),gain=Option(c,"017",100);commit=()=>{Metadata.music=music<0?-1:music;if(music>=0)Metadata.musicVolume=gain;};break;
                case "MFAD":commit=()=>Metadata.music=-1;break;
                case "MVOL":int target=Option(c,"017",0);commit=()=>Metadata.musicVolume=target;break;
                case "SEPL":
                    int ch=Short(c,0)%20,loop=Short(c,1);if(ch<0)throw new InvalidOperationException("Negative SEPL channel is not a supported native scan fixture");
                    string asset=Asset(c,2);asset=hasAsset(asset)?asset:null;int volume=Option(c,"017",-1);int pan=Option(c,"018",0);
                    bool tagged=c.args.Any(a=>a.StartsWith("`070:",StringComparison.Ordinal));int classification=tagged?unchecked((sbyte)Option(c,"070",0)):0;
                    commit=()=>{var s=Metadata.se[ch];s.requestedAsset=asset;if(loop==1&&s.lastLoopAsset==asset&&s.loop==1&&s.volume>0)return;s.loop=loop==1?1:0;s.lastLoopAsset=loop==1?asset:null;s.actorClassification=classification;s.volume=tagged&&!NativeActorAudio.Enabled(state,classification)?0:volume<0?100:volume;s.pan=pan;};break;
                case "SEFD":int channel=Short(c,0)%20;commit=()=>{for(int i=0;i<20;i++)if(channel<0||i==channel){Metadata.se[i].lastLoopAsset=null;Metadata.se[i].volume=0;}};break;
                case "SESP":int stopped=Short(c,0)%20;commit=()=>{for(int i=0;i<20;i++)if(stopped<0||i==stopped){Metadata.se[i].requestedAsset=null;Metadata.se[i].lastLoopAsset=null;}};break;
                case "SEVL":
                    if(!nativeScan){int seChannel=Short(c,0)%20;if(seChannel<0)throw new InvalidOperationException("Negative SEVL channel is unsupported");int seTarget=Math.Max(0,Math.Min(100,Option(c,"017",0)));commit=()=>Metadata.se[seChannel].volume=seTarget;}
                    break; // Original6ae10 persistent volume assignment is inside !scan branch.
                case "VPLY":case "VPL2":string voice=Asset(c,0);voice=hasAsset(voice)?voice:null;commit=()=>{Metadata.historyVoice=voice;Metadata.pendingVoice=c.op=="VPL2"?null:voice;};break;
                case "VCLR":commit=()=>{Metadata.pendingVoice=null;Metadata.historyVoice=null;};break;
            }
        }
        public void AfterCommand(RuntimeState state,Command c)
        {
            if(completed||prepared!=c)throw new InvalidOperationException("Unbalanced scan audio command");
            commit?.Invoke();state.audio.Clear();prepared=null;commit=null;
        }
        public void Restore(RuntimeState state)
        {
            Finish(state);
            if(Metadata.music>=0)state.audio.Add(new AudioChannel{channel=-2,asset="BGM:"+Metadata.music,loop=true,volume=Metadata.musicVolume*.01,nativeScriptVolume=Metadata.musicVolume});
            for(int i=0;i<20;i++){var s=Metadata.se[i];if(s.loop>0&&!string.IsNullOrEmpty(s.lastLoopAsset)){s.requestedAsset=s.lastLoopAsset;state.audio.Add(new AudioChannel{channel=i,asset=s.lastLoopAsset,loop=true,volume=s.volume*.01,nativeActorClassification=s.actorClassification});}}
        }
        public void CompleteWithoutRestore(RuntimeState state)=>Finish(state);
        // Call after Restore for original END_/RTM_ cleanup5f200; RTMN sets preserveMusic.
        public void ClearForSceneEnd(RuntimeState state,bool preserveMusic=false)
        {
            if(!completed)throw new InvalidOperationException("Restore or complete scan before scene cleanup");
            preserveMusic|=Metadata.preserveMusicOnEnd;
            state.audio.RemoveAll(a=>a.channel!=-2||!preserveMusic);
            Metadata.ClearSceneEnd(preserveMusic);
        }
        void Finish(RuntimeState state){if(completed||prepared!=null)throw new InvalidOperationException("Unbalanced scan audio completion");state.audio.Clear();completed=true;}
    }
}
