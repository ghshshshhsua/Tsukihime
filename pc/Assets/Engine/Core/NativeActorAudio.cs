using System;
namespace Moonlit.Core
{
    public static class NativeActorAudio
    {
        // Original ldexp(1,classification-1), followed by AArch64 fcvtzs wN,d0.
        static uint EnableBits(int classification)=>classification<=0?0:classification>=32?0x7fffffffu:1u<<(classification-1);
        public static bool Enabled(RuntimeState state,int classification)=>state.nativeVoiceVolume!=0&&(state.nativeVoiceActorMask&EnableBits(classification))!=0;
        public static int GainPercent(int voiceVolume,int actorVolume)=>voiceVolume*actorVolume/100;
        public static float Gain(int classification,int voiceVolume,int actorVolume,uint enabled,int effectVolume)
        {
            if(classification<1||classification>19)return effectVolume*.01f;
            return (enabled&(1u<<(classification-1)))==0?0:GainPercent(voiceVolume,actorVolume)*.01f;
        }
    }
}
