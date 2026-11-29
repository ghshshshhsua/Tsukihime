using System;
using UnityEngine;
using UnityEngine.EventSystems;
namespace Moonlit.Unity
{
    public sealed class NativeChoicePointer:MonoBehaviour,IPointerEnterHandler,IPointerClickHandler
    {
        public Action Hover,Confirm;
        public void OnPointerEnter(PointerEventData data){Hover?.Invoke();}
        public void OnPointerClick(PointerEventData data){if(data.button==PointerEventData.InputButton.Left)Confirm?.Invoke();}
    }
}
