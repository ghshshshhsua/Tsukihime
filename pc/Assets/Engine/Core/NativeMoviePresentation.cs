using System;
namespace Moonlit.Core
{
    // Original movie task 0x40480, including its two computed jump tables.
    // This transient task cannot be saved: the original locks the system menu.
    public sealed class NativeMoviePresentation
    {
        public readonly int movie;
        public readonly bool canSkip;
        public int phase,elapsed;
        public float openness,secondary,skipRate=1;
        public bool skipLatched,completed,stopDevice,startTitleMusic,initialCue;
        public bool whiteCover;
        public NativeMoviePresentation(int movie,bool previouslyCompleted)
        {
            this.movie=movie;canSkip=!RequiresCompletion(movie)||previouslyCompleted;whiteCover=movie==5||movie==37;
        }
        public static bool RequiresCompletion(int id)=>id==4||id==5||id==6||id==35||id==36||id==37;
        public static int EndThreshold(int id)
        {
            switch(id){case 4:return 23040;case 5:return 6420;case 6:return 6300;case 13:return 540;case 35:return 18960;case 36:return 8880;case 37:return 15240;}
            return id==7?312:id>=39&&id<=45?618:420;
        }
        public static float NativeOpenRate(int id)=>id==4||id==5||id==6||id==13||id>=35&&id<=37||id>=39&&id<=45?1:BitConverter.Int32BitsToSingle(0x3caaaaac);
        public static float NativeCloseRate(int id)=>id==7?BitConverter.Int32BitsToSingle(0x3caaaaac):1;
        public void Tick(int frames,float movieSeconds,bool ready,bool playing,bool pressed)
        {
            stopDevice=startTitleMusic=initialCue=false;if(completed||frames<0)return;
            elapsed=movieSeconds>0?(int)(movieSeconds*60f):elapsed+frames;
            float secondaryRate=BitConverter.Int32BitsToSingle(0x3c2aaaac);
            switch(phase)
            {
                case 0:phase=1;goto case 1;
                case 1:
                    if(!ready)return;
                    elapsed=0;openness=secondary=0;skipLatched=false;phase=2;
                    initialCue=movie>45||movie<0||((0x3ff8000020ffUL>>movie)&1)==0;
                    goto case 2;
                case 2:
                    openness=Math.Min(1,openness+NativeOpenRate(movie)*frames);
                    if(openness>=.5f)secondary=Math.Min(1,secondary+secondaryRate*frames);
                    if(elapsed>=60){phase=3;if(movie==5)whiteCover=false;}return;
                case 3:
                    if(movie==13)
                    {
                        if(elapsed<210)return;initialCue=true;phase=4;goto case 4;
                    }
                    if(movie==4&&elapsed<=21599)
                    {
                        if(!canSkip||!pressed)return;skipLatched=true;
                    }
                    phase=4;goto case 4;
                case 4:
                    if(movie==13&&elapsed<330)return;
                    if(movie==4)startTitleMusic=true;
                    phase=5;return;
                case 5:
                    if(!playing){stopDevice=true;phase=6;goto case 6;}
                    if(canSkip&&(skipLatched||pressed)){elapsed=EndThreshold(movie);phase=7;skipRate=BitConverter.Int32BitsToSingle(0x3c888889);return;}
                    goto case 6;
                case 6:
                    secondary=Math.Min(1,secondary+secondaryRate*frames);
                    if(elapsed>=EndThreshold(movie))openness=Math.Max(0,openness-NativeCloseRate(movie)*frames);
                    if(openness<=0&&!playing){stopDevice=true;completed=true;}return;
                case 7:
                    secondary=Math.Min(1,secondary+secondaryRate*frames);openness-=skipRate*frames;
                    if(openness<=0){openness=0;phase=8;stopDevice=true;}return;
                case 8:stopDevice=true;phase=6;return;
            }
        }
    }
}
