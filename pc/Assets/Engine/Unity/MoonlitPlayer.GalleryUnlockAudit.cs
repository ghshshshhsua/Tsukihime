using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        [Serializable] sealed class MusicUnlockReference {public MusicUnlockSample[] samples;}
        [Serializable] sealed class MusicUnlockSample {public int track,main;public string label;public int[] heard,movies,entered,registered;public bool available;}
        void AuditGallerySongUnlocks()
        {
            var original=galleryProgress;
            var reference=JsonUtility.FromJson<MusicUnlockReference>(File.ReadAllText(Path.Combine(SmokeRoot,"ui-function-review-20261024/native-music-unlocks.json")));
            try
            {
                foreach(var sample in reference.samples)
                {
                    galleryProgress=new GalleryProgress{progressFormat=2,songs=sample.heard.ToList(),movies=sample.movies.ToList(),entered=sample.entered.ToList()};
                    var track=nativeUi.Data.musicTracks[sample.track];
                    bool result=NativeGallerySongUnlocked(track);
                    var registered=result&&!galleryProgress.songs.Contains(track.id)?new[]{track.id}:new int[0];
                    UiCheck("Original music unlock "+sample.track+" "+sample.label,track.id==sample.main&&result==sample.available&&registered.SequenceEqual(sample.registered));
                }
                galleryProgress=new GalleryProgress{progressFormat=2,movies=new List<int>{5,6},entered=new List<int>{560,562}};
                RegisterNativeGallerySongs();
                UiCheck("All four original music rewards register main tracks",new[]{80,82,124,126}.All(galleryProgress.songs.Contains));
                galleryProgress=null;LoadGalleryProgress();
                UiCheck("Original music rewards survive progress reload",new[]{80,82,124,126}.All(galleryProgress.songs.Contains));
                var aliasTrack=nativeUi.Data.musicTracks.First(t=>(t.aliases??new int[0]).Any(a=>a>=0&&a!=t.id));
                int alias=aliasTrack.aliases.First(a=>a>=0&&a!=aliasTrack.id);
                galleryProgress=new GalleryProgress{progressFormat=2,songs=new List<int>{alias}};
                RegisterNativeGallerySongs();galleryProgress=null;LoadGalleryProgress();
                UiCheck("Original heard alias registers and persists its main track",galleryProgress.songs.Contains(alias)&&galleryProgress.songs.Contains(aliasTrack.id));
            }
            finally{galleryProgress=original;StoreGalleryProgress();}
        }
    }
}
