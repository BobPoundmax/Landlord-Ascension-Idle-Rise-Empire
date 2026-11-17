using System;
using Landlord.Core.Config;

namespace Landlord.Core.State
{
    /// <summary>Creates new games and new runs. The only place that knows the starting layout.</summary>
    public static class GameStateFactory
    {
        /// <summary>Index of the "iron floor" type: its first unit is never sold or confiscated (06 §4).</summary>
        public const int IronFloorIndex = 0;

        public static GameState NewGame(BalanceData balance, long utcNowTicks = 0)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            var state = new GameState { LastSaveUtcTicks = utcNowTicks };
            state.Run = NewRun(balance, state.Meta);
            return state;
        }

        /// <summary>
        /// Fresh run after a donation or on a new game: one Cardboard Box with the raccoon tenant (02 §2.2),
        /// start cash from config (Inheritance from the foundation tree is added in S3-4).
        /// </summary>
        public static RunState NewRun(BalanceData balance, MetaState meta)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (meta == null) throw new ArgumentNullException(nameof(meta));

            var run = new RunState { Cash = balance.Economy.StartCash };
            for (var i = 0; i < balance.PropertyCount; i++)
                run.Properties.Add(new PropertyState());
            for (var g = 0; g < balance.GroupCount; g++)
                run.Groups.Add(new GroupState());

            if (balance.PropertyCount > IronFloorIndex)
            {
                var box = run.Properties[IronFloorIndex];
                box.Count = 1;
                box.PeakCount = 1;
            }

            return run;
        }
    }
}
