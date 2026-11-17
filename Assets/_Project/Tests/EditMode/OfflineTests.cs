using Landlord.Core.Config;
using Landlord.Core.State;
using Landlord.Core.Systems;
using NUnit.Framework;

namespace Landlord.Core.Tests
{
    public class OfflineTests
    {
        private BalanceData _balance;
        private Simulation _sim;
        private GameState _state;
        private const int Box = 0;
        private const int Garage = 1;

        [SetUp]
        public void SetUp()
        {
            _balance = BalancePresets.Tuned();
            _sim = new Simulation(_balance);
            _state = GameStateFactory.NewGame(_balance);
            _state.Run.Cash = 1000;
        }

        [Test]
        public void NoAutomation_StoragesFillThenIdle_UpkeepStops()
        {
            // 06 §3 rule 1: box fills in 1000 s, then idles and pays nothing.
            var r = OfflineProgress.Apply(_sim, _state, 8 * 3600);

            Assert.AreEqual(100, _state.Run.Properties[Box].Ticks);
            Assert.AreEqual(1, r.FullStorages);
            Assert.AreEqual(100, r.StoredGained, 1e-9);
            Assert.AreEqual(0.012 * 1000, r.Totals.Maintenance, 0.012 * 60, "upkeep only while the box worked");
            Assert.AreEqual(0, r.Totals.AutoCollectedGross);
            Assert.AreEqual(8 * 3600, r.Totals.Seconds, 1e-6);
        }

        [Test]
        public void Automated_CollectsAllAbsence()
        {
            // 06 §3 rule 2: automated types work the whole time.
            _state.Run.Properties[Garage].Count = 10;
            _state.Run.Groups[0].AutomationStage = 4; // manager
            var r = OfflineProgress.Apply(_sim, _state, 3600);

            var gross = (10 * 1.0 + 0.1) * 3600;
            Assert.AreEqual(gross, r.Totals.AutoCollectedGross, 1e-6);
            Assert.AreEqual(gross * 0.5, r.Totals.AutoCollectedTax, 1e-6);
            Assert.AreEqual(0, r.FullStorages);
            Assert.AreEqual(0, _state.Run.Properties[Garage].Ticks);
        }

        [Test]
        public void CashChange_IsCollectedMinusUpkeepMinusInterest()
        {
            _state.Run.Properties[Garage].Count = 30;
            _state.Run.Groups[0].AutomationStage = 2;
            var r = OfflineProgress.Apply(_sim, _state, 2 * 3600);
            var t = r.Totals;
            Assert.AreEqual(t.AutoCollectedNet - t.Maintenance - t.Interest, r.CashChange, 1e-6);
            Assert.AreEqual(r.CashAfter, _state.Run.Cash);
        }

        [Test]
        public void Debt_GrowsAtBaseRateOffline()
        {
            // 06 §3 rule 3: offline interest is r0 without progression, even for a huge debt.
            _state.Run.Cash = -1e6; // ~2 800 h of a box's income
            _state.Run.Properties[Box].Ticks = 100; // idle: no upkeep
            var r = OfflineProgress.Apply(_sim, _state, 600);
            Assert.AreEqual(1e6 * System.Math.Pow(1.002, 10), -_state.Run.Cash, 1e-3);
            Assert.AreEqual(1e6 * (System.Math.Pow(1.002, 10) - 1), r.Totals.Interest, 1e-3);
            Assert.IsTrue(r.EndedInDebt);
        }

        [Test]
        public void ZeroSeconds_ChangesNothing()
        {
            var before = _state.Clone();
            var r = OfflineProgress.Apply(_sim, _state, 0);
            Assert.AreEqual(0, r.Seconds);
            Assert.AreEqual(before.Run.Clock, _state.Run.Clock);
            Assert.AreEqual(before.Run.Cash, _state.Run.Cash);
        }

        [Test]
        public void SevenDays_IsFast()
        {
            for (var i = 0; i < 18; i++) _state.Run.Properties[i].Count = 50;
            _state.Run.Groups[0].AutomationStage = 2;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            OfflineProgress.Apply(_sim, _state, 7 * 86400);
            watch.Stop();
            Assert.Less(watch.ElapsedMilliseconds, 200, "08 §4: a week of offline catch-up must stay well under a frame budget burst");
        }

        [Test]
        public void Offline_EqualsOnlineForAutomatedIncome()
        {
            _state.Run.Properties[Garage].Count = 20;
            _state.Run.Groups[0].AutomationStage = 3;
            var online = _state.Clone();

            OfflineProgress.Apply(_sim, _state, 1800);
            for (var i = 0; i < 1800 * 5; i++) _sim.Advance(online, 0.2);

            Assert.AreEqual(online.Run.RunEarned, _state.Run.RunEarned, online.Run.RunEarned * 1e-9);
            Assert.AreEqual(online.Run.Properties[Garage].Ticks, _state.Run.Properties[Garage].Ticks);
        }
    }
}
