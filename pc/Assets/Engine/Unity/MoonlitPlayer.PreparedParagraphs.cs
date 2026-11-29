using System;
using System.IO;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  void LoadPreparedParagraphs()
  {
   NativePreparedParagraphs.Clear();
   string path=Path.Combine(Application.streamingAssetsPath,"ChineseMod","packed-paragraphs.json");
   if(!GameFiles.Exists(path))return;
   string hash;using(var algorithm=ResourcePackCryptography.CreateHash(false))hash=BitConverter.ToString(algorithm.ComputeHash(GameFiles.ReadAllBytes(Path.Combine(ContentRoot,"chapter.json")))).Replace("-","").ToLowerInvariant();
   NativePreparedParagraphs.Configure(JsonUtility.FromJson<NativePreparedParagraphs.Data>(GameFiles.ReadAllText(path)),hash);
   Debug.Log("Original formatter translated paragraphs mounted: "+NativePreparedParagraphs.Count);
  }
 }
}
