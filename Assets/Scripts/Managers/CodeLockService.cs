using System;
using System.Collections.Generic;
using _Scripts.Combinations;
using _Scripts.Configs;
using _Scripts.Dices;
using UnityEngine;
using VContainer;

namespace _Scripts.Managers
{
    public enum LockBreakResult
    {
        None,
        Success,
        Forced
    }
    
    public class CodeLockService
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        public event Action<CombinationConfig> OnLockSet;
        public event Action OnLockBroken;
        public event Action<CombinationConfig, CombinationConfig, LockBreakResult, IReadOnlyList<Dice>> OnAttemptEvaluated;
        
        public CombinationConfig CurrentLock { get; private set; }
        public bool IsActive => CurrentLock != null;
        
        private readonly DiceDamageService _damageService;

        [Inject]
        public CodeLockService(DiceDamageService damageService)
        {
            _damageService = damageService;
        }
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

        public void SetLock(LevelConfig levelConfig)
        {
            CurrentLock = levelConfig.HasLock ? levelConfig.GetRandomLock() : null;
            OnLockSet?.Invoke(CurrentLock);
        }

        public LockBreakResult EvaluateAttempt(List<Dice> dices, CombinationConfig playedCombo)
        {
            var result = playedCombo == CurrentLock ? LockBreakResult.Success :
                dices.Count == 5 ? LockBreakResult.Forced : LockBreakResult.None;
            OnAttemptEvaluated?.Invoke(CurrentLock, playedCombo, result, dices);
            return result;
        }

        public void BreakLock(LockBreakResult result, List<Dice> dices)
        {
            CurrentLock = null;
            OnLockBroken?.Invoke();
        }
    }
}
