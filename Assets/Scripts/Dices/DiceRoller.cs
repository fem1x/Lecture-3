using System;
using System.Collections.Generic;
using System.Linq;
using _Scripts.Configs;
using _Scripts.Managers;
using _Scripts.Utility;
using Cysharp.Threading.Tasks;
using VContainer;
using UnityEngine;
using Random = UnityEngine.Random;

namespace _Scripts.Dices
{
    public class DiceRoller
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== ===== 
        public event Action<bool, List<Dice>> OnRollCompleted; //(isFirstThrow, dices)
        public event Action OnRollStateChanged;
        public bool IsRolling { get; private set; }
        public bool CanRoll { get; private set; } = false;
        
        private readonly DiceRollConfig _config;
        private readonly ResourceManager _resourceManager;
        
        [Inject]
        public DiceRoller(DiceRollConfig config, ResourceManager resourceManager)
        {
            _config = config;
            _resourceManager = resourceManager;
        }
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== ===== 
        
        public void SetCanRoll(bool canRoll) => CanRoll = canRoll;
        
        public async UniTask ThrowAsync(List<Dice> dices)
        {
            if (IsRolling) return;
            await ExecuteRollAsync(dices, _config.FirstRollSettings, true);
        }

        public async UniTask RerollAsync(List<Dice> dices)
        {
            if (IsRolling || dices == null || dices.Count == 0) return;
            await ExecuteRollAsync(dices, _config.RerollSettings, false);
        }
        
        private async UniTask ExecuteRollAsync(List<Dice> dices, DiceThrowSettings settings, bool spendDice)
        {
            IsRolling = true;
            try
            {
                foreach (var dice in dices)
                    if (dice != null) dice.BeginRoll();

                OnRollStateChanged?.Invoke();

                foreach (var dice in dices)
                {
                    if (dice == null) continue;

                    DiceThrow(dice, settings);
                    if (spendDice) //DiceCount
                        _resourceManager.SpendOneDice(); 
                    
                    if (settings.TimeBetweenThrows > 0f)
                        await UniTask.Delay(TimeSpan.FromSeconds(settings.TimeBetweenThrows));
                }

                await UniTask.Delay(TimeSpan.FromSeconds(0.2f));
                await UniTask.WhenAll(dices.Select(ResolveValueWhenStoppedAsync));
            }
            finally
            {
                foreach (var dice in dices)
                    if (dice != null) dice.EndRoll();

                IsRolling = false;
                OnRollStateChanged?.Invoke();
            }

            OnRollCompleted?.Invoke(spendDice, dices);
        }

        private async UniTask ResolveValueWhenStoppedAsync(Dice dice)
        {
            var attempts = 0;
            var stableTime = 0f;

            while (dice != null)
            {
                await UniTask.Yield(PlayerLoopTiming.FixedUpdate);
                if (dice == null) return;

                if (!dice.IsStopped)
                {
                    stableTime = 0f;
                    continue;
                }

                stableTime += Time.fixedDeltaTime;
                if (stableTime < _config.StableDuration) continue;

                if (dice.IsTopFaceAligned(_config.MaxFaceAngle))
                {
                    dice.UpdateValue();
                    return;
                }

                if (attempts >= _config.CorrectionAttempts)
                {
                    dice.AlignTopFace(_config.CorrectionLiftHeight);
                    dice.UpdateValue();
                    return;
                }

                dice.NudgeForSettling(_config.CorrectionUpwardImpulse, _config.CorrectionTorqueImpulse);
                attempts++;
                stableTime = 0f;
            }
        }

        private void DiceThrow(Dice dice, DiceThrowSettings settings)
        {
            var forceMag = Utils.NumberInRange(settings.Force, settings.ForceRandomize);
            var torqueMag = Utils.NumberInRange(settings.Torque, settings.TorqueRandomize);

            var dir = settings.Direction.normalized;
            if (settings.DirectionRandomize > 0f)
            {
                var offset = Random.insideUnitSphere * settings.DirectionRandomize;
                dir = (dir + offset).normalized;
            }

            var force = dir * forceMag;
            var torque = Random.insideUnitSphere.normalized * torqueMag;

            dice.Roll(force, torque);
        }
    }
}
