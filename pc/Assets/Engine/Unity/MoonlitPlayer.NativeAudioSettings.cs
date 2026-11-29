using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
namespace Moonlit.Unity
{
    [Serializable] public sealed class NativeVoicePrefix {public string prefix;public int actor,speaker;}
    [Serializable] public sealed class NativeAudioData {public string source;public NativeVoicePrefix[] voices;public string[] effectTests,systemSounds;}
    [Serializable] public sealed class NativeVoiceSample {public int actor;public string key;}
    public sealed partial class MoonlitPlayer
    {
        NativeAudioData nativeAudio;AudioSource configTestSource;int configTestGeneration,configTestActor=-1;bool configTestEffect;
        void LoadNativeAudio(){if(nativeAudio==null)nativeAudio=JsonUtility.FromJson<NativeAudioData>(GameFiles.ReadAllText(Path.Combine(Application.streamingAssetsPath,"OriginalUI/native-audio.json")));}
        int NativeVoiceActor(string key){LoadNativeAudio();return nativeAudio.voices.FirstOrDefault(v=>key!=null&&key.StartsWith(v.prefix,StringComparison.OrdinalIgnoreCase))?.actor??18;}
        float ActorVoiceVolume(int actor)
        {
            uint enabled=(uint)(Setting(36)|(Setting(38)<<16));
            return actor>=0&&actor<19&&(enabled&(1u<<actor))!=0?Setting(52+actor*2)/100f*Setting(6)/100f:0;
        }
        void ObserveVoice(string key)
        {
            if(string.IsNullOrEmpty(key))return;LoadGalleryProgress();int actor=NativeVoiceActor(key);
            var sample=galleryProgress.voices.FirstOrDefault(v=>v.actor==actor);
            if(sample==null){sample=new NativeVoiceSample{actor=actor};galleryProgress.voices.Add(sample);}
            if(sample.key==key)return;sample.key=key;StoreGalleryProgress();
        }
        int[] EncounteredActors(){LoadGalleryProgress();return galleryProgress.voices.Select(v=>v.actor).Where(a=>a>=0&&a<19).Distinct().OrderBy(a=>a).ToArray();}
        float ConfigActorY(int id,float originalY)
        {
            if(configPage!=1||id<95||id>189)return originalY;int actor=(id-95)/5,index=Array.IndexOf(EncounteredActors(),actor);return originalY-(actor-index)*122;
        }
        IEnumerator PlayNativeConfigTest(int id)
        {
            LoadNativeAudio();LoadGalleryProgress();int generation=++configTestGeneration;
            if(configTestSource!=null)configTestSource.Stop();
            bool effect=id==85;int actor=effect?-1:(id-98)/5;
            string key=effect?nativeAudio.effectTests.FirstOrDefault(resources.Has):galleryProgress.voices.FirstOrDefault(v=>v.actor==actor)?.key;
            if(key==null||!resources.Has(key))yield break;
            AudioClip clip=null;yield return resources.Audio(key,c=>clip=c);if(clip==null||generation!=configTestGeneration||auxiliaryPage!="config")yield break;
            if(configTestSource==null){configTestSource=gameObject.AddComponent<AudioSource>();configTestSource.playOnAwake=false;}
            configTestActor=actor;configTestEffect=effect;configTestSource.clip=clip;configTestSource.loop=false;
            configTestSource.volume=effect?NativeEffectVolume:ActorVoiceVolume(actor);configTestSource.Play();
        }
        void StopConfigTest(){configTestGeneration++;if(configTestSource!=null)configTestSource.Stop();}
    }
}
