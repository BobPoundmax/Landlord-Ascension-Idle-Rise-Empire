using System.Text;
using Landlord.Core.Events;
using Landlord.Core.Formatting;
using Landlord.Core.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Landlord.UI
{
    /// <summary>
    /// "Books" overlay (02 §7 / S2-12): income breakdown + last 50 ledger lines. Opened by tapping Cash.
    /// </summary>
    public sealed class AccountingPanel
    {
        private readonly IGameSession _session;
        private readonly Transform _canvasRoot;
        private GameObject _root;
        private CachedLabel _body;

        public AccountingPanel(IGameSession session, Transform canvasRoot)
        {
            _session = session;
            _canvasRoot = canvasRoot;
        }

        public bool IsOpen => _root != null;

        public void Open()
        {
            if (_root != null) Close();

            var dim = UiFactory.Image("Accounting", _canvasRoot, new Color(0, 0, 0, 0.75f));
            dim.rectTransform.Stretch();
            dim.raycastTarget = true;
            _root = dim.gameObject;

            var panel = UiFactory.Image("Panel", dim.transform, UiFactory.Panel).rectTransform;
            panel.Place(0.5f, 0.5f, 0.5f, 0.5f, -480, -700, -480, -700);

            var title = UiFactory.Text("Title", panel, 48, UiFactory.Accent, TextAlignmentOptions.Center, "Books");
            title.rectTransform.Place(0, 1, 1, 1, 24, -90, 24, 24);

            _body = new CachedLabel(UiFactory.Text("Body", panel, 30, UiFactory.TextMain, TextAlignmentOptions.TopLeft));
            _body.Text.rectTransform.Place(0, 0, 1, 1, 36, 160, 36, 110);
            _body.Text.textWrappingMode = TextWrappingModes.Normal;
            _body.Text.overflowMode = TextOverflowModes.Truncate;
            _body.Text.lineSpacing = 6;

            var ok = UiFactory.Button("Close", panel, UiFactory.Accent, "Close", 36, Close, out var okLabel);
            okLabel.color = UiFactory.Background;
            ok.GetComponent<RectTransform>().Place(0.5f, 0, 0.5f, 0, -200, 40, -200, -120);

            Refresh();
        }

        public void Close()
        {
            if (_root != null) Object.Destroy(_root);
            _root = null;
            _body = null;
        }

        public void Refresh()
        {
            if (_body == null) return;
            var balance = _session.Balance;
            var state = _session.State;
            var s = Accounting.Snapshot(balance, state);
            var sb = new StringBuilder(1024);

            Line(sb, "Gross income", NumberFormatter.FormatRate(s.GrossPerSec), "#FFFFFF");
            Line(sb, "  automation collects", NumberFormatter.FormatRate(s.AutoGrossPerSec), "#73D973");
            Line(sb, "  waiting in storages", NumberFormatter.Format(s.Stored) +
                (s.FullStorages > 0 ? $"  ({s.FullStorages} full!)" : ""), "#F2BF40");
            Line(sb, "Tax on collect", FormatTax(s), "#B4B8C0");
            Line(sb, "Upkeep", NumberFormatter.FormatRate(-s.MaintenancePerSec), "#F27366");
            Line(sb, "Debt interest", s.InterestPerSec > 0
                ? NumberFormatter.FormatRate(-s.InterestPerSec)
                : "—", s.InterestPerSec > 0 ? "#F27366" : "#B4B8C0");
            sb.Append("────────────────────────\n");
            Line(sb, "Net (paper)", NumberFormatter.FormatRate(s.NetPerSec),
                s.NetPerSec >= 0 ? "#73D973" : "#F27366");

            sb.Append("\n<color=#F2BF40>Journal</color>  <color=#B4B8C0>(last ")
                .Append(OperationLedger.Capacity).Append(")</color>\n");
            var ledger = state.Ledger;
            if (ledger.Count == 0)
            {
                sb.Append("<color=#B4B8C0>No operations yet — knock or buy something.</color>\n");
            }
            else
            {
                var show = System.Math.Min(ledger.Count, 12);
                for (var i = 0; i < show; i++)
                    AppendEntry(sb, ledger[i]);
                if (ledger.Count > show)
                    sb.Append("<color=#B4B8C0>… ").Append(ledger.Count - show).Append(" more</color>\n");
            }

            _body.Set(sb.ToString());
        }

        private static string FormatTax(AccountingSnapshot s)
        {
            if (s.TaxMax <= 0 && s.TaxMin <= 0) return "—";
            var min = s.TaxMin * 100;
            var max = s.TaxMax * 100;
            var range = System.Math.Abs(max - min) < 0.5
                ? $"{max:0}%"
                : $"{min:0}%…{max:0}%";
            return range + "  (" + s.TaxCutsLine + ")";
        }

        private static void Line(StringBuilder sb, string label, string value, string color) =>
            sb.Append(label).Append("<pos=58%><color=").Append(color).Append('>').Append(value).Append("</color>\n");

        private static void AppendEntry(StringBuilder sb, LedgerEntry e)
        {
            var sign = e.Amount >= 0 ? "+" : "";
            var color = e.Amount >= 0 ? "#73D973" : "#F27366";
            sb.Append("<color=#B4B8C0>").Append(NumberFormatter.FormatDuration(e.Clock)).Append("</color>  ")
                .Append(e.Detail).Append("  <color=").Append(color).Append('>')
                .Append(sign).Append(NumberFormatter.Format(e.Amount)).Append("</color>");
            if (e.Tax > 0)
                sb.Append(" <color=#B4B8C0>tax −").Append(NumberFormatter.Format(e.Tax)).Append("</color>");
            sb.Append('\n');
        }
    }
}
