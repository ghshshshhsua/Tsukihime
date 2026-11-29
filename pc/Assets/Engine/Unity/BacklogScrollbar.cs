using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
 // Long histories still need a handle large enough to grab with a mouse.
 public sealed class BacklogScrollbar : Scrollbar
 {
  void LateUpdate(){size=Mathf.Max(size,.04f);}
 }
}
