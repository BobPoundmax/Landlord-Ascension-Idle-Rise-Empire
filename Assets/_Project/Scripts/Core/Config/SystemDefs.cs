using System.Collections.Generic;

namespace Landlord.Core.Config
{
    /// <summary>Core economy numbers (02 §1-§4, §6).</summary>
    public sealed class EconomyDef
    {
        public double CostGrowth { get; set; } = 1.15;
        public int MaxTicks { get; set; } = 100;
        /// <summary>Maintenance per second as a share of base gross (no prestige, no boosts).</summary>
        public double MaintenanceRate { get; set; } = 0.12;
        public double TaxStart { get; set; } = 0.50;
        public double TaxFloor { get; set; } = 0.05;
        /// <summary>Cap of each tax-cut source: tree, ads/bundle, group staff (02 §4).</summary>
        public double SourceTaxCutMax { get; set; } = 0.15;
        /// <summary>Ad streak: tax cut per streak day (05 §2.1).</summary>
        public double AdStreakCutPerDay { get; set; } = 0.01;
        public double StartCash { get; set; }
        public double ManualSaleShare { get; set; } = 0.75;
        public double ForcedSaleShare { get; set; } = 0.50;
        /// <summary>The product of all temporary boosts is capped here (02 §2.3).</summary>
        public double BoostCap { get; set; } = 20;
        /// <summary>Automation step price = AutomationPriceScale x tier price of that grade (04 §3).</summary>
        public double AutomationPriceScale { get; set; } = 0.25;
    }

    /// <summary>Overdraft and confiscation (02 §5, 06 §2).</summary>
    public sealed class DebtDef
    {
        public double RateMinPerMinute { get; set; } = 0.002;
        public double RateMaxPerMinute { get; set; } = 0.02;
        public double InterestPeriodSeconds { get; set; } = 60;
        /// <summary>Confiscation starts when debt exceeds this many seconds of gross income.</summary>
        public double ConfiscationThresholdSeconds { get; set; } = 3600;
        public double ConfiscationGraceSeconds { get; set; } = 300;
        public double ConfiscationCooldownMultiplier { get; set; } = 2;
        public double ConfiscationCooldownMinSeconds { get; set; } = 60;
    }

    /// <summary>Door knock (02 §2.2, D-036/D-041/D-042/D-046).</summary>
    public sealed class KnockDef
    {
        public double Base { get; set; } = 1;
        public double PersistenceStep { get; set; } = 0.2;
        public double PersistenceMax { get; set; } = 5;
        /// <summary>Knocks closer than this keep the streak growing.</summary>
        public double PersistenceIntervalSeconds { get; set; } = 0.5;
        /// <summary>A pause this long resets persistence to x1.</summary>
        public double PersistenceResetSeconds { get; set; } = 1;
        public double FatigueMax { get; set; } = 30;
        public double FatigueRestSeconds { get; set; } = 15;
        public double FatigueDecayPerSecond { get; set; } = 2;
        public List<KnockUpgradeDef> Upgrades { get; set; } = new List<KnockUpgradeDef>();
    }

    public enum WalletContent { Cash, Marketer, TaxConsultant, Prosecutor, Realtor, Billionaire, IrsNotice }

    public sealed class WalletOutcomeDef
    {
        public WalletContent Content { get; set; }
        public double Weight { get; set; }
    }

    /// <summary>Lost wallet, the "golden cookie" (02 §2.3, D-037).</summary>
    public sealed class WalletDef
    {
        public double OnboardingWindowSeconds { get; set; } = 600;
        public double OnboardingIntervalMin { get; set; } = 30;
        public double OnboardingIntervalMax { get; set; } = 50;
        public double IntervalMin { get; set; } = 90;
        public double IntervalMax { get; set; } = 240;
        public double LifetimeSeconds { get; set; } = 13;
        public List<WalletOutcomeDef> Outcomes { get; set; } = new List<WalletOutcomeDef>();

        public double CashShareOfBalance { get; set; } = 0.15;
        public double CashSecondsOfGross { get; set; } = 900;
        public double CashMin { get; set; } = 13;
        public double MarketerMultiplier { get; set; } = 7;
        public double MarketerSeconds { get; set; } = 77;
        public double TaxConsultantSeconds { get; set; } = 180;
        public double ProsecutorMultiplier { get; set; } = 3;
        public double ProsecutorManagedSeconds { get; set; } = 300;
        public double RealtorSpeed { get; set; } = 2;
        public double RealtorSeconds { get; set; } = 120;
        public double BillionaireKnockMultiplier { get; set; } = 777;
        public double BillionaireSeconds { get; set; } = 13;
        public double IrsFineShare { get; set; } = 0.05;
    }

    /// <summary>Donation / prestige (03 §2-§3).</summary>
    public sealed class PrestigeDef
    {
        /// <summary>TotalRep = floor(cbrt(LifetimeEarned / ReputationDivisor)).</summary>
        public double ReputationDivisor { get; set; } = 5e6;
        /// <summary>StatusPoints = cbrt(RecordDonation / StatusDivisor).</summary>
        public double StatusDivisor { get; set; } = 1e10;
        public double IncomePerStatusPoint { get; set; } = 0.02;
    }
}
