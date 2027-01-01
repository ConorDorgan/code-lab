using System;
using FootRace.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FootRace
{
    /// <summary>A course in Match Setup: a card to choose from, or a place in the running order. Drag it between the two.</summary>
    public sealed class CourseRow : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public TMP_Text Label, Place;
        public UnityEngine.UI.RawImage Picture;
        public UnityEngine.UI.Button Move, Try;
        public CanvasGroup Group;

        public string Id { get; private set; }

        public sealed class Actions
        {
            public Action<string> Move, Try;
            public Action<CourseRow, Vector2> Dragged;
            public Action<CourseRow> Dropped;
        }

        private Actions _do;

        /// <summary>place is where it comes in the running order from 1, or 0 when it isn't being played.</summary>
        public void Show(SectionDef course, int place, Texture picture, Actions actions)
        {
            _do = actions;
            name = Id = course.Id;
            Label.text = course.Name;
            if (Place) Place.text = place.ToString();
            Picture.texture = picture;
            Picture.gameObject.SetActive(picture);
            Move.onClick.AddListener(() => _do.Move(Id));
            Try.onClick.AddListener(() => _do.Try(Id));
            gameObject.SetActive(true);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            Group.blocksRaycasts = false; // so the wheel still scrolls the list below
            transform.localRotation = Quaternion.Euler(0, 0, -3);
            MenuButton.Heard("menu_move");
        }

        public void OnDrag(PointerEventData e) => _do.Dragged(this, e.position);
        public void OnEndDrag(PointerEventData e) => _do.Dropped(this);
    }
}
