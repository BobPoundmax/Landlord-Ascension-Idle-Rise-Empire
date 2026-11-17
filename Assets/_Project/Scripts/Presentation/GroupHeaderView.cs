using System.Globalization;
using Landlord.Core.Commands;
using Landlord.Core.Formatting;
using Landlord.Core.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Landlord.UI
{
    /// <summary>
    /// Group strip above the group's cards (S2-4, S2-6): automation ladder step and tax staff, with the
    /// group's tax rate and every cut source signed separately (02 §4).
    /// </summary>
    public sealed class GroupHeaderView
    {
        public const float Height = 150;

        private readonly IGameSession _session;
        private readonly int _group;
        private readonly GameObject _root;
        private readonly CachedLabel _title;
        private readonly CachedLabel _tax;
        private readonly Button _automation;
        private readonly CachedLabel _automationLabel;
        private readonly Button _staff;
        private readonly CachedLabel _staffLabel;

        public GroupHeaderView(IGameSession session, int group, Transform parent)
        {
            _session = session;
            _group = group;

            var strip = UiFactory.Image("Group_" + session.Balance.Groups[group].Id, parent, UiFactory.Panel);
            _root = strip.gameObject;
            var layout = _root.AddComponent<LayoutElement>();
            layout.preferredHeight = Height;
            layout.minHeight = Height;

            _title = new CachedLabel(UiFactory.Text("Title", strip.transform, 34, UiFactory.Accent, TextAlignmentOptions.TopLeft));
            _title.Text.rectTransform.Place(0, 0.55f, 0.5f, 1, 24, 0, 0, 10);
            _tax = new CachedLabel(UiFactory.Text("Tax", strip.transform, 26, UiFactory.TextDim, TextAlignmentOptions.TopLeft));
            _tax.Text.rectTransform.Place(0, 0, 0.5f, 0.55f, 24, 10, 0, 0);
            _tax.Text.textWrappingMode = TextWrappingModes.Normal;

            _automation = UiFactory.Button("Automation", strip.transform, UiFactory.ButtonColor, "", 26, OnAutomation, out var a);
            _automation.GetComponent<RectTransform>().Place(0.5f, 0.5f, 1, 1, 8, 4, 16, 10);
            _automationLabel = new CachedLabel(a);
            _staff = UiFactory.Button("Staff", strip.transform, UiFactory.ButtonColor, "", 26, OnStaff, out var s);
            _staff.GetComponent<RectTransform>().Place(0.5f, 0, 1, 0.5f, 8, 10, 16, 4);
            _staffLabel = new CachedLabel(s);
        }

        public int Group => _group;

        public void SetVisible(bool visible)
        {
            if (_root.activeSelf != visible) _root.SetActive(visible);
        }

        public void Refresh()
        {
            if (!_root.activeSelf) return;
            var balance = _session.Balance;
            var state = _session.State;
            var run = state.Run;
            var g = run.Groups[_group];

            var stageName = g.AutomationStage > 0 ? Pretty(balance.Automation[g.AutomationStage - 1].Id) : "no automation";
            var share = StorageSystem.AutomationShareOfStage(balance, g.AutomationStage);
            _title.Set($"{balance.Groups[_group].Name}  <size=26><color=#B4B8C0>{stageName}{(share > 0 ? $" ({share * 100:0}% auto)" : "")} · {BuyAutomationCommand.BuildingsInGroup(balance, run, _group)} bld</color></size>");

            var t = TaxSystem.Breakdown(balance, state, _group);
            var cuts = new System.Collections.Generic.List<string>();
            if (t.StaffCut > 0) cuts.Add("staff −" + P(t.StaffCut));
            if (t.AdCut > 0) cuts.Add("ads −" + P(t.AdCut));
            if (t.TreeCut > 0) cuts.Add("tree −" + P(t.TreeCut));
            _tax.Set($"Tax {P(t.Rate)}" + (cuts.Count > 0 ? $" ({string.Join(", ", cuts)})" : " (no cuts yet)") + (t.AtFloor ? " · floor" : ""));

            var stepError = BuyAutomationCommand.CanBuy(balance, state, _group, out var stepCost);
            var step = BuyAutomationCommand.Next(balance, state, _group);
            _automation.interactable = stepError == GroupUpgradeError.None;
            _automationLabel.Set(step == null
                ? "Automation: complete"
                : stepError == GroupUpgradeError.Locked
                    ? $"{Pretty(step.Id)} at {step.UnlockBuildings} bld"
                    : $"{Pretty(step.Id)} ({step.Share * 100:0}%) ${NumberFormatter.Format(stepCost)}");

            var staffError = HireTaxStaffCommand.CanHire(balance, state, _group, out var staffCost);
            var slot = HireTaxStaffCommand.Next(balance, state, _group);
            _staff.interactable = staffError == GroupUpgradeError.None;
            _staffLabel.Set(slot == null
                ? "Tax staff: all hired"
                : staffError == GroupUpgradeError.Locked
                    ? $"{Pretty(slot.Id)}: locked"
                    : $"{Pretty(slot.Id)} −{slot.TaxCut * 100:0}% ${NumberFormatter.Format(staffCost)}");
        }

        private static string P(double rate) => (rate * 100).ToString("0", CultureInfo.InvariantCulture) + "%";

        private static string Pretty(string id) =>
            string.IsNullOrEmpty(id) ? id : char.ToUpperInvariant(id[0]) + id.Substring(1).Replace('_', ' ');

        private void OnAutomation()
        {
            _session.BuyAutomation(_group);
            Refresh();
        }

        private void OnStaff()
        {
            _session.HireTaxStaff(_group);
            Refresh();
        }
    }
}
