using System.Collections.Generic;
using _Scripts.Combinations;
using _Scripts.Dices;
using UnityEngine;

namespace _Scripts.Managers
{
    public class RunStatisticsService
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        private const string HighscoreKey = "RunStatistics.Highscore";
        private readonly Dictionary<CombinationConfig, int> _combinationCounts = new();

        public int RunHighscore { get; private set; }
        public int AllTimeHighscore { get; private set; } = PlayerPrefs.GetInt(HighscoreKey, 0);
        public bool IsNewHighscore { get; private set; }
        public CombinationConfig MostPlayedCombination { get; private set; }
        public int MostPlayedCombinationCount { get; private set; }
        public int PlayedDiceCount { get; private set; }
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

        public void ResetRun()
        {
            RunHighscore = 0;
            IsNewHighscore = false;
            MostPlayedCombination = null;
            MostPlayedCombinationCount = 0;
            PlayedDiceCount = 0;
            _combinationCounts.Clear();
        }

        public void RecordScore(ScoreSequencePlan plan, int diceCount)
        {
            if (plan.Combination == null) return;

            PlayedDiceCount += diceCount;
            RunHighscore = Mathf.Max(RunHighscore, plan.TotalScore);
            if (plan.TotalScore > AllTimeHighscore)
            {
                AllTimeHighscore = plan.TotalScore;
                IsNewHighscore = true;
                PlayerPrefs.SetInt(HighscoreKey, AllTimeHighscore);
                PlayerPrefs.Save();
            }

            _combinationCounts.TryGetValue(plan.Combination, out var count);
            count++;
            _combinationCounts[plan.Combination] = count;
            if (count > MostPlayedCombinationCount)
            {
                MostPlayedCombination = plan.Combination;
                MostPlayedCombinationCount = count;
            }
        }
    }
}
