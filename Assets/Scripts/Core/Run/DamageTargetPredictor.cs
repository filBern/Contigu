using System.Collections.Generic;

namespace Contigu.Core
{
    /// <summary>
    /// Read-only prediction of which enemy a placement's damage will touch, made BEFORE RunManager.PlacePiece runs so the presentation
    /// layer can hold the target's HP display at its pre-placement value. Every placement hits the pest the player chose, the front alive one
    /// by default (RunManager.ApplyDamageToEncounter); it never mutates the run.
    /// </summary>
    public static class DamageTargetPredictor
    {
        /// <summary>The enemy indices this placement's damage touches: the targeted enemy only (empty when nothing is alive or no encounter is active).</summary>
        public static List<int> FindDamagedEnemyIndices(RunManager run)
        {
            var result = new List<int>();
            if (!run.HasActiveEncounter)
            {
                return result;
            }
            int target = run.EffectiveTargetIndex;
            if (target >= 0)
            {
                result.Add(target);
            }
            return result;
        }
    }
}
