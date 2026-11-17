using System;
using Landlord.Core.Config;
using Landlord.Core.State;
using Landlord.Core.Systems;
using NUnit.Framework;

namespace Landlord.Core.Tests
{
    public class ExpenseTaxDebtTests
    {
        private BalanceData _balance;
        private GameState _state;
        private Simulation _sim;
        private const int Box = 0;
        private const int Garage = 1;

        [SetUp]
        public void SetUp()
        {
            _balance = BalancePresets.Tuned();
            _state = GameStateFactory.NewGame(_balance);
            _sim = new Simulation(_balance);
        }

        // ---------------------------------------------------------------- S2-1 maintenance

        [Test]
        public void Maintenance_IsTwelvePercentOfBaseGross()
        {
            _state.Run.Properties[Garage].Count = 10;
            _state.Run.Properties[Garage].TiersBought = 1; // x2
            Assert.AreEqual(0.12 * 1.0 * 2 * 10, ExpenseSystem.MaintenanceOfType(_balance, _state.Run, Garage), 1e-12);
        }

        [Test]
        public void Maintenance_ComesFromCashAndCanGoNegative()
        {
            _state.Run.Properties[Garage].Count = 10; // 1.2/s
            ExpenseSystem.Advance(_balance, _state, 10);
            Assert.AreEqual(-(1.2 + 0.012) * 10, _state.Run.Cash, 1e-9);
        }

        [Test]
        public void Maintenance_IgnoresPrestigeMultiplier()
        {
            _state.Meta.RecordDonation = 1e15; // x1.92 income
            Assert.AreEqual(0.012, ExpenseSystem.MaintenancePerSecond(_balance, _state.Run), 1e-12);
        }

        [Test]
        public void IdleType_PaysNoMaintenance()
        {
            var box = _state.Run.Properties[Box];
            box.Ticks = _balance.Economy.MaxTicks;
            Assert.IsFalse(ExpenseSystem.IsWorking(_balance, _state.Run, Box));
            Assert.AreEqual(0, ExpenseSystem.MaintenancePerSecond(_balance, _state.Run));
        }

        [Test]
        public void AutomatedGroup_AlwaysPays()
        {
            var box = _state.Run.Properties[Box];
            box.Ticks = _balance.Economy.MaxTicks;
            _state.Run.Groups[0].AutomationStage = 1;
            Assert.IsTrue(ExpenseSystem.IsWorking(_balance, _state.Run, Box));
            Assert.AreEqual(0.012, ExpenseSystem.MaintenancePerSecond(_balance, _state.Run), 1e-12);
        }

        [Test]
        public void Simulation_TypeFillingThisStepStillPaysForIt()
        {
            _state.Run.Properties[Box].Ticks = 99;
            _state.Run.Properties[Box].TickProgress = 9.9;
            _sim.Advance(_state, 0.2);
            Assert.AreEqual(100, _state.Run.Properties[Box].Ticks);
            Assert.Less(_state.Run.Cash, 0, "maintenance is charged for the step in which the storage filled up");

            var cash = _state.Run.Cash;
            var rate = DebtSystem.RatePerMinute(_balance, _state);
            _sim.Advance(_state, 0.2);
            Assert.AreEqual(cash * Math.Pow(1 + rate, 0.2 / 60), _state.Run.Cash, 1e-15, "idle: only interest, no maintenance");
        }

        // ---------------------------------------------------------------- S2-2 tax

        [Test]
        public void Tax_StartsAtFiftyPercent()
        {
            var b = TaxSystem.Breakdown(_balance, _state, 0);
            Assert.AreEqual(0.5, b.Rate, 1e-12);
            Assert.AreEqual(0, b.TreeCut);
            Assert.AreEqual(0, b.AdCut);
            Assert.AreEqual(0, b.StaffCut);
        }

        [TestCase(0, 0.0, 0.0)]
        [TestCase(7, 0.0, 0.07)]
        [TestCase(30, 0.0, 0.15)]
        [TestCase(3, 0.05, 0.08)]
        [TestCase(15, 0.05, 0.15)]
        [TestCase(4, 0.10, 0.14)]
        [TestCase(9, 0.15, 0.15)]
        public void AdCut_StreakFillsWhatTheBundleLeaves(int streak, double bundle, double expected)
        {
            // 05 §2.1: AdBundleCut = BundleCut + min(streak, 15 - BundleCut) x 1%
            _state.Meta.AdStreakDays = streak;
            _state.Meta.TaxBundleCut = bundle;
            Assert.AreEqual(expected, TaxSystem.AdCut(_balance, _state.Meta), 1e-12);
        }

