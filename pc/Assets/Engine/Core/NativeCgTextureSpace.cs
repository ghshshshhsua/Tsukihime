using System;
namespace Moonlit.Core
{
    // Original a3180 assigns logical texture dimensions after quality scaling.
    // Gallery crops use that space; exported PNG dimensions are storage pixels.
    public readonly struct NativeCgTextureSpace
    {
        public readonly float Width,Height;
        public NativeCgTextureSpace(Media media)
        {
            if(media!=null&&media.cgSourceWidth>0&&media.cgSourceHeight>0){Width=media.cgSourceWidth;Height=media.cgSourceHeight;return;}
            if(media==null||media.logicalWidth<=0||media.logicalHeight<=0)throw new ArgumentException("Missing original CG texture geometry");
            Width=(float)Math.Round(media.logicalWidth*3.0);
            Height=(float)Math.Round(media.logicalHeight*1080.0/362.0);
        }
    }
}
