using Landlord.Core.Commands;
using Landlord.Core.Config;
using Landlord.Core.State;
using Landlord.Core.Systems;
using NUnit.Framework;

namespace Landlord.Core.Tests
{
    public class KnockTests
    {
        private const double TwoTapsPerSecond = 0.5;

        private BalanceData _balance;
        private GameState _state;
        private int _box;
        private int _garage;

        [SetUp]
        public void SetUp()
        {
            _balance = BalancePresets.Tuned();
            _state = GameStateFactory.NewGame(_balance);
            _box = _balance.IndexOfProperty("box");
            _garage = _balance.IndexOfProperty("garage");
        }

        private KnockResult Knock(double t) => KnockCommand.Execute(_balance, _state, t);

        private void FillStorage(int type, int ticks)
        {
            var p = _state.Run.Properties[type];
            if (p.Count == 0) p.Count = 1;
            p.Ticks = ticks;
            p.Storage = ticks * 10.0;
        }

        // ---- stash phase

        [Test]
        public void Stash_EmptyStorages_PaysKnockBaseWithoutTax()
        {
            var r = Knock(0);

            Assert.AreEqual(KnockPhase.Stash, r.Phase);
            Assert.AreEqual(1, r.Gross, 1e-12);
            Assert.AreEqual(0, r.Tax);
            Assert.AreEqual(1, _state.Run.Cash, 1e-12);
            Assert.AreEqual(1, _state.Run.RunEarned, 1e-12);
            Assert.AreEqual(1, _state.Meta.LifetimeEarned, 1e-12);
        }

        [Test]
        public void Stash_HandUpgradesMultiplyBase()
        {
            _state.Run.Knock.UpgradesBought = 3; // knuckles, glove, signet rings: x8
            Assert.AreEqual(8, Knock(0).Gross, 1e-12);
        }

        [Test]
        public void Stash_GrossPercentUpgradeAddsShareOfIncome()
        {
            _state.Run.Knock.UpgradesBought = 4; // x8 + 1% of Gross/s
            _state.Run.Properties[_garage].Count = 100; // 100/s + box 0.1/s
            Assert.AreEqual(8 + 0.01 * 100.1, Knock(0).Gross, 1e-9);
        }

        // ---- persistence

        [Test]
        public void Persistence_GrowsByStepUpToMax()
        {
            var t = 0.0;
            for (var i = 0; i < 40; i++, t += TwoTapsPerSecond) Knock(t);
            Assert.AreEqual(5, _state.Run.Knock.Persistence, 1e-9);
        }

        [Test]
        public void Persistence_FirstTwoKnocksAreX1ThenGrows()
        {
            Assert.AreEqual(1, Knock(0).Persistence);
            Assert.AreEqual(1, Knock(0.5).Persistence);
            Assert.AreEqual(1.2, Knock(1.0).Persistence, 1e-9);
            Assert.AreEqual(1.4, Knock(1.5).Persistence, 1e-9);
        }

        [Test]
        public void Persistence_SlowTapsDoNotGrow()
        {
            Knock(0);
            Knock(0.8);
            Assert.AreEqual(1, Knock(1.6).Persistence);
        }

        [Test]
        public void Persistence_PauseOfOneSecondResets()
        {
            var t = 0.0;
            for (var i = 0; i < 10; i++, t += TwoTapsPerSecond) Knock(t);
            Assert.Greater(_state.Run.Knock.Persistence, 2);

            var last = t - TwoTapsPerSecond;
            Assert.AreEqual(1, KnockSystem.EffectivePersistence(_balance, _state.Run.Knock, last + 1.0));
            Assert.AreEqual(1, Knock(last + 1.0).Persistence);
        }

        [Test]
        public void Stash_ValueScalesWithPersistence()
        {
            var t = 0.0;
            KnockResult r = default;
            for (var i = 0; i < 25; i++, t += TwoTapsPerSecond) r = Knock(t);
            Assert.AreEqual(5, r.Persistence, 1e-9);
            Assert.AreEqual(5, r.Gross, 1e-9);
        }

        // ---- fatigue

        [Test]
        public void Fatigue_ThirtySecondsOfStashKnockingExhaustsTheHand()
        {
            var t = 0.0;
            for (; t < 29.75; t += TwoTapsPerSecond) Knock(t); // last knock at 29.5
            Assert.IsFalse(KnockSystem.IsExhausted(_state.Run.Knock, t));

            Knock(30);
            Assert.IsTrue(KnockSystem.IsExhausted(_state.Run.Knock, 30.1));
            Assert.AreEqual(45, _state.Run.Knock.ExhaustedUntil, 1e-9);
            Assert.AreEqual(0, _state.Run.Knock.Fatigue);
            Assert.AreEqual(1, _state.Run.Knock.Persistence);
        }

