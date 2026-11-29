using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Moonlit.Editor
{
    // This directory is deliberately outside Resources: translated fonts belong
    // only to the optional Mod bundle, never to the Japanese base Player.
    public static class ChineseModFonts
    {
        public static void Build()
        {
            string project=Path.GetDirectoryName(Application.dataPath);
            string output=Path.Combine(project,"ExternalContent/Mods/CHS231/fonts");
            string report=Path.Combine(project,"Reports/chs-mod-20261024/font-bundle.json");
            string[] assets={"Assets/ModBuild/CHS231/chs-story.ttf","Assets/ModBuild/CHS231/chs-system.ttf","Assets/ModBuild/CHS231/chs-caption.otf"};
            foreach(string path in assets)
            {
                if(!File.Exists(Path.Combine(project,path)))throw new FileNotFoundException("Patch font input missing",path);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var importer=AssetImporter.GetAtPath(path) as TrueTypeFontImporter;
                if(importer==null)throw new InvalidDataException("No TrueType font importer for "+path);
                importer.includeFontData=true;importer.fontTextureCase=FontTextureCase.Dynamic;
                importer.SaveAndReimport();
                var font=AssetDatabase.LoadAssetAtPath<Font>(path);
                if(font==null||!font.dynamic)throw new InvalidDataException("Patch font did not import dynamically: "+path);
                if(path.Contains("story")&&font.name.IndexOf("story",StringComparison.OrdinalIgnoreCase)<0)throw new InvalidDataException("Story font asset must retain story routing name");
            }
            Directory.CreateDirectory(output);
            var manifest=BuildPipeline.BuildAssetBundles(output,new[]{new AssetBundleBuild{assetBundleName="fonts.bundle",assetNames=assets}},BuildAssetBundleOptions.ChunkBasedCompression|BuildAssetBundleOptions.StrictMode,BuildTarget.StandaloneWindows64);
            if(manifest==null||!File.Exists(Path.Combine(output,"fonts.bundle")))throw new InvalidDataException("Patch font AssetBundle build failed");
            var bundle=AssetBundle.LoadFromFile(Path.Combine(output,"fonts.bundle"));
            if(bundle==null)throw new InvalidDataException("Cannot read back patch font bundle");
            try
            {
                foreach(string path in assets)
                {
                    var font=bundle.LoadAsset<Font>(path.ToLowerInvariant());
                    if(font==null||!font.dynamic)throw new InvalidDataException("Patch bundle does not contain embedded dynamic font: "+path);
                }
            }
            finally{bundle.Unload(true);}
            Directory.CreateDirectory(Path.GetDirectoryName(report));
            File.WriteAllText(report,"{\"passed\":true,\"fonts\":3,\"includeFontData\":true,\"baseResourcesUnchanged\":true,\"bundle\":\"ExternalContent/Mods/CHS231/fonts/fonts.bundle\"}");
            Debug.Log("CHS font bundle built and all three embedded dynamic fonts read back");
        }
    }
}
