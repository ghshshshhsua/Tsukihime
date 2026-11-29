using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 [Serializable] sealed class ActualHistoryFrame {public string file,sourceSha256;public int scene,pc;public bool target;public int[] outputs;}
 [Serializable] sealed class ActualHistorySequence {public string name;public ActualHistoryFrame[] frames;}
 [Serializable] sealed class ActualHistorySet {public ActualHistorySequence[] sequences;}
 public sealed partial class MoonlitPlayer
 {
  IEnumerator AuditActualHistorySequences(CropAuditReport report)
  {
   var path=Path.Combine(SmokeRoot,"native-actual-history-sequences.json");if(!File.Exists(path))yield break;
   var data=JsonUtility.FromJson<ActualHistorySet>(File.ReadAllText(path));
   void Check(string name,bool ok,string detail){report.checks.Add(new MotionAuditCheck{name=name,passed=ok,detail=detail});if(!ok)Debug.LogError("ACTUAL HISTORY "+name+" "+detail);}
   foreach(var sequence in data.sequences)
   {
    var parent=new GameObject("Actual history sequence",typeof(RectTransform));var probe=new StageRenderer(parent.GetComponent<RectTransform>(),resources);
    try
    {
     for(int f=0;f<sequence.frames.Length;f++)
     {
      var frame=sequence.frames[f];var bytes=File.ReadAllBytes(Path.Combine(SmokeRoot,frame.file));string hash;
      using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
      string label=sequence.name+" "+frame.scene+":"+frame.pc;
      var state=JsonUtility.FromJson<RuntimeState>(System.Text.Encoding.UTF8.GetString(bytes));
      if(f==0)probe.BeginTransition(state,0);
      else if(!probe.BeginNativeTransition(state))throw new InvalidOperationException("Recorded FADS rejected: "+label);
      // These are consecutive recorded FADS states, not a replay of elapsed
      // story time. Settle only the transition device with the input state
      // frozen so the screenshot exposes the incoming composition.
      if(probe.IsTransitioning)probe.TickDisplayFrames(2,100000);
      probe.Render();yield return new WaitForEndOfFrame();
      Check("actual history input "+label,hash==frame.sourceSha256,"SHA256="+hash);
      if(!frame.target)continue;
      var slots=probe.CompositionRt.Plans.Where(p=>!p.independentOutput).Select(p=>p.lastSlot).ToArray();
      Check("actual history native outputs "+label,probe.CompositionRt.HasTemporalFrame&&slots.SequenceEqual(frame.outputs),"temporal="+probe.CompositionRt.HasTemporalFrame+" outputs="+string.Join(",",slots));
      var points=new[]{new Vector2Int(100,100),new Vector2Int(600,400),new Vector2Int(960,540),new Vector2Int(1400,700),new Vector2Int(1800,1000)};
      var before=probe.CompositePixels(points);probe.Render();var after=probe.CompositePixels(points);report.probes+=points.Length*2;
      float error=0;for(int i=0;i<points.Length;i++)error=Mathf.Max(error,Mathf.Abs(before[i].r-after[i].r),Mathf.Abs(before[i].g-after[i].g),Mathf.Abs(before[i].b-after[i].b));
      Check("actual history idempotent redraw "+label,error<=1.1f/255,"RGB error="+error);
      probe.SaveComposite(Path.Combine(SmokeRoot,"actual-history-"+frame.scene+"-"+frame.pc+".png"));
     }
    }
    finally{probe.Dispose();Destroy(parent);}
   }
  }
 }
}
