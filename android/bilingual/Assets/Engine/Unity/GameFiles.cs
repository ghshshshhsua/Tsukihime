using System;
using System.Collections;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Moonlit.Core;
namespace Moonlit.Unity
{
    [Serializable]
    public sealed class ResourceModManifest
    {
        public int format;
        public string id,name,version,language,baseChapterSha256;
        public bool enabled=true;
    }

    // Texture/table reads remain in encrypted packs. Only native decoders receive
    // a temporary physical file, keyed by the selected resource's plaintext hash.
    public static class GameFiles
    {
        static IndexedResourcePack pack;
        static readonly List<IndexedResourcePack> overlays=new List<IndexedResourcePack>();
        static readonly Dictionary<string,IndexedResourcePack> overrides=new Dictionary<string,IndexedResourcePack>(StringComparer.OrdinalIgnoreCase);
        static ResourceModManifest[] mountedMods=Array.Empty<ResourceModManifest>();
        static readonly object cacheLock=new object();
        // WMF holds media with read sharing only: recency stays in memory.
        static readonly Dictionary<string,long> cacheAccess=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
        static long cacheAccessClock;
        static string root,cache; static string embeddedLanguage="ja";
        public const long CacheLimitBytes=512L*1024*1024;
        public static bool IsPacked=>pack!=null;
        public static string ContentRoot=>Path.Combine(root,"Content");
        public static string CacheRoot=>cache;
        public static int EntryCount=>pack?.Count??0;
        public static int MountedModCount=>mountedMods.Length;
        public static string[] MountedModIds=>mountedMods.Select(m=>m.id).ToArray();
        public static string ActiveModLanguage=>mountedMods.Length==0?embeddedLanguage:mountedMods[mountedMods.Length-1].language;
        public static long CacheBytes=>cache!=null&&Directory.Exists(cache)?new DirectoryInfo(cache).GetFiles().Sum(f=>f.Length):0;
        public static int CacheFileCount=>cache!=null&&Directory.Exists(cache)?Directory.GetFiles(cache).Length:0;
        public static long DirectReadCount {get;private set;}

