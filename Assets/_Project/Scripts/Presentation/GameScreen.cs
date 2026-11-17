using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Landlord.Core;
using Landlord.Core.Commands;
using Landlord.Core.Formatting;
using Landlord.Core.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Landlord.UI
{
    /// <summary>
    /// Main screen v0 (S1-11, Q-11 placeholder): balance on top, the door in the middle, property cards below.
    /// Grey boxes only. Reads state through <see cref="IGameSession"/> and sends commands; never writes state.
    /// </summary>
    public sealed class GameScreen : MonoBehaviour
    {
        private const float RefreshInterval = 0.1f; // 10 Hz (08 §2.2)
        private const float PopupSeconds = 1.2f;
        private const int ExtraVisibleTypes = 1;    // next type to buy; Hidden/Silhouette rules come in S4

        private IGameSession _session;
        private readonly List<PropertyCardView> _cards = new List<PropertyCardView>();
        private readonly List<GroupHeaderView> _groups = new List<GroupHeaderView>();

        private CachedLabel _cash;
        private CachedLabel _income;
        private CachedLabel _stored;
        private CachedLabel _doorLabel;
        private CachedLabel _knockStatus;
        private CachedLabel _popup;
        private CachedLabel _handLabel;
        private Image _fatigueFill;
        private Button _handButton;
        private AccountingPanel _books;
        private float _refreshTimer;
        private float _popupTimer;

        public static GameScreen Create(IGameSession session, Camera camera)
        {
            var go = new GameObject("GameScreen");
            var screen = go.AddComponent<GameScreen>();
            screen.Build(session, camera);
            return screen;
        }

        public IReadOnlyList<PropertyCardView> Cards => _cards;

        private void Build(IGameSession session, Camera camera)
        {
            _session = session;
            EnsureEventSystem();

            var canvasGo = new GameObject("Canvas", typeof(RectTransform));
            canvasGo.layer = LayerMask.NameToLayer("UI");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            if (camera != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 5;
            }
            else
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var root = (RectTransform)canvasGo.transform;
            UiFactory.Image("Background", root, UiFactory.Background).rectTransform.Stretch();

            BuildTopBar(root);
            BuildDoor(root);
            BuildCards(root);
            _root = root;
            _books = new AccountingPanel(_session, root);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (_session is IDebugControls debug)
                _debugPanel = new DebugPanel(debug, this, root);
#endif
            Refresh();
        }

        /// <summary>True while the Books (accounting) overlay is open.</summary>
        public bool IsBooksOpen => _books != null && _books.IsOpen;

        public void OpenBooks() => _books?.Open();

        public void CloseBooks() => _books?.Close();

        private RectTransform _root;
        private GameObject _offlinePanel;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        private DebugPanel _debugPanel;
#endif

        /// <summary>True while the "while you were away" screen is open.</summary>
        public bool IsOfflineReportOpen => _offlinePanel != null;

        /// <summary>
        /// "While you were away" (S2-10, 06 §5 without the ad buttons): what automation collected, what was
        /// withheld and charged, what waits in storages. Everything is already applied; the button only closes it.
        /// </summary>
        public void ShowOfflineReport(OfflineReport report)
        {
            if (report == null || _root == null) return;
            if (_offlinePanel != null) Destroy(_offlinePanel);

            var dim = UiFactory.Image("OfflineReport", _root, new Color(0, 0, 0, 0.75f));
            dim.rectTransform.Stretch();
            dim.raycastTarget = true; // blocks taps on the game behind
            _offlinePanel = dim.gameObject;

            var panel = UiFactory.Image("Panel", dim.transform, UiFactory.Panel).rectTransform;
            panel.Place(0.5f, 0.5f, 0.5f, 0.5f, -470, -420, -470, -420);

            var title = UiFactory.Text("Title", panel, 52, UiFactory.Accent, TextAlignmentOptions.Center,
                "Good morning, tycoon!");
            title.rectTransform.Place(0, 1, 1, 1, 24, -110, 24, 30);
            var away = UiFactory.Text("Away", panel, 32, UiFactory.TextDim, TextAlignmentOptions.Center,
                "You were away " + NumberFormatter.FormatDuration(report.Seconds));
            away.rectTransform.Place(0, 1, 1, 1, 24, -170, 24, 115);

            var t = report.Totals;
            var lines = new StringBuilder();
            Line(lines, "Automation collected", "+" + NumberFormatter.Format(t.AutoCollectedNet), "#73D973");
            Line(lines, "  tax withheld", "-" + NumberFormatter.Format(t.AutoCollectedTax), "#B4B8C0");
            Line(lines, "Upkeep", "-" + NumberFormatter.Format(t.Maintenance), "#F27366");
            if (t.Interest > 0) Line(lines, "Debt interest", "-" + NumberFormatter.Format(t.Interest), "#F27366");
            Line(lines, "Waiting in storages", NumberFormatter.Format(report.StoredAfter) +
                (report.FullStorages > 0 ? $"  ({report.FullStorages} full!)" : ""), "#F2BF40");
            if (t.LostToFullStorage > 0) Line(lines, "Lost to full storages", "-" + NumberFormatter.Format(t.LostToFullStorage), "#B4B8C0");
            lines.Append('\n');
            Line(lines, "Cash", (report.CashChange >= 0 ? "+" : "") + NumberFormatter.Format(report.CashChange) +
                " → $" + NumberFormatter.Format(report.CashAfter), report.EndedInDebt ? "#F27366" : "#FFFFFF");

            var body = UiFactory.Text("Body", panel, 36, UiFactory.TextMain, TextAlignmentOptions.TopLeft, lines.ToString());
            body.rectTransform.Place(0, 0, 1, 1, 48, 200, 48, 200);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.lineSpacing = 12;

            var hint = UiFactory.Text("Hint", panel, 28, UiFactory.TextDim, TextAlignmentOptions.Center,
                report.EndedInDebt ? "You are in debt: knock to collect the storages!" : "Knock on the door to collect the storages.");
            hint.rectTransform.Place(0, 0, 1, 0, 24, 150, 24, -190);

            var ok = UiFactory.Button("Ok", panel, UiFactory.Accent, "Got it", 40, CloseOfflineReport, out var okLabel);
            okLabel.color = UiFactory.Background;
            ok.GetComponent<RectTransform>().Place(0.5f, 0, 0.5f, 0, -220, 40, -220, -140);
        }

        public void CloseOfflineReport()
        {
            if (_offlinePanel != null) Destroy(_offlinePanel);
            _offlinePanel = null;
        }

        private static void Line(StringBuilder sb, string label, string value, string color) =>
            sb.Append(label).Append("<pos=62%><color=").Append(color).Append('>').Append(value).Append("</color>\n");

        private void BuildTopBar(RectTransform root)
        {
            var bar = UiFactory.Image("TopBar", root, UiFactory.Panel).rectTransform;
            bar.Place(0, 1, 1, 1, 0, -250, 0, 0);

            // Whole top bar opens Books (02 §7): tap the balance to see what drains Cash.
            var tap = bar.gameObject.AddComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.onClick.AddListener(OnBooks);

            _cash = new CachedLabel(UiFactory.Text("Cash", bar, 78, UiFactory.TextMain));
            _cash.Text.rectTransform.Place(0, 0.48f, 1, 1, 24, 0, 24, 16);
            _income = new CachedLabel(UiFactory.Text("Income", bar, 34, UiFactory.TextDim));
            _income.Text.rectTransform.Place(0, 0.24f, 1, 0.48f, 24, 0, 24, 0);
            _stored = new CachedLabel(UiFactory.Text("Stored", bar, 30, UiFactory.TextDim));
            _stored.Text.rectTransform.Place(0, 0, 1, 0.24f, 24, 12, 24, 0);

            var hint = UiFactory.Text("BooksHint", bar, 22, UiFactory.TextDim, TextAlignmentOptions.TopRight, "tap for Books");
            hint.rectTransform.Place(0, 0.48f, 1, 1, 24, 0, 24, 8);
        }

        private void BuildDoor(RectTransform root)
        {
            var area = UiFactory.Rect("DoorArea", root).Place(0, 1, 1, 1, 0, -1000, 0, 250);

            _popup = new CachedLabel(UiFactory.Text("KnockPopup", area, 40, UiFactory.Good));
            _popup.Text.rectTransform.Place(0, 1, 1, 1, 24, -70, 24, 10);

            var door = UiFactory.Button("Door", area, UiFactory.Door, "", 52, OnKnock, out var doorText);
            door.GetComponent<RectTransform>().Place(0.5f, 1, 0.5f, 1, -210, -520, -210, 80);
            _doorLabel = new CachedLabel(doorText);

            var fatigueBack = UiFactory.Image("FatigueBar", area, UiFactory.Panel);
            fatigueBack.rectTransform.Place(0.5f, 1, 0.5f, 1, -210, -560, -210, 535);
            _fatigueFill = UiFactory.FillBar("Fill", fatigueBack.transform, UiFactory.Accent);

            _knockStatus = new CachedLabel(UiFactory.Text("KnockStatus", area, 30, UiFactory.TextDim));
            _knockStatus.Text.rectTransform.Place(0, 1, 1, 1, 24, -610, 24, 565);

            _handButton = UiFactory.Button("HandUpgrade", area, UiFactory.ButtonColor, "", 32, OnBuyHand, out var handText);
            _handButton.GetComponent<RectTransform>().Place(0.5f, 1, 0.5f, 1, -360, -740, -360, 630);
            _handLabel = new CachedLabel(handText);
        }

        private void BuildCards(RectTransform root)
        {
            var scrollRt = UiFactory.Image("Cards", root, UiFactory.Panel).rectTransform;
            scrollRt.Place(0, 0, 1, 1, 0, 0, 0, 1000);
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;

            var viewport = UiFactory.Rect("Viewport", scrollRt).Stretch(12);
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll.viewport = viewport;

            var content = UiFactory.Rect("Content", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;

            var balance = _session.Balance;
            for (var i = 0; i < balance.PropertyCount; i++)
            {
                var group = balance.Properties[i].GroupIndex;
                if (_groups.Count == group) _groups.Add(new GroupHeaderView(_session, group, content));
                _cards.Add(new PropertyCardView(_session, i, content));
            }
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            go.AddComponent<InputSystemUIInputModule>();
        }

        private void Update()
        {
            if (_session == null) return;

            if (_popupTimer > 0)
            {
                _popupTimer -= Time.unscaledDeltaTime;
                if (_popupTimer <= 0) _popup.Set("");
            }

            _refreshTimer -= Time.unscaledDeltaTime;
            if (_refreshTimer > 0) return;
            _refreshTimer = RefreshInterval;
            Refresh();
        }

        public void Refresh()
        {
            var balance = _session.Balance;
            var state = _session.State;
            var run = state.Run;

            _cash.Set(run.Cash < 0
                ? $"<color=#F27366>{NumberFormatter.Format(run.Cash)}</color>"
                : "$" + NumberFormatter.Format(run.Cash));

            var gross = IncomeSystem.GrossTotal(balance, state);
            var afterTax = 0.0;
            for (var i = 0; i < balance.PropertyCount; i++)
                afterTax += IncomeSystem.GrossOfType(balance, state, i) * (1 - TaxSystem.TaxRateOfType(balance, state, i));
            var maintenance = ExpenseSystem.MaintenancePerSecond(balance, run);
            var net = afterTax - maintenance;
            _income.Set($"Gross {NumberFormatter.FormatRate(gross)} · after tax {NumberFormatter.FormatRate(afterTax)} · upkeep -{NumberFormatter.Format(maintenance)}/s · " +
                        (net >= 0 ? $"<color=#73D973>net {NumberFormatter.FormatRate(net)}</color>" : $"<color=#F27366>net {NumberFormatter.FormatRate(net)}</color>"));

            if (run.Cash < 0)
            {
                var rate = DebtSystem.RatePerMinute(balance, state) * 100;
                _stored.Set($"<color=#F27366>DEBT {NumberFormatter.Format(run.Debt)} = {DebtSystem.DebtInHours(balance, state).ToString("0.0", CultureInfo.InvariantCulture)} h of income · interest {rate.ToString("0.00", CultureInfo.InvariantCulture)}%/min</color>");
            }
            else
            {
                _stored.Set($"Waiting in storages: {NumberFormatter.Format(StorageSystem.TotalStored(run))} — knock to collect");
            }

            RefreshDoor();
            RefreshCards();
            if (_books != null && _books.IsOpen) _books.Refresh();
        }

        private void RefreshDoor()
        {
            var balance = _session.Balance;
            var knock = _session.State.Run.Knock;
            var now = _session.Now;

            var persistence = KnockSystem.EffectivePersistence(balance, knock, now);
            var exhausted = KnockSystem.IsExhausted(knock, now);
            var target = KnockSystem.RentTarget(_session.State.Run);

            _doorLabel.Set(target >= 0 ? $"RENT\nDUE!\n<size=40>x{persistence.ToString("0.0", CultureInfo.InvariantCulture)}</size>" : $"KNOCK\n<size=40>x{persistence.ToString("0.0", CultureInfo.InvariantCulture)}</size>");

            var fatigue = KnockSystem.EffectiveFatigue(balance, knock, now);
            _fatigueFill.fillAmount = exhausted ? 1 : (float)(fatigue / balance.Knock.FatigueMax);
            _fatigueFill.color = exhausted ? UiFactory.Bad : fatigue >= 0.8 * balance.Knock.FatigueMax ? new Color(1f, 0.55f, 0.2f) : UiFactory.Accent;

            _knockStatus.Set(exhausted
                ? $"<color=#F27366>Hand is resting: {NumberFormatter.FormatDuration(knock.ExhaustedUntil - now)} (knocking restarts it)</color>"
                : target >= 0
                    ? $"Collecting {balance.Properties[target].Name}: {_session.State.Run.Properties[target].Ticks} ticks owed"
                    : $"Storages empty — shaking the stash: {NumberFormatter.Format(KnockSystem.KnockValue(balance, _session.State) * persistence)} per knock");

            var next = BuyKnockUpgradeCommand.Next(balance, _session.State);
            _handButton.interactable = BuyKnockUpgradeCommand.CanBuy(balance, _session.State) == KnockUpgradeError.None;
            _handLabel.Set(next == null ? "Hand: fully upgraded" : $"Upgrade hand: {next.Id.Replace('_', ' ')} — ${NumberFormatter.Format(next.Cost)}");
        }

        private void RefreshCards()
        {
            var run = _session.State.Run;
            var lastOwned = -1;
            for (var i = 0; i < run.Properties.Count; i++)
                if (run.Properties[i].Count > 0 || run.Properties[i].PeakCount > 0) lastOwned = i;

            var balance = _session.Balance;
            foreach (var card in _cards)
            {
                card.SetVisible(card.Type <= lastOwned + ExtraVisibleTypes);
                card.Refresh();
            }
            foreach (var header in _groups)
            {
                // A group strip shows once the player owns something in that group.
                var owned = false;
                foreach (var i in balance.PropertiesInGroup(header.Group))
                    if (run.Properties[i].Count > 0 || run.Properties[i].PeakCount > 0) owned = true;
                header.SetVisible(owned);
                header.Refresh();
            }
        }

        private void OnKnock()
        {
            var r = _session.Knock();
            _popup.Set(r.Phase == KnockPhase.Rent
                ? $"+{NumberFormatter.Format(r.Net)} rent <color=#B4B8C0>(tax -{NumberFormatter.Format(r.Tax)})</color>"
                : $"+{NumberFormatter.Format(r.Net)} from the stash");
            _popupTimer = PopupSeconds;
            Refresh();
        }

        private void OnBuyHand()
        {
            _session.BuyKnockUpgrade();
            Refresh();
        }

        private void OnBooks()
        {
            if (_books == null) return;
            if (_books.IsOpen) _books.Close();
            else _books.Open();
        }
    }
}
