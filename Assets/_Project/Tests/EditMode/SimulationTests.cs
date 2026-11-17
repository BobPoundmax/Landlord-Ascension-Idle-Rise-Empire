using Landlord.Core.Config;
using Landlord.Core.State;
using NUnit.Framework;

namespace Landlord.Core.Tests
{
    public class SimulationTests
    {
        private BalanceData _balance;
        private Simulation _sim;

        [SetUp]
        public void SetUp()
        {
            _balance = BalancePresets.Tuned();
            _sim = new Simulation(_balance);
        }

        private GameState NewGameWithBuildings()
        {
            var state = GameStateFactory.NewGame(_balance);
            state.Run.Properties[1].Count = 3;
            state.Run.Properties[2].Count = 2;
            state.Run.Properties[4].Count = 1;
            return state;
        }

        [Test]
        public void Advance_MovesClock()
        {
            var state = GameStateFactory.NewGame(_balance);
            _sim.Advance(state, 0.2);
            _sim.Advance(state, 0.2);
            Assert.AreEqual(0.4, state.Run.Clock, 1e-12);
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void Advance_InvalidDt_DoesNothing(double dt)
        {
            var state = GameStateFactory.NewGame(_balance);
            _sim.Advance(state, dt);
            Assert.AreEqual(0, state.Run.Clock);
            Assert.AreEqual(0, state.Run.Properties[0].TickProgress);
        }

        [Test]
        public void Advance_IsDeterministic()
        {
            var a = NewGameWithBuildings();
            var b = NewGameWithBuildings();
            for (var i = 0; i < 5000; i++)
            {
                _sim.Advance(a, 0.2);
                _sim.Advance(b, 0.2);
            }

            Assert.AreEqual(a.Run.Clock, b.Run.Clock);
            for (var i = 0; i < _balance.PropertyCount; i++)
            {
                Assert.AreEqual(a.Run.Properties[i].Ticks, b.Run.Properties[i].Ticks);
                Assert.AreEqual(a.Run.Properties[i].Storage, b.Run.Properties[i].Storage);
                Assert.AreEqual(a.Run.Properties[i].TickProgress, b.Run.Properties[i].TickProgress);
            }
        }

        [Test]
        public void AdvanceChunked_EqualsOnlineSteps()
        {
            var online = NewGameWithBuildings();
            var offline = NewGameWithBuildings();

            for (var i = 0; i < 3 * 3600 * 5; i++) _sim.Advance(online, 0.2);
            _sim.AdvanceChunked(offline, 3 * 3600, 60, SimMode.Offline);

            Assert.AreEqual(online.Run.Clock, offline.Run.Clock, 1e-6);
            for (var i = 0; i < _balance.PropertyCount; i++)
            {
                Assert.AreEqual(online.Run.Properties[i].Ticks, offline.Run.Properties[i].Ticks, _balance.Properties[i].Id);
                Assert.AreEqual(online.Run.Properties[i].Storage, offline.Run.Properties[i].Storage,
                    1e-9 * (1 + online.Run.Properties[i].Storage), _balance.Properties[i].Id);
            }
        }

        [Test]
        public void AdvanceChunked_RunsTheRemainder()
        {
            var state = GameStateFactory.NewGame(_balance);
            _sim.AdvanceChunked(state, 125, 60, SimMode.Offline);
            Assert.AreEqual(125, state.Run.Clock, 1e-12);
            Assert.AreEqual(12, state.Run.Properties[0].Ticks);
        }

        [Test]
        public void AdvanceChunked_EightHoursIsFast()
        {
            var state = NewGameWithBuildings();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            _sim.AdvanceChunked(state, 8 * 3600, 60, SimMode.Offline);
            watch.Stop();
            Assert.Less(watch.ElapsedMilliseconds, 50, "08 §4: 8 h offline must take < 50 ms");
        }
    }
}
