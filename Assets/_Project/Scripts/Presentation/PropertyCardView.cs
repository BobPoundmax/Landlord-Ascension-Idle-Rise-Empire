using Landlord.Core.Commands;
using Landlord.Core.Config;
using Landlord.Core.Formatting;
using Landlord.Core.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Landlord.UI
{
    /// <summary>
    /// One property card: name, count, storage, rent, buy ×1/×10/×Max and next tier upgrade (S1-11, S2-5).
    /// </summary>
    public sealed class PropertyCardView
    {
        public const float Height = 220;

        private readonly IGameSession _session;
        private readonly int _type;
        private readonly GameObject _root;
        private readonly CachedLabel _title;
        private readonly CachedLabel _storage;
        private readonly CachedLabel _rent;
        private readonly Image _storageFill;
        private readonly Button _buyOne;
        private readonly Button _buyTen;
        private readonly Button _buyMax;
        private readonly Button _tier;
        private readonly CachedLabel _buyOneLabel;
        private readonly CachedLabel _buyTenLabel;
        private readonly CachedLabel _buyMaxLabel;
        private readonly CachedLabel _tierLabel;

        public PropertyCardView(IGameSession session, int type, Transform parent)
        {
            _session = session;
            _type = type;

            var card = UiFactory.Image("Card_" + session.Balance.Properties[type].Id, parent, UiFactory.Card);
            _root = card.gameObject;
            var layout = _root.AddComponent<LayoutElement>();
            layout.preferredHeight = Height;
            layout.minHeight = Height;

            var info = UiFactory.Rect("Info", card.transform).Place(0, 0, 0.56f, 1, 24, 12, 0, 12);
            _title = new CachedLabel(UiFactory.Text("Title", info, 40, UiFactory.TextMain, TextAlignmentOptions.TopLeft));
            _title.Text.rectTransform.Place(0, 0.62f, 1, 1);
            _rent = new CachedLabel(UiFactory.Text("Rent", info, 30, UiFactory.TextDim, TextAlignmentOptions.Left));
            _rent.Text.rectTransform.Place(0, 0.36f, 1, 0.62f);
            _storage = new CachedLabel(UiFactory.Text("Storage", info, 30, UiFactory.TextDim, TextAlignmentOptions.Left));
            _storage.Text.rectTransform.Place(0, 0.12f, 1, 0.36f);

            var barBack = UiFactory.Image("StorageBar", info, UiFactory.Panel);
            barBack.rectTransform.Place(0, 0, 1, 0.08f);
            _storageFill = UiFactory.FillBar("Fill", barBack.transform, UiFactory.Accent);

            var buttons = UiFactory.Rect("Buttons", card.transform).Place(0.56f, 0, 1, 1, 12, 12, 16, 12);
            _buyOne = UiFactory.Button("BuyOne", buttons, UiFactory.ButtonColor, "", 28, () => Buy(BuyAmount.One), out var one);
            _buyOne.GetComponent<RectTransform>().Place(0, 2f / 3f, 1, 1, 0, 4, 0, 0);
            _buyTen = UiFactory.Button("BuyTen", buttons, UiFactory.ButtonColor, "", 26, () => Buy(BuyAmount.Ten), out var ten);
            _buyTen.GetComponent<RectTransform>().Place(0, 1f / 3f, 0.5f, 2f / 3f, 0, 4, 4, 4);
            _buyMax = UiFactory.Button("BuyMax", buttons, UiFactory.ButtonColor, "", 26, () => Buy(BuyAmount.Max), out var max);
            _buyMax.GetComponent<RectTransform>().Place(0.5f, 1f / 3f, 1, 2f / 3f, 4, 4, 0, 4);
            _tier = UiFactory.Button("Tier", buttons, UiFactory.ButtonColor, "", 26, OnTier, out var tier);
            _tier.GetComponent<RectTransform>().Place(0, 0, 1, 1f / 3f, 0, 0, 0, 4);
            _buyOneLabel = new CachedLabel(one);
            _buyTenLabel = new CachedLabel(ten);
            _buyMaxLabel = new CachedLabel(max);
            _tierLabel = new CachedLabel(tier);
        }

        public int Type => _type;

        public void SetVisible(bool visible)
        {
            if (_root.activeSelf != visible) _root.SetActive(visible);
        }

        public void Refresh()
        {
            if (!_root.activeSelf) return;

            var balance = _session.Balance;
            var state = _session.State;
            var def = balance.Properties[_type];
            var p = state.Run.Properties[_type];
            var maxTicks = balance.Economy.MaxTicks;

            var tierMult = TierMultiplier(balance, p.TiersBought);
            _title.Set(p.Count > 0
                ? (tierMult > 1
                    ? $"{def.Name}  <color=#B4B8C0>x{p.Count}</color>  <color=#F2BF40>×{tierMult:0.##}</color>"
                    : $"{def.Name}  <color=#B4B8C0>x{p.Count}</color>")
                : def.Name);

            var gross = IncomeSystem.GrossOfType(balance, state, _type);
            var tax = TaxSystem.TaxRateOfType(balance, state, _type);
            var upkeep = ExpenseSystem.MaintenanceOfType(balance, state.Run, _type);
            _rent.Set(p.Count > 0
                ? $"{NumberFormatter.FormatRate(gross)} · tax {tax * 100:0}% · upkeep -{NumberFormatter.Format(upkeep)}/s"
                : $"Rent {NumberFormatter.FormatRate(def.BaseRent)} per unit");

            if (p.Count > 0)
            {
                var idle = p.Ticks >= maxTicks;
                _storage.Set(idle
                    ? $"<color=#F27366>FULL {p.Ticks}/{maxTicks} · {NumberFormatter.Format(p.Storage)} — tenants pay the neighbor!</color>"
                    : $"Storage {p.Ticks}/{maxTicks} · {NumberFormatter.Format(p.Storage)} · tick {def.TickPeriod:0}s");
                _storageFill.fillAmount = (float)p.Ticks / maxTicks;
                _storageFill.color = idle ? UiFactory.Bad : UiFactory.Accent;
            }
            else
            {
                _storage.Set("Not owned");
                _storageFill.fillAmount = 0;
            }

            UpdateButton(_buyOne, _buyOneLabel, BuyAmount.One, "Buy");
            UpdateButton(_buyTen, _buyTenLabel, BuyAmount.Ten, "x10");
            UpdateButton(_buyMax, _buyMaxLabel, BuyAmount.Max, "Max");
            UpdateTier();
        }

        private void UpdateButton(Button button, CachedLabel label, BuyAmount amount, string caption)
        {
            var preview = BuyPropertyCommand.Preview(_session.Balance, _session.State, _type, amount);
            button.interactable = preview.Success;
            label.Set(amount == BuyAmount.Max
                ? (preview.Success ? $"{caption} x{preview.Bought}" : caption)
                : $"{caption}  ${NumberFormatter.Format(preview.Cost)}");
        }

        private void UpdateTier()
        {
            var balance = _session.Balance;
            var state = _session.State;
            var error = BuyTierCommand.CanBuy(balance, state, _type, out var cost);
            var next = BuyTierCommand.Next(balance, state, _type);
            _tier.interactable = error == TierError.None;
            if (next == null)
            {
                _tierLabel.Set("Tiers: max");
                return;
            }

            var label = $"Tier ×{next.IncomeMultiplier:0} @{next.Threshold}";
            _tierLabel.Set(error == TierError.Locked
                ? $"{label} · need {next.Threshold}"
                : $"{label} ${NumberFormatter.Format(cost)}");
        }

        private static double TierMultiplier(BalanceData balance, int bought)
        {
            var n = System.Math.Min(bought, balance.Tiers.Count);
            double mult = 1;
            for (var t = 0; t < n; t++) mult *= balance.Tiers[t].IncomeMultiplier;
            return mult;
        }

        private void Buy(BuyAmount amount)
        {
            _session.BuyProperty(_type, amount);
            Refresh();
        }

        private void OnTier()
        {
            _session.BuyTier(_type);
            Refresh();
        }
    }
}
