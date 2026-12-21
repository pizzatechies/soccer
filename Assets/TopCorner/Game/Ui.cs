using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UIImage = UnityEngine.UI.Image;
using UIText = UnityEngine.UI.Text;

namespace TopCorner.Game
{
    /// <summary>
    /// Builds uGUI from code (one overlay canvas scaled from 1080x1920) and runs its buttons.
    /// Buttons are hit-tested here against the Input System pointer, so no EventSystem is needed.
    /// Animation runs on unscaled time, so slow motion never slows the interface.
    /// </summary>
    public sealed class Ui : MonoBehaviour
    {
        public sealed class UiButton
        {
            public RectTransform Rect;
            public UIImage Image;
            public UIText Label;
            public Action OnClick;
            public bool Interactable = true;
            public Color Color;
        }

        readonly List<UiButton> _buttons = new List<UiButton>();
        UiButton _pressed;
        Rect _safe;
        Font _font;

        public Canvas Canvas { get; private set; }
        public RectTransform Root { get; private set; }
        public Font Font => _font;

        public static Ui Create(Transform parent)
        {
            var go = new GameObject("Interface");
            go.transform.SetParent(parent, false);
            Ui ui = go.AddComponent<Ui>();
            ui.Build();
            return ui;
        }

        void Build()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Canvas = gameObject.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = 10;
            var scaler = gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            Root = Panel("Safe area", (RectTransform)transform);
            Stretch(Root);
            ApplySafeArea();
        }

        void ApplySafeArea()
        {
            Rect safe = Screen.safeArea;
            if (safe == _safe || Screen.width <= 0 || Screen.height <= 0) return;
            _safe = safe;
            Root.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            Root.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            Root.offsetMin = Vector2.zero;
            Root.offsetMax = Vector2.zero;
        }

        // ------------------------------------------------------------------ builders

        public static RectTransform Panel(string name, RectTransform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        /// <summary>Places a fixed-size box at an anchor point (0..1 each axis) with an offset.</summary>
        public static void Place(RectTransform rt, Vector2 anchor, Vector2 size, Vector2 offset, Vector2? pivot = null)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot ?? anchor;
            rt.sizeDelta = size;
            rt.anchoredPosition = offset;
        }

        public UIImage Box(string name, RectTransform parent, Color color, bool rounded = true)
        {
            RectTransform rt = Panel(name, parent);
            UIImage img = rt.gameObject.AddComponent<UIImage>();
            img.sprite = rounded ? Tex.RoundedSprite() : null;
            img.type = rounded ? UIImage.Type.Sliced : UIImage.Type.Simple;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public UIImage Circle(string name, RectTransform parent, Color color, float diameter)
        {
            RectTransform rt = Panel(name, parent);
            rt.sizeDelta = new Vector2(diameter, diameter);
            UIImage img = rt.gameObject.AddComponent<UIImage>();
            img.sprite = Tex.CircleSprite();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public UIText Label(string name, RectTransform parent, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter, bool shadow = true)
        {
            RectTransform rt = Panel(name, parent);
            UIText t = rt.gameObject.AddComponent<UIText>();
            t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            if (shadow)
            {
                var s = rt.gameObject.AddComponent<UnityEngine.UI.Shadow>();
                s.effectColor = Palette.Outline;
                s.effectDistance = new Vector2(0f, -Mathf.Max(3f, size * 0.06f));
            }
            return t;
        }

        public UiButton Button(string name, RectTransform parent, string label, Vector2 size, Color color, Action onClick, int fontSize = 52, Color? textColor = null)
        {
            UIImage img = Box(name, parent, color);
            img.rectTransform.sizeDelta = size;
            UIText t = Label("Label", img.rectTransform, label, fontSize, textColor ?? Palette.TextDark, TextAnchor.MiddleCenter, shadow: false);
            Stretch(t.rectTransform);
            var b = new UiButton { Rect = img.rectTransform, Image = img, Label = t, OnClick = onClick, Color = color };
            _buttons.Add(b);
            return b;
        }

        public static void SetInteractable(UiButton b, bool on)
        {
            b.Interactable = on;
            b.Image.color = on ? b.Color : Color.Lerp(b.Color, Palette.Shadow, 0.55f);
        }

        // ------------------------------------------------------------------ input

        public bool IsOverButton(Vector2 screen)
        {
            return HitButton(screen) != null;
        }

        UiButton HitButton(Vector2 screen)
        {
            for (int i = _buttons.Count - 1; i >= 0; i--)
            {
                UiButton b = _buttons[i];
                if (b.Rect == null || !b.Rect.gameObject.activeInHierarchy) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(b.Rect, screen, null)) return b;
            }
            return null;
        }

        void Update()
        {
            ApplySafeArea();
            Pointer p = Pointer.current;
            if (p != null)
            {
                Vector2 pos = p.position.ReadValue();
                if (p.press.wasPressedThisFrame) _pressed = HitButton(pos);
                if (_pressed != null && p.press.wasReleasedThisFrame)
                {
                    UiButton b = _pressed;
                    _pressed = null;
                    if (b.Interactable && HitButton(pos) == b)
                    {
                        Sfx.Play(SfxId.Click, 0.6f);
                        b.OnClick?.Invoke();
                    }
                }
            }

            float k = 1f - Mathf.Exp(-25f * Time.unscaledDeltaTime);
            foreach (UiButton b in _buttons)
            {
                if (b.Rect == null) continue;
                float target = b == _pressed ? 0.92f : 1f;
                float s = Mathf.Lerp(b.Rect.localScale.x, target, k);
                b.Rect.localScale = new Vector3(s, s, 1f);
            }
        }

        /// <summary>A whole number with thousands separators: 12,450.</summary>
        public static string Num(int n)
        {
            return n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
