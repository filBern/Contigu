using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Contigu.Presentation
{
    /// <summary>
    /// A card the finger drags to the left or to the right, like the cards of Reign: it follows the finger (with a slight tilt), the side it leans to is
    /// reported while it moves, and past the threshold it flies off and commits that side; short of it, it springs back. One finger, no hover. A side that
    /// cannot be taken makes the card spring back and reports the refusal. Decorative motion (tilt, fling, spring) is skipped with "reduced motion".
    /// </summary>
    public sealed class SwipeCard : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        /// <summary>-1 for the left side, +1 for the right side, once the card has been let go past the threshold (or <see cref="Commit"/> was called).</summary>
        public Action<int> Committed;
        /// <summary>Whether a side can be taken (null: always).</summary>
        public Func<int, bool> CanCommit;
        /// <summary>How far the card leans: -1 (fully left) to +1 (fully right); 0 at rest.</summary>
        public Action<float> Progress;
        /// <summary>A side was asked for but cannot be taken.</summary>
        public Action<int> Refused;
        /// <summary>Distance (canvas units) past which a release commits.</summary>
        public float Threshold = 150f;
        public bool Interactable = true;

        private RectTransform _rect;
        private RectTransform _parent;
        private float _y;
        private float _grab;
        private bool _dragging;
        private Coroutine _anim;

        private void Awake()
        {
            _rect = (RectTransform)transform;
            _parent = _rect.parent as RectTransform;
            _y = _rect.anchoredPosition.y;
        }

        private float LocalX(PointerEventData e)
        {
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_parent, e.position, e.pressEventCamera, out local);
            return local.x;
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (!Interactable || _parent == null) { return; }
            StopAnim();
            _dragging = true;
            _grab = LocalX(e) - _rect.anchoredPosition.x;
        }

        public void OnDrag(PointerEventData e)
        {
            if (!_dragging) { return; }
            Place(Mathf.Clamp(LocalX(e) - _grab, -Threshold * 2.2f, Threshold * 2.2f));
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!_dragging) { return; }
            _dragging = false;
            float x = _rect.anchoredPosition.x;
            if (Mathf.Abs(x) >= Threshold) { Commit(x > 0f ? 1 : -1); } else { SpringBack(); }
        }

        /// <summary>Takes a side (a tap on its panel does the same as a swipe): the card flies off that way, then <see cref="Committed"/> runs.</summary>
        public void Commit(int side)
        {
            if (!Interactable) { return; }
            if (CanCommit != null && !CanCommit(side))
            {
                if (Refused != null) { Refused(side); }
                SpringBack();
                return;
            }
            Interactable = false;
            StopAnim();
            if (MotionSettings.Reduced)
            {
                Place(side * Threshold);
                if (Committed != null) { Committed(side); }
                return;
            }
            _anim = StartCoroutine(Fling(side));
        }

        /// <summary>Back to the middle, ready for the next card.</summary>
        public void ResetCard()
        {
            StopAnim();
            _dragging = false;
            Interactable = true;
            Place(0f);
        }

        private void Place(float x)
        {
            if (_rect == null) { return; }
            _rect.anchoredPosition = new Vector2(x, _y);
            _rect.localRotation = MotionSettings.Reduced ? Quaternion.identity : Quaternion.Euler(0f, 0f, -x * 0.035f);
            if (Progress != null) { Progress(Mathf.Clamp(x / Threshold, -1f, 1f)); }
        }

        private void StopAnim()
        {
            if (_anim != null) { StopCoroutine(_anim); _anim = null; }
        }

        private void SpringBack()
        {
            StopAnim();
            if (MotionSettings.Reduced || !isActiveAndEnabled) { Place(0f); return; }
            _anim = StartCoroutine(Spring());
        }

        private IEnumerator Spring()
        {
            float from = _rect.anchoredPosition.x;
            for (float t = 0f; t < 0.16f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.16f;
                Place(Mathf.Lerp(from, 0f, 1f - (1f - k) * (1f - k)));
                yield return null;
            }
            Place(0f);
            _anim = null;
        }

        private IEnumerator Fling(int side)
        {
            float from = _rect.anchoredPosition.x, to = side * Threshold * 3.2f;
            for (float t = 0f; t < 0.2f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.2f;
                Place(Mathf.Lerp(from, to, k * k));
                yield return null;
            }
            Place(to);
            _anim = null;
            if (Committed != null) { Committed(side); }
        }
    }
}
