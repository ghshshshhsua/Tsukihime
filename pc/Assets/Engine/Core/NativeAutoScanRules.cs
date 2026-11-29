namespace Moonlit.Core
{
 public enum NativeAutoScanStop {None,UnreadZ,ForcedZ,Bookmark,Movie,Choice,End,NodeReplayEnd}
 public readonly struct NativeAutoScanDisposition
 {
  public readonly NativeAutoScanStop stop;public readonly bool restoreAudio,suppressMovie;
  public NativeAutoScanDisposition(NativeAutoScanStop stop,bool restoreAudio=false,bool suppressMovie=false){this.stop=stop;this.restoreAudio=restoreAudio;this.suppressMovie=suppressMovie;}
 }
 public static class NativeAutoScanRules
 {
  // Normal original scan only. Its start eligibility excludes script/gallery
  // replay. The supplied argument is the native-evaluated numeric argument.
  public static NativeAutoScanDisposition AfterCommand(string op,int argument=0,bool movieArgumentPresent=true,bool readOnly=true,bool sourceWasRead=false,bool forceStop=false,bool nodeReplay=false,bool qualifiedNodeCompletion=false)
  {
   switch(op)
   {
    case "ZM":case "ZZ":case "ZY":
     if(forceStop)return new NativeAutoScanDisposition(NativeAutoScanStop.ForcedZ,true);
     return readOnly&&!sourceWasRead?new NativeAutoScanDisposition(NativeAutoScanStop.UnreadZ,true):default;
    case "ATSV":return (argument&8)==0?new NativeAutoScanDisposition(NativeAutoScanStop.Bookmark,true):default;
    case "TOMP":return movieArgumentPresent&&argument==7?new NativeAutoScanDisposition(NativeAutoScanStop.None,suppressMovie:true):new NativeAutoScanDisposition(NativeAutoScanStop.Movie);
    case "SELD":case "SELA":case "SELS":case "CHJC":return new NativeAutoScanDisposition(NativeAutoScanStop.Choice,true);
    case "END_":case "RTM_":case "RTMN":return new NativeAutoScanDisposition(NativeAutoScanStop.End,true);
    case "RDED":return nodeReplay&&qualifiedNodeCompletion?new NativeAutoScanDisposition(NativeAutoScanStop.NodeReplayEnd,true):default;
    // RDST, RDAS, JUMP, MSAD, CLO*, waits and ordinary commands do not stop.
    // RTM2 is not a stop: unsupported execution must fail preflight instead.
    default:return default;
   }
  }
 }
}
