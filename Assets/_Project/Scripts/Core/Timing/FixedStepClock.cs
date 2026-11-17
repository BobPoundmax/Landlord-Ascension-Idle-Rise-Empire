using System;

namespace Landlord.Core.Timing
{
    /// <summary>
    /// Accumulates real time and emits fixed logic steps (08_Tech_Unity §2.2: step = 0.2 s).
    /// Pure C#: the same clock drives online play, offline catch-up and the balance simulator.
    /// </summary>
    public sealed class FixedStepClock
    {
        public const double DefaultStepSeconds = 0.2;

        private double _accumulator;

        public FixedStepClock(double stepSeconds = DefaultStepSeconds, int maxStepsPerFrame = 50)
        {
            if (stepSeconds <= 0) throw new ArgumentOutOfRangeException(nameof(stepSeconds));
            if (maxStepsPerFrame <= 0) throw new ArgumentOutOfRangeException(nameof(maxStepsPerFrame));
            StepSeconds = stepSeconds;
            MaxStepsPerFrame = maxStepsPerFrame;
        }

        public double StepSeconds { get; }

        /// <summary>Guards against a "spiral of death" after a long frame; the rest of the time is dropped.</summary>
        public int MaxStepsPerFrame { get; }

        /// <summary>Time accumulated but not yet consumed by a step, in seconds.</summary>
        public double Pending => _accumulator;

        /// <summary>Adds real elapsed time and returns how many fixed steps should run now.</summary>
        public int Accumulate(double deltaSeconds)
        {
            if (deltaSeconds <= 0 || double.IsNaN(deltaSeconds)) return 0;

            _accumulator += deltaSeconds;
            var steps = (int)Math.Floor(_accumulator / StepSeconds);
            if (steps > MaxStepsPerFrame)
            {
                steps = MaxStepsPerFrame;
                _accumulator = 0;
                return steps;
            }

            _accumulator -= steps * StepSeconds;
            return steps;
        }

        public void Reset() => _accumulator = 0;
    }
}
