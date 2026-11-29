using System;
using System.IO;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class CgTextureSpaceGolden {public CgTextureSpaceRow[] rows;}
  [Serializable] sealed class CgTextureSpaceRow {public string key;public int sourceWidth,sourceHeight;}
  [Serializable] sealed class CgGeometryGolden {public CgGeometryRow[] rows;}
  [Serializable] sealed class CgGeometryRow {public int width,height;public float minimum,maximum,initial;public CgPanRow[] samples;}
  [Serializable] sealed class CgPanRow {public float scale,dx,dy,x,y;}
  void AuditNativeCgGeometry()
  {
   var textureGolden=JsonUtility.FromJson<CgTextureSpaceGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-cg-texture-space-reference-20261024.json")));
   foreach(var row in textureGolden.rows){var space=new NativeCgTextureSpace(resources.Info(row.key));UiCheck("CG texture coordinate dimensions match original loader "+row.key,space.Width==row.sourceWidth&&space.Height==row.sourceHeight);}
   var golden=JsonUtility.FromJson<CgGeometryGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-cg-geometry-reference-20261024.json")));
   foreach(var row in golden.rows)
   {
    var g=new NativeCgGeometry();g.Image(1,row.width,row.height);
    UiCheck("Original CG scale bounds "+row.width+"x"+row.height,Math.Abs(g.Minimum-row.minimum)<.00001&&Math.Abs(g.Maximum-row.maximum)<.00001&&Math.Abs(g.Scale-row.initial)<.00001);
    foreach(var s in row.samples){g.Reset();g.Zoom(s.scale);g.Pan(s.dx,s.dy);UiCheck("Original CG pan "+row.width+"x"+row.height+" "+s.scale+" "+s.dx+","+s.dy,Math.Abs(g.X-s.x)<.001&&Math.Abs(g.Y-s.y)<.001);}
   }
   var retained=new NativeCgGeometry();retained.Image(1,3840,2160);retained.Zoom(1);retained.Pan(100,50);retained.Image(1,3840,2160);
   UiCheck("CG same group and dimensions retain transform",retained.Scale==1&&retained.X==1060&&retained.Y==590);
   retained.Image(2,3840,2160);UiCheck("CG new group resets source fit and center",retained.Scale==.5f&&retained.X==960&&retained.Y==540);
  }
 }
}
