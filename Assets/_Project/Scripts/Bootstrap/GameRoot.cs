using Landlord.Core.Timing;
using UnityEngine;

namespace Landlord.Bootstrap
{
    /// <summary>
    /// Composition root (08_Tech_Unity §2.1): the only MonoBehaviour with an Update loop.
    /// Systems, services and views get wired here by hand; no DI container.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameRoot : MonoBehaviour
    {
        private const int ActiveFrameRate = 60;

        private FixedStepClock _clock;

        public long TotalSteps { get; private set; }

        private void Awake()
        {
            Application.targetFrameRate = ActiveFrameRate;
            _clock = new FixedStepClock();
        }

        private void Update()
        {
            var steps = _clock.Accumulate(Time.unscaledDeltaTime);
            for (var i = 0; i < steps; i++)
            {
                // Simulation.Advance(state, _clock.StepSeconds) goes here in Sprint 1.
                TotalSteps++;
            }
        }
    }
}
