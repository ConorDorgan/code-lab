using System;
using FootRace.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FootRace
{
    /// <summary>A course in Match Setup. Drag it between the two lists, or up and down the running order.</summary>
    public sealed class CourseRow : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public TMP_Text Label;
        public UnityEngine.UI.Image Tag;
        public UnityEngine.UI.Button Move, Try;
        public CanvasGroup Group;

        public string Id { get; private set; }

        private Action<CourseRow, Vector2> _dragged;
        private Action<CourseRow> _dropped;

        /// <summary>place is where it comes in the running order from 1, or 0 when it isn't being played.</summary>
        public void Show(SectionDef course, int place, Color tag, Action<string> move, Action<string> tryIt, Action<CourseRow, Vector2> dragged, Action<CourseRow> dropped)
        {
            name = Id = course.Id;
            Label.text = place > 0 ? $"{place}. {course.Name}" : course.Name;
            Tag.color = tag;
            Move.GetComponentInChildren<TMP_Text>().text = place > 0 ? "Remove" : "Add";
            Move.onClick.AddListener(() => move(Id));
            Try.onClick.AddListener(() => tryIt(Id));
            _dragged = dragged;
            _dropped = dropped;
            gameObject.SetActive(true);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            Group.blocksRaycasts = false; // so the wheel still scrolls the list below
            Group.alpha = 0.85f;
        }

        public void OnDrag(PointerEventData e) => _dragged(this, e.position);
        public void OnEndDrag(PointerEventData e) => _dropped(this);
    }
}
