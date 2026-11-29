using System.Linq;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed class NativeFlowLabels:MonoBehaviour
    {
        public RectTransform Content;public RectTransform[] Arts;public NativeFlowLayout Layout;
        void LateUpdate()=>Refresh();
        public void Refresh()
        {
            if(Content==null||Layout==null)return;float contentY=Content.anchoredPosition.y,scroll=-(int)contentY;
            foreach(var phase in Layout.labels.Select((v,i)=>new{label=v,index=i}).GroupBy(v=>v.label.phase))
            {
                var entries=phase.ToArray();float? border=Layout.phaseEnds.TryGetValue(phase.Key,out float end)?end:(float?)null;
                float offset=NativeFlowLayout.LabelOffset(scroll,entries[0].label.y,entries[entries.Length-1].label.y,border);
                foreach(var entry in entries)Arts[entry.index].anchoredPosition=new Vector2(entry.label.x,-entry.label.y-offset-contentY);
            }
        }
    }
}
