using UnityEngine;
using UnityEngine.EventSystems;

namespace FootRace
{
    /// <summary>Scrolls a list to whatever the keys or a gamepad have selected in it.</summary>
    [RequireComponent(typeof(UnityEngine.UI.ScrollRect))]
    public sealed class KeepInView : MonoBehaviour
    {
        private const float Speed = 14, Edge = 24;

        private UnityEngine.UI.ScrollRect _list;
        private GameObject _last;
        private float _goal;
        private bool _moving;

        private void Awake() => _list = GetComponent<UnityEngine.UI.ScrollRect>();

        private void LateUpdate()
        {
            var now = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            var rows = _list.content;
            if (now != _last)
            {
                _last = now;
                _moving = now && !MenuButton.ByPointer && now.transform.IsChildOf(rows);
                if (_moving)
                {
                    var row = now.transform;
                    while (row.parent != rows) row = row.parent;
                    var r = (RectTransform)row;
                    float top = -(rows.InverseTransformPoint(r.TransformPoint(r.rect.max)).y - rows.rect.yMax) - Edge, bottom = top + r.rect.height + 2 * Edge;
                    float seen = _list.viewport.rect.height, at = rows.anchoredPosition.y;
                    _goal = Mathf.Clamp(top < at ? top : bottom > at + seen ? bottom - seen : at, 0, Mathf.Max(0, rows.rect.height - seen));
                }
            }
            if (!_moving) return;
            var place = rows.anchoredPosition;
            place.y = Mathf.Lerp(place.y, _goal, 1 - Mathf.Exp(-Time.unscaledDeltaTime * Speed));
            rows.anchoredPosition = place;
            _moving = Mathf.Abs(place.y - _goal) > 0.5f;
        }
    }
}
