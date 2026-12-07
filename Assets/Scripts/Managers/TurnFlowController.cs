using System;
using System.Collections.Generic;
using System.Linq;
using _Scripts.Combinations;
using _Scripts.Data_Transfer.Contexts;
using _Scripts.Dices;
using _Scripts.Interfaces;
using _Scripts.UI;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer;

namespace _Scripts.Managers
{
    public class TurnFlowController : MonoBehaviour
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== ===== 
        [Header("Input")]
        [SerializeField] private InputActionReference _rollAction;

        [Header("Dice Table")]
        [SerializeField] private GameObject _retainingWall;
        [SerializeField] private Collider _tableSurface;

        [Header("SFX")]
        [SerializeField] private string _submitSfx;
        
        private bool _isScoring;
        
        public event Action<ScoreSequencePlan, List<Dice>> OnScoreCalculated;
        public event Action<CombinationConfig, CombinationConfig, LockBreakResult, IReadOnlyList<Dice>> OnLockAttempted;
        
        #region DI
        private DiceTableController _tableController;
        private IScoreCalculator _calculator;
        private ScoreManager _scoreManager;
        private RunStatisticsService _runStatistics;
        private ResourceManager _resourceManager;
        private DiceSpawner _diceSpawner;
        private DiceRoller _diceRoller;
        private LevelFlowController _levelFlowController;
        private ISfxPlayer _sfxPlayer;
        private ScoreSequenceController _scoreSequenceController;
        private CodeLockService _codeLockService;
        private CombinationEvaluator _evaluator;
        private LockSequenceController _lockSequenceController;
        private ReturnSequenceController _returnSequenceController;
        private EndTurnSequenceController _endTurnSequenceController;
        
        [Inject]
        public void Construct(
            DiceTableController tableController,
            IScoreCalculator calculator,
            ScoreManager scoreManager,
            RunStatisticsService runStatistics,
            ResourceManager resourceManager,
            DiceSpawner diceSpawner,
            DiceRoller diceRoller,
            LevelFlowController levelFlowController,
            ISfxPlayer sfxPlayer,
            ScoreSequenceController scoreSequenceController,
            CodeLockService codeLockService,
            CombinationEvaluator evaluator,
            LockSequenceController lockSequenceController,
            ReturnSequenceController returnSequenceController,
            EndTurnSequenceController endTurnSequenceController)
        {
            _tableController = tableController;
            _calculator = calculator;
            _scoreManager = scoreManager;
            _runStatistics = runStatistics;
            _resourceManager = resourceManager;
            _diceSpawner = diceSpawner;
            _diceRoller = diceRoller;
            _levelFlowController = levelFlowController;
            _sfxPlayer = sfxPlayer;
            _scoreSequenceController = scoreSequenceController;
            _codeLockService = codeLockService;
            _evaluator = evaluator;
            _lockSequenceController = lockSequenceController;
            _returnSequenceController = returnSequenceController;
            _endTurnSequenceController = endTurnSequenceController;
        }
        #endregion
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== ===== 

        private void Awake()
        {
            if (_retainingWall != null)
                _retainingWall.SetActive(false);
        }

        private void OnEnable()
        {
            if (_rollAction == null) return;
            
            _rollAction.action.Enable();
            _rollAction.action.performed += HandleRollPerformed;
        }

        private void OnDisable()
        {
            if (_rollAction == null) return;
            
            _rollAction.action.performed -= HandleRollPerformed;
            _rollAction.action.Disable();
        }

        private void HandleRollPerformed(InputAction.CallbackContext ctx) => OnRollButtonClicked();

        public bool IsThrowAction => _tableController.HasPendingDices;
        public bool IsRolling => _diceRoller.IsRolling;
        public event Action OnRollStateChanged
        {
            add => _diceRoller.OnRollStateChanged += value;
            remove => _diceRoller.OnRollStateChanged -= value;
        }
        public event Action OnRollActionChanged
        {
            add => _tableController.OnPendingDicesChanged += value;
            remove => _tableController.OnPendingDicesChanged -= value;
        }
        public bool CanPerformRoll => !SettingsMenuView.BlocksGameplayInput && _diceRoller.CanRoll &&
            !_diceRoller.IsRolling && !_isScoring &&
            (IsThrowAction || (_tableController.HasSelectedDices && _resourceManager.CanReroll));

        public void OnRollButtonClicked()
        {
            if (!CanPerformRoll) return;

            ExecuteRollAsync().Forget();
        }
        
        private async UniTaskVoid ExecuteRollAsync()
        {
            if (_tableController.HasPendingDices)
            {
                await ThrowPendingDicesAsync(_tableController.ExtractPendingDices());
            }
            else
            {
                var selectedDices = _tableController.GetSelectedDices();
                if (selectedDices.Count == 0)
                {
                    Debug.LogWarning("No dice selected for reroll!");
                    return;
                }

                if (!_resourceManager.TryUseReroll()) return;

                foreach (var dice in selectedDices)
                    dice.Data.SetLock(false);

                await _diceRoller.RerollAsync(selectedDices);
            }
        }

