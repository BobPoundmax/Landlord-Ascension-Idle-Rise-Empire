using System.Collections.Generic;

namespace Landlord.Core.Save
{
    /// <summary>
    /// Save file DTO (08 §3): separate from the runtime GameState so the runtime model can change freely.
    /// Plain public fields for JSON. Properties and groups are stored by id, so reordering or adding types in
    /// the balance sheet does not shift anyone's buildings. Bump <see cref="CurrentVersion"/> and add a
    /// migration (Services/Save) whenever a field changes meaning or is renamed.
    /// </summary>
    public sealed class SaveData
    {
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;
        /// <summary>UTC ticks when the file was written: offline time is measured from here.</summary>
        public long SavedAtUtcTicks;

        public MetaSave Meta = new MetaSave();
        public RunSave Run = new RunSave();
    }

    public sealed class MetaSave
    {
        public double LifetimeEarned;
        public long ReputationGranted;
        public long ReputationUnspent;
        public double RecordDonation;
        public int DonationCount;
        public double PeakGrossLastRun;
        public int AdStreakDays;
        public double TaxBundleCut;
    }

    public sealed class RunSave
    {
        public double Cash;
        public double RunEarned;
        public double Clock;
        public double PeakGross;
        public KnockSave Knock = new KnockSave();
        public List<PropertySave> Properties = new List<PropertySave>();
        public List<GroupSave> Groups = new List<GroupSave>();
    }

    public sealed class KnockSave
    {
        public int UpgradesBought;
        public double Persistence = 1;
        public double Fatigue;
        public double LastKnockTime;
        public double ExhaustedUntil;
    }

    public sealed class PropertySave
    {
        public string Id;
        public int Count;
        public int TiersBought;
        public double Storage;
        public int Ticks;
        public double TickProgress;
        public double AutomationCarry;
        public int PeakCount;
    }

    public sealed class GroupSave
    {
        public string Id;
        public int AutomationStage;
        public int StaffHired;
    }
}
