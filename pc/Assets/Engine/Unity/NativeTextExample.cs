using System;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    public sealed class NativeTextExample : MonoBehaviour
    {
        public Func<int> Speed,Wait;public Func<bool> Instant,Fade;
        NativeTextReveal reveal;readonly NativeTextPreviewCycle cycle=new NativeTextPreviewCycle();float remainder;
        void Update()
        {
            if(Speed==null)return;if(reveal==null)reveal=gameObject.AddComponent<NativeTextReveal>();
            remainder+=Time.unscaledDeltaTime*60;int frames=(int)remainder;remainder-=frames;
            int speed=Speed();for(int i=0;i<frames;i++)cycle.Tick(speed,Wait?.Invoke()??2200);
            reveal.Set(Instant()||speed==0?float.PositiveInfinity:cycle.Visible,Fade()?NativeTextTiming.Tail(speed):0);
        }
    }
}
