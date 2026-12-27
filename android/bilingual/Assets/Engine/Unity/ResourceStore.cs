using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.Networking;
namespace Moonlit.Unity
{
    public sealed partial class ResourceStore : IDisposable
    {
        private readonly System.Collections.Generic.Dictionary<int,NativeFilter> filters;public NativeFilter Filter(int id)=>filters.TryGetValue(id,out var f)?f:null;
        private readonly string root,supportRoot; private readonly Dictionary<string,Media> media;
        private readonly Dictionary<string,Texture2D> images=new Dictionary<string,Texture2D>();
        private readonly Dictionary<Texture2D,bool> imageTransparency=new Dictionary<Texture2D,bool>();
        private readonly Dictionary<int,Texture2D> cropMasks=new Dictionary<int,Texture2D>();
        private readonly Dictionary<int,Texture2D> transitionMasks=new Dictionary<int,Texture2D>();
        private readonly Dictionary<string,AudioClip> clips=new Dictionary<string,AudioClip>();
        private readonly LinkedList<string> imageLru=new LinkedList<string>();
        public ResourceStore(Chapter chapter,string root) {this.root=root;supportRoot=MobileContent.Root;filters=(chapter.filters??Array.Empty<NativeFilter>()).ToDictionary(f=>f.id);media=chapter.media.ToDictionary(m=>m.key,StringComparer.OrdinalIgnoreCase);}
        public bool Has(string key)=>media.ContainsKey(key);
        public Media Info(string key)=>media.TryGetValue(key,out var m)?m:null;
        public string PathFor(string key)=>GameFiles.ResolveFile(VirtualPathFor(key));
        public string VirtualPathFor(string key)
        {
            if(!media.TryGetValue(key,out var m)) throw new FileNotFoundException("资源尚未转换: "+key);
            var path=Path.GetFullPath(Path.Combine(root,m.path));
            if(!path.StartsWith(Path.GetFullPath(root)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Media path escapes pack");
            return path;
        }
        public Texture2D Image(string key)
        {
            if(images.TryGetValue(key,out var cached)) {imageLru.Remove(key);imageLru.AddLast(key);return cached;}
            var image=new Texture2D(2,2,TextureFormat.RGBA32,false,false){name=key,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            if(!MobileImages.Load(image,GameFiles.ReadAllBytes(VirtualPathFor(key)),false)) {UnityEngine.Object.Destroy(image);throw new InvalidDataException("Invalid image: "+key);}
            imageTransparency[image]=image.GetPixels32().Any(p=>p.a!=255);
            image.Apply(false,true);
            images.Add(key,image);imageLru.AddLast(key);return image;
        }
        // Transparency metadata is used by diagnostic pixel invariants. Both
        // opaque and transparent art now use the complete group renderer.
        internal bool ImageHasTransparency(Texture texture)
        {
            if(!(texture is Texture2D image))return true;
            if(imageTransparency.TryGetValue(image,out bool transparent))return transparent;
            if(!image.isReadable)return true;
            return image.GetPixels32().Any(p=>p.a!=255);
        }
        public Texture2D CropMask(int index)
        {
            if(cropMasks.TryGetValue(index,out var image))return image;
            image=new Texture2D(2,2,TextureFormat.RGBA32,false,false){name="Original crop edge "+index,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var path=Path.Combine(supportRoot,"NativeMasks","edge-"+index+".png");
            if(!image.LoadImage(GameFiles.ReadAllBytes(path),true)){UnityEngine.Object.Destroy(image);throw new InvalidDataException("Invalid original crop mask: "+index);}
            cropMasks.Add(index,image);return image;
        }
        public Texture2D TransitionMask(int index)
        {
            if(transitionMasks.TryGetValue(index,out var image))return image;
            var path=Path.Combine(supportRoot,"NativeTransitions","rule-"+index+".png");
            image=new Texture2D(2,2,TextureFormat.RGBA32,false,true){name="Original transition rule "+index,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            if(!image.LoadImage(GameFiles.ReadAllBytes(path),true)){UnityEngine.Object.Destroy(image);throw new InvalidDataException("Invalid original transition mask: "+index);}
            transitionMasks.Add(index,image);return image;
        }
        public void TrimImages(HashSet<string> active)
        {
            long bytes=images.Values.Sum(t=>(long)t.width*t.height*4);
            var node=imageLru.First;
            while(bytes>256L*1024*1024 && node!=null)
            {
                var next=node.Next;var key=node.Value;
                if(!active.Contains(key)&&!nativePreloadedImages.Contains(key)) {var texture=images[key];bytes-=(long)texture.width*texture.height*4;imageTransparency.Remove(texture);UnityEngine.Object.Destroy(texture);images.Remove(key);imageLru.Remove(node);}
                node=next;
            }
        }
        public int AudioRetryCount {get;private set;}
        static bool Playable(AudioClip clip)=>clip!=null&&clip.loadState==AudioDataLoadState.Loaded
            &&clip.samples>0&&clip.channels>0&&clip.frequency>0;
        bool TryCachedAudio(string key,out AudioClip clip)
        {
            if(!clips.TryGetValue(key,out clip))return false;
            if(Playable(clip))return true;
            clips.Remove(key);
            if(clip!=null)UnityEngine.Object.Destroy(clip);
            clip=null;
            return false;
        }
        public IEnumerator Audio(string key,Action<AudioClip> ready)
        {
            if(TryCachedAudio(key,out var clip)){ready(clip);yield break;}
            var virtualPath=VirtualPathFor(key);
            string error="invalid audio clip";
            for(int attempt=0;attempt<2;attempt++)
            {
                // Drive resolution here so caller error handling also catches worker failures.
                string audioPath=null;
                var resolve=GameFiles.ResolveFileAsync(virtualPath,path=>audioPath=path);
                while(resolve.MoveNext())yield return resolve.Current;
                var type=string.Equals(Path.GetExtension(audioPath),".ogg",StringComparison.OrdinalIgnoreCase)?AudioType.OGGVORBIS:AudioType.WAV;
                if(type==AudioType.WAV&&!string.Equals(Path.GetExtension(audioPath),".wav",StringComparison.OrdinalIgnoreCase))
                    yield return NativeAudioDecoder.Decode(audioPath,(GameFiles.IsPacked?Path.Combine(Path.GetDirectoryName(Application.dataPath),"Decoder","vgmstream-cli.exe"):Path.Combine(root,"tools","vgmstream","vgmstream-cli.exe")),path=>audioPath=path);
                using(var request=UnityWebRequestMultimedia.GetAudioClip(new Uri(audioPath).AbsoluteUri,type))
                {
                    yield return request.SendWebRequest();
                    AudioClip downloaded=null;
                    if(request.result==UnityWebRequest.Result.Success)
                    {
                        error="decoder returned an empty or failed clip";
                        try{downloaded=DownloadHandlerAudioClip.GetContent(request);}
                        catch(UnityException ex){error=ex.Message;}
                    }
                    else error=request.error;
                    // Another request may have populated the same key in the meantime.
                    if(TryCachedAudio(key,out clip))
                    {
                        if(downloaded!=null&&downloaded!=clip)UnityEngine.Object.Destroy(downloaded);
                        ready(clip);yield break;
                    }
                    if(Playable(downloaded))
                    {
                        downloaded.name=key;clips.Add(key,downloaded);
                        ready(downloaded);yield break;
                    }
                    if(downloaded!=null)UnityEngine.Object.Destroy(downloaded);
                }
                if(attempt==0)
                {
                    AudioRetryCount++;
                    Debug.LogWarning("Audio retry: "+key+" "+error);
                    yield return null;
                }
            }
            throw new IOException("音频加载失败: "+key+" "+error);
        }
        public void TrimAudio(HashSet<string> active)
        {
            foreach(var key in clips.Keys.ToArray()) if(clips.Count>12 && !active.Contains(key)) {UnityEngine.Object.Destroy(clips[key]);clips.Remove(key);}
        }
        public void Dispose() {DisposeStoryEffects();foreach(var image in images.Values) UnityEngine.Object.Destroy(image);foreach(var mask in cropMasks.Values)UnityEngine.Object.Destroy(mask);foreach(var mask in transitionMasks.Values)UnityEngine.Object.Destroy(mask);foreach(var clip in clips.Values) UnityEngine.Object.Destroy(clip);images.Clear();imageTransparency.Clear();clips.Clear();}
    }
}
