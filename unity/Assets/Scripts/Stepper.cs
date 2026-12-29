using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FootRace
{
    /// <summary>One choice out of a few, with an arrow on each side. Left and right change it, as does clicking either half.</summary>
    public sealed class Stepper : UnityEngine.UI.Selectable, IPointerClickHandler, ISubmitHandler
    {
        /// <summary>Given -1 or 1.</summary>
        public Action<int> Moved = _ => { };

        public override void OnMove(AxisEventData e)
        {
            if (e.moveDir == MoveDirection.Left) Move(-1);
            else if (e.moveDir == MoveDirection.Right) Move(1);
            else base.OnMove(e);
        }

        public void OnSubmit(BaseEventData e) => Move(1);

        public void OnPointerClick(PointerEventData e)
        {
            var rect = (RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, e.pressEventCamera, out var at);
            Move(at.x < rect.rect.center.x ? -1 : 1);
        }

        private void Move(int way)
        {
            if (!IsInteractable()) return;
            Moved(way);
            MenuButton.Heard("menu_tally");
        }
    }
}
