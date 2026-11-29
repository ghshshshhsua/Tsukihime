using System;
using System.IO;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        void AuditTitleCursorBlend(TitleLifecycleReport report,Action<string,bool> check)
        {
            check("Title cursor preserves original texture and geometry",titleCursor.texture==originalUi.Texture("title/07")&&titleCursor.texture.width==488&&titleCursor.texture.height==256&&titleCursor.rectTransform.anchoredPosition==new Vector2(720,-552)&&titleCursor.rectTransform.sizeDelta==new Vector2(488,256));
            var material=titleCursor.material;check("Title cursor uses original additive fixed blend",material!=null&&material.shader.name=="Moonlit/NativeTitleCursor");
            var priorTexture=titleMovieImage.texture;var priorColor=titleCursor.color;bool priorEnabled=titleCursor.enabled;
            var frozen=RenderTexture.GetTemporary(1920,1080,0,RenderTextureFormat.ARGB32);Texture2D background=null,legacy=null,additive=null;
            try
            {
                titleVideo.Pause();Graphics.Blit(priorTexture,frozen);titleMovieImage.texture=frozen;titleCursor.color=Color.white;
                // All three captures render the production Canvas against one copied,
                // paused movie frame. Neither decoder progress nor particles can drift.
                titleCursor.enabled=false;background=CaptureProductionCanvas();
                titleCursor.enabled=true;titleCursor.material=null;legacy=CaptureProductionCanvas();
                titleCursor.material=material;additive=CaptureProductionCanvas();
                File.WriteAllBytes(Path.Combine(SmokeRoot,"title-cursor-disabled-control.png"),background.EncodeToPNG());File.WriteAllBytes(Path.Combine(SmokeRoot,"title-cursor-legacy-alpha-control.png"),legacy.EncodeToPNG());File.WriteAllBytes(Path.Combine(SmokeRoot,"title-cursor-original-additive.png"),additive.EncodeToPNG());
                var baseline=background.GetPixels32();var old=legacy.GetPixels32();var correct=additive.GetPixels32();
                int left=Mathf.FloorToInt(720f*Screen.width/1920),right=Mathf.CeilToInt(1208f*Screen.width/1920),bottom=Mathf.FloorToInt(272f*Screen.height/1080),top=Mathf.CeilToInt(528f*Screen.height/1080);
                for(int y=bottom;y<top;y++)for(int x=left;x<right;x++)
                {
                    int i=y*Screen.width+x;var b=baseline[i];var o=old[i];var c=correct[i];
                    if(o.r+1<b.r||o.g+1<b.g||o.b+1<b.b)report.cursorLegacyDarkenedPixels++;
                    if(c.r+1<b.r||c.g+1<b.g||c.b+1<b.b)report.cursorAdditiveDarkenedPixels++;
                    if(Math.Abs(c.r-b.r)>1||Math.Abs(c.g-b.g)>1||Math.Abs(c.b-b.b)>1)report.cursorAdditiveChangedPixels++;
                }
                check("Legacy alpha control reproduces cursor background darkening",report.cursorLegacyDarkenedPixels>0);
                check("Original additive cursor does not darken frozen title background",report.cursorAdditiveDarkenedPixels==0&&report.cursorAdditiveChangedPixels>0);
            }
            finally
            {
                titleCursor.material=material;titleCursor.color=priorColor;titleCursor.enabled=priorEnabled;titleMovieImage.texture=priorTexture;
                if(background!=null)Destroy(background);if(legacy!=null)Destroy(legacy);if(additive!=null)Destroy(additive);RenderTexture.ReleaseTemporary(frozen);
            }
        }
    }
}
