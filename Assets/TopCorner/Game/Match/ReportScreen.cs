using System;
using TopCorner.Core.Online;
using UnityEngine;
using UIImage = UnityEngine.UI.Image;
using UIText = UnityEngine.UI.Text;

namespace TopCorner.Game
{
    /// <summary>REPORT YOUR RIVAL: pick a reason; it goes to the moderation service. Sits on top of the pause and full-time screens.</summary>
    public sealed class ReportScreen
    {
        readonly RectTransform _root;
        readonly UIText _status;
        readonly Ui.UiButton[] _reasons;
        readonly Ui.UiButton _close;
        bool _sending;

        public ReportScreen(Ui ui, Action<int> onReason, Action onClose)
        {
            _root = Ui.Panel("Report", ui.Root);
            Ui.Stretch(_root);
            UIImage shade = ui.Box("Dim", _root, Palette.WithAlpha(Palette.Shadow, 0.8f), rounded: false);
            Ui.Stretch(shade.rectTransform, -2000f);
            // Swallows taps on the dimmed background, so nothing underneath gets pressed.
            Ui.UiButton blocker = ui.Button("Blocker", _root, "", new Vector2(10f, 10f), Palette.Clear, null);
            Ui.Stretch(blocker.Rect, -2000f);
            blocker.Interactable = false;

            UIText title = ui.Label("Title", _root, "REPORT YOUR RIVAL", 72, Palette.Text);
            Ui.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(1400f, 90f), new Vector2(0f, -50f), new Vector2(0.5f, 1f));
            UIText sub = ui.Label("Sub", _root, "What happened? Reports go to the game's moderators.", 34, Palette.TextDim);
            Ui.Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(1400f, 50f), new Vector2(0f, -150f), new Vector2(0.5f, 1f));

            _reasons = new Ui.UiButton[ReportReasons.Labels.Length];
            for (int i = 0; i < _reasons.Length; i++)
            {
                int index = i;
                Ui.UiButton b = ui.Button("Reason " + i, _root, ReportReasons.Labels[i], new Vector2(560f, 100f), Palette.PanelLight, () => onReason(index), 38, Palette.Text);
                float x = i % 2 == 0 ? -300f : 300f;
                float y = i < 2 ? 60f : -70f;
                Ui.Place(b.Rect, new Vector2(0.5f, 0.5f), new Vector2(560f, 100f), new Vector2(x, y), new Vector2(0.5f, 0.5f));
                _reasons[i] = b;
            }

            _status = ui.Label("Status", _root, "", 36, Palette.Text);
            Ui.Place(_status.rectTransform, new Vector2(0.5f, 0f), new Vector2(1400f, 56f), new Vector2(0f, 170f), new Vector2(0.5f, 0f));
            _close = ui.Button("Close", _root, "CANCEL", new Vector2(320f, 100f), Palette.Accent, onClose, 42);
            Ui.Place(_close.Rect, new Vector2(0.5f, 0f), new Vector2(320f, 100f), new Vector2(0f, 40f), new Vector2(0.5f, 0f));
            Hide();
        }

        public bool Shown => _root.gameObject.activeSelf;

        public void Show()
        {
            _sending = false;
            _status.text = "";
            _close.Label.text = "CANCEL";
            foreach (Ui.UiButton b in _reasons) Ui.SetInteractable(b, true);
            _root.gameObject.SetActive(true);
        }

        public void Hide() => _root.gameObject.SetActive(false);

        public void Sending()
        {
            _sending = true;
            foreach (Ui.UiButton b in _reasons) Ui.SetInteractable(b, false);
            _status.text = "Sending...";
            _status.color = Palette.Text;
        }

        /// <summary>The report went (or didn't). After a sent report the reasons stay off: one report per match.</summary>
        public void Done(bool sent)
        {
            _sending = false;
            _status.text = sent ? "Report sent. Thanks. You can also block them." : "Couldn't send the report. Check your connection and try again.";
            _status.color = sent ? Palette.Good : Palette.Bad;
            if (!sent)
                foreach (Ui.UiButton b in _reasons) Ui.SetInteractable(b, true);
            _close.Label.text = sent ? "DONE" : "CANCEL";
        }

        public bool Busy => _sending;
    }
}
