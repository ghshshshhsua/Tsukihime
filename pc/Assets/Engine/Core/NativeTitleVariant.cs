using System;
namespace Moonlit.Core
{
    public readonly struct NativeTitleVariant
    {
        public readonly int stage,movie,bgm,background;
        public const double StartSeconds=8;
        public NativeTitleVariant(int stage){this.stage=stage;movie=stage==5?3:stage==3?2:stage==1?1:0;bgm=stage==5?72:2;background=movie+2;}
        // Original8d1c0 advances exactly one switch branch per initialization.
        // 926b0 tests global entered bits, not runtime read/completed flags.
        public static NativeTitleVariant Initialize(int previous,Func<int,bool> entered)
        {
            int next;
            switch(previous){case 0:next=entered(560)?1:0;break;case 1:next=entered(383)?3:1;break;case 3:next=entered(562)?5:3;break;case 5:next=5;break;default:next=0;break;}
            return new NativeTitleVariant(next);
        }
        // Original8d2e0/8e200 case27: independent from title/route progress.
        public static bool HasContinue(bool systemPresent,int slot,int slotPresent)=>systemPresent&&(uint)slot<139&&slotPresent>0;
    }
}
