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
        readonly NativeVariantBlur variantBlur=new NativeVariantBlur();
        HashSet<string> generatedVariants;
        void LoadGeneratedVariants()
        {
            generatedVariants=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string path=Path.Combine(supportRoot,"GeneratedBlur","variants.json");
            if(!GameFiles.Exists(path))return;
            var list=JsonUtility.FromJson<GeneratedVariantList>(GameFiles.ReadAllText(path));
            if(list==null||list.version!=1||list.keys==null)throw new InvalidDataException("Invalid generated variant manifest");
            foreach(var key in list.keys)
            {
                if(!media.TryGetValue(key,out var variant)||string.IsNullOrEmpty(variant.variantBase)||!media.TryGetValue(variant.variantBase,out var basis)||!string.IsNullOrEmpty(basis.variantBase)||!GameFiles.Exists(VirtualPathFor(basis.key)))
                    throw new InvalidDataException("Missing generated variant source: "+key);
                generatedVariants.Add(key);
            }
        }
        public bool CanLoadImage(string key)
        {
            if(!media.ContainsKey(key))return false;
            if(GameFiles.Exists(VirtualPathFor(key)))return true;
            if(generatedVariants==null)LoadGeneratedVariants();
            return generatedVariants.Contains(key);
        }
        Texture GenerateVariant(string key)
        {
            if(generatedVariants==null)LoadGeneratedVariants();
            if(!generatedVariants.Contains(key))throw new FileNotFoundException("Image missing without a qualified blur replacement",key);
            var variant=media[key];var basis=media[variant.variantBase];
            return variantBlur.Generate(Image(basis.key),basis,variant);
        }
    }
}
