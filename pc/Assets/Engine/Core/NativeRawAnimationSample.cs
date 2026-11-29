using System;
namespace Moonlit.Core
{
    // Original 0x97b80 writes native bases before 0x9a270 copies them.
    public static class NativeRawAnimationSample
    {
        public readonly struct Rotation
        {
            public readonly int Centi;
            public readonly float Degrees;
            public Rotation(int centi) { Centi=centi; Degrees=centi/100f; }
        }
        public readonly struct Scale
        {
            public readonly short Milli;
            public readonly float Residual;
            public readonly float Effective;
            public Scale(short milli,float residual)
            {
                Milli=milli; Residual=residual;
                Effective=milli*.001f+residual;
            }
        }
        public static Rotation FromRotation(float sampledCenti)=>new Rotation((int)sampledCenti);
        public static Scale FromScale(float sampledMilli)
        {
            int truncated=(int)sampledMilli;
            bool fractional=sampledMilli!=(float)truncated;
            int nativeBase=truncated+(fractional?(sampledMilli>=0?1:-1):0);
            short stored=unchecked((short)nativeBase);
            // Original subtracts the narrowed int16 base, including overflow, before multiplying.
            float residual=fractional?(sampledMilli-stored)*.001f:0;
            return new Scale(stored,residual);
        }
    }
}
