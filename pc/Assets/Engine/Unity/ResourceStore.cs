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
        private readonly Dictionary<string,Texture> images=new Dictionary<string,Texture>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string,Texture2D> zoomArtwork=new Dictionary<string,Texture2D>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<Texture,bool> imageTransparency=new Dictionary<Texture,bool>();
        private readonly Dictionary<int,Texture2D> cropMasks=new Dictionary<int,Texture2D>();
        private readonly Dictionary<int,Texture2D> transitionMasks=new Dictionary<int,Texture2D>();
        private readonly Dictionary<string,AudioClip> clips=new Dictionary<string,AudioClip>();
        private readonly LinkedList<string> imageLru=new LinkedList<string>();
        public ResourceStore(Chapter chapter,string root) {this.root=root;supportRoot=Application.streamingAssetsPath;filters=(chapter.filters??Array.Empty<NativeFilter>()).ToDictionary(f=>f.id);media=chapter.media.ToDictionary(m=>m.key,StringComparer.OrdinalIgnoreCase);}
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
        public Texture Image(string key)
        {
            if(images.TryGetValue(key,out var cached)) {imageLru.Remove(key);imageLru.AddLast(key);return cached;}
            Texture image;
            if(UsesFaceComposition(key)||!GameFiles.Exists(VirtualPathFor(key)))image=GenerateVariant(key);
            else
            {
                var decoded=new Texture2D(2,2,TextureFormat.RGBA32,false,false){name=key,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                if(!decoded.LoadImage(GameFiles.ReadAllBytes(VirtualPathFor(key)),false)) {UnityEngine.Object.Destroy(decoded);throw new InvalidDataException("Invalid image: "+key);}
                imageTransparency[decoded]=decoded.GetPixels32().Any(p=>p.a!=255);decoded.Apply(false,true);image=decoded;
            }
            if(image is RenderTexture)imageTransparency[image]=true;
            images.Add(key,image);imageLru.AddLast(key);return image;
        }
        public Texture StageImage(string key)
        {
            int scale=key.Equals("BOY_A_00_00_N00",StringComparison.OrdinalIgnoreCase)?4:
                      key.Equals("IMG1512",StringComparison.OrdinalIgnoreCase)?2:0;
            if(scale==0)return Image(key);
            if(zoomArtwork.TryGetValue(key,out var cached))return cached;
            var source=media[key];
            string path=Path.Combine(supportRoot,"ZoomArtwork",source.key+".png");
            if(!GameFiles.Exists(path))return Image(key);
            var artwork=new Texture2D(2,2,TextureFormat.RGBA32,false,false)
            {name=source.key,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            if(!artwork.LoadImage(GameFiles.ReadAllBytes(path),true)||artwork.width!=source.width*scale||
                artwork.height!=source.height*scale)
            {
                UnityEngine.Object.Destroy(artwork);
                throw new InvalidDataException("Invalid zoom artwork: "+source.key);
            }
            zoomArtwork.Add(key,artwork);
            return artwork;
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
            if(zoomArtwork.Count>0)
            {
                foreach(var key in zoomArtwork.Keys.Where(key=>!active.Contains(key)).ToArray())
                {DestroyImage(zoomArtwork[key]);zoomArtwork.Remove(key);}
            }
            long bytes=images.Values.Sum(t=>(long)t.width*t.height*4);
            var node=imageLru.First;
            while(bytes>256L*1024*1024 && node!=null)
            {
                var next=node.Next;var key=node.Value;
                if(!active.Contains(key)&&!nativePreloadedImages.Contains(key)) {var texture=images[key];bytes-=(long)texture.width*texture.height*4;imageTransparency.Remove(texture);DestroyImage(texture);images.Remove(key);imageLru.Remove(node);}
                node=next;
            }
        }
        public IEnumerator Audio(string key,Action<AudioClip> ready)
        {
            if(clips.TryGetValue(key,out var clip)) {ready(clip);yield break;}
            string audioPath=null;yield return GameFiles.ResolveFileAsync(VirtualPathFor(key),path=>audioPath=path);
            if(!string.Equals(Path.GetExtension(audioPath),".wav",StringComparison.OrdinalIgnoreCase))
                yield return NativeAudioDecoder.Decode(audioPath,(GameFiles.IsPacked?Path.Combine(Path.GetDirectoryName(Application.dataPath),"Decoder","vgmstream-cli.exe"):Path.Combine(root,"tools","vgmstream","vgmstream-cli.exe")),path=>audioPath=path);
            using(var request=UnityWebRequestMultimedia.GetAudioClip(new Uri(audioPath).AbsoluteUri,AudioType.WAV))
            {
                yield return request.SendWebRequest();
                if(request.result!=UnityWebRequest.Result.Success) throw new IOException("音频加载失败: "+key+" "+request.error);
                // Another coroutine may have completed the same resource while this request was pending.
                var downloaded=DownloadHandlerAudioClip.GetContent(request);
                if(clips.TryGetValue(key,out clip)){if(downloaded!=clip)UnityEngine.Object.Destroy(downloaded);}
                else{clip=downloaded;clip.name=key;clips.Add(key,clip);}
                ready(clip);
            }
        }
        public void TrimAudio(HashSet<string> active)
        {
            foreach(var key in clips.Keys.ToArray()) if(clips.Count>12 && !active.Contains(key)) {UnityEngine.Object.Destroy(clips[key]);clips.Remove(key);}
        }
        static void DestroyImage(Texture texture){if(texture is RenderTexture target)target.Release();UnityEngine.Object.Destroy(texture);}
        public void Dispose() {variantBlur.Dispose();DisposeStoryEffects();foreach(var image in images.Values) DestroyImage(image);foreach(var image in zoomArtwork.Values) DestroyImage(image);foreach(var mask in cropMasks.Values)UnityEngine.Object.Destroy(mask);foreach(var mask in transitionMasks.Values)UnityEngine.Object.Destroy(mask);foreach(var clip in clips.Values) UnityEngine.Object.Destroy(clip);images.Clear();zoomArtwork.Clear();imageTransparency.Clear();clips.Clear();}
    }
}
