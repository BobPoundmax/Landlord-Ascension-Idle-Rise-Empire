using Landlord.Core.Config;
using Landlord.Core.State;
using Landlord.Core.Systems;
using NUnit.Framework;

namespace Landlord.Core.Tests
{
    public class IncomeAndStorageTests
    {
        private BalanceData _balance;
        private int _box;
        private int _garage;

        [SetUp]
        public void SetUp()
        {
            _balance = BalancePresets.Tuned();
            _box = _balance.IndexOfProperty("box");
            _garage = _balance.IndexOfProperty("garage");
        }

        private GameState NewGame() => GameStateFactory.NewGame(_balance);

        private static void Run(BalanceData balance, GameState state, double seconds, double step)
        {
            var steps = (int)System.Math.Round(seconds / step);
            for (var i = 0; i < steps; i++) StorageSystem.Advance(balance, state, step);
        }

        [Test]
        public void Gross_IsRentTimesCountTimesTierMultiplier()
        {
            var state = NewGame();
            state.Run.Properties[_garage].Count = 3;
            state.Run.Properties[_garage].TiersBought = 2;

            Assert.AreEqual(1.0 * 3 * 4, IncomeSystem.GrossOfType(_balance, state, _garage), 1e-12);
            Assert.AreEqual(0.1 + 12, IncomeSystem.GrossTotal(_balance, state), 1e-12);
        }

        [Test]
        public void Gross_UnownedType_IsZero()
        {
            Assert.AreEqual(0, IncomeSystem.GrossOfType(_balance, NewGame(), _garage));
        }

        // 03 §3.2 example: record 1e15 -> cbrt(1e5) = 46 points -> x1.92.
        [TestCase(0, 0, 1.0)]
        [TestCase(1e10, 1, 1.02)]
        [TestCase(8e10, 2, 1.04)]
        [TestCase(1e15, 46, 1.92)]
        public void PrestigeMultiplier_FollowsStatusPoints(double record, int points, double mult)
        {
            var meta = new MetaState { RecordDonation = record };
            Assert.AreEqual(points, IncomeSystem.StatusPoints(_balance, meta));
            Assert.AreEqual(mult, IncomeSystem.PrestigeMultiplier(_balance, meta), 1e-12);
        }

        [Test]
        public void PrestigeMultiplier_ScalesGross()
        {
            var state = NewGame();
            state.Meta.RecordDonation = 1e15;
            Assert.AreEqual(0.1 * 1.92, IncomeSystem.GrossTotal(_balance, state), 1e-12);
        }

        [Test]
        public void Tick_AddsRentPerTickToStorage()
        {
            var state = NewGame(); // one box: 0.1/s, period 10 s
            StorageSystem.Advance(_balance, state, 9.99);
            Assert.AreEqual(0, state.Run.Properties[_box].Ticks);

            StorageSystem.Advance(_balance, state, 0.01);
            Assert.AreEqual(1, state.Run.Properties[_box].Ticks);
            Assert.AreEqual(1.0, state.Run.Properties[_box].Storage, 1e-9);
        }

        [Test]
        public void Storage_DoesNotChangeCashOrEarned()
        {
            var state = NewGame();
            StorageSystem.Advance(_balance, state, 100);
            Assert.AreEqual(0, state.Run.Cash);
            Assert.AreEqual(0, state.Run.RunEarned);
            Assert.AreEqual(0, state.Meta.LifetimeEarned);
        }

        [Test]
        public void SmallAndLargeSteps_GiveSameResult()
        {
            var online = NewGame();
            var offline = NewGame();
            foreach (var s in new[] { online, offline })
            {
                s.Run.Properties[_garage].Count = 2;
                s.Run.Properties[_balance.IndexOfProperty("room")].Count = 1;
            }

            Run(_balance, online, 600, 0.2);
            Run(_balance, offline, 600, 60);

            for (var i = 0; i < _balance.PropertyCount; i++)
            {
                Assert.AreEqual(offline.Run.Properties[i].Ticks, online.Run.Properties[i].Ticks, _balance.Properties[i].Id);
                Assert.AreEqual(offline.Run.Properties[i].Storage, online.Run.Properties[i].Storage, 1e-6, _balance.Properties[i].Id);
            }
        }

        [Test]
        public void OneHugeStep_EqualsManySteps()
        {
            var a = NewGame();
            var b = NewGame();
            Run(_balance, a, 500, 0.2);
            StorageSystem.Advance(_balance, b, 500);
            Assert.AreEqual(b.Run.Properties[_box].Ticks, a.Run.Properties[_box].Ticks);
            Assert.AreEqual(50, a.Run.Properties[_box].Ticks);
        }

        [Test]
        public void FullStorage_IdlesAtMaxTicks()
        {
            var state = NewGame(); // box: 100 ticks x 10 s = 1000 s to fill
            StorageSystem.Advance(_balance, state, 5000);

            var box = state.Run.Properties[_box];
            Assert.AreEqual(100, box.Ticks);
            Assert.AreEqual(100 * 0.1 * 10, box.Storage, 1e-9);
            Assert.AreEqual(0, box.TickProgress);
            Assert.IsTrue(StorageSystem.IsIdle(_balance, state.Run, _box));
            Assert.AreEqual(0, StorageSystem.SecondsUntilFull(_balance, state.Run, _box));

            StorageSystem.Advance(_balance, state, 1000);
            Assert.AreEqual(100, box.Ticks, "idle storage must not grow");
            Assert.AreEqual(0, box.TickProgress, "idle storage must not accumulate progress");
        }

        [Test]
        public void SecondsUntilFull_BoxIsSeventeenMinutes()
        {
            var state = NewGame();
            Assert.AreEqual(1000, StorageSystem.SecondsUntilFull(_balance, state.Run, _box), 1e-9);
            StorageSystem.Advance(_balance, state, 25);
            Assert.AreEqual(975, StorageSystem.SecondsUntilFull(_balance, state.Run, _box), 1e-9);
        }

        [Test]
        public void TickValue_IsLockedAtTickTime()
        {
            // D-024: upgrades bought later do not re-value rent already in the storage.
            var state = NewGame();
            StorageSystem.Advance(_balance, state, 10);
            var before = state.Run.Properties[_box].Storage;

            state.Run.Properties[_box].TiersBought = 3; // x8 from now on
            Assert.AreEqual(before, state.Run.Properties[_box].Storage);

            StorageSystem.Advance(_balance, state, 10);
            Assert.AreEqual(before + 8 * before, state.Run.Properties[_box].Storage, 1e-9);
        }

        [Test]
        public void UnownedTypes_DoNotTick()
        {
            var state = NewGame();
            StorageSystem.Advance(_balance, state, 1000);
            Assert.AreEqual(0, state.Run.Properties[_garage].Ticks);
            Assert.AreEqual(0, state.Run.Properties[_garage].TickProgress);
        }

        [Test]
        public void PeakGross_TracksMaximum()
        {
            var state = NewGame();
            state.Run.Properties[_garage].Count = 5;
            StorageSystem.Advance(_balance, state, 0.2);
            state.Run.Properties[_garage].Count = 1;
            StorageSystem.Advance(_balance, state, 0.2);
            Assert.AreEqual(5.1, state.Run.PeakGross, 1e-12);
        }

        [Test]
        public void TotalStored_SumsAllStorages()
        {
            var state = NewGame();
            state.Run.Properties[_garage].Count = 1;
            StorageSystem.Advance(_balance, state, 30);
            Assert.AreEqual(3 * 1.0 + 30 * 1.0, StorageSystem.TotalStored(state.Run), 1e-9);
        }
    }
}
