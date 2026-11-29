using System;
using System.Collections;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        NativeCgTransition nativeCgTransition;
        Coroutine nativeCgTransitionRoutine;
        RenderTexture nativeCgPreviousScreen;
        RawImage nativeCgTransitionImage;
        Material nativeCgTransitionMaterial;
        bool CgTransitionActive=>nativeCgTransition!=null;
        void BeginNativeCgEnter(Action showImmediately)=>BeginNativeCgTransition(NativeCgTransitionKind.Enter,0,showImmediately);
        void BeginNativeCgChange(int direction,Action showImmediately)=>BeginNativeCgTransition(NativeCgTransitionKind.Change,direction,showImmediately);
        void BeginNativeCgExit(Action closeImmediately)=>BeginNativeCgTransition(NativeCgTransitionKind.Exit,0,closeImmediately);
        void BeginNativeCgTransition(NativeCgTransitionKind kind,int direction,Action change)
        {
            if(CgTransitionActive)return;
            // Load before taking the snapshot, so disk decoding cannot consume transition time.
            var rule=kind==NativeCgTransitionKind.Change?resources.TransitionMask(direction>0?27:26):null;
            if(kind!=NativeCgTransitionKind.Change)
            {
                var snapshot=CaptureNativeCgScreen();
                // The exit callback destroys the viewer and restores its selected grid.
                // Run before installing ownership so its forced Cancel cannot destroy this snapshot.
                try{change();}catch{RenderTexture.ReleaseTemporary(snapshot);throw;}
                nativeCgPreviousScreen=snapshot;
            }
            nativeCgTransition=new NativeCgTransition(kind,direction);
            if(nativeCgPreviousScreen!=null)CreateNativeCgTransitionImage(rule);
            nativeCgTransitionRoutine=StartCoroutine(RunNativeCgTransition(change,rule));
        }
        IEnumerator RunNativeCgTransition(Action change,Texture rule)
        {
            while(nativeCgTransition!=null&&!nativeCgTransition.Finished)
            {
                yield return null;
                nativeCgTransition.Tick(Time.unscaledDeltaTime);
                if(nativeCgTransition.CaptureNow){nativeCgPreviousScreen=CaptureNativeCgScreen();CreateNativeCgTransitionImage(rule);}
                if(nativeCgTransition.ChangeNow){change();nativeCgTransitionImage.transform.SetAsLastSibling();}
                ApplyNativeCgTransition();
            }
            nativeCgTransitionRoutine=null;CancelNativeCgTransition();
        }
        void CreateNativeCgTransitionImage(Texture rule)
        {
            nativeCgTransitionImage=Rect("Original CG transition",screen,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080)).gameObject.AddComponent<RawImage>();
            nativeCgTransitionImage.texture=nativeCgPreviousScreen;nativeCgTransitionImage.raycastTarget=true;
            nativeCgTransitionMaterial=new Material(Shader.Find("Moonlit/NativeCgTransition"));
            nativeCgTransitionMaterial.SetTexture("_Rule",rule??Texture2D.whiteTexture);
            nativeCgTransitionMaterial.SetFloat("_Masked",rule!=null?1:0);nativeCgTransitionMaterial.SetFloat("_Softness",NativeCgTransition.Softness(Screen.width));
            nativeCgTransitionImage.material=nativeCgTransitionMaterial;ApplyNativeCgTransition();
        }
        void ApplyNativeCgTransition(){if(nativeCgTransitionMaterial!=null)nativeCgTransitionMaterial.SetFloat("_Progress",nativeCgTransition.ShaderProgress);}
        void CancelNativeCgTransition()
        {
            if(nativeCgTransitionRoutine!=null)StopCoroutine(nativeCgTransitionRoutine);nativeCgTransitionRoutine=null;nativeCgTransition=null;
            if(nativeCgTransitionImage!=null){nativeCgTransitionImage.gameObject.SetActive(false);Destroy(nativeCgTransitionImage.gameObject);}nativeCgTransitionImage=null;
            if(nativeCgTransitionMaterial!=null)Destroy(nativeCgTransitionMaterial);nativeCgTransitionMaterial=null;
            if(nativeCgPreviousScreen!=null)RenderTexture.ReleaseTemporary(nativeCgPreviousScreen);nativeCgPreviousScreen=null;
        }
        RenderTexture CaptureNativeCgScreen()
        {
            // Keep capture on the GPU: no ReadPixels, PNG encode, or CPU texture upload.
            var priorMode=canvas.renderMode;var priorCamera=canvas.worldCamera;float priorPlane=canvas.planeDistance;var priorTarget=RenderTexture.active;
            var target=RenderTexture.GetTemporary(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32);target.filterMode=FilterMode.Bilinear;target.wrapMode=TextureWrapMode.Clamp;
            var cameraObject=new GameObject("CG transition capture camera");var camera=cameraObject.AddComponent<Camera>();
            try
            {
                camera.enabled=false;camera.orthographic=true;camera.orthographicSize=540;camera.nearClipPlane=.1f;camera.farClipPlane=100;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;camera.targetTexture=target;
                canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;Canvas.ForceUpdateCanvases();camera.Render();return target;
            }
            catch{RenderTexture.ReleaseTemporary(target);throw;}
            finally{RenderTexture.active=priorTarget;canvas.renderMode=priorMode;canvas.worldCamera=priorCamera;canvas.planeDistance=priorPlane;Canvas.ForceUpdateCanvases();camera.targetTexture=null;Destroy(cameraObject);}
        }
    }
}
