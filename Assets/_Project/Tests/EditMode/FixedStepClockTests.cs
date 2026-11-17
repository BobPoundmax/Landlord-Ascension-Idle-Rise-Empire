using Landlord.Core.Timing;
using NUnit.Framework;

namespace Landlord.Core.Tests
{
    public class FixedStepClockTests
    {
        [Test]
        public void Accumulate_LessThanStep_ReturnsZeroAndKeepsRemainder()
        {
            var clock = new FixedStepClock(0.2);
            Assert.AreEqual(0, clock.Accumulate(0.15));
            Assert.AreEqual(0.15, clock.Pending, 1e-9);
        }

        [Test]
        public void Accumulate_CarriesRemainderAcrossFrames()
        {
            var clock = new FixedStepClock(0.2);
            clock.Accumulate(0.15);
            Assert.AreEqual(1, clock.Accumulate(0.15));
            Assert.AreEqual(0.1, clock.Pending, 1e-9);
        }

        [Test]
        public void Accumulate_LongFrame_IsCappedAndDropsBacklog()
        {
            var clock = new FixedStepClock(0.2, maxStepsPerFrame: 5);
            Assert.AreEqual(5, clock.Accumulate(10));
            Assert.AreEqual(0, clock.Pending, 1e-9);
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(double.NaN)]
        public void Accumulate_InvalidDelta_IsIgnored(double delta)
        {
            var clock = new FixedStepClock(0.2);
            Assert.AreEqual(0, clock.Accumulate(delta));
            Assert.AreEqual(0, clock.Pending, 1e-9);
        }
    }
}
