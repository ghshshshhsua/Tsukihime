namespace Moonlit.Core
{
    public static class NativeAudioSamplePosition
    {
        // Original1206b8 compares the signed requested offset as uint64 against
        // the stream end when its header loop flag is zero. All17 active BGM
        // Nintendo Opus headers have no intrinsic loop; script049 is separate.
        public static bool CanStart(int requested,int sampleCount)=>sampleCount>0&&requested>=0&&requested<sampleCount;
    }
}
