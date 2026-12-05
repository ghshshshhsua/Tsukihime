using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
namespace Moonlit.Unity
{
    public sealed partial class ResourceStore
    {
        [Serializable] sealed class FaceManifest {public int version;public FaceEntry[] expressions;}
        [Serializable] sealed class FaceEntry
        {
            public string key,basis,patch;
            public int x,y,width,height;
            public bool transparent;
        }
        Dictionary<string,FaceEntry> generatedFaces;

        internal bool UsesFaceComposition(string key)
        {
            if (generatedFaces == null) LoadGeneratedVariants();
            return generatedFaces.ContainsKey(key);
        }

        internal (byte[] image, byte[] patch, int x, int y) ReadArtCnnArtwork(string key)
        {
            if (!UsesFaceComposition(key)) return (GameFiles.ReadAllBytes(VirtualPathFor(key)), null, 0, 0);
            var expression = generatedFaces[key];
            return (GameFiles.ReadAllBytes(VirtualPathFor(expression.basis)),
                GameFiles.ReadAllBytes(FacePatchPath(expression)), expression.x, expression.y);
        }

        Dictionary<string,FaceEntry> LoadGeneratedFaces()
        {
            var faces=new Dictionary<string,FaceEntry>(StringComparer.OrdinalIgnoreCase);
            string manifestPath=Path.Combine(supportRoot,"GeneratedFaces","expressions.json");
            if(!GameFiles.Exists(manifestPath))return faces;
            var manifest=JsonUtility.FromJson<FaceManifest>(GameFiles.ReadAllText(manifestPath));
            if(manifest==null||manifest.version!=1||manifest.expressions==null)
                throw new InvalidDataException("Invalid face expression manifest");
            foreach(var face in manifest.expressions)
            {
                if(face==null||string.IsNullOrEmpty(face.key)||string.IsNullOrEmpty(face.basis)||
                    !media.TryGetValue(face.key,out var image)||!media.TryGetValue(face.basis,out var body)||
                    image.kind!="image"||body.kind!="image"||!string.IsNullOrEmpty(image.variantBase)||
                    !string.IsNullOrEmpty(body.variantBase)||image.width!=body.width||image.height!=body.height||
                    image.logicalWidth!=body.logicalWidth||image.logicalHeight!=body.logicalHeight||
                    image.centerX!=body.centerX||image.centerY!=body.centerY||image.nativeQuality!=body.nativeQuality||
                    face.x<0||face.y<0||face.width<=0||face.height<=0||face.width>body.width-face.x||
                    face.height>body.height-face.y||
                    face.patch!="Support/GeneratedFaces/patches/"+face.key+".png"||
                    !GameFiles.Exists(VirtualPathFor(body.key))||!GameFiles.Exists(FacePatchPath(face))||
                    !faces.TryAdd(face.key,face))
                    throw new InvalidDataException("Invalid face expression source: "+face?.key);
            }
            return faces;
        }

        string FacePatchPath(FaceEntry face)=>Path.Combine(supportRoot,"GeneratedFaces","patches",Path.GetFileName(face.patch));

        Texture2D ComposeFace(FaceEntry entry,bool forceCpu=false)
        {
            var patch=new Texture2D(2,2,TextureFormat.RGBA32,false,false);
            Texture2D result=null;
            try
            {
                if(!patch.LoadImage(GameFiles.ReadAllBytes(FacePatchPath(entry)),false)||
                    patch.width!=entry.width||patch.height!=entry.height)
                    throw new InvalidDataException("Invalid face patch: "+entry.key);
                var body=Image(entry.basis) as Texture2D;
                if(body==null||body.width!=media[entry.key].width||body.height!=media[entry.key].height)
                    throw new InvalidDataException("Invalid face body texture: "+entry.key);

                result=new Texture2D(body.width,body.height,TextureFormat.RGBA32,false,false)
                {name=entry.key,filterMode=body.filterMode,wrapMode=body.wrapMode};
                bool copyOnGpu=!forceCpu&&(SystemInfo.copyTextureSupport&CopyTextureSupport.Basic)!=0&&
                    body.graphicsFormat==result.graphicsFormat&&patch.graphicsFormat==result.graphicsFormat;
                if(copyOnGpu)
                {
                    // Copy raw RGBA, including transparent texels. A blend would
                    // leave pixels from the previous face under the new one.
                    patch.Apply(false,true);
                    result.Apply(false,true);
                    Graphics.CopyTexture(body,0,0,result,0,0);
                    Graphics.CopyTexture(patch,0,0,0,0,entry.width,entry.height,result,0,0,entry.x,entry.y);
                }
                else
                {
                    var readableBody=new Texture2D(2,2,TextureFormat.RGBA32,false,false);
                    try
                    {
                        if(!readableBody.LoadImage(GameFiles.ReadAllBytes(VirtualPathFor(entry.basis)),false)||
                            readableBody.width!=body.width||readableBody.height!=body.height)
                            throw new InvalidDataException("Face body could not be decoded: "+entry.basis);
                        result.SetPixels32(readableBody.GetPixels32());
                        result.SetPixels32(entry.x,entry.y,entry.width,entry.height,patch.GetPixels32());
                        result.Apply(false,true);
                    }
                    finally{UnityEngine.Object.Destroy(readableBody);}
                }
                imageTransparency[result]=entry.transparent;
                return result;
            }
            catch
            {
                if(result!=null)UnityEngine.Object.Destroy(result);
                throw;
            }
            finally{UnityEngine.Object.Destroy(patch);}
        }

        internal Texture2D ComposeFaceOnCpuForAudit(string key)
        {
            if(generatedVariants==null)LoadGeneratedVariants();
            var texture=ComposeFace(generatedFaces[key],true);
            imageTransparency.Remove(texture);
            return texture;
        }
    }
}
