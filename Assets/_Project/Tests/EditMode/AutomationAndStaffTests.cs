using Landlord.Core.Commands;
using Landlord.Core.Config;
using Landlord.Core.State;
using Landlord.Core.Systems;
using NUnit.Framework;

namespace Landlord.Core.Tests
{
    public class AutomationAndStaffTests
    {
        private BalanceData _balance;
        private GameState _state;
        private const int Box = 0;     // 0.1/s, tick 10 s -> 1.0 per tick
        private const int Garage = 1;
        private const int Room = 2;
        private const int Slums = 0;

        [SetUp]
        public void SetUp()
        {
            _balance = BalancePresets.Tuned();
            _state = GameStateFactory.NewGame(_balance);
        }

        private void Ticks(int count) => StorageSystem.Advance(_balance, _state, 10.0 * count);

        // ---------------------------------------------------------------- shares (D-047)

        [TestCase(1, 20, 10, 10)]  // bouncer: 1 of 2
        [TestCase(2, 20, 15, 5)]   // collector: 3 of 4
        [TestCase(3, 20, 18, 2)]   // agent: 9 of 10
        [TestCase(4, 20, 20, 0)]   // manager: every tick
        public void Share_SendsWholeTicksToCash(int stage, int ticks, int toCash, int toStorage)
        {
            _state.Run.Groups[Slums].AutomationStage = stage;
            Ticks(ticks);

            var box = _state.Run.Properties[Box];
            Assert.AreEqual(toStorage, box.Ticks);
            Assert.AreEqual(toStorage * 1.0, box.Storage, 1e-9);
            Assert.AreEqual(toCash * 1.0 * 0.5, _state.Run.Cash, 1e-9, "taxed at 50%");
            Assert.AreEqual(_state.Run.Cash, _state.Run.RunEarned, 1e-9);
        }

        [Test]
        public void Share_SameForSmallAndLargeSteps()
        {
            _state.Run.Groups[Slums].AutomationStage = 2;
            var other = _state.Clone();
            for (var i = 0; i < 6000; i++) StorageSystem.Advance(_balance, _state, 0.2);
            StorageSystem.Advance(_balance, other, 1200);
            Assert.AreEqual(other.Run.Properties[Box].Ticks, _state.Run.Properties[Box].Ticks);
            Assert.AreEqual(other.Run.Cash, _state.Run.Cash, 1e-9);
        }

        [Test]
        public void Automated_NeverIdlesAndLosesOverflow()
        {
            _state.Run.Groups[Slums].AutomationStage = 1;
            Ticks(400); // 200 to cash, 200 kept but storage holds only 100

            var box = _state.Run.Properties[Box];
            Assert.AreEqual(100, box.Ticks);
            Assert.AreEqual(200 * 0.5, _state.Run.Cash, 1e-9);
            Assert.IsFalse(StorageSystem.IsIdle(_balance, _state.Run, Box));
            Assert.IsTrue(ExpenseSystem.IsWorking(_balance, _state.Run, Box));
        }

        [Test]
        public void NoAutomation_UnchangedBehaviour()
        {
            Ticks(20);
            Assert.AreEqual(20, _state.Run.Properties[Box].Ticks);
            Assert.AreEqual(0, _state.Run.Cash);
        }

        // ---------------------------------------------------------------- buying steps (D-045)

        [Test]
        public void BuyStep_LockedUntilTenBuildingsInGroup()
        {
            _state.Run.Cash = 1e6;
            _state.Run.Properties[Box].Count = 5;
            _state.Run.Properties[Garage].Count = 4;
            Assert.AreEqual(GroupUpgradeError.Locked, BuyAutomationCommand.Execute(_balance, _state, Slums));

            _state.Run.Properties[Room].Count = 1;
            Assert.AreEqual(GroupUpgradeError.None, BuyAutomationCommand.Execute(_balance, _state, Slums));
            Assert.AreEqual(1, _state.Run.Groups[Slums].AutomationStage);
            Assert.AreEqual(1e6 - 13750, _state.Run.Cash, 1e-6, "bouncer of Slums = 1/4 x 50 x 1.1K");
        }

