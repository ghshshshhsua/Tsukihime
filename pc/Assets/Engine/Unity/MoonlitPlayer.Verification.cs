using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        IEnumerator VerificationGuard(IEnumerator routine)
        {
            var pending=new Stack<IEnumerator>();pending.Push(routine);
            while(pending.Count>0)
            {
                object current=null;bool more=false;Exception failure=null;
                try{more=pending.Peek().MoveNext();if(more)current=pending.Peek().Current;}catch(Exception ex){failure=ex;}
                if(failure!=null){Directory.CreateDirectory(SmokeRoot);File.WriteAllText(Path.Combine(SmokeRoot,"verification-exception.txt"),failure.ToString());Debug.LogException(failure);Application.Quit(1);yield break;}
                if(!more){pending.Pop();continue;}
                if(current is IEnumerator nested){pending.Push(nested);continue;}yield return current;
            }
        }
        Texture2D CaptureProductionCanvas()
        {
            var priorTarget=RenderTexture.active;var priorMode=canvas.renderMode;var priorCamera=canvas.worldCamera;float priorPlane=canvas.planeDistance;
            var target=RenderTexture.GetTemporary(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32);var cameraObject=new GameObject("Verification offscreen UI camera");var camera=cameraObject.AddComponent<Camera>();var capture=new Texture2D(Screen.width,Screen.height,TextureFormat.RGBA32,false);
            try{camera.enabled=false;camera.orthographic=true;camera.orthographicSize=540;camera.nearClipPlane=.1f;camera.farClipPlane=100;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;camera.targetTexture=target;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;capture.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);capture.Apply();return capture;}
            finally{RenderTexture.active=priorTarget;canvas.renderMode=priorMode;canvas.worldCamera=priorCamera;canvas.planeDistance=priorPlane;Canvas.ForceUpdateCanvases();camera.targetTexture=null;RenderTexture.ReleaseTemporary(target);Destroy(cameraObject);}
        }
    }
}