        private async UniTask ThrowPendingDicesAsync(List<Dice> dices)
        {
            if (_retainingWall == null)
            {
                await _diceRoller.ThrowAsync(dices);
                return;
            }

            var awaitingLanding = new HashSet<Dice>(dices.Where(dice => dice != null));
            _retainingWall.SetActive(false);

            foreach (var dice in awaitingLanding)
                dice.RollCollisionEntered += OnRollCollisionEntered;

            try
            {
                await _diceRoller.ThrowAsync(dices);
            }
            finally
            {
                foreach (var dice in awaitingLanding)
                    dice.RollCollisionEntered -= OnRollCollisionEntered;
            }

            void OnRollCollisionEntered(Dice dice, Collider collider)
            {
                if (collider != _tableSurface || !awaitingLanding.Remove(dice)) return;

                dice.RollCollisionEntered -= OnRollCollisionEntered;
                if (awaitingLanding.Count == 0 && this != null && isActiveAndEnabled && _retainingWall != null)
                    _retainingWall.SetActive(true);
            }
        }
        
        public void OnScoreButtonClicked()
        {
            if (_diceRoller.IsRolling || _isScoring) return;
            
            var selectedDices = _tableController.GetSelectedDices();
            if (selectedDices.Count == 0) return;
            
            _sfxPlayer.Play(_submitSfx);
            
            ExecuteScoreFlowAsync(selectedDices).Forget();
        }

        private async UniTaskVoid ExecuteScoreFlowAsync(List<Dice> selectedDices)
        {
            _isScoring = true;
            _tableController.SetInteractionLock(true);
    
            if (_codeLockService.IsActive)
                await CodeLockFlow(selectedDices);
            else 
                await StandardFlow(selectedDices);

            _isScoring = false;
            
            if (TryCompleteLevel()) return;
    
            PrepareNextTurn(selectedDices);

            _tableController.SetInteractionLock(false);
            _levelFlowController.CheckDefeatCondition();
        }

        private bool TryCompleteLevel()
        {
            if (!_scoreManager.HasEnoughScore) return false;

            _tableController.SetInteractionLock(false);
            _tableController.DeactivateAllDices();
            _levelFlowController.CompleteLevel();
            return true;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void AddDebugScore(int score)
        {
            if (!_diceRoller.CanRoll || _diceRoller.IsRolling || _isScoring) return;

            _scoreManager.AddScore(score);
            TryCompleteLevel();
        }
#endif

        private async UniTask StandardFlow(List<Dice> selectedDices)
        {
            var scoreSequence = _calculator.Calculate(selectedDices);
            _runStatistics.RecordScore(scoreSequence, selectedDices.Count);
            OnScoreCalculated?.Invoke(scoreSequence, selectedDices);
    
            await _scoreSequenceController.PlaySequenceAsync(scoreSequence);
            await _endTurnSequenceController.ProcessAllDicesAsync(
                selectedDices, forceDegrade: false, destroyCancellationToken, scoreSequence.Combination);
        }

        private async UniTask CodeLockFlow(List<Dice> selectedDices)
        {
            var combination = _evaluator.Evaluate(selectedDices);
            var result = _codeLockService.EvaluateAttempt(selectedDices, combination);
            OnLockAttempted?.Invoke(_codeLockService.CurrentLock, combination, result, selectedDices);
            if (result == LockBreakResult.None)
            {
                Debug.LogWarning("Invalid unlock attempt!");
                return;
            }
            
            await _lockSequenceController.PlaySequenceAsync(selectedDices, result);
            _codeLockService.BreakLock(result, selectedDices);

            if (result == LockBreakResult.Forced)
                await _endTurnSequenceController.ProcessAllDicesAsync(selectedDices, forceDegrade: true, destroyCancellationToken);
            else
                await _returnSequenceController.ReturnAllDiceAsync(selectedDices);
        }

        private void PrepareNextTurn(List<Dice> playedDices)
        {
            int countToReturn = Mathf.Min(playedDices.Count, _resourceManager.DiceCount);
            if (countToReturn > 0)
            {
                var dicesToReturn = playedDices.Take(countToReturn).ToList();
                _tableController.AddPendingDices(dicesToReturn);
                _diceSpawner.ResetDicesToSpawn(_tableController.PendingDices);
        
                var eliminatedDices = playedDices.Skip(countToReturn).ToList();
                foreach (var extraDice in eliminatedDices)
                    extraDice.gameObject.SetActive(false);
            }
            else
            {
                foreach (var dice in playedDices)
                    dice.gameObject.SetActive(false);
            }

            _tableController.ClearSelection();
        }
    }
}
