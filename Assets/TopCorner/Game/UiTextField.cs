using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UIText = UnityEngine.UI.Text;

namespace TopCorner.Game
{
    /// <summary>
    /// A one-line text box drawn with the Ui helpers. Tapping it opens the phone's keyboard on touch
    /// devices, or takes typing from the keyboard on desktop. Enter (or the keyboard's Done) keeps the
    /// text; Escape (or Cancel) puts the old text back. Call Update every frame while it is on screen.
    /// </summary>
    public sealed class UiTextField
    {
        static UiTextField _focused;

        readonly Ui.UiButton _box;
        readonly string _placeholder;
        readonly int _maxLength;
        readonly TouchScreenKeyboardType _type;
        string _text = "";
        string _before = "";
        TouchScreenKeyboard _keyboard;
        float _blink;

        /// <summary>Called with the new text when an edit is kept.</summary>
        public Action<string> Committed;

        public RectTransform Rect => _box.Rect;
        public bool Focused => _focused == this;

        public string Text
        {
            get => _text;
            set
            {
                _text = value ?? "";
                Draw();
            }
        }

        public UiTextField(Ui ui, RectTransform parent, string name, Vector2 size, string placeholder, int maxLength, int fontSize = 36, bool url = false)
        {
            _placeholder = placeholder;
            _maxLength = maxLength;
            _type = url ? TouchScreenKeyboardType.URL : TouchScreenKeyboardType.Default;
            _box = ui.Button(name, parent, "", size, Palette.Outline, Focus, fontSize, Palette.Text);
            _box.Label.alignment = TextAnchor.MiddleLeft;
            _box.Label.horizontalOverflow = HorizontalWrapMode.Overflow;
            RectTransform lr = _box.Label.rectTransform;
            lr.offsetMin = new Vector2(24f, 0f);
            lr.offsetMax = new Vector2(-24f, 0f);
            // Clip long text (a web address) on the left side of the box rather than spilling out of it.
            _box.Image.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            Draw();
        }

        public void Focus()
        {
            if (Focused) return;
            _focused?.Commit();
            _focused = this;
            _before = _text;
            _blink = 0f;
            if (TouchScreenKeyboard.isSupported)
            {
                _keyboard = TouchScreenKeyboard.Open(_text, _type, false, false, false, false, _placeholder, _maxLength);
            }
            else if (Keyboard.current != null)
            {
                Keyboard.current.onTextInput += OnChar;
            }
            Draw();
        }

        /// <summary>Keeps what was typed and closes the keyboard.</summary>
        public void Commit()
        {
            if (!Focused) return;
            Close();
            Committed?.Invoke(_text);
        }

        /// <summary>Puts the text back as it was and closes the keyboard.</summary>
        public void Cancel()
        {
            if (!Focused) return;
            _text = _before;
            Close();
        }

        void Close()
        {
            _focused = null;
            if (Keyboard.current != null) Keyboard.current.onTextInput -= OnChar;
            if (_keyboard != null && _keyboard.active) _keyboard.active = false;
            _keyboard = null;
            Draw();
        }

        void OnChar(char ch)
        {
            if (!Focused || char.IsControl(ch)) return;
            if (_text.Length >= _maxLength) return;
            _text += ch;
            Draw();
        }

        public void Update(float udt)
        {
            if (!Focused) return;
            _blink += udt;

            if (_keyboard != null)
            {
                _text = Clip(_keyboard.text);
                switch (_keyboard.status)
                {
                    case TouchScreenKeyboard.Status.Done:
                    case TouchScreenKeyboard.Status.LostFocus:
                        Commit();
                        return;
                    case TouchScreenKeyboard.Status.Canceled:
                        Cancel();
                        return;
                }
            }
            else
            {
                Keyboard k = Keyboard.current;
                if (k != null)
                {
                    if (k.backspaceKey.wasPressedThisFrame && _text.Length > 0) _text = _text.Substring(0, _text.Length - 1);
                    if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) { Commit(); return; }
                    if (k.escapeKey.wasPressedThisFrame) { Cancel(); return; }
                    if ((k.leftCtrlKey.isPressed || k.leftMetaKey.isPressed || k.rightCtrlKey.isPressed) && k.vKey.wasPressedThisFrame)
                        _text = Clip(_text + (GUIUtility.systemCopyBuffer ?? "").Replace("\n", " ").Replace("\r", ""));
                }
            }
            Draw();
        }

        string Clip(string s)
        {
            s ??= "";
            return s.Length > _maxLength ? s.Substring(0, _maxLength) : s;
        }

        void Draw()
        {
            UIText label = _box.Label;
            bool empty = _text.Length == 0;
            if (Focused)
            {
                bool caret = (_blink % 1f) < 0.55f && _keyboard == null;
                label.text = _text + (caret ? "|" : " ");
                label.color = Palette.Text;
                _box.Image.color = Palette.PanelLight;
            }
            else
            {
                label.text = empty ? _placeholder : _text;
                label.color = empty ? Palette.WithAlpha(Palette.TextDim, 0.6f) : Palette.Text;
                _box.Image.color = Palette.Outline;
            }
            // Keep the end of long text in view while typing.
            label.alignment = Focused && label.preferredWidth > _box.Rect.rect.width - 48f ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        }

        /// <summary>Closes whichever field has the keyboard, keeping its text.</summary>
        public static void CommitFocused() => _focused?.Commit();
    }
}
