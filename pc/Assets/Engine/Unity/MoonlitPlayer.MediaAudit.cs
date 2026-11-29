using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.EventSystems;
namespace Moonlit.Unity
{
    [Serializable] public sealed class MediaPlaybackCheck {public string name,detail;public bool passed;}
    [Serializable] public sealed class MediaPlaybackReport {public bool passed,isolatedSaveDataChecked;public List<MediaPlaybackCheck> checks=new List<MediaPlaybackCheck>();}
    public sealed partial class MoonlitPlayer
    {
        IEnumerator MediaPlaybackAudit()
        {
            var report=new MediaPlaybackReport{isolatedSaveDataChecked=SaveRoot!=Application.persistentDataPath};
            void Check(string name,bool passed,string detail=""){report.checks.Add(new MediaPlaybackCheck{name=name,passed=passed,detail=detail});if(!passed)Debug.LogError("MEDIA AUDIT "+name+": "+detail);}
            // Exact-frame gain assertions below explicitly call machine.Tick.
            // Resource-loading yields must not also advance the display audio clock.
            // Real Update/menu/freeze behavior is exercised by AuditNativeDelayedAudio.
            pcInputAuditRunning=uiAuditManual=nativeAudioAuditManual=true;StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=true;smoke=false;
            Command C(string op,params string[] args)=>new Command{op=op,args=args,source=op};
            var fixture=new Chapter{format=1,entryScene=1,lines=Array.Empty<Line>(),media=Array.Empty<Media>(),scenes=new[]{new Scene{id=1,name="media fixture",sha256="media-fixture",commands=new[]{C("ZZ","START"),C("MPLY","2","`001:1000","`017:80"),C("MPLY","10","`001:1000","`011:500","`017:60"),C("MPLY","10","`049:0","`017:20"),C("MFAD","`001:1000","`011:0"),C("MPLY","2","`049:0"),C("MPLY","-1")}}}};
            machine=new StoryMachine(fixture);var ev=machine.Step();yield return SyncAudio(ev);
            Check("Native fade-in begins on actual BGM source",channels.TryGetValue(-2,out var first)&&first.isPlaying&&first.clip.name=="BGM:2"&&first.volume==0);
            machine.Tick(30);ApplyNativeAudioSettings();Check("Original absolute gain ramp reaches 50 percent",first!=null&&Mathf.Abs(first.volume-.5f*NativeAudioVolume(-2))<.00001f);
            CaptureAudioPositions();int oldSample=machine.State.audio.Single().sample;ev=machine.Step();yield return SyncAudio(ev);
            Check("Crossfade retains actual outgoing source",channels.TryGetValue(-3,out var outgoing)&&ReferenceEquals(outgoing,first)&&outgoing.isPlaying&&playing[-3]=="BGM:2");
            Check("Incoming BGM owns a separate actual source",channels.TryGetValue(-2,out var incoming)&&!ReferenceEquals(first,incoming)&&incoming.isPlaying&&incoming.clip.name=="BGM:10"&&incoming.volume==0);
            Check("Outgoing position survives device reassignment",machine.State.audio.Single(a=>a.channel==-3).sample==oldSample);
            ev=machine.Step();yield return SyncAudio(ev);Check("Repeated MPLY does not restart or relatch looping",ReferenceEquals(incoming,channels[-2])&&incoming.loop&&incoming.clip.name=="BGM:10");
            CaptureAudioPositions();var saved=JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(machine.State));int sample=saved.audio.Single(a=>a.channel==-2).sample;
            StopAudio();machine.Restore(saved);yield return SyncAudio(null);
            Check("Crossfade restores both real devices",channels[-2].isPlaying&&channels[-3].isPlaying&&channels[-2].clip.name=="BGM:10"&&channels[-3].clip.name=="BGM:2");
            Check("Audio restore starts at saved sample",Math.Abs(channels[-2].timeSamples-sample)<channels[-2].clip.frequency/5,"sample "+sample+" -> "+channels[-2].timeSamples);
            ev=machine.Step();Check("MFAD explicit nonblocking option",ev.seconds==0&&machine.State.audio.Single(a=>a.channel==-2).stopAfterFade);
            machine.SettleNativeAudioFades();TickRuntimeAudio();Check("Fast-forward removes stopped device slots",machine.State.audio.Count==0&&channels.Values.All(a=>!a.isPlaying));
            ev=machine.Step();yield return SyncAudio(ev);Check("MPLY loop option reaches actual device",channels[-2].isPlaying&&!channels[-2].loop);
            ev=machine.Step();yield return SyncAudio(ev);Check("Negative music ID stops actual sources",machine.State.audio.Count==0&&channels.Values.All(a=>!a.isPlaying));
            StopAudio();
            machine=new StoryMachine(new Chapter{format=1,entryScene=1,lines=Array.Empty<Line>(),media=Array.Empty<Media>(),scenes=new[]{new Scene{id=1,name="original 069 device fixture",sha256="069",commands=new[]{C("ZZ","START"),C("MPLY","8","`069:502272"),C("MPLY","8","`069:0")}}}});
            ev=machine.Step();yield return SyncAudio(ev);var offsetSource=channels[-2];
            Check("Original MPLY069 starts actual BGM8 at sample502272",offsetSource.isPlaying&&offsetSource.clip.name=="BGM:8"&&offsetSource.clip.frequency==48000&&Math.Abs(offsetSource.timeSamples-502272)<9600,"timeSamples="+offsetSource.timeSamples+"; original four calls start at10.464sec");
            offsetSource.timeSamples=1000000;ev=machine.Step();yield return SyncAudio(ev);
            Check("Same-track MPLY preserves position despite a different069",ReferenceEquals(offsetSource,channels[-2])&&offsetSource.isPlaying&&Math.Abs(offsetSource.timeSamples-1000000)<9600,"timeSamples="+offsetSource.timeSamples+"; original early return does not reseek");
            StopAudio();
            yield return AuditNativeOrdinarySe(Check);
            yield return AuditNativeAudioRange(Check);
            smoke=true;yield return Movie("MOVIE:7");Check("Opening movie 7 is omitted during skip",moviePlaybackDone&&storyMovieKey==null&&!movieImage.gameObject.activeSelf);
            int previousMovieVolume=Setting(48);byte previousMovieMute=settings.values[100];PutSetting(48,37);settings.values[100]=0;
            LoadGalleryProgress();galleryProgress.movies.Remove(4);
            var previousSelection=new GameObject("Isolated movie prior selection",typeof(RectTransform),typeof(UnityEngine.UI.Button));previousSelection.transform.SetParent(screen,false);EventSystem.current.SetSelectedGameObject(previousSelection);
            yield return Movie("MOVIE:4");float deadline=Time.realtimeSinceStartup+15;while(!moviePlaybackStarted&&!moviePlaybackDone&&Time.realtimeSinceStartup<deadline)yield return null;
            Check("Other movie starts despite script skip",moviePlaybackStarted&&!moviePlaybackDone&&movieImage.gameObject.activeSelf);
            Check("Original movie task locks story system navigation",NativeStoryMovieActive);
            Check("Movie uses independent original volume offset 48",video.audioTrackCount>0&&Mathf.Abs(video.GetDirectAudioVolume(0)-.37f)<.00001f);
            menuOpen=false;HandlePcInput(new PcInput{escape=true});Check("Escape cannot open system menu during movie",!menuOpen&&NativeStoryMovieActive);
            bool previousBusy=busy;busy=false;string blockedSave=Path.Combine(SaveRoot,"movie-blocked-"+Guid.NewGuid().ToString("N")+".json");SaveTo(blockedSave);Check("Movie never becomes a manual save checkpoint",!File.Exists(blockedSave));busy=previousBusy;
            settings.values[100]=1;ApplyNativeAudioSettings();Check("Original BGM mute also mutes movie audio",video.audioTrackCount>0&&video.GetDirectAudioVolume(0)==0);
            settings.values[100]=0;PutSetting(48,66);ApplyNativeAudioSettings();Check("Movie audio settings update the actual track",video.audioTrackCount>0&&Mathf.Abs(video.GetDirectAudioVolume(0)-.66f)<.00001f);
            var wait=WaitNativeMovie();bool yielded=wait.MoveNext();Check("TOMW waits despite held fast-forward",yielded&&!moviePlaybackDone);(wait as IDisposable)?.Dispose();
            Check("Production movie fade cover follows native openness",movieFadeCover.gameObject.activeSelf&&Mathf.Abs(movieFadeCover.color.a-(1-moviePresentation.openness))<.00001f);
            Check("Movie and cover render above story system controls",movieImage.transform.GetSiblingIndex()>modeControlsRoot.GetSiblingIndex()&&movieFadeCover.transform.GetSiblingIndex()>movieImage.transform.GetSiblingIndex());
            Check("Movie entry clears prior keyboard UI selection",EventSystem.current.currentSelectedGameObject==null);Destroy(previousSelection);
            var pointer=new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,movieFadeCover.rectTransform.TransformPoint(new Vector3(-350,500,0)))};var raycasts=new List<RaycastResult>();EventSystem.current.RaycastAll(pointer,raycasts);
            Check("Production raycaster blocks hidden controls behind movie",raycasts.Count>0&&raycasts[0].gameObject==movieFadeCover.gameObject,"first hit "+(raycasts.Count>0?raycasts[0].gameObject.name:"none"));
            Check("First-view long movie requires prior completion for skip",!moviePresentation.canSkip);
            moviePresentation.phase=5;moviePresentation.openness=1;RequestNativeMovieSkip();TickNativeMoviePresentationFrames(1);Check("First-view movie ignores skip command",moviePresentation.phase==5&&!moviePlaybackDone);
            moviePresentation=new NativeMoviePresentation(7,true){phase=2};moviePresentation.Tick(24,0,true,true,false);ApplyNativeMovieCover();
            Check("Original 1 over 48 opening ramp reaches half opacity",Mathf.Abs(movieFadeCover.color.a-.5f)<.00001f&&movieFadeCover.color.r==0,"controlled original task phase fixture on production cover");
            moviePresentation=new NativeMoviePresentation(37,true);ApplyNativeMovieCover();Check("Original movie 37 uses white fade cover",movieFadeCover.color.r==1&&movieFadeCover.color.g==1&&movieFadeCover.color.b==1&&movieFadeCover.color.a==1);
            moviePresentation=new NativeMoviePresentation(8,true){phase=5,openness=1};HandlePcInput(new PcInput{enter=true});TickNativeMoviePresentationFrames(1);
            Check("Portable movie skip enters native closing phase",moviePresentation.phase==7&&!moviePlaybackDone,"controlled skippable task fixture with actual decoder and input handler");
            TickNativeMoviePresentationFrames(30);Check("Native skip fades actual cover across 60 frames",moviePresentation.phase==7&&Mathf.Abs(movieFadeCover.color.a-.5f)<.00001f);
            TickNativeMoviePresentationFrames(31);Check("Completed skip stops decoder before releasing task",moviePresentation.phase==8&&!video.isPlaying&&NativeStoryMovieActive&&movieFadeCover.color.a==1);
            TickNativeMoviePresentationFrames(1);TickNativeMoviePresentationFrames(1);Check("Native closing task releases movie overlay and lock",moviePlaybackDone&&!NativeStoryMovieActive&&!movieImage.gameObject.activeSelf&&!movieFadeCover.gameObject.activeSelf);
            StopAudio();Check("Rebuild cleanup stops and hides story movie",moviePlaybackDone&&!NativeStoryMovieActive&&!video.isPlaying&&!movieImage.gameObject.activeSelf);PutSetting(48,previousMovieVolume);settings.values[100]=previousMovieMute;menuOpen=true;
            yield return Movie("MOVIE:8");deadline=Time.realtimeSinceStartup+15;while(!moviePlaybackStarted&&!moviePlaybackDone&&Time.realtimeSinceStartup<deadline)yield return null;
            bool errorFixtureStarted=moviePlaybackStarted&&movieFadeCover.gameObject.activeSelf;OnNativeMovieError(video,"isolated post-start decoder error fixture");
            Check("Post-start movie error immediately clears cover and lock",errorFixtureStarted&&moviePlaybackDone&&!NativeStoryMovieActive&&!video.isPlaying&&!movieImage.gameObject.activeSelf&&!movieFadeCover.gameObject.activeSelf);
            report.passed=report.isolatedSaveDataChecked&&report.checks.All(c=>c.passed);Directory.CreateDirectory(SmokeRoot);File.WriteAllText(Path.Combine(SmokeRoot,"media-playback-audit.json"),JsonUtility.ToJson(report,true));Debug.Log("MOONLIT_MEDIA_PLAYBACK "+report.passed+" "+report.checks.Count);Application.Quit(report.passed?0:1);
        }
    }
}
