using System;
using UnityEngine;

namespace Landlord.UI
{
    /// <summary>
    /// In-game debug strip (S2-11, 08 §8.3): ×10 speed, +cash, +8 h offline, reset, Base64 export/import.
    /// Created only from GameScreen under DEVELOPMENT_BUILD / UNITY_EDITOR — stripped from release builds.
    /// </summary>
    public sealed class DebugPanel
    {
        public const double CashGrant = 1_000_000;
        public const double SkipHours = 8;

        private readonly IDebugControls _debug;
        private readonly GameScreen _screen;
        private readonly GameObject _panel;
        private readonly CachedLabel _status;
        private bool _open = true;

        public DebugPanel(IDebugControls debug, GameScreen screen, Transform canvasRoot)
        {
            _debug = debug;
            _screen = screen;

            var toggle = UiFactory.Button("DebugToggle", canvasRoot, new Color(0.55f, 0.25f, 0.25f), "DBG", 28, ToggleOpen, out _);
            toggle.GetComponent<RectTransform>().Place(1, 1, 1, 1, -110, -60, -16, -16);

            var strip = UiFactory.Image("DebugPanel", canvasRoot, new Color(0.12f, 0.08f, 0.08f, 0.92f));
            _panel = strip.gameObject;
            strip.rectTransform.Place(0, 0, 1, 0, 0, 0, 0, -210);

            _status = new CachedLabel(UiFactory.Text("Status", strip.transform, 26, UiFactory.Bad));
            _status.Text.rectTransform.Place(0, 0.72f, 1, 1, 16, 0, 16, 8);

            AddButton(strip.transform, "Speed", 0, "×10 speed", OnSpeed);
            AddButton(strip.transform, "Cash", 1, "+$1M", OnCash);
            AddButton(strip.transform, "Skip", 2, "+8 h", OnSkip);
            AddButton(strip.transform, "Reset", 3, "Reset save", OnReset);
            AddButton(strip.transform, "Export", 4, "Copy save", OnExport);
            AddButton(strip.transform, "Import", 5, "Paste save", OnImport);

            RefreshStatus();
        }

        public void RefreshStatus()
        {
            if (_panel == null || !_panel.activeSelf) return;
            _status.Set($"DEBUG  speed ×{_debug.SpeedScale:0}  ·  not in release builds");
        }

        private void ToggleOpen()
        {
            _open = !_open;
            _panel.SetActive(_open);
            if (_open) RefreshStatus();
        }

        private static void AddButton(Transform parent, string name, int index, string label, Action onClick)
        {
            const int cols = 6;
            var w = 1f / cols;
            var btn = UiFactory.Button(name, parent, UiFactory.ButtonColor, label, 24, onClick, out _);
            btn.GetComponent<RectTransform>().Place(index * w, 0, (index + 1) * w, 0.72f, 6, 12, 6, 8);
        }

        private void OnSpeed()
        {
            _debug.ToggleSpeed();
            RefreshStatus();
            _screen.Refresh();
        }

        private void OnCash()
        {
            _debug.DebugAddCash(CashGrant);
            _screen.Refresh();
        }

        private void OnSkip()
        {
            _debug.DebugSkipHours(SkipHours);
            _screen.Refresh();
        }

        private void OnReset()
        {
            _debug.ResetProgress();
            RefreshStatus();
            _screen.Refresh();
        }

        private void OnExport()
        {
            GUIUtility.systemCopyBuffer = _debug.DebugExportSave();
            _status.Set("DEBUG  save copied to clipboard");
        }

        private void OnImport()
        {
            if (_debug.DebugImportSave(GUIUtility.systemCopyBuffer, out var error))
            {
                _status.Set("DEBUG  save pasted from clipboard");
                _screen.Refresh();
            }
            else
            {
                _status.Set("DEBUG  import failed: " + error);
            }
        }
    }
}
