using System.Collections.Generic;
using _Scripts.Dices;
using _Scripts.Interfaces;
using UnityEngine;

namespace _Scripts.Combinations.Rules
{
    [System.Serializable]
    public class DumpRule : ICombinationRule
    {
        [field: SerializeField] public int MinDiceCount { get; private set; } = 1;
        [field: SerializeField] public int MaxDiceCount { get; private set; } = 5;

        public bool Matches(IReadOnlyList<Dice> dices)
        {
            var count = dices.Count;
            if (count < MinDiceCount || count > MaxDiceCount)
                return false;

            foreach (var dice in dices)
            {
                if (dice == null || dice.Data.RolledValue < 0 || dice.Data.RolledValue > 6)
                    return false;
            }

            return true;
        }
    }
}
