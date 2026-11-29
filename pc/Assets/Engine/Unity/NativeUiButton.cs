using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    // The hit rectangle is independent of the artwork; both come from 0xadc50 / 0xadca0.
    public sealed class NativeUiButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public int NativeId;public Action Click;public Action<int> Sound;public GameObject[] States;public CanvasGroup Opacity;
        public bool Hovered=>hovered;public bool Marked;public bool Interactable=true;bool hovered,pressed;int shown=-1,previous=-1;float oldAlpha;
        public void Refresh(){int state=!Interactable?4:Marked?(hovered||pressed?3:2):(hovered||pressed?1:0);if(state==shown)return;previous=shown;oldAlpha=(state==1&&shown==0)||(state==3&&shown==2)?1:0;shown=state;for(int i=0;i<States.Length;i++){States[i].SetActive(i==shown||(i==previous&&oldAlpha>0));var group=States[i].GetComponent<CanvasGroup>()??States[i].AddComponent<CanvasGroup>();group.alpha=i==shown?1:oldAlpha;}States[shown].transform.SetAsFirstSibling();if(oldAlpha>0)States[previous].transform.SetAsLastSibling();}
        public void Tick(int frames){if(oldAlpha<=0||previous<0)return;oldAlpha=Mathf.Max(0,oldAlpha-frames*.1f);States[previous].GetComponent<CanvasGroup>().alpha=oldAlpha;if(oldAlpha<=0)States[previous].SetActive(false);}
        public void OnPointerEnter(PointerEventData e){if(Interactable&&Opacity.alpha>=.999f)Sound?.Invoke(0);hovered=true;Refresh();}
        public void OnPointerExit(PointerEventData e){hovered=pressed=false;Refresh();}
        public void OnPointerDown(PointerEventData e){if(e.button==PointerEventData.InputButton.Left){pressed=true;Refresh();}}
        public void OnPointerUp(PointerEventData e){pressed=false;Refresh();}
        public void OnPointerClick(PointerEventData e){if(e.button==PointerEventData.InputButton.Left&&Opacity.alpha>=.999f){Sound?.Invoke(Interactable?1:2);if(Interactable)Click?.Invoke();}}
        void OnDisable(){hovered=pressed=false;shown=previous=-1;oldAlpha=0;}
        void OnEnable(){if(States!=null)Refresh();}
    }
    public sealed class NativeGalleryHover : MonoBehaviour,IPointerEnterHandler,IPointerExitHandler
    {
        public Action Enter,Exit;
        public void OnPointerEnter(PointerEventData e){Enter?.Invoke();}
        public void OnPointerExit(PointerEventData e){Exit?.Invoke();}
    }
    public sealed class NativeUiDrag : MonoBehaviour,IPointerDownHandler,IDragHandler
    {
        public RectTransform Space;public float Start,Range;public Action<float> Changed;
        public void OnPointerDown(PointerEventData e){if(e.button==PointerEventData.InputButton.Left)Apply(e);}
        public void OnDrag(PointerEventData e){if(e.button==PointerEventData.InputButton.Left)Apply(e);}
        void Apply(PointerEventData e){if(RectTransformUtility.ScreenPointToLocalPointInRectangle(Space,e.position,e.pressEventCamera,out var p))Changed?.Invoke(Mathf.Clamp01((p.x-Start)/Range));}
    }
}
