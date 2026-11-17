using System;
using Landlord.Services.Timing;
using NUnit.Framework;

namespace Landlord.Core.Tests
{
    public class TimeServiceTests
    {
        private static readonly DateTime Start = new DateTime(2026, 11, 17, 12, 0, 0, DateTimeKind.Utc);

        [Test]
        public void Mock_StandsStillUntilAdvanced()
        {
            var time = new MockTimeService(Start);
            Assert.AreEqual(Start.Ticks, time.UtcNowTicks);
            time.Advance(8 * 3600);
            Assert.AreEqual(Start.AddHours(8), time.UtcNow);
        }

        [Test]
        public void Mock_FrameSetsDeltaAndMovesClock()
        {
            var time = new MockTimeService(Start);
            time.Frame(0.016);
            Assert.AreEqual(0.016, time.DeltaTime, 1e-12);
            Assert.AreEqual(Start.AddMilliseconds(16), time.UtcNow);
        }

        [Test]
        public void Offline_IsTimeSinceLastSave()
        {
            var time = new MockTimeService(Start);
            var saved = time.UtcNowTicks;
            time.Advance(5400);
            Assert.AreEqual(5400, OfflineTime.SecondsSince(saved, time.UtcNowTicks), 1e-6);
        }

        [Test]
        public void Offline_ClockTurnedBack_IsZero()
        {
            // 08 §4.3: now < LastSave -> offline = 0
            var time = new MockTimeService(Start);
            var saved = time.UtcNowTicks;
            time.Advance(-3600);
            Assert.AreEqual(0, OfflineTime.SecondsSince(saved, time.UtcNowTicks));
        }

        [Test]
        public void Offline_IsCappedAtSevenDays()
        {
            var time = new MockTimeService(Start);
            var saved = time.UtcNowTicks;
            time.Advance(30 * 86400);
            Assert.AreEqual(7 * 86400, OfflineTime.SecondsSince(saved, time.UtcNowTicks), 1e-6);
        }

        [Test]
        public void Offline_NoSaveYet_IsZero()
        {
            Assert.AreEqual(0, OfflineTime.SecondsSince(0, Start.Ticks));
        }
    }
}
