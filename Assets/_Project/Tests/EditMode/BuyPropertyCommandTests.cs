using Landlord.Core.Commands;
using Landlord.Core.Config;
using Landlord.Core.State;
using NUnit.Framework;

namespace Landlord.Core.Tests
{
    public class BuyPropertyCommandTests
    {
        private BalanceData _balance;
        private GameState _state;
        private int _garage;

        [SetUp]
        public void SetUp()
        {
            _balance = BalancePresets.Tuned();
            _state = GameStateFactory.NewGame(_balance);
            _garage = _balance.IndexOfProperty("garage");
        }

        [Test]
        public void BuyOne_SpendsPriceAndAddsUnit()
        {
            _state.Run.Cash = 150;

            var r = BuyPropertyCommand.Execute(_balance, _state, _garage, BuyAmount.One);

            Assert.IsTrue(r.Success);
            Assert.AreEqual(1, r.Bought);
            Assert.AreEqual(100, r.Cost, 1e-9);
            Assert.AreEqual(50, _state.Run.Cash, 1e-9);
            Assert.AreEqual(1, _state.Run.Properties[_garage].Count);
            Assert.AreEqual(115, r.NextPrice, 1e-9);
        }

        [Test]
        public void BuyOne_NotEnoughCash_ChangesNothing()
        {
            _state.Run.Cash = 99.99;

            var r = BuyPropertyCommand.Execute(_balance, _state, _garage, BuyAmount.One);

            Assert.AreEqual(BuyError.NotEnoughCash, r.Error);
            Assert.AreEqual(0, r.Bought);
            Assert.AreEqual(99.99, _state.Run.Cash);
            Assert.AreEqual(0, _state.Run.Properties[_garage].Count);
        }

        [Test]
        public void BuyTen_IsAllOrNothing()
        {
            var tenCost = Formulas.Cost(_balance.Properties[_garage], _balance.Economy, 0, 10);
            _state.Run.Cash = tenCost - 0.01;

            Assert.AreEqual(BuyError.NotEnoughCash, BuyPropertyCommand.Execute(_balance, _state, _garage, BuyAmount.Ten).Error);
            Assert.AreEqual(0, _state.Run.Properties[_garage].Count);

            _state.Run.Cash = tenCost;
            var r = BuyPropertyCommand.Execute(_balance, _state, _garage, BuyAmount.Ten);
            Assert.IsTrue(r.Success);
            Assert.AreEqual(10, _state.Run.Properties[_garage].Count);
            Assert.AreEqual(0, _state.Run.Cash, 1e-9);
        }

        [Test]
        public void BuyMax_BuysMaxAffordable()
        {
            _state.Run.Cash = 1e6;
            var expected = Formulas.MaxAffordable(_balance.Properties[_garage], _balance.Economy, 0, 1e6);

            var r = BuyPropertyCommand.Execute(_balance, _state, _garage, BuyAmount.Max);

            Assert.IsTrue(r.Success);
            Assert.AreEqual(expected, r.Bought);
            Assert.AreEqual(expected, _state.Run.Properties[_garage].Count);
            Assert.GreaterOrEqual(_state.Run.Cash, 0);
            Assert.Less(_state.Run.Cash, r.NextPrice, "after xMax the next unit must be unaffordable");
        }

        [Test]
        public void BuyMax_CannotAffordOne_Fails()
        {
            _state.Run.Cash = 10;
            var r = BuyPropertyCommand.Execute(_balance, _state, _garage, BuyAmount.Max);
            Assert.AreEqual(BuyError.NotEnoughCash, r.Error);
            Assert.AreEqual(100, r.NextPrice, 1e-9);
        }

        [Test]
        public void Buy_InDebt_Fails()
        {
            _state.Run.Cash = -500;
            Assert.AreEqual(BuyError.NotEnoughCash, BuyPropertyCommand.Execute(_balance, _state, 0, BuyAmount.One).Error);
            Assert.AreEqual(-500, _state.Run.Cash);
        }

        [Test]
        public void Box_CanBeBoughtLikeAnyType()
        {
            // Q-09 (recommendation accepted for MVP): the box is bought like a cursor in Cookie Clicker.
            _state.Run.Cash = 1000;
            var r = BuyPropertyCommand.Execute(_balance, _state, 0, BuyAmount.One);
            Assert.IsTrue(r.Success);
            Assert.AreEqual(15 * 1.15, r.Cost, 1e-9, "the free iron-floor box counts as owned");
            Assert.AreEqual(2, _state.Run.Properties[0].Count);
        }

        [TestCase(-1)]
        [TestCase(18)]
        public void UnknownType_Fails(int type)
        {
            _state.Run.Cash = 1e9;
            Assert.AreEqual(BuyError.UnknownType, BuyPropertyCommand.Execute(_balance, _state, type, BuyAmount.One).Error);
        }

        [Test]
        public void Preview_DoesNotChangeState()
        {
            _state.Run.Cash = 1000;
            var r = BuyPropertyCommand.Preview(_balance, _state, _garage, BuyAmount.Max);
            Assert.IsTrue(r.Success);
            Assert.Greater(r.Bought, 1);
            Assert.AreEqual(1000, _state.Run.Cash);
            Assert.AreEqual(0, _state.Run.Properties[_garage].Count);
        }

        [Test]
        public void PeakCount_FollowsPurchases()
        {
            _state.Run.Cash = 1e6;
            BuyPropertyCommand.Execute(_balance, _state, _garage, BuyAmount.Ten);
            Assert.AreEqual(10, _state.Run.Properties[_garage].PeakCount);
        }

        [Test]
        public void BoughtType_StartsTicking()
        {
            _state.Run.Cash = 100;
            BuyPropertyCommand.Execute(_balance, _state, _garage, BuyAmount.One);
            new Simulation(_balance).Advance(_state, 30);
            Assert.AreEqual(1, _state.Run.Properties[_garage].Ticks);
            Assert.AreEqual(30, _state.Run.Properties[_garage].Storage, 1e-9);
        }
    }
}
