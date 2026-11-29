using UnityEngine;
using UnityEngine.Video;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        int titleMovieGeneration;bool titleMoviePreparing,titleMovieFailed;VideoPlayer.ErrorEventHandler titleMovieErrorHandler;
        bool TitlePresentationReady=>titleMovieFailed||(!titleMoviePreparing&&titleVideo!=null&&titleVideo.isPrepared&&(titleVideo.isPlaying||titleVideo.isPaused));
        bool TitleMoviePreparationCurrent(int generation)=>generation==titleMovieGeneration&&titleRoot!=null&&titleRoot.gameObject.activeInHierarchy;
        // Called on both title re-entry and StopTitleMovie. A stopped preparation may
        // finish asynchronously; it no longer owns the title image or playback.
        void CancelTitleMoviePreparation(){titleMovieGeneration++;titleMoviePreparing=false;titleMovieFailed=false;if(titleVideo!=null&&titleMovieErrorHandler!=null)titleVideo.errorReceived-=titleMovieErrorHandler;titleMovieErrorHandler=null;}
        void WatchTitleMovieErrors(int generation)
        {
            if(titleMovieErrorHandler!=null)titleVideo.errorReceived-=titleMovieErrorHandler;
            titleMovieErrorHandler=(v,error)=>{if(TitleMoviePreparationCurrent(generation))TitleMovieUnavailable(error);};titleVideo.errorReceived+=titleMovieErrorHandler;
        }
        void TitleMovieUnavailable(string error)
        {
            titleMoviePreparing=false;titleMovieFailed=true;
            if(titleMovieImage!=null)titleMovieImage.gameObject.SetActive(false);
            // The original static title background remains usable when the PC codec
            // fails. This is an error recovery path, not an original visual effect.
            Debug.LogWarning("Original title movie: "+error+"; using original static title background.");
        }
    }
}
