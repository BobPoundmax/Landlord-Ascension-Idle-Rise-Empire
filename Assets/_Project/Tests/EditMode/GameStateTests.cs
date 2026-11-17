using Landlord.Core.Config;
using Landlord.Core.State;
using NUnit.Framework;

namespace Landlord.Core.Tests
{
    public class GameStateTests
    {
        [Test]
        public void NewGame_StartsWithOneBoxAndStartCash()
        {
            var balance = BalancePresets.Tuned();
            balance.Economy.StartCash = 42;

            var state = GameStateFactory.NewGame(balance, utcNowTicks: 123);

            Assert.AreEqual(42, state.Run.Cash);
            Assert.AreEqual(123, state.LastSaveUtcTicks);
            Assert.AreEqual(balance.PropertyCount, state.Run.Properties.Count);
            Assert.AreEqual(balance.GroupCount, state.Run.Groups.Count);
            Assert.AreEqual(1, state.Run.Properties[GameStateFactory.IronFloorIndex].Count);
            for (var i = 1; i < state.Run.Properties.Count; i++)
                Assert.AreEqual(0, state.Run.Properties[i].Count, balance.Properties[i].Id);
        }

        [Test]
        public void NewGame_RunCountersAreZero()
        {
            var run = GameStateFactory.NewGame(BalancePresets.Tuned()).Run;

            Assert.AreEqual(0, run.RunEarned);
            Assert.AreEqual(0, run.Clock);
            Assert.AreEqual(0, run.Debt);
            Assert.AreEqual(1, run.Knock.Persistence);
            Assert.AreEqual(0, run.Knock.UpgradesBought);
            foreach (var p in run.Properties)
            {
                Assert.AreEqual(0, p.Storage);
                Assert.AreEqual(0, p.Ticks);
                Assert.AreEqual(0, p.TiersBought);
            }
            foreach (var g in run.Groups)
            {
                Assert.AreEqual(0, g.AutomationStage);
                Assert.AreEqual(0, g.StaffHired);
            }
        }

        [Test]
        public void NewRun_KeepsMetaUntouched()
        {
            var balance = BalancePresets.Tuned();
            var meta = new MetaState { LifetimeEarned = 5e9, ReputationGranted = 10, RecordDonation = 1e10, DonationCount = 1 };

            var run = GameStateFactory.NewRun(balance, meta);

            Assert.AreEqual(5e9, meta.LifetimeEarned);
            Assert.AreEqual(10, meta.ReputationGranted);
            Assert.AreEqual(1, run.Properties[0].Count);
        }

        [Test]
        public void Debt_IsNegativeCash()
        {
            var run = new RunState { Cash = -250 };
            Assert.AreEqual(250, run.Debt);
            run.Cash = 10;
            Assert.AreEqual(0, run.Debt);
        }

        [Test]
        public void Clone_IsDeep()
        {
            var original = GameStateFactory.NewGame(BalancePresets.Tuned());
            original.Meta.LifetimeEarned = 7;

            var copy = original.Clone();
            copy.Run.Cash = 999;
            copy.Run.Properties[0].Count = 50;
            copy.Run.Groups[0].AutomationStage = 2;
            copy.Run.Knock.Fatigue = 12;
            copy.Meta.LifetimeEarned = 8;

            Assert.AreEqual(0, original.Run.Cash);
            Assert.AreEqual(1, original.Run.Properties[0].Count);
            Assert.AreEqual(0, original.Run.Groups[0].AutomationStage);
            Assert.AreEqual(0, original.Run.Knock.Fatigue);
            Assert.AreEqual(7, original.Meta.LifetimeEarned);
        }
    }
}