        [Test]
        public void Exhausted_StashKnockPaysX1AndRestartsRestTimer()
        {
            _state.Run.Knock.ExhaustedUntil = 45;
            _state.Run.Knock.LastKnockTime = 30;
            _state.Run.Knock.Persistence = 1;

            var r = Knock(35);

            Assert.IsTrue(r.Exhausted);
            Assert.AreEqual(1, r.Gross, 1e-12);
            Assert.AreEqual(50, _state.Run.Knock.ExhaustedUntil, 1e-9);
            Assert.AreEqual(1, Knock(35.4).Persistence, "persistence must not grow while resting");
            Assert.AreEqual(1, _state.Run.Knock.Persistence);
        }

        [Test]
        public void Exhausted_RestOverAfterFifteenQuietSeconds()
        {
            _state.Run.Knock.ExhaustedUntil = 45;
            _state.Run.Knock.LastKnockTime = 30;

            var r = Knock(45);
            Assert.IsFalse(r.Exhausted);
            Assert.AreEqual(0, _state.Run.Knock.Fatigue);
        }

        [Test]
        public void Exhausted_RentKnockTakesOneTickAndKeepsTimer()
        {
            FillStorage(_box, 50);
            _state.Run.Knock.ExhaustedUntil = 45;
            _state.Run.Knock.LastKnockTime = 30;
            _state.Run.Knock.Persistence = 4;

            var r = Knock(35);

            Assert.AreEqual(KnockPhase.Rent, r.Phase);
            Assert.AreEqual(1, r.Ticks);
            Assert.AreEqual(45, _state.Run.Knock.ExhaustedUntil, 1e-9);
        }

        [Test]
        public void Fatigue_RentKnocksDoNotTire()
        {
            FillStorage(_box, 100);
            FillStorage(_garage, 100);
            var t = 0.0;
            for (var i = 0; i < 40; i++, t += TwoTapsPerSecond) Assert.AreEqual(KnockPhase.Rent, Knock(t).Phase);
            Assert.AreEqual(0, _state.Run.Knock.Fatigue);
        }

        [Test]
        public void Fatigue_DecaysDuringPause()
        {
            var t = 0.0;
            for (var i = 0; i < 21; i++, t += TwoTapsPerSecond) Knock(t); // 20 gaps x 0.5 s = 10
            Assert.AreEqual(10, _state.Run.Knock.Fatigue, 1e-9);

            var last = t - TwoTapsPerSecond;
            Assert.AreEqual(4, KnockSystem.EffectiveFatigue(_balance, _state.Run.Knock, last + 3), 1e-9);
            Assert.AreEqual(0, KnockSystem.EffectiveFatigue(_balance, _state.Run.Knock, last + 10), 1e-9);
        }

        // ---- rent phase

        [Test]
        public void Rent_TakesFloorPersistenceTicksWithTax()
        {
            FillStorage(_box, 10); // 10 ticks, storage 100
            _state.Run.Knock.Persistence = 3.6;
            _state.Run.Knock.LastKnockTime = -0.5;

            var r = Knock(0);

            Assert.AreEqual(KnockPhase.Rent, r.Phase);
            Assert.AreEqual(_box, r.Type);
            Assert.AreEqual(3, r.Ticks);
            Assert.AreEqual(30, r.Gross, 1e-9);
            Assert.AreEqual(15, r.Tax, 1e-9, "start tax is 50%");
            Assert.AreEqual(15, _state.Run.Cash, 1e-9);
            Assert.AreEqual(7, _state.Run.Properties[_box].Ticks);
            Assert.AreEqual(70, _state.Run.Properties[_box].Storage, 1e-9);
        }

        [Test]
        public void Rent_LastTicksEmptyTheStorageExactly()
        {
            FillStorage(_box, 2);
            _state.Run.Properties[_box].Storage = 1.0 / 3.0;
            _state.Run.Knock.Persistence = 5;
            _state.Run.Knock.LastKnockTime = -0.5;

            var r = Knock(0);

            Assert.AreEqual(2, r.Ticks);
            Assert.AreEqual(1.0 / 3.0, r.Gross, 1e-15);
            Assert.AreEqual(0, _state.Run.Properties[_box].Ticks);
            Assert.AreEqual(0, _state.Run.Properties[_box].Storage);
        }

