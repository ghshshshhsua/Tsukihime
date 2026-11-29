using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
namespace Moonlit.Unity
{
    public sealed class NativeUiSound : MonoBehaviour,IPointerEnterHandler
    {
        public System.Action<int> Play;
        public void OnPointerEnter(PointerEventData e){Play?.Invoke(0);}
    }
    public sealed partial class MoonlitPlayer
    {
        readonly AudioSource[] systemSounds=new AudioSource[4];int systemSoundSlot;
        float SystemSoundVolume=>settings.values[102]!=0?0:Setting(10)/100f;
        void PlaySystemSound(int id){if(resources!=null&&SystemSoundVolume>0)StartCoroutine(LoadSystemSound(id));}
        IEnumerator LoadSystemSound(int id)
        {
            LoadNativeAudio();if(id<0||id>=nativeAudio.systemSounds.Length)yield break;
            int slot=systemSoundSlot++&3;AudioClip clip=null;yield return resources.Audio(nativeAudio.systemSounds[id],c=>clip=c);
            if(clip==null||SystemSoundVolume<=0)yield break;
            if(systemSounds[slot]==null){systemSounds[slot]=gameObject.AddComponent<AudioSource>();systemSounds[slot].playOnAwake=false;}
            var source=systemSounds[slot];source.Stop();source.clip=clip;source.volume=SystemSoundVolume;source.loop=false;source.Play();
        }
        void ApplySystemSoundVolume(){foreach(var source in systemSounds)if(source!=null)source.volume=SystemSoundVolume;}
    }
}
