namespace Moonlit.Core
{
    public readonly struct NativeScalePath
    {
        public readonly float globalX,globalY,imageX,imageY;
        public readonly bool imageScaleFlag;
        public NativeScalePath(float globalX,float globalY,float imageX,float imageY,bool imageScaleFlag)
        {this.globalX=globalX;this.globalY=globalY;this.imageX=imageX;this.imageY=imageY;this.imageScaleFlag=imageScaleFlag;}
    }
    public static class NativeScaleMode
    {
        // 62d20 reads the prior signed byte when arg7 is absent, then strb.
        public static int Assign(int previous,int? requested=null)=>unchecked((byte)(requested??previous));
        // Shared STCH/SCH2 60840 resets pending874 before optional arg18 copy.
        // An explicit self-source sees that already-reset byte, hence0.
        public static int ImageChange(int? sourceMode=null,bool selfSource=false)=>selfSource?0:unchecked((byte)(sourceMode??0));
        // 37f50 chooses where to apply the effective per-axis scale. This is a
        // route descriptor, not permission to remove scaling from the picture.
        // Uniform scale and device scaling remain in the global branch in both.
        public static NativeScalePath Split(int mode,float effectiveX,float effectiveY,float uniform=1,int width=1920,int height=1080)
        {
            bool imageScale=unchecked((byte)mode)!=0;
            float x=imageScale?1:effectiveX,y=imageScale?1:effectiveY;
            return new NativeScalePath(((x*uniform)*width)/1920f,((y*uniform)*height)/1080f,imageScale?effectiveX:1,imageScale?effectiveY:1,imageScale);
        }
    }
}