        [Test]
        public void Rent_TargetsFullestStorageThenPricierType()
        {
            FillStorage(_box, 40);
            FillStorage(_garage, 30);
            Assert.AreEqual(_box, KnockSystem.RentTarget(_state.Run));

            _state.Run.Properties[_garage].Ticks = 40;
            Assert.AreEqual(_garage, KnockSystem.RentTarget(_state.Run), "tie goes to the pricier type");
        }

        [Test]
        public void Rent_TaxFollowsGroupStaff()
        {
            FillStorage(_box, 10);
            _state.Run.Groups[0].StaffHired = 2; // -2 and -3 points
            Assert.AreEqual(0.45, TaxSystem.TaxRate(_balance, _state, 0), 1e-12);
            Assert.AreEqual(0.5, TaxSystem.TaxRate(_balance, _state, 1), 1e-12);

            var r = Knock(0);
            Assert.AreEqual(r.Gross * 0.45, r.Tax, 1e-9);
        }

        [Test]
        public void Tax_NeverBelowFloor()
        {
            _state.Run.Groups[0].StaffHired = 4;
            _balance.Economy.TaxStart = 0.10;
            Assert.AreEqual(0.05, TaxSystem.TaxRate(_balance, _state, 0), 1e-12);
        }

        [Test]
        public void Rent_FullStorageAtTwoTapsPerSecond_TakesAboutThirtyKnocks()
        {
            // 02 §2.2: a full storage (100 ticks) is collected in roughly 29-31 knocks.
            StorageSystem.Advance(_balance, _state, 1000); // box fills to 100 ticks (no upkeep: Cash stays 0)
            Assert.AreEqual(100, _state.Run.Properties[_box].Ticks);
            var stored = _state.Run.Properties[_box].Storage;

            var knocks = 0;
            var t = 1000.0;
            while (_state.Run.Properties[_box].Ticks > 0 && knocks < 200)
            {
                Knock(t);
                t += TwoTapsPerSecond;
                knocks++;
            }

            Assert.That(knocks, Is.InRange(29, 31));
            Assert.AreEqual(stored * 0.5, _state.Run.Cash, 1e-9);
            Assert.AreEqual(KnockPhase.Stash, Knock(t).Phase, "empty storages switch to the stash");
        }

        [Test]
        public void Rent_RepaysDebtFirst()
        {
            FillStorage(_box, 10);
            _state.Run.Cash = -20;
            _state.Run.Knock.Persistence = 5;
            _state.Run.Knock.LastKnockTime = -0.5;

            Knock(0); // 5 ticks x 10 = 50 gross, 25 net
            Assert.AreEqual(5, _state.Run.Cash, 1e-9);
            Assert.AreEqual(25, _state.Run.RunEarned, 1e-9);
        }

        [Test]
        public void Knock_TimeGoingBackIsClamped()
        {
            Knock(10);
            Knock(5);
            Assert.AreEqual(10, _state.Run.Knock.LastKnockTime);
        }

        // ---- hand upgrades

        [Test]
        public void BuyUpgrade_InOrderForCash()
        {
            _state.Run.Cash = 650;

            Assert.AreEqual(KnockUpgradeError.None, BuyKnockUpgradeCommand.Execute(_balance, _state));
            Assert.AreEqual(KnockUpgradeError.None, BuyKnockUpgradeCommand.Execute(_balance, _state));
            Assert.AreEqual(KnockUpgradeError.NotEnoughCash, BuyKnockUpgradeCommand.Execute(_balance, _state));

            Assert.AreEqual(2, _state.Run.Knock.UpgradesBought);
            Assert.AreEqual(50, _state.Run.Cash, 1e-9);
            Assert.AreEqual("signet_rings", BuyKnockUpgradeCommand.Next(_balance, _state).Id);
        }

        [Test]
        public void BuyUpgrade_AllBought()
        {
            _state.Run.Knock.UpgradesBought = _balance.Knock.Upgrades.Count;
            _state.Run.Cash = 1e300;
            Assert.IsNull(BuyKnockUpgradeCommand.Next(_balance, _state));
            Assert.AreEqual(KnockUpgradeError.AllBought, BuyKnockUpgradeCommand.Execute(_balance, _state));
        }
    }
}
