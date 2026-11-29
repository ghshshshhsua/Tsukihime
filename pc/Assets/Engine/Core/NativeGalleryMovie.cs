using System;
namespace Moonlit.Core
{
    // cGalleryMoviePlayer 18d60/18ea4/19040/19280. Separate from story TOMP.
    public sealed class NativeGalleryMovie
    {
        public readonly int movie;
        public int phase; // 0 cover in, 1 device preparation, 2 playing, 3 cover out, 4 done
        public float cover,elapsed;
        public bool startTitleMusic,titleMusicStarted,stopRequested;
        public bool WhiteCover=>phase<3&&movie==5;
        public NativeGalleryMovie(int movie){this.movie=movie;}
        // Original curve selector 26774(2), virtual +18 => 26a30.
        public static float CoverCurve(float seconds){float t=Math.Max(0,Math.Min(1,seconds/.5f));return -t*(t-2);}
        public void Tick(float seconds,float deviceSeconds,bool ended)
        {
            startTitleMusic=false;seconds=Math.Max(0,seconds);
            if(phase==0){elapsed+=seconds;cover=CoverCurve(elapsed);if(elapsed>=.5f){phase=1;elapsed=0;}return;}
            if(phase==2)
            {
                elapsed+=seconds;if(deviceSeconds>=1)cover=0;
                if(movie==4&&elapsed>=360&&!titleMusicStarted){startTitleMusic=titleMusicStarted=true;}
                if(ended||stopRequested)BeginReturn();return;
            }
            if(phase==3){elapsed+=seconds;cover=1-CoverCurve(elapsed);if(elapsed>=.5f){cover=0;phase=4;}}
        }
        public void Started(){if(phase!=1)return;phase=2;elapsed=0;}
        public void RequestStop(){if(phase==2)stopRequested=true;}
        public void BeginReturn(){if(phase>=3)return;phase=3;elapsed=0;cover=1;}
    }
}
