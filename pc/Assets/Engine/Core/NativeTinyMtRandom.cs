using System;
namespace Moonlit.Core
{
    [Serializable] public sealed class NativeTinyMtState
    {
        public bool initialized;public uint seed,a,b,c,d;
    }
    // Original SDK TinyMt Initialize / GenerateRandomU32, then main 0xfe2c4.
    public static class NativeTinyMtRandom
    {
        const uint Mat1=0x8f7011ee,Mat2=0xfc78ff1f,TMat=0x3793fdff;
        public static NativeTinyMtState Create(uint seed){var state=new NativeTinyMtState();Initialize(state,seed);return state;}
        static void Transition(NativeTinyMtState state)
        {
            unchecked
            {
                uint x=(state.a&0x7fffffff)^state.b^state.c;x^=x<<1;
                uint y=state.d^(state.d>>1)^x;
                state.a=state.b;state.b=state.c;state.c=x^(y<<10);state.d=y;
                if((y&1)!=0){state.b^=Mat1;state.c^=Mat2;}
            }
        }
        public static void Initialize(NativeTinyMtState state,uint seed)
        {
            if(state==null)throw new ArgumentNullException(nameof(state));
            uint[] s={seed,Mat1,Mat2,TMat};
            unchecked{for(uint i=1;i<8;i++)s[i&3]^=i+1812433253u*(s[(i-1)&3]^(s[(i-1)&3]>>30));}
            if((s[0]&0x7fffffff)==0&&s[1]==0&&s[2]==0&&s[3]==0){s[0]=84;s[1]=73;s[2]=78;s[3]=89;}
            state.seed=seed;state.a=s[0];state.b=s[1];state.c=s[2];state.d=s[3];state.initialized=true;
            for(int i=0;i<8;i++)Transition(state);
        }
        public static uint NextUInt(NativeTinyMtState state)
        {
            if(state==null||!state.initialized)throw new InvalidOperationException("Initialize native TinyMt state before drawing");
            Transition(state);uint t;unchecked{t=state.a+(state.c>>8);}
            uint value=state.d^t;if((t&1)!=0)value^=TMat;return value;
        }
        public static float NextFloat(NativeTinyMtState state)
        {
            float value=(NextUInt(state)>>8)*(1f/16777216f);
            return value-(int)value;
        }
        public static float NextSigned(NativeTinyMtState state)
        {
            float value=NextFloat(state);return 2f*value-1f;
        }
    }
}
