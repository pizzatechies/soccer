using TopCorner.Core.Match;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UIImage = UnityEngine.UI.Image;
using UIText = UnityEngine.UI.Text;

namespace TopCorner.Game
{
    /// <summary>
    /// The match controls. A floating stick appears wherever a thumb lands on the left half; four
    /// buttons on the right change with the moment: SHOOT, PASS, THROUGH and SPRINT with the ball,
    /// TACKLE, PRESS, SWITCH and SPRINT without it. Every finger is tracked on its own, so you can
    /// run and shoot at once. Keyboard and gamepad work too.
    /// </summary>
    public sealed class MatchControls
    {
        const int NoTouch = int.MinValue;
        const int MouseId = -2;
        const float StickRadius = 110f;
        const float DeadZone = 0.12f;
        static readonly Vector2 StickHome = new Vector2(260f, 250f);

        sealed class Btn
        {
            public RectTransform Rect;
            public UIImage Image;
            public UIText Label;
            public float Radius;
            public int Touch = NoTouch;
            public bool Held, WasHeld;
        }

        readonly Ui _ui;
        readonly RectTransform _root;
        readonly RectTransform _stickBase, _knob;
        readonly UIImage _baseImg, _knobImg, _charge;
        readonly Btn[] _btns = new Btn[4];
        readonly int[] _live = new int[16];
        int _liveCount;
        readonly bool[] _slot = new bool[4];

        int _stickTouch = NoTouch;
        Vector2 _stickOrigin;
        Vector2 _stick;
        bool _attack = true;

        // Taps wait here until a simulation step has seen them.
        bool _pass, _through, _tackle, _switch;

        public bool Attack => _attack;

        public MatchControls(Ui ui)
        {
            _ui = ui;
            _root = Ui.Panel("Match controls", ui.Root);
            Ui.Stretch(_root);

            _baseImg = ui.Circle("Stick", _root, Palette.WithAlpha(Palette.Panel, 0.5f), StickRadius * 2.4f);
            _stickBase = _baseImg.rectTransform;
            Ui.Place(_stickBase, new Vector2(0f, 0f), new Vector2(StickRadius * 2.4f, StickRadius * 2.4f), StickHome, new Vector2(0.5f, 0.5f));
            _knobImg = ui.Circle("Knob", _stickBase, Palette.WithAlpha(Palette.Text, 0.8f), 118f);
            _knob = _knobImg.rectTransform;
            Ui.Place(_knob, new Vector2(0.5f, 0.5f), new Vector2(118f, 118f), Vector2.zero, new Vector2(0.5f, 0.5f));

            _charge = ui.Circle("Charge", _root, Palette.Fire, 262f);
            _charge.type = UIImage.Type.Filled;
            _charge.fillMethod = UIImage.FillMethod.Radial360;
            _charge.fillOrigin = (int)UIImage.Origin360.Top;
            _charge.fillAmount = 0f;
            Ui.Place(_charge.rectTransform, new Vector2(1f, 0f), new Vector2(262f, 262f), new Vector2(-190f, 205f), new Vector2(0.5f, 0.5f));

            _btns[0] = MakeButton("A", new Vector2(-190f, 205f), 220f);
            _btns[1] = MakeButton("B", new Vector2(-430f, 135f), 160f);
            _btns[2] = MakeButton("C", new Vector2(-170f, 445f), 160f);
            _btns[3] = MakeButton("D", new Vector2(-405f, 345f), 140f);
            SetMode(true, true);
        }

        Btn MakeButton(string name, Vector2 offset, float diameter)
        {
            UIImage img = _ui.Circle("Button " + name, _root, Palette.PanelLight, diameter);
            Ui.Place(img.rectTransform, new Vector2(1f, 0f), new Vector2(diameter, diameter), offset, new Vector2(0.5f, 0.5f));
            UIText label = _ui.Label("Label", img.rectTransform, "", diameter > 200f ? 44 : 32, Palette.Text, TextAnchor.MiddleCenter, shadow: false);
            Ui.Stretch(label.rectTransform);
            return new Btn { Rect = img.rectTransform, Image = img, Label = label, Radius = diameter * 0.5f };
        }

        public void SetVisible(bool on)
        {
            if (_root.gameObject.activeSelf == on) return;
            _root.gameObject.SetActive(on);
            Release();
        }

        /// <summary>Drops every finger and key, for pauses and screen changes.</summary>
        public void Release()
        {
            _stickTouch = NoTouch;
            _stick = Vector2.zero;
            foreach (Btn b in _btns)
            {
                b.Touch = NoTouch;
                b.Held = b.WasHeld = false;
            }
            ClearEdges();
            _charge.fillAmount = 0f;
        }

        public void ClearEdges()
        {
            _pass = _through = _tackle = _switch = false;
        }

        void SetMode(bool attack, bool force = false)
        {
            if (attack == _attack && !force) return;
            _attack = attack;
            string[] labels = attack ? new[] { "SHOOT", "PASS", "THROUGH", "SPRINT" } : new[] { "TACKLE", "PRESS", "SWITCH", "SPRINT" };
            for (int i = 0; i < 4; i++)
            {
                _btns[i].Label.text = labels[i];
                Color c = i == 0 ? (attack ? Palette.Accent : Palette.Bad) : Palette.PanelLight;
                _btns[i].Image.color = c;
                _btns[i].Label.color = i == 0 ? Palette.TextDark : Palette.Text;
            }
        }

