using Landlord.Core.Commands;
using Landlord.Core.Config;
using Landlord.Core.State;
using Landlord.Core.Systems;
using NUnit.Framework;

namespace Landlord.Core.Tests
{
    public class BuyTierCommandTests
    {
        private BalanceData _balance;
        private GameState _state;
        private const int Garage = 1;

        [SetUp]
        public void SetUp()
        {
            _balance = BalancePresets.Tuned();
            _state = GameStateFactory.NewGame(_balance);
        }

        [Test]
        public void FirstTier_NeedsOneUnitAndCostsTenBaseCost()
        {
            _state.Run.Cash = 5000;
            Assert.AreEqual(TierError.Locked, BuyTierCommand.Execute(_balance, _state, Garage));

            _state.Run.Properties[Garage].Count = 1;
            Assert.AreEqual(TierError.None, BuyTierCommand.Execute(_balance, _state, Garage));
            Assert.AreEqual(4000, _state.Run.Cash, 1e-9);
            Assert.AreEqual(1, _state.Run.Properties[Garage].TiersBought);
            Assert.AreEqual(2, IncomeSystem.UnitRent(_balance, _state.Run, Garage), 1e-12);
        }

        [Test]
        public void SecondTier_NeedsTenUnits()
        {
            _state.Run.Cash = 1e9;
            _state.Run.Properties[Garage].Count = 9;
            _state.Run.Properties[Garage].TiersBought = 1;
            Assert.AreEqual(TierError.Locked, BuyTierCommand.Execute(_balance, _state, Garage));
            _state.Run.Properties[Garage].Count = 10;
            Assert.AreEqual(TierError.None, BuyTierCommand.Execute(_balance, _state, Garage));
        }

        [Test]
        public void NotEnoughCash_ChangesNothing()
        {
            _state.Run.Properties[Garage].Count = 1;
            _state.Run.Cash = 999;
            Assert.AreEqual(TierError.NotEnoughCash, BuyTierCommand.Execute(_balance, _state, Garage));
            Assert.AreEqual(999, _state.Run.Cash);
            Assert.AreEqual(0, _state.Run.Properties[Garage].TiersBought);
        }

        [Test]
        public void AllBought()
        {
            _state.Run.Properties[Garage].TiersBought = _balance.Tiers.Count;
            Assert.IsNull(BuyTierCommand.Next(_balance, _state, Garage));
            Assert.AreEqual(TierError.AllBought, BuyTierCommand.Execute(_balance, _state, Garage));
        }

        [Test]
        public void TierStaysWhenCountDrops()
        {
            // D-027
            _state.Run.Properties[Garage].Count = 10;
            _state.Run.Properties[Garage].TiersBought = 2;
            _state.Run.Properties[Garage].Count = 3;
            Assert.AreEqual(4, IncomeSystem.UnitRent(_balance, _state.Run, Garage), 1e-12);
        }
    }
}
