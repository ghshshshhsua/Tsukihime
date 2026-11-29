using System.Collections.Generic;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class NativeCompositionRtRenderer
    {
        RenderTexture historyStart,historyEnd;
        NativeCompositionPassState historyStartPass=new NativeCompositionPassState(),historyEndPass=new NativeCompositionPassState(),temporalAfter;
        IReadOnlyList<NativeCompositionRtPlan> temporalPlans;
        RuntimeState historyOwner;
        int historyFrame=-1;
        bool historyStartValid,historyEndValid,historyFrameCovered,temporalFrame;
        public bool HasTemporalFrame=>temporalFrame;
        IEnumerable<Group> OrderedGroups()=>Plans.Where(p=>groups.ContainsKey(p.firstSlot)).Select(p=>groups[p.firstSlot]).Where(g=>g.output.gameObject.activeSelf);
        RenderTexture HistoryTarget(string name)
        {
            var rt=new RenderTexture(Width,Height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear){name=name,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};rt.Create();return rt;
        }
        void BeginHistoryFrame(RuntimeState state)
        {
            if(historyFrame==Time.frameCount&&ReferenceEquals(historyOwner,state))return;
            historyFrame=Time.frameCount;historyOwner=state;
            historyStartValid=historyEndValid;historyStartPass=historyEndPass.Copy();
            if(historyStartValid)
            {
                var active=RenderTexture.active;
                try{if(historyStart==null)historyStart=HistoryTarget("Native frame initial G");Graphics.Blit(historyEnd,historyStart);}
                finally{RenderTexture.active=active;}
            }
        }
        void CaptureHistory()
        {
            historyEndValid=false;if(!historyFrameCovered)return;
            var active=OrderedGroups().ToArray();
            var lastWrite=active.LastOrDefault(g=>g.plan.jobs.Any(j=>j.target==NativeCompositionRtTarget.Group));
            if(lastWrite!=null)
            {
                if(historyEnd==null)historyEnd=HistoryTarget("Native frame final G");
                Graphics.Blit(lastWrite.targets[NativeCompositionRtTarget.Group],historyEnd);historyEndValid=true;
            }
            else if(historyStartValid)
            {
                if(historyEnd==null)historyEnd=HistoryTarget("Native frame final G");
                Graphics.Blit(historyStart,historyEnd);historyEndValid=true;
            }
            historyEndPass=historyStartPass.Copy();
            if(temporalFrame)historyEndPass=temporalAfter.Copy();
            else
            {
                var lastGroup=active.LastOrDefault(g=>!g.plan.independentOutput);
                if(lastGroup!=null){var finish=lastGroup.plan.jobs.Last();historyEndPass.deferredAlpha=(int)(finish.color>>24);historyEndPass.deferredShader=finish.shader;historyEndPass.deferredFixed=finish.fixedBlend;}
            }
        }
        // Host resizing changes raster density, not the native 720/1080 target
        // selector. Preserve the logical cache at the new raster dimensions.
        void ResizeHistory()
        {
            void Resize(ref RenderTexture rt){if(rt==null)return;var old=rt;rt=HistoryTarget(old.name);Graphics.Blit(old,rt);old.Release();Object.Destroy(old);}
            var active=RenderTexture.active;
            try{Resize(ref historyStart);Resize(ref historyEnd);}
            finally{RenderTexture.active=active;}
        }
        public void ResetHistory(){historyStartValid=historyEndValid=temporalFrame=false;historyFrame=-1;historyOwner=null;historyStartPass=new NativeCompositionPassState();historyEndPass=new NativeCompositionPassState();}
        void DisposeHistory(){foreach(var rt in new[]{historyStart,historyEnd})if(rt!=null){rt.Release();Object.Destroy(rt);}historyStart=historyEnd=null;}
    }
}
