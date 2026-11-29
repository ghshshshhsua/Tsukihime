using System;
using System.Collections;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  IEnumerator ActualCompositionRegression(Action<string,bool,string> check)
  {
   string folder=Path.Combine(SmokeRoot,"actual-composition");if(!Directory.Exists(folder))yield break;
   var points=(from y in Enumerable.Range(0,27) from x in Enumerable.Range(0,48) select new Vector2Int(x*40+20,y*40+20)).ToArray();
   foreach(string file in Directory.GetFiles(folder,"actual-1021-*.json").OrderBy(p=>p))
   {
    var state=JsonUtility.FromJson<RuntimeState>(File.ReadAllText(file));var expected=JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(state));
    foreach(var layer in expected.visibleLayers)if(layer.alpha==0&&(layer.scaleX==0||layer.scaleY==0||layer.uniformScale==0)){layer.nativeCapture=null;layer.scaleX=layer.scaleY=layer.uniformScale=1;}
    stage.BeginTransition(expected,0);var reference=stage.CompositePixels(points);int referenceGroups=stage.CompositionRt.ActiveGroupCount;
    stage.BeginTransition(state,0);var actual=stage.CompositePixels(points);float error=0;
    for(int i=0;i<points.Length;i++)error=Mathf.Max(error,Mathf.Abs(reference[i].r-actual[i].r),Mathf.Abs(reference[i].g-actual[i].g),Mathf.Abs(reference[i].b-actual[i].b));
    check("actual collapsed group "+Path.GetFileNameWithoutExtension(file),referenceGroups>0&&stage.CompositionRt.ActiveGroupCount==referenceGroups&&error<=1.1f/255,"groups="+stage.CompositionRt.ActiveGroupCount+" equivalent="+referenceGroups+" pixels="+points.Length+" maxRgb="+error);
    stage.SaveComposite(Path.Combine(SmokeRoot,Path.GetFileNameWithoutExtension(file)+".png"));yield return null;
   }
  }
 }
}
