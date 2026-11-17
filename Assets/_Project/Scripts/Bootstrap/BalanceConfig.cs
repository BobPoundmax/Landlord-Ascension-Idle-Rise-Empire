using System.Collections.Generic;
using Landlord.Core.Config;
using UnityEngine;

namespace Landlord.Bootstrap
{
    /// <summary>
    /// Balance asset (08 §2.1): points at the CSV sheets in Assets/_Project/Config/Csv and turns them into
    /// <see cref="BalanceData"/>. Created and validated by Landlord ▸ Balance ▸ Import (S1-3).
    /// Later Remote Config overrides values on top of what this returns (Beta).
    /// </summary>
    [CreateAssetMenu(menuName = "Landlord/Balance Config", fileName = "BalanceConfig")]
    public sealed class BalanceConfig : ScriptableObject
    {
        [Tooltip("CSV sheets; file name = sheet name (Groups, Properties, Tiers, Automation, TaxStaff, KnockUpgrades, Wallet, Economy).")]
        [SerializeField] private List<TextAsset> _sheets = new List<TextAsset>();

        public IReadOnlyList<TextAsset> Sheets => _sheets;

        public void SetSheets(IEnumerable<TextAsset> sheets)
        {
            _sheets = new List<TextAsset>(sheets);
        }

        /// <summary>Parses the sheets. Errors include CSV problems and <see cref="BalanceValidator"/> findings.</summary>
        public BalanceData Load(List<string> errors)
        {
            var texts = new Dictionary<string, string>();
            foreach (var sheet in _sheets)
                if (sheet != null) texts[sheet.name] = sheet.text;

            var data = BalanceCsv.Import(texts, errors);
            if (errors.Count == 0) errors.AddRange(data.Validate());
            return data;
        }
    }
}
