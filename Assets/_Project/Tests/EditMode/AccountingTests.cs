using Landlord.Core.Config;
using Landlord.Core.Events;
using Landlord.Core.State;
using Landlord.Core.Systems;
using NUnit.Framework;

namespace Landlord.Core.Tests
{
    public class AccountingTests
    {
        private BalanceData _balance;
        private GameState _state;

        [SetUp]
        public void SetUp()
        {
            _balance = BalancePresets.Tuned();
            _state = GameStateFactory.NewGame(_balance);
        }

        [Test]
        public void Ledger_KeepsLastFiftyNewestFirst()
        {
            var ledger = _state.Ledger;
            for (var i = 0; i < 60; i++)
                ledger.Record(i, LedgerKind.BuyProperty, "n" + i, -i);

            Assert.AreEqual(OperationLedger.Capacity, ledger.Count);
            Assert.AreEqual("n59", ledger[0].Detail);
            Assert.AreEqual("n10", ledger[49].Detail);
        }

        [Test]
        public void Snapshot_SplitsAutomationAndFlagsFullStorages()
        {
            const int garage = 1;
            _state.Run.Properties[garage].Count = 10;
            _state.Run.Groups[0].AutomationStage = 1; // bouncer 50%
            _state.Run.Properties[0].Count = 1;
            _state.Run.Properties[0].Ticks = _balance.Economy.MaxTicks;

            var snap = Accounting.Snapshot(_balance, _state);
            Assert.Greater(snap.GrossPerSec, 0);
            Assert.Greater(snap.AutoGrossPerSec, 0);
            Assert.Less(snap.AutoGrossPerSec, snap.GrossPerSec);
            Assert.AreEqual(1, snap.FullStorages);
            Assert.Less(snap.NetPerSec, snap.AfterTaxPerSec);
        }

        [Test]
        public void Snapshot_InterestAppearsWhenInDebt()
        {
            _state.Run.Cash = -1000;
            var snap = Accounting.Snapshot(_balance, _state);
            Assert.Greater(snap.InterestPerSec, 0);
        }
    }
}
