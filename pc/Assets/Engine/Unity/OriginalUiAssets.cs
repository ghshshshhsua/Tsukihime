using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    [Serializable] public sealed class OriginalUiManifest {public int format;public OriginalUiTexture[] textures;public OriginalUiFont[] fonts;public string titleMovie;public string[] titleMovies;}
    [Serializable] public sealed class OriginalUiTexture {public string key,name,path,source;public int width,height,index;}
    [Serializable] public sealed class OriginalUiFont {public string locale,role,resource,source,sha256,bundle,assetName;}
    [Serializable] public sealed class OriginalFontCoverageManifest {public int format;public OriginalFontCoverage[] fonts;}
    [Serializable] public sealed class OriginalFontCoverage {public string locale,role,resource,sha256;public int count;public OriginalFontRange[] ranges;}
    [Serializable] public sealed class OriginalFontRange {public int first,last;}
    // Owns the original pixel atlases and font assets. All region coordinates use the source's top-left convention.
    public sealed class OriginalUiAssets : IDisposable
    {
        readonly string root,translatedAtlasRoot;readonly bool embeddedChineseAtlases;readonly OriginalUiManifest manifest;
        readonly Dictionary<string,OriginalUiTexture> entries=new Dictionary<string,OriginalUiTexture>();
        readonly Dictionary<string,Texture2D> textures=new Dictionary<string,Texture2D>();
        readonly Dictionary<string,Sprite> sprites=new Dictionary<string,Sprite>();
        readonly Dictionary<string,OriginalFontCoverage> fontCoverage=new Dictionary<string,OriginalFontCoverage>();
        readonly Dictionary<Font,OriginalUiFont> fontEntries=new Dictionary<Font,OriginalUiFont>();
        readonly Dictionary<string,AssetBundle> fontBundles=new Dictionary<string,AssetBundle>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string,Font> bundledFonts=new Dictionary<string,Font>(StringComparer.OrdinalIgnoreCase);
        public string Language => "ja";
        public int TextureCount=>manifest.textures.Length;
        public string TitleMovie=>TitleMovieFor(0);
        public string TitleMovieFor(int index){if(index<0||index>3)throw new ArgumentOutOfRangeException(nameof(index));return Path.Combine(root,manifest.titleMovies!=null&&index<manifest.titleMovies.Length?manifest.titleMovies[index]:index==0?manifest.titleMovie:"titlebg"+(index+1)+".mp4");}
        public OriginalUiAssets(string root)
        {
            this.root=Path.GetFullPath(root);manifest=JsonUtility.FromJson<OriginalUiManifest>(GameFiles.ReadAllText(Path.Combine(root,"manifest.json")));
            if(manifest.format!=1)throw new InvalidDataException("Unsupported original UI manifest");
            if(Application.platform==RuntimePlatform.WindowsPlayer&&GameFiles.ActiveModLanguage=="zh-Hans")
                translatedAtlasRoot=Path.Combine(Path.GetDirectoryName(Application.dataPath),"ChineseMedia","TranslatedUI");
            embeddedChineseAtlases=Application.platform==RuntimePlatform.Android&&GameFiles.ActiveModLanguage=="zh-Hans";
            foreach(var item in manifest.textures)entries.Add(item.key,item);
            var coveragePath=Path.Combine(this.root,"font-coverage.json");
            if(!GameFiles.Exists(coveragePath))throw new FileNotFoundException("Original source-font cmap coverage is required",coveragePath);
            var coverage=JsonUtility.FromJson<OriginalFontCoverageManifest>(GameFiles.ReadAllText(coveragePath));
            if(coverage==null||coverage.format!=1||coverage.fonts==null)throw new InvalidDataException("Invalid original source-font cmap coverage");
            foreach(var item in manifest.fonts)
            {
                OriginalFontCoverage found=null;
                foreach(var candidate in coverage.fonts)if(candidate.locale==item.locale&&candidate.role==item.role){if(found!=null)throw new InvalidDataException("Duplicate original font coverage: "+item.role);found=candidate;}
                if(found==null||found.resource!=item.resource||!string.Equals(found.sha256,item.sha256,StringComparison.OrdinalIgnoreCase)||found.ranges==null)throw new InvalidDataException("Missing or mismatched original font coverage/SHA: "+item.role);
                int count=0,previous=-1;
                foreach(var range in found.ranges){if(range.first<=previous||range.last<range.first||range.last>0x10ffff||range.first<0||range.first<=0xdfff&&range.last>=0xd800)throw new InvalidDataException("Invalid original font cmap ranges: "+item.role);count+=range.last-range.first+1;previous=range.last;}
                if(count==0||count!=found.count)throw new InvalidDataException("Invalid original font cmap count: "+item.role);
                fontCoverage.Add(item.locale+"/"+item.role,found);
            }
        }
        string Key(string key)=>key.StartsWith("ja/")?key:Language+"/"+key;
        bool ReadTranslatedAtlas(OriginalUiTexture info,Texture2D texture)
        {
            if(translatedAtlasRoot==null&&!embeddedChineseAtlases)return false;
            try
            {
                byte[] bytes;
                if(embeddedChineseAtlases)
                {
                    var asset=Resources.Load<TextAsset>("ChinesePresentation/Atlases/"+info.key);
                    if(asset==null)return false;
                    bytes=asset.bytes;
                    Resources.UnloadAsset(asset);
                }
                else
                {
                    string path=Path.Combine(translatedAtlasRoot,info.key+".png");
                    if(!File.Exists(path))return false;
                    bytes=File.ReadAllBytes(path);
                }
                if(texture.LoadImage(bytes,false)&&texture.width==info.width&&texture.height==info.height)
                    return true;
                Debug.LogWarning("Translated UI atlas has incompatible dimensions: "+info.key);
            }
            catch(Exception error) when(error is IOException||error is UnauthorizedAccessException)
            {
                Debug.LogWarning("Translated UI atlas could not be read: "+info.key+" ("+error.Message+")");
            }
            return false;
        }
        public Texture2D Texture(string key)
        {
            key=Key(key);if(textures.TryGetValue(key,out var result))return result;
            if(!entries.TryGetValue(key,out var info))throw new FileNotFoundException("Original UI texture missing: "+key);
            var path=Path.GetFullPath(Path.Combine(root,info.path));if(!path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("UI resource outside root");
            result=new Texture2D(2,2,TextureFormat.RGBA32,false);result.name=key+" / "+info.name;result.wrapMode=TextureWrapMode.Clamp;result.filterMode=FilterMode.Bilinear;
            if(ReadTranslatedAtlas(info,result))result.name="Translated "+result.name;
            else if(!result.LoadImage(GameFiles.ReadAllBytes(path),false))throw new InvalidDataException("Cannot decode original UI: "+key);
            if(result.width!=info.width||result.height!=info.height)throw new InvalidDataException("Wrong original UI dimensions: "+key);
            textures.Add(key,result);return result;
        }
        public Sprite Slice(string key,Rect topLeft)
        {
            key=Key(key);var id=key+":"+topLeft.ToString();if(sprites.TryGetValue(id,out var sprite))return sprite;
            var texture=Texture(key);if(topLeft.x<0||topLeft.y<0||topLeft.xMax>texture.width||topLeft.yMax>texture.height)throw new ArgumentOutOfRangeException(nameof(topLeft),key);
            sprite=Sprite.Create(texture,new Rect(topLeft.x,texture.height-topLeft.y-topLeft.height,topLeft.width,topLeft.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);sprite.name=id;sprites.Add(id,sprite);return sprite;
        }
        public Sprite Whole(string key){var t=Texture(key);return Slice(key,new Rect(0,0,t.width,t.height));}
        public Font Font(string role,string locale=null)
        {
            foreach(var item in manifest.fonts)if(item.locale==(locale??Language)&&item.role==role)
            {
                Font font;
                if(string.IsNullOrEmpty(item.bundle))font=Resources.Load<Font>(item.resource);
                else
                {
                    var path=Path.GetFullPath(Path.Combine(root,item.bundle));
                    if(!path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Font bundle outside UI root");
                    if(string.IsNullOrEmpty(item.assetName))throw new InvalidDataException("Font bundle asset name is required: "+item.role);
                    var key=path+"|"+item.assetName;
                    if(!bundledFonts.TryGetValue(key,out font))
                    {
                        if(!fontBundles.TryGetValue(path,out var bundle))
                        {
                            bundle=AssetBundle.LoadFromMemory(GameFiles.ReadAllBytes(path));
                            if(bundle==null)throw new InvalidDataException("Cannot load font bundle: "+item.bundle);
                            fontBundles.Add(path,bundle);
                        }
                        font=bundle.LoadAsset<Font>(item.assetName);
                        if(font!=null)bundledFonts.Add(key,font);
                    }
                }
                if(font==null)throw new FileNotFoundException("Original font was not imported: "+item.resource);fontEntries[font]=item;return font;
            }
            throw new FileNotFoundException("No original font "+Language+"/"+role);
        }
        public bool SourceHasCharacter(string role,int codepoint,string locale=null)
        {
            if(!fontCoverage.TryGetValue((locale??Language)+"/"+role,out var coverage))throw new InvalidDataException("No original cmap coverage for "+role);
            int low=0,high=coverage.ranges.Length-1;
            while(low<=high){int middle=(low+high)/2;var range=coverage.ranges[middle];if(codepoint<range.first)high=middle-1;else if(codepoint>range.last)low=middle+1;else return true;}return false;
        }
        public bool SourceHasCharacter(Font font,int codepoint)
        {
            if(!fontEntries.TryGetValue(font,out var entry))throw new InvalidDataException("Font has no verified original cmap coverage: "+(font==null?"null":font.name));
            return SourceHasCharacter(entry.role,codepoint,entry.locale);
        }
        public void Dispose(){foreach(var s in sprites.Values)UnityEngine.Object.Destroy(s);foreach(var t in textures.Values)UnityEngine.Object.Destroy(t);foreach(var bundle in fontBundles.Values)if(bundle!=null)bundle.Unload(true);sprites.Clear();textures.Clear();fontEntries.Clear();bundledFonts.Clear();fontBundles.Clear();}
    }
    public sealed class OriginalUiHover : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
    {
        public GameObject[] highlights;public Text[] texts;public Color normal=Color.white,highlight=Color.white;
        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e){Set(true);}
        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e){Set(false);}
        void OnDisable(){Set(false);}
        void Set(bool value){if(texts!=null)foreach(var t in texts)if(t!=null)t.color=value?highlight:normal;if(highlights!=null)foreach(var g in highlights)if(g!=null)g.SetActive(value);}
    }
}
