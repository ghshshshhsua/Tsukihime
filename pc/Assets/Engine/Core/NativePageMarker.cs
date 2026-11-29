using System;
using System.Runtime.CompilerServices;
namespace Moonlit.Core
{
    public readonly struct NativePageMarkerLayout
    {
        public readonly int type,logicalX,logicalY,alphaByte;
        public readonly float x,y,width,height;
        public NativePageMarkerLayout(int type,int logicalX,int logicalY,int alphaByte,float x,float y,float width,float height)
        {this.type=type;this.logicalX=logicalX;this.logicalY=logicalY;this.alphaByte=alphaByte;this.x=x;this.y=y;this.width=width;this.height=height;}
    }
    public static class NativePageMarker
    {
        // Mono may keep CLI floating expressions in double precision until an
        // integer conversion. The source AArch64 rounds every FMUL/FDIV to S32.
        // A non-inlined bit roundtrip forces that exact storage boundary without
        // an allocation or an epsilon that would move valid integer boundaries.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static float F32(float value)=>BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value));
        // Original a8120 -> ab8e0 truncates actual ending writer X/Y in the
        // 640x448 viewport. 391a0 then adds offsets before38ec0 draws the frame.
        // Ordinary JP window modes0..2 only; endX/endY are output pixels,
        // positive right/down, not a glyph ink corner or a font-size fraction.
        public static NativePageMarkerLayout FromPhysicalEndPen(float endX,float endY,int outputWidth,int outputHeight,int windowType,bool pageEnds,float visibility=1)
        {
            if(outputWidth<=0||outputHeight<=0)throw new ArgumentOutOfRangeException("Native marker output dimensions");
            int x=(int)F32(F32(endX*640f)/outputWidth),y=(int)F32(F32(endY*448f)/outputHeight);
            int type=windowType==1?(pageEnds?1:0):1;
            float dy=windowType==1?(pageEnds?5.5f:3.5f):6.5f;
            int alpha=(int)F32(255f*F32(type==1?visibility*.5f:visibility));
            float sx=F32(outputWidth/640f),sy=F32(outputHeight/448f);
            return new NativePageMarkerLayout(type,x,y,alpha,F32((x+2f)*sx),F32((y+dy)*sy),
                F32(39f*F32(.36f*sx)),F32(39f*F32(.45f*sy)));
        }
    }
}
