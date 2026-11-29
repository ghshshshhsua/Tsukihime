using System;
using System.Collections;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  bool movieTitleAudioPrepared;
  IEnumerator PrepareNativeMovieAudio(int id,int generation)
  {
   // Original movie4 phase4 requests BGM2 at360s. Loading its40.8MB PCM
   // clip there stalls presentation; prepare it before the first video frame.
   // This only fills ResourceStore's cache. The native event still owns Play.
   movieTitleAudioPrepared=false;
   if(id!=4||!resources.Has("BGM:2"))yield break;
   AudioClip clip=null;var routine=resources.Audio("BGM:2",c=>clip=c);
   try
   {
    while(true)
    {
     bool more=false;object current=null;
     try{more=routine.MoveNext();if(more)current=routine.Current;}
     catch(Exception ex){Record("Opening music preparation: "+ex.Message);break;}
     if(!more)break;yield return current;
     if(generation!=moviePlaybackGeneration)yield break;
    }
   }
   finally{(routine as IDisposable)?.Dispose();}
   if(generation==moviePlaybackGeneration)movieTitleAudioPrepared=clip!=null;
  }
 }
}
