using System;
using System.Collections.Generic;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class ResourceStore
 {
  readonly HashSet<string> nativePreloadedImages=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  public void SyncNativePreloads(RuntimeState state)
  {
   // Unity keeps the source texture shared; the existing per-draw shader owns
   // filter/color variants instead of storing thirty duplicate baked textures.
   var next=(state.nativePreloads??new List<NativePreloadEntry>()).Select(p=>p.asset).ToHashSet(StringComparer.OrdinalIgnoreCase);
   foreach(string key in next)Image(key);
   // SPRC releases only unused preloaded sources, preserving active layer views.
   var live=state.layers.Concat(state.visibleLayers).Select(l=>l.asset).ToHashSet(StringComparer.OrdinalIgnoreCase);
   foreach(string key in nativePreloadedImages.Where(k=>!next.Contains(k)&&!live.Contains(k)).ToArray())
    if(images.TryGetValue(key,out var texture)){imageTransparency.Remove(texture);DestroyImage(texture);images.Remove(key);imageLru.Remove(key);}
   nativePreloadedImages.Clear();nativePreloadedImages.UnionWith(next);
  }
 }
}
