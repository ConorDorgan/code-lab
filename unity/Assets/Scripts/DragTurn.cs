using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FootRace
{
    /// <summary>A see-through part of the screen that can be dragged sideways.</summary>
    public sealed class DragTurn : MonoBehaviour, IDragHandler
    {
        /// <summary>Given how much of the screen's height it moved.</summary>
        public Action<float> Turned = _ => { };

        public void OnDrag(PointerEventData e) => Turned(e.delta.x / Screen.height);
    }
}