        /// <summary>Reads fingers, keys and pads for this frame. Call once per frame while playing.</summary>
        public void Update(MatchSim sim, int team = 0)
        {
            SetMode(sim.HasBall(team) || sim.TakingRestart(team));
            foreach (Btn b in _btns)
            {
                b.WasHeld = b.Held;
                b.Held = false;
            }

            PollPointers();

            Vector2 keys = Vector2.zero;
            bool[] slot = _slot;
            System.Array.Clear(slot, 0, 4);
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) keys.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) keys.x += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) keys.y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) keys.y += 1f;
                slot[0] |= kb.kKey.isPressed;
                slot[1] |= _attack ? kb.jKey.isPressed : kb.eKey.isPressed;
                slot[2] |= _attack ? kb.lKey.isPressed : kb.spaceKey.isPressed;
                slot[3] |= kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                if (kb.spaceKey.wasPressedThisFrame) _switch = true;
            }
            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 ls = pad.leftStick.ReadValue();
                if (ls.sqrMagnitude > keys.sqrMagnitude) keys = ls;
                slot[0] |= pad.buttonEast.isPressed;
                slot[1] |= pad.buttonSouth.isPressed;
                slot[2] |= _attack ? pad.buttonNorth.isPressed : pad.buttonWest.isPressed;
                slot[3] |= pad.rightTrigger.isPressed || pad.rightShoulder.isPressed;
                if (pad.buttonWest.wasPressedThisFrame) _switch = true;
            }
            for (int i = 0; i < 4; i++) _btns[i].Held |= slot[i];
            if (_stickTouch == NoTouch && keys.sqrMagnitude > 0.01f) _stick = Vector2.ClampMagnitude(keys, 1f);
            else if (_stickTouch == NoTouch) _stick = Vector2.zero;

            // Taps on press; holds read in Input().
            if (Pressed(0) && !_attack) _tackle = true;
            if (Pressed(1) && _attack) _pass = true;
            if (Pressed(2))
            {
                if (_attack) _through = true;
                else _switch = true;
            }

            DrawControls(sim, team);
        }

        bool Pressed(int i) => _btns[i].Held && !_btns[i].WasHeld;

        void PollPointers()
        {
            _liveCount = 0;
            Touchscreen ts = Touchscreen.current;
            if (ts != null)
            {
                foreach (TouchControl t in ts.touches)
                {
                    if (!t.press.isPressed) continue;
                    int id = t.touchId.ReadValue();
                    Track(id, t.position.ReadValue(), t.press.wasPressedThisFrame);
                }
            }
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.isPressed)
                Track(MouseId, mouse.position.ReadValue(), mouse.leftButton.wasPressedThisFrame);

            // Fingers that lifted let go of what they held.
            if (_stickTouch != NoTouch && !IsLive(_stickTouch))
            {
                _stickTouch = NoTouch;
                _stick = Vector2.zero;
            }
            foreach (Btn b in _btns)
            {
                if (b.Touch == NoTouch) continue;
                if (IsLive(b.Touch)) b.Held = true;
                else b.Touch = NoTouch;
            }
        }

        void Track(int id, Vector2 screen, bool began)
        {
            if (_liveCount < _live.Length) _live[_liveCount++] = id;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, null, out Vector2 local);
            if (began)
            {
                if (_ui.IsOverButton(screen)) return;
                foreach (Btn b in _btns)
                {
                    Vector2 c = b.Rect.localPosition;
                    if ((local - c).sqrMagnitude <= (b.Radius * 1.15f) * (b.Radius * 1.15f))
                    {
                        b.Touch = id;
                        return;
                    }
                }
                Rect r = _root.rect;
                if (_stickTouch == NoTouch && local.x < r.center.x && local.y < r.yMax - 180f)
                {
                    _stickTouch = id;
                    _stickOrigin = local;
                }
                return;
            }
            if (id == _stickTouch)
            {
                Vector2 d = (local - _stickOrigin) / StickRadius;
                if (d.magnitude > 1f)
                {
                    // Let the stick follow a thumb that drifts too far.
                    _stickOrigin += (local - _stickOrigin) - d.normalized * StickRadius;
                    d = d.normalized;
                }
                _stick = d.magnitude < DeadZone ? Vector2.zero : d;
            }
        }

        bool IsLive(int id)
        {
            for (int i = 0; i < _liveCount; i++)
                if (_live[i] == id) return true;
            return false;
        }

        void DrawControls(MatchSim sim, int team)
        {
            Rect r = _root.rect;
            if (_stickTouch != NoTouch)
            {
                _stickBase.anchoredPosition = _stickOrigin - new Vector2(r.xMin, r.yMin);
                _baseImg.color = Palette.WithAlpha(Palette.Panel, 0.6f);
            }
            else
            {
                _stickBase.anchoredPosition = StickHome;
                _baseImg.color = Palette.WithAlpha(Palette.Panel, 0.32f);
            }
            _knob.anchoredPosition = _stick * StickRadius;

            foreach (Btn b in _btns)
            {
                float s = b.Held ? 0.9f : 1f;
                b.Rect.localScale = new Vector3(s, s, 1f);
            }
            _charge.fillAmount = _attack ? sim.ShootChargeOf(team) : 0f;
        }

        /// <summary>This frame's input for the simulation. The stick turns into a ground direction through the camera.</summary>
        public MatchInput Input(Camera cam)
        {
            Vector3 f = cam != null ? cam.transform.forward : Vector3.forward;
            f.y = 0f;
            if (f.sqrMagnitude < 1e-3f && cam != null) f = new Vector3(cam.transform.up.x, 0f, cam.transform.up.z);
            f = f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
            var right = new Vector3(f.z, 0f, -f.x);
            Vector3 move = right * _stick.x + f * _stick.y;

            return new MatchInput
            {
                Move = move.ToNumerics(),
                Sprint = _btns[3].Held,
                Pass = _pass,
                Through = _through,
                Tackle = _tackle,
                Switch = _switch,
                ShootHeld = _attack && _btns[0].Held,
                PressHeld = !_attack && _btns[1].Held,
            };
        }
    }
}
