using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Landlord.UI
{
    /// <summary>
    /// Builds grey placeholder UI from code (MVP rule: no art until the loop is fun, 01 §0).
    /// Replaced by prefabs and the art skin in Alpha.
    /// </summary>
    public static class UiFactory
    {
        public static readonly Color Background = new Color(0.13f, 0.14f, 0.16f);
        public static readonly Color Panel = new Color(0.20f, 0.21f, 0.24f);
        public static readonly Color Card = new Color(0.25f, 0.26f, 0.30f);
        public static readonly Color ButtonColor = new Color(0.33f, 0.35f, 0.40f);
        public static readonly Color Accent = new Color(0.95f, 0.75f, 0.25f);
        public static readonly Color Door = new Color(0.45f, 0.30f, 0.18f);
        public static readonly Color TextMain = new Color(0.95f, 0.95f, 0.95f);
        public static readonly Color TextDim = new Color(0.70f, 0.72f, 0.76f);
        public static readonly Color Good = new Color(0.45f, 0.85f, 0.45f);
        public static readonly Color Bad = new Color(0.95f, 0.45f, 0.40f);

        private static Sprite _white;

        /// <summary>1x1 white sprite: Image.Type.Filled does nothing without a sprite.</summary>
        public static Sprite WhiteSprite
        {
            get
            {
                if (_white == null)
                {
                    var tex = Texture2D.whiteTexture;
                    _white = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                    _white.name = "White";
                }
                return _white;
            }
        }

        /// <summary>Horizontal fill bar inside <paramref name="parent"/>; drive it with fillAmount 0..1.</summary>
        public static Image FillBar(string name, Transform parent, Color color)
        {
            var fill = Image(name, parent, color);
            fill.rectTransform.Stretch();
            fill.sprite = WhiteSprite;
            fill.type = UnityEngine.UI.Image.Type.Filled;
            fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            return fill;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Anchors the rect to a parent region given in 0..1 coordinates, with pixel insets.</summary>
        public static RectTransform Place(this RectTransform rt, float xMin, float yMin, float xMax, float yMax,
            float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static RectTransform Stretch(this RectTransform rt, float inset = 0) =>
            rt.Place(0, 0, 1, 1, inset, inset, inset, inset);

        public static Image Image(string name, Transform parent, Color color)
        {
            var img = Rect(name, parent).gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        public static TextMeshProUGUI Text(string name, Transform parent, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center, string text = "")
        {
            var t = Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.text = text;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }

        public static Button Button(string name, Transform parent, Color color, string label, float fontSize,
            Action onClick, out TextMeshProUGUI labelText)
        {
            var img = Image(name, parent, color);
            var button = img.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.disabledColor = new Color(1, 1, 1, 0.35f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(() => onClick());

            labelText = Text("Label", img.transform, fontSize, TextMain, TextAlignmentOptions.Center, label);
            labelText.rectTransform.Stretch(8);
            labelText.textWrappingMode = TextWrappingModes.Normal;
            return button;
        }
    }

    /// <summary>Sets text only when it changes: avoids rebuilding TMP meshes every frame (08 §9).</summary>
    public sealed class CachedLabel
    {
        private readonly TMP_Text _text;
        private string _last;

        public CachedLabel(TMP_Text text) => _text = text;

        public TMP_Text Text => _text;

        public void Set(string value)
        {
            if (value == _last) return;
            _last = value;
            _text.text = value;
        }
    }
}
