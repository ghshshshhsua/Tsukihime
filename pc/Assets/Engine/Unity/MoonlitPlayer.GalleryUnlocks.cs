using System.Linq;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        // Actual 0x19ec4: aliases and route rewards register the main BGM id.
        // 0x40a00 maps completion bit 0 to movie5 and bit 1 to movie6.
        bool NativeGallerySongUnlocked(NativeMusicTrack track)
        {
            if(galleryProgress.songs.Contains(track.id)||(track.aliases??new int[0]).Any(galleryProgress.songs.Contains))return true;
            switch(track.id)
            {
                case 80:return galleryProgress.movies.Contains(5);
                case 124:return galleryProgress.movies.Contains(6);
                case 82:return galleryProgress.entered.Contains(560);
                case 126:return galleryProgress.entered.Contains(562);
                default:return false;
            }
        }
        void RegisterNativeGallerySongs()
        {
            bool changed=false;
            foreach(var track in nativeUi.Data.musicTracks)
                if(!galleryProgress.songs.Contains(track.id)&&NativeGallerySongUnlocked(track)){galleryProgress.songs.Add(track.id);changed=true;}
            if(changed)StoreGalleryProgress();
        }
    }
}