        [Test]
        public void Tax_SourcesAddUpToFloor()
        {
            _state.Meta.AdStreakDays = 15;
            _state.Run.Groups[2].StaffHired = 4;
            var b = TaxSystem.Breakdown(_balance, _state, 2);
            Assert.AreEqual(0.15, b.AdCut, 1e-12);
            Assert.AreEqual(0.15, b.StaffCut, 1e-12);
            Assert.AreEqual(0.20, b.Rate, 1e-12, "tree cut (15 pp) arrives with S3-4");
            Assert.AreEqual(0.35, TaxSystem.TaxRate(_balance, _state, 1), 1e-12, "ad cut is global, staff is per group");
        }

        [Test]
        public void Tax_NeverBelowFloor()
        {
            _balance.Economy.TaxStart = 0.25;
            _state.Meta.AdStreakDays = 15;
            _state.Run.Groups[0].StaffHired = 4;
            var b = TaxSystem.Breakdown(_balance, _state, 0);
            Assert.AreEqual(0.05, b.Rate, 1e-12);
            Assert.IsTrue(b.AtFloor);
        }

        // ---------------------------------------------------------------- S2-3 debt

        private void SetDebtInHours(double hours)
        {
            _state.Run.Properties[Garage].Count = 100; // 100/s -> H = 360 000
            _state.Run.Cash = -hours * IncomeSystem.GrossTotal(_balance, _state) * 3600;
        }

        // 02 §5.1: debt of 1 h of income grows 0.4%/min, of 5 h - 1.2%/min.
        [TestCase(0.001, 0.002)]
        [TestCase(1, 0.004)]
        [TestCase(5, 0.012)]
        [TestCase(50, 0.02)]
        public void Rate_IsProgressiveAndCapped(double hours, double expected)
        {
            SetDebtInHours(hours);
            Assert.AreEqual(expected, DebtSystem.RatePerMinute(_balance, _state), 1e-5);
        }

        [Test]
        public void Rate_OfflineStaysAtBase()
        {
            SetDebtInHours(5);
            Assert.AreEqual(0.002, DebtSystem.RatePerMinute(_balance, _state, SimMode.Offline), 1e-12);
        }

        [Test]
        public void Rate_NoDebt_IsZero()
        {
            _state.Run.Cash = 10;
            Assert.AreEqual(0, DebtSystem.RatePerMinute(_balance, _state));
            Assert.AreEqual(0, DebtSystem.Advance(_balance, _state, 60, SimMode.Online));
            Assert.AreEqual(10, _state.Run.Cash);
        }

        [Test]
        public void Interest_OneMinuteAtOneHourDebt()
        {
            SetDebtInHours(1);
            var debt = _state.Run.Debt;
            var interest = DebtSystem.Advance(_balance, _state, 60, SimMode.Online);
            Assert.AreEqual(debt * 0.004, interest, debt * 1e-9);
            Assert.AreEqual(debt * 1.004, _state.Run.Debt, debt * 1e-9);
        }

        [Test]
        public void Interest_SmallStepsCloseToOneBigStep()
        {
            SetDebtInHours(1);
            var copy = _state.Clone();
            for (var i = 0; i < 300; i++) DebtSystem.Advance(_balance, _state, 0.2, SimMode.Online);
            DebtSystem.Advance(_balance, copy, 60, SimMode.Online);
            Assert.AreEqual(copy.Run.Debt, _state.Run.Debt, copy.Run.Debt * 1e-5);
        }

        [Test]
        public void Income_RepaysDebtFirst()
        {
            _state.Run.Cash = -100;
            Treasury.Receive(_state, 150);
            Assert.AreEqual(50, _state.Run.Cash, 1e-12);
            Assert.AreEqual(150, _state.Run.RunEarned, 1e-12);
        }

        [Test]
        public void DebtInHours_UsesHourlyGross()
        {
            SetDebtInHours(2.5);
            Assert.AreEqual(2.5, DebtSystem.DebtInHours(_balance, _state), 1e-9);
        }

        [Test]
        public void NothingOwned_DebtGrowsAtMaxRate()
        {
            _state.Run.Properties[Box].Count = 0;
            _state.Run.Cash = -10;
            Assert.AreEqual(0.02, DebtSystem.RatePerMinute(_balance, _state), 1e-12);
        }
    }
}
