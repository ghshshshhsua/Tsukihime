using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
namespace Moonlit.Unity
{
    [Serializable] public sealed class NativeUiData {public int format;public string sourceSha256;public string[] messages;public NativeUiDefinition[] controls;public NativeConfigPage[] pages;public NativeUiPoint[] titlePositions;public byte[] defaults;public NativeUiRectangle[] phaseRects,digitRects,voiceRects,voiceFaces,voiceNames;public NativeSystemCursor[] systemCursor;public NativeGallerySprite[] gallerySprites,galleryTexts;public NativeUiRectangle[] galleryMenuRects;public NativeMusicTrack[] musicTracks;public NativeCgEntry[] cgEntries;public float galleryVolume;public NativeEndingEntry[] endingEntries;public NativeMovieEntry[] movieEntries;public NativeFlowGroup[] flowGroups;public NativeTextureMapping[] flowTextures;public NativeUiRectangle[] flowConnectionRects,flowLabelRects,titleFloatRects,titleSparkleRects;}
    [Serializable] public sealed class NativeUiRectangle {public float x,y,width,height;public Rect Rect=>new Rect(x,y,width,height);}
    [Serializable] public sealed class NativeSystemCursor {public float x,y,lightX,lightY;}
    [Serializable] public sealed class NativeUiPoint {public float x,y;}
    [Serializable] public sealed class NativeUiDefinition {public int id,group;public string table;public uint flags;public float x,y,hitX,hitY,hitWidth,hitHeight;public NativeUiState[] states;}
    [Serializable] public sealed class NativeUiState {public NativeUiDraw[] draws;}
    [Serializable] public sealed class NativeUiDraw {public string key;public uint flags,color;public int blend;public float x,y,left,top,width,height;}
    [Serializable] public sealed class NativeConfigPage {public int index,maxScroll;public NativeConfigRow[] rows;}
    [Serializable] public sealed class NativeConfigRow {public int maximum;public NativeConfigOption[] options;}
    [Serializable] public sealed class NativeConfigOption {public int id,kind;public float x,y;}
    [Serializable] public sealed class NativeGallerySprite {public int address,depth;public string key;public float x,y,scaleX,scaleY,rotation,left,top,width,height;}
    [Serializable] public sealed class NativeMusicTrack {public int index,id,text;public int[] credits,aliases;}
    [Serializable] public sealed class NativeCgEntry {public int group,member,thumbnail,left,top,width,height,flags;public string file;}
    [Serializable] public sealed class NativeEndingEntry {public int index,scene,node,message;}
    [Serializable] public sealed class NativeMovieEntry {public int index,movie;}
    [Serializable] public sealed class NativeTextureMapping {public int id;public string key;}
    [Serializable] public sealed class NativeFlowGroup {public int index,phase;public NativeFlowNode[] nodes;}
    [Serializable] public sealed class NativeFlowNode {public int[] values;}
    public sealed class NativeUiCatalog
    {
        public readonly NativeUiData Data;readonly Dictionary<int,NativeUiDefinition> controls;
        public NativeUiCatalog(string root){Data=JsonUtility.FromJson<NativeUiData>(GameFiles.ReadAllText(Path.Combine(root,"native-ui.json")));if(Data.format!=1)throw new InvalidDataException("Unsupported native UI table");controls=Data.controls.ToDictionary(c=>c.id);}
        public NativeUiDefinition Control(int id)=>controls[id];
    }
}