        // readManifest receives JSON text; injection keeps standalone tests free of Unity.
        public static void Initialize(string streamingAssetsPath,string modsRoot=null,Func<string,ResourceModManifest> readManifest=null,bool disableMods=false)
        {
            lock(cacheLock)
            {
                ShutdownCore();root=Path.GetFullPath(streamingAssetsPath).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);DirectReadCount=0;
                string path=Path.Combine(root,"game.pak");if(!File.Exists(path))return;
                try
                {
                    pack=new IndexedResourcePack(path);
                    cache=Path.Combine(UnityEngine.Application.temporaryCachePath,"FullMedia");
                    string update=Path.Combine(root,"update.pak");if(File.Exists(update))Mount(update,null);
                    if(disableMods||Environment.GetCommandLineArgs().Contains("--moonlit-disable-mods"))return;
                    if(modsRoot==null)
                    {
                        var product=new DirectoryInfo(root);for(int i=0;i<3&&product!=null;i++)product=product.Parent;
                        if(product!=null)modsRoot=Path.Combine(product.FullName,"Mods");
                    }
                    if(modsRoot!=null&&Directory.Exists(modsRoot))LoadMods(Path.GetFullPath(modsRoot),readManifest??ReadManifest);
                }
                catch{ShutdownCore();throw;}
            }
        }
        public static void InitializeEmbedded(string virtualRoot,string apkPath,long offset,long length,string contentLanguage="ja")
        {
            lock(cacheLock)
            {
                ShutdownCore();root=Path.GetFullPath(virtualRoot).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);DirectReadCount=0;
                try {if(contentLanguage!="ja"&&contentLanguage!="zh-Hans")throw new InvalidDataException("Unsupported embedded language");embeddedLanguage=contentLanguage;pack=new IndexedResourcePack(apkPath,offset,length);cache=Path.Combine(UnityEngine.Application.temporaryCachePath,"FullMedia");}
                catch{ShutdownCore();throw;}
            }
        }
        static ResourceModManifest ReadManifest(string json)
        {
#if UNITY_5_3_OR_NEWER
            return UnityEngine.JsonUtility.FromJson<ResourceModManifest>(json);
#else
            throw new InvalidOperationException("Standalone callers must supply a Mod JSON reader");
#endif
        }
        static void LoadMods(string modsRoot,Func<string,ResourceModManifest> reader)
        {
            var candidates=new List<KeyValuePair<string,ResourceModManifest>>();
            foreach(string directory in Directory.GetDirectories(modsRoot).OrderBy(p=>p,StringComparer.OrdinalIgnoreCase))
            {
                string manifestPath=Path.Combine(directory,"mod.json");if(!File.Exists(manifestPath))continue;
                try
                {
                    RejectLink(directory);RejectLink(manifestPath);
                    if(new FileInfo(manifestPath).Length>65536)throw new InvalidDataException("Mod manifest exceeds 64 KiB");
                    var manifest=reader(File.ReadAllText(manifestPath,Encoding.UTF8));
                    if(manifest==null)throw new InvalidDataException("Missing Mod manifest object");
                    if(!manifest.enabled)continue;
                    if(manifest.format!=1||!Token(manifest.id,64)||string.IsNullOrWhiteSpace(manifest.name)||manifest.name.Length>200||string.IsNullOrWhiteSpace(manifest.version)||manifest.version.Length>64||!Token(manifest.language,35))throw new InvalidDataException("Invalid Mod manifest format, id, name, version or language");
                    if(manifest.baseChapterSha256==null||manifest.baseChapterSha256.Length!=64||manifest.baseChapterSha256.Any(c=>!Uri.IsHexDigit(c)))throw new InvalidDataException("Missing or invalid baseChapterSha256");
                    if(!pack.Contains("Content/chapter.json")||!string.Equals(pack.GetEntry("Content/chapter.json").Sha256,manifest.baseChapterSha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Mod baseChapterSha256 does not match this game version");
                    candidates.Add(new KeyValuePair<string,ResourceModManifest>(directory,manifest));
                }
                catch(Exception error){throw new InvalidDataException("Cannot load Mod '"+Path.GetFileName(directory)+"': "+error.Message,error);}
            }
            var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var owners=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(var candidate in candidates.OrderBy(c=>c.Value.id,StringComparer.OrdinalIgnoreCase))
            {
                if(!ids.Add(candidate.Value.id))throw new InvalidDataException("Duplicate enabled Mod id: "+candidate.Value.id);
                string path=Path.Combine(candidate.Key,"mod.pak");RejectLink(path);Mount(path,owners,candidate.Value.id);
            }
            mountedMods=candidates.OrderBy(c=>c.Value.id,StringComparer.OrdinalIgnoreCase).Select(c=>c.Value).ToArray();
        }
        static bool Token(string value,int max)=>!string.IsNullOrEmpty(value)&&value.Length<=max&&value.All(c=>c>='a'&&c<='z'||c>='A'&&c<='Z'||c>='0'&&c<='9'||c=='-'||c=='_'||c=='.');
        static void RejectLink(string path)
        {if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Linked Mod files or directories are not supported");}
        static void Mount(string path,Dictionary<string,string> modOwners,string modId=null)
        {
            var overlay=new IndexedResourcePack(path);
            try
            {
                if(!overlay.Encrypted)throw new InvalidDataException("Updates and Mods must use encrypted TSUKIPK2: "+Path.GetFileName(path));
                foreach(var entry in overlay.Entries)
                {
                    if(!entry.Path.StartsWith("Content/",StringComparison.OrdinalIgnoreCase)&&!entry.Path.StartsWith("Support/",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Unknown overlay resource namespace: "+entry.Path);
                    if(modOwners!=null&&modOwners.TryGetValue(entry.Path,out var owner))throw new InvalidDataException("Enabled Mods '"+owner+"' and '"+modId+"' both replace "+entry.Path);
                }
                foreach(var entry in overlay.Entries){overrides[entry.Path]=overlay;if(modOwners!=null)modOwners.Add(entry.Path,modId);}
                overlays.Add(overlay);
            }
            catch{overlay.Dispose();throw;}
        }
        static IndexedResourcePack Source(string key)=>overrides.TryGetValue(key,out var overlay)?overlay:pack;
        static string Key(string path)
        {
            if(pack==null)return null;
            string absolute=Path.GetFullPath(path),prefix=root+Path.DirectorySeparatorChar;
            if(!absolute.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))return null;
            string relative=absolute.Substring(prefix.Length).Replace('\\','/');
            return relative.StartsWith("Content/",StringComparison.OrdinalIgnoreCase)?relative:"Support/"+relative;
        }
        public static bool Exists(string path){string key=Key(path);return key==null?File.Exists(path):Source(key).Contains(key);}
        public static byte[] ReadAllBytes(string path)
        {
            string key=Key(path);if(key==null)return File.ReadAllBytes(path);
            DirectReadCount++;return Source(key).ReadAllBytes(key);
        }
        public static string ReadAllText(string path)
        {using(var stream=new MemoryStream(ReadAllBytes(path)))using(var reader=new StreamReader(stream,Encoding.UTF8,true))return reader.ReadToEnd();}
        public static IEnumerator ResolveFileAsync(string path,Action<string> ready)
        {
            if(Key(path)==null){ready(path);yield break;}
            var task=Task.Run(()=>ResolveFile(path));while(!task.IsCompleted)yield return null;
            if(task.IsFaulted)throw task.Exception.GetBaseException();ready(task.Result);
        }
        public static string ResolvedPathIfCached(string path)
        {
            string key=Key(path);if(key==null)return path;
            return Path.Combine(cache,Source(key).GetEntry(key).Sha256+"-"+Path.GetFileName(key));
        }
        public static string ResolveFile(string path)
        {lock(cacheLock){return Materialize(path);}}
        // Android can retain FullMedia when a process is killed during a write.
        // The hash in a filename identifies the expected payload, not its current bytes.
        static bool CachedMediaMatches(string path,long length,string digest,bool audio)
        {
            using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(stream.Length!=length||length==0)return false;
                if(!audio)return true;
                using(var hash=System.Security.Cryptography.SHA256.Create())
                    return string.Equals(BitConverter.ToString(hash.ComputeHash(stream)).Replace("-",""),
                        digest,StringComparison.OrdinalIgnoreCase);
            }
        }
        static string Materialize(string path)
        {
            string key=Key(path);if(key==null)return path;
            string extension=Path.GetExtension(key).ToLowerInvariant();
            if(extension!=".mp4" && extension!=".wav" && extension!=".at9" && extension!=".opus" && extension!=".ogg" && extension!=".wem" && extension!=".bin" && extension!=".bwav" && extension!=".bfwav")throw new InvalidOperationException("Only native audio/video may be materialized: "+key);
            var source=Source(key);var entry=source.GetEntry(key);Directory.CreateDirectory(cache);
            string target=Path.Combine(cache,entry.Sha256+"-"+Path.GetFileName(key));
            // ResolveFile holds cacheLock, so a pre-existing temporary file is stale.
            string temporary=target+".tmp";
            if(File.Exists(temporary))File.Delete(temporary);
            if(File.Exists(target))
            {
                bool valid;
                try{valid=CachedMediaMatches(target,entry.Length,entry.Sha256,extension!=".mp4");}
                catch(FileNotFoundException){valid=false;}
                if(valid){cacheAccess[target]=++cacheAccessClock;return target;}
                File.Delete(target);
                cacheAccess.Remove(target);
                UnityEngine.Debug.LogWarning("Media cache: rebuilding invalid "+extension+" entry "+entry.Sha256.Substring(0,12));
            }
            if(entry.Length>CacheLimitBytes)throw new IOException("Media exceeds bounded cache capacity");
            long total=CacheBytes;
            foreach(var file in new DirectoryInfo(cache).GetFiles().OrderBy(f=>cacheAccess.TryGetValue(f.FullName,out var access)?access:0))
            {
                if(total+entry.Length<=CacheLimitBytes)break;
                try{long size=file.Length;file.Delete();total-=size;cacheAccess.Remove(file.FullName);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
            if(total+entry.Length>CacheLimitBytes)throw new IOException("Media cache is full of files still in use");
            try
            {
                // CopyTo verifies the resource length and digest before publication.
                using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    source.CopyTo(key,output);
                File.Move(temporary,target);
            }
            finally{if(File.Exists(temporary))File.Delete(temporary);}
            cacheAccess[target]=++cacheAccessClock;return target;
        }
        public static void Shutdown(){lock(cacheLock){ShutdownCore();}}
        static void ShutdownCore()
        {
            foreach(var overlay in overlays)overlay.Dispose();overlays.Clear();overrides.Clear();mountedMods=Array.Empty<ResourceModManifest>();
            pack?.Dispose();pack=null;
            if(cache!=null&&Directory.Exists(cache))
            {
                // Delete only this process's randomly assigned private cache.
                foreach(string file in Directory.GetFiles(cache))try{File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}
                try{Directory.Delete(cache);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
            cache=null;cacheAccess.Clear();cacheAccessClock=0;
        }
    }
}