        [Test]
        public void BuyStep_InOrderUntilManager()
        {
            _state.Run.Cash = 1e12;
            _state.Run.Properties[Room].Count = 100;
            for (var i = 0; i < 4; i++)
                Assert.AreEqual(GroupUpgradeError.None, BuyAutomationCommand.Execute(_balance, _state, Slums));
            Assert.AreEqual(GroupUpgradeError.AllBought, BuyAutomationCommand.Execute(_balance, _state, Slums));
            Assert.AreEqual(1e12 - (13.75e3 + 137.5e3 + 13.75e6 + 1.375e9), _state.Run.Cash, 1);
        }

        [Test]
        public void BuyStep_NotEnoughCash()
        {
            _state.Run.Properties[Room].Count = 10;
            _state.Run.Cash = 13749;
            Assert.AreEqual(GroupUpgradeError.NotEnoughCash, BuyAutomationCommand.Execute(_balance, _state, Slums));
            Assert.AreEqual(0, _state.Run.Groups[Slums].AutomationStage);
        }

        [Test]
        public void Manager_CollectsWaitingStoragesOnArrival()
        {
            _state.Run.Properties[Room].Count = 100;
            _state.Run.Groups[Slums].AutomationStage = 3;
            _state.Run.Properties[Box].Storage = 40;
            _state.Run.Properties[Box].Ticks = 40;
            _state.Run.Cash = 1.375e9;

            Assert.AreEqual(GroupUpgradeError.None, BuyAutomationCommand.Execute(_balance, _state, Slums));
            Assert.AreEqual(0, _state.Run.Properties[Box].Ticks);
            Assert.AreEqual(20, _state.Run.Cash, 1e-6, "40 collected at 50% tax");
        }

        [Test]
        public void Step_CoversTypesOpenedLater()
        {
            _state.Run.Groups[Slums].AutomationStage = 4;
            _state.Run.Properties[Garage].Count = 1; // bought after the manager
            StorageSystem.Advance(_balance, _state, 30);
            Assert.AreEqual(0, _state.Run.Properties[Garage].Ticks);
            Assert.Greater(_state.Run.Cash, 0);
        }

        // ---------------------------------------------------------------- tax staff (04 §3.1)

        [Test]
        public void Staff1_NeedsAutomationAndCostsTenMinutesOfGroupGross()
        {
            _state.Run.Properties[Garage].Count = 10; // group gross 10.1/s
            _state.Run.Cash = 1e6;
            Assert.AreEqual(GroupUpgradeError.Locked, HireTaxStaffCommand.Execute(_balance, _state, Slums));

            _state.Run.Groups[Slums].AutomationStage = 1;
            Assert.AreEqual(GroupUpgradeError.None, HireTaxStaffCommand.Execute(_balance, _state, Slums));
            Assert.AreEqual(1e6 - 600 * 10.1, _state.Run.Cash, 1e-6);
            Assert.AreEqual(0.48, TaxSystem.TaxRate(_balance, _state, Slums), 1e-12);
            Assert.AreEqual(0.50, TaxSystem.TaxRate(_balance, _state, 1), 1e-12);
        }

        [Test]
        public void Staff2_Needs50Buildings_Staff3_AllTypes_Staff4_250Buildings()
        {
            _state.Run.Groups[Slums].AutomationStage = 1;
            _state.Run.Groups[Slums].StaffHired = 1;
            _state.Run.Cash = 1e12;
            _state.Run.Properties[Garage].Count = 48; // 49 with the box
            Assert.AreEqual(GroupUpgradeError.Locked, HireTaxStaffCommand.Execute(_balance, _state, Slums));
            _state.Run.Properties[Garage].Count = 49;
            Assert.AreEqual(GroupUpgradeError.None, HireTaxStaffCommand.Execute(_balance, _state, Slums));

            Assert.AreEqual(GroupUpgradeError.Locked, HireTaxStaffCommand.Execute(_balance, _state, Slums), "room not owned");
            _state.Run.Properties[Room].Count = 1;
            Assert.AreEqual(GroupUpgradeError.None, HireTaxStaffCommand.Execute(_balance, _state, Slums));

            Assert.AreEqual(GroupUpgradeError.Locked, HireTaxStaffCommand.Execute(_balance, _state, Slums));
            _state.Run.Properties[Garage].Count = 248;
            Assert.AreEqual(GroupUpgradeError.None, HireTaxStaffCommand.Execute(_balance, _state, Slums));
            Assert.AreEqual(GroupUpgradeError.AllBought, HireTaxStaffCommand.Execute(_balance, _state, Slums));

            Assert.AreEqual(0.35, TaxSystem.TaxRate(_balance, _state, Slums), 1e-12);
        }
    }
}
