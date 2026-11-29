using System;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    // Original title draw 0x8d5d0 uses mode 30: shader 0, fixed state 1.
    public sealed class NativeTitleCursorBlend:MonoBehaviour
    {
        Material owned;
        public void Initialize(RawImage image)
        {
            var shader=Resources.Load<Shader>("NativeTitleCursor");
            if(shader==null)throw new InvalidOperationException("Original title cursor additive shader missing");
            owned=new Material(shader){name="Original title cursor / native blend 30"};image.material=owned;
        }
        void OnDestroy(){if(owned!=null)Destroy(owned);}
    }
}
