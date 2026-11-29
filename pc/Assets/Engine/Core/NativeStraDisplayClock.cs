using System;
namespace Moonlit.Core
{
    public static class NativeStraDisplayClock
    {
        // cdd9c measures the previous profiler's elapsed nanoseconds. It truncates
        // to microseconds, scales by the float16683.349609375, adds77 then /100,
        // and clamps1..5. b0190 returns min(deviceCount,2). No fractional carry.
        public static int FromNanoseconds(long elapsedNanoseconds)
        {
            if(elapsedNanoseconds<0)throw new ArgumentOutOfRangeException(nameof(elapsedNanoseconds));
            float scaled=((float)(elapsedNanoseconds/1000)*100f)/16683.349609375f;
            ulong quantized=(ulong)scaled;
            ulong raw=(quantized+77)/100;
            return ReadDeviceFrames((int)Math.Max(1UL,Math.Min(5UL,raw)));
        }
        public static int ReadDeviceFrames(int frames)=>frames>1?2:frames;
    }
}
