using System;
using System.Collections.Generic;
using System.IO;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class ResourceStore
    {
        [Serializable] sealed class GeneratedVariantList {public int version;public string[] keys;}
        [Serializable] sealed class SpriteResolutionList {public int version;public SpriteResolutionEntry[] pairs;}
        [Serializable] sealed class SpriteResolutionEntry {public string key,basis;public float shiftU,shiftV;}
        readonly NativeVariantBlur variantBlur=new NativeVariantBlur();
        HashSet<string> generatedVariants;
        Dictionary<string,SpriteResolutionEntry> generatedResolutions;
        void LoadGeneratedVariants()
        {
            var blurred=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var resized=new Dictionary<string,SpriteResolutionEntry>(StringComparer.OrdinalIgnoreCase);
            string path=Path.Combine(supportRoot,"GeneratedBlur","variants.json");
            if(GameFiles.Exists(path))
            {
                var list=JsonUtility.FromJson<GeneratedVariantList>(GameFiles.ReadAllText(path));
                if(list==null||list.version!=1||list.keys==null)throw new InvalidDataException("Invalid generated variant manifest");
                foreach(var key in list.keys)
                {
                    if(!media.TryGetValue(key,out var variant)||string.IsNullOrEmpty(variant.variantBase)||!media.TryGetValue(variant.variantBase,out var basis)||!string.IsNullOrEmpty(basis.variantBase)||!GameFiles.Exists(VirtualPathFor(basis.key)))
                        throw new InvalidDataException("Missing generated variant source: "+key);
                    blurred.Add(key);
                }
            }
            path=Path.Combine(supportRoot,"GeneratedResolution","variants.json");
            if(GameFiles.Exists(path))
            {
                var list=JsonUtility.FromJson<SpriteResolutionList>(GameFiles.ReadAllText(path));
                if(list==null||list.version!=1||list.pairs==null)throw new InvalidDataException("Invalid generated resolution manifest");
                foreach(var pair in list.pairs)
                {
                    if(pair==null||string.IsNullOrEmpty(pair.key)||string.IsNullOrEmpty(pair.basis)||
                        !media.TryGetValue(pair.key,out var variant)||!media.TryGetValue(pair.basis,out var basis)||
                        variant.kind!="image"||basis.kind!="image"||!string.IsNullOrEmpty(variant.variantBase)||
                        !string.IsNullOrEmpty(basis.variantBase)||basis.nativeQuality<0||variant.nativeQuality>3||
                        variant.nativeQuality<=basis.nativeQuality||variant.width<=0||variant.height<=0||
                        !(Math.Abs(pair.shiftU)<=3.001f/variant.width&&Math.Abs(pair.shiftV)<=3.001f/variant.height)||
                        !GameFiles.Exists(VirtualPathFor(basis.key))||!resized.TryAdd(pair.key,pair))
                        throw new InvalidDataException("Invalid generated resolution source: "+pair?.key);
                }
            }
            var faces=LoadGeneratedFaces();
            generatedVariants=blurred;
            generatedResolutions=resized;
            generatedFaces=faces;
        }
        public bool CanLoadImage(string key)
        {
            if(!media.ContainsKey(key))return false;
            if(GameFiles.Exists(VirtualPathFor(key)))return true;
            if(generatedVariants==null)LoadGeneratedVariants();
            return generatedVariants.Contains(key)||generatedResolutions.ContainsKey(key)||generatedFaces.ContainsKey(key);
        }
        Texture GenerateVariant(string key)
        {
            if(generatedVariants==null)LoadGeneratedVariants();
            if(generatedFaces.TryGetValue(key,out var expression))return ComposeFace(expression);
            if(generatedResolutions.TryGetValue(key,out var resolution))
            {
                var original=media[resolution.basis];
                return variantBlur.ResizeSprite(Image(original.key),original,media[key],resolution.shiftU,resolution.shiftV);
            }
            if(!generatedVariants.Contains(key))throw new FileNotFoundException("Image missing without a qualified generated replacement",key);
            var variant=media[key];var basis=media[variant.variantBase];
            return variantBlur.Generate(Image(basis.key),basis,variant);
        }
    }
}
