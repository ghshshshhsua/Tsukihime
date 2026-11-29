using System;
using UnityEngine;
using UnityEngine.EventSystems;
namespace Moonlit.Unity
{
    public sealed class NativeCgDrag : MonoBehaviour,IBeginDragHandler,IDragHandler,IEndDragHandler
    {
        public RectTransform Image,Space;public Action<Vector2> Pan;public bool Dragged;Vector2 prior;
        public void OnBeginDrag(PointerEventData e){Dragged=true;RectTransformUtility.ScreenPointToLocalPointInRectangle(Space,e.position,e.pressEventCamera,out prior);}
        public void OnDrag(PointerEventData e){if(RectTransformUtility.ScreenPointToLocalPointInRectangle(Space,e.position,e.pressEventCamera,out var point)){Pan?.Invoke(point-prior);prior=point;}}
        public void OnEndDrag(PointerEventData e){}
    }
}
