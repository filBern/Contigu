using UnityEngine;
using UnityEngine.UI;
using Contigu.Core;

namespace Contigu.Presentation
{
    /// <summary>
    /// A small card in the top-right corner of the garden during a round: what is shaping this round (the pact or event the player took, its effects, and the
    /// boosts picked up since), one short line each. Hidden when nothing is.
    /// </summary>
    public sealed class ActiveEffectsView : MonoBehaviour
    {
        private const float Width = 300f;
        private RectTransform _root;
        private Text _title;
        private Text _body;

        public void Build(Transform parent)
        {
            var card = UIFactory.CreateSlicedImage(parent, "ActiveEffects", UISprites.CardBackground);
            card.color = new Color(1f, 0.96f, 0.88f, 1f);
            card.raycastTarget = false;
            _root = card.rectTransform;
            _root.anchorMin = _root.anchorMax = new Vector2(1f, 1f);
            _root.pivot = new Vector2(1f, 1f);
            _root.anchoredPosition = new Vector2(-14f, -10f);
            _root.sizeDelta = new Vector2(Width, 110f);
            UIFactory.AddDropShadow(card, 3f);
            _title = UIFactory.CreateText(_root, "Title", "", 20, UITheme.TextPrimary, TextAnchor.UpperLeft);
            _title.raycastTarget = false;
            _title.rectTransform.anchorMin = new Vector2(0f, 1f);
            _title.rectTransform.anchorMax = new Vector2(1f, 1f);
            _title.rectTransform.pivot = new Vector2(0.5f, 1f);
            _title.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            _title.rectTransform.sizeDelta = new Vector2(-24f, 28f);
            _body = UIFactory.CreateText(_root, "Body", "", 15, UITheme.TextPrimary, TextAnchor.UpperLeft);
            _body.raycastTarget = false;
            _body.horizontalOverflow = HorizontalWrapMode.Wrap;
            _body.rectTransform.anchorMin = new Vector2(0f, 1f);
            _body.rectTransform.anchorMax = new Vector2(1f, 1f);
            _body.rectTransform.pivot = new Vector2(0.5f, 1f);
            _body.rectTransform.anchoredPosition = new Vector2(0f, -36f);
            _body.rectTransform.sizeDelta = new Vector2(-24f, 70f);
            _root.gameObject.SetActive(false);
        }

        /// <summary>Shows the lines of <paramref name="run"/>'s current round, or hides the card when there are none.</summary>
        public void Refresh(RunManager run)
        {
            if (_root == null) { return; }
            var lines = run != null ? run.ActiveEffectLines : null;
            if (lines == null || lines.Count == 0)
            {
                _root.gameObject.SetActive(false);
                return;
            }
            _title.text = lines[0];
            var rest = new System.Text.StringBuilder();
            for (int i = 1; i < lines.Count; i++)
            {
                if (i > 1) { rest.Append('\n'); }
                rest.Append(lines[i]);
            }
            _body.text = rest.ToString();
            _root.sizeDelta = new Vector2(Width, 44f + Mathf.Max(0, lines.Count - 1) * 22f);
            _root.gameObject.SetActive(true);
        }
    }
}
