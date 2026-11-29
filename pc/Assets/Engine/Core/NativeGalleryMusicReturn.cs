namespace Moonlit.Core
{
    // 19280 -> 9c960(1), 9c470(saved,100,0). 9c470 returns unchanged
    // when its current resource ID equals saved; it does not restore an envelope.
    public readonly struct NativeGalleryMusicReturn
    {
        public readonly bool keepCurrent,restartPrevious;
        public NativeGalleryMusicReturn(int savedId,int currentId)
        {
            keepCurrent=savedId>=0&&currentId==savedId;
            restartPrevious=savedId>=0&&!keepCurrent;
        }
    }
}
