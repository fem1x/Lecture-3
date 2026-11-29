using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using _Scripts.Charms;
using _Scripts.Combinations;
using _Scripts.Configs;
using _Scripts.Data_Transfer.Contexts;
using _Scripts.Dices;
using _Scripts.Managers;
using UnityEngine;
using VContainer;

public class Debugger : MonoBehaviour
{
    // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
    [SerializeField, Tooltip("Automatically record each playthrough to Application.persistentDataPath/PlaytestLogs.")]
    private bool _enableDebug;

    private Bootstrap _bootstrap;
    private GameStateManager _gameState;
    private LevelFlowController _levels;
    private LevelService _levelService;
    private ResourceManager _resources;
    private ScoreManager _score;
    private RepairTokensManager _tokens;
    private DiceRoller _roller;
    private DiceTableController _table;
    private TurnFlowController _turn;
    private CodeLockService _locks;
    private CharmsService _charms;
    private CharmsConveyorService _conveyor;
    private DiceRepairService _repair;
    private DiceUpgradeService _upgrade;
    private readonly List<DiceData> _observedDice = new();
    private readonly Dictionary<int, string> _previousDice = new();
    private string _path;
    private bool _active;
    private bool _failed;
    private int _sequence;
    // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

    [Inject]
    public void Construct(Bootstrap bootstrap, GameStateManager gameState, LevelFlowController levels,
        LevelService levelService, ResourceManager resources, ScoreManager score, RepairTokensManager tokens,
        DiceRoller roller, DiceTableController table, TurnFlowController turn, CodeLockService locks,
        CharmsService charms, CharmsConveyorService conveyor, DiceRepairService repair, DiceUpgradeService upgrade)
    {
        _bootstrap = bootstrap; _gameState = gameState; _levels = levels; _levelService = levelService;
        _resources = resources; _score = score; _tokens = tokens; _roller = roller; _table = table;
        _turn = turn; _locks = locks; _charms = charms; _conveyor = conveyor; _repair = repair; _upgrade = upgrade;
        if (!_enableDebug) return;
        _bootstrap.OnGameStarted += StartSession;
        _gameState.StateChanged += StateChanged;
        _levels.OnLevelStarted += LevelStarted;
        _levels.OnLevelWon += LevelWon;
        _roller.OnRollCompleted += Rolled;
        _turn.OnScoreCalculated += Scored;
        _locks.OnAttemptEvaluated += LockAttempt;
        _conveyor.OnConveyorInitialized += Offered;
        _conveyor.OnConveyorMoved += ConveyorMoved;
        _conveyor.OnChoiceMade += CharmChosen;
        _charms.OnCharmAdded += CharmAdded;
        _charms.OnCharmRemoved += CharmRemoved;
        _tokens.OnTokensCountChange += TokensChanged;
        _repair.OnRepaired += Repaired;
        _upgrade.OnFaceUpgraded += Upgraded;
    }

    private void OnDestroy()
    {
        if (_bootstrap == null || !_enableDebug) return;
        Finish("interrupted");
        _bootstrap.OnGameStarted -= StartSession;
        _gameState.StateChanged -= StateChanged;
        _levels.OnLevelStarted -= LevelStarted;
        _levels.OnLevelWon -= LevelWon;
        _roller.OnRollCompleted -= Rolled;
        _turn.OnScoreCalculated -= Scored;
        _locks.OnAttemptEvaluated -= LockAttempt;
        _conveyor.OnConveyorInitialized -= Offered;
        _conveyor.OnConveyorMoved -= ConveyorMoved;
        _conveyor.OnChoiceMade -= CharmChosen;
        _charms.OnCharmAdded -= CharmAdded;
        _charms.OnCharmRemoved -= CharmRemoved;
        _tokens.OnTokensCountChange -= TokensChanged;
        _repair.OnRepaired -= Repaired;
        _upgrade.OnFaceUpgraded -= Upgraded;
        UnsubscribeDice();
    }

    private void OnApplicationQuit() => Finish("interrupted");

    private void StartSession()
    {
        Finish("interrupted");
        UnsubscribeDice();
        _failed = false;
        _sequence = 0;
        try
        {
            var directory = Path.Combine(Application.persistentDataPath, "PlaytestLogs");
            Directory.CreateDirectory(directory);
            var now = DateTime.Now;
            var index = 1;
            while (true)
            {
                _path = Path.Combine(directory, $"playtest-{now:yyyy-MM-dd}-{index:D3}-{now:HH-mm-ss}.jsonl");
                if (Directory.EnumerateFiles(directory, $"playtest-{now:yyyy-MM-dd}-{index:D3}-*.jsonl").Any())
                {
                    index++;
                    continue;
                }

                using (new FileStream(_path, FileMode.CreateNew, FileAccess.Write)) { }
                break;
            }
            _active = true;
            foreach (var dice in _table.AllDices)
            {
                var data = dice.Data;
                _observedDice.Add(data);
                _previousDice[data.Id] = JsonUtility.ToJson(Snapshot(data));
                data.OnDataChanged += DiceChanged;
            }
            Write("session_start", $"version={Application.version}; unity={Application.unityVersion}; platform={Application.platform}; incomplete_until_session_end=true");
            Debug.Log($"[Playtest] Recording to {_path}");
        }
        catch (Exception ex) { Fail(ex); }
    }

    private void UnsubscribeDice()
    {
        foreach (var dice in _observedDice) dice.OnDataChanged -= DiceChanged;
        _observedDice.Clear();
        _previousDice.Clear();
    }

    private void StateChanged(GameState state)
    {
        if (!_active) return;
        if (state == GameState.GameResult) Finish(_gameState.LastGameResult.ToString());
        else if (state == GameState.MainMenu) Finish("interrupted");
    }

    private void Finish(string result)
    {
        if (!_active) return;
        Write("session_end", result);
        _active = false;
    }

    private void LevelStarted(LevelConfig level) => Write("level_start", $"level={level.name}; order={level.OrderIndex}; quota={level.ScoreQuota}; lock={Name(_locks.CurrentLock)}; config={JsonUtility.ToJson(level)}");
    private void LevelWon(LevelConfig level, TokenRewardData reward) => Write("level_won", $"level={level.name}; base_tokens={reward.LevelTokens}; throws_tokens={reward.ThrowsTokens}; rerolls_tokens={reward.RerollsTokens}; total_tokens={reward.TotalTokens}");
    private void Rolled(bool first, List<Dice> dice) => Write(first ? "throw" : "reroll", "", dice);
    private void LockAttempt(CombinationConfig required, CombinationConfig played, LockBreakResult result, IReadOnlyList<Dice> dice) => Write("lock_attempt", $"required={Name(required)}; played={Name(played)}; result={result}", dice);
    private void Offered() => Write("charm_offers", string.Join("; ", _conveyor.Charms.Select(c => $"{Name(c)}={JsonUtility.ToJson(c)}")));
    private void ConveyorMoved(int index) => Write("conveyor_move", $"index={index}; charm={Name(_conveyor.CurrentCharm)}");
    private void CharmChosen(string action, CharmConfigBase selected, CharmConfigBase removed) => Write("charm_choice", $"action={action}; selected={Name(selected)}; removed={Name(removed)}");
    private void CharmAdded(CharmBase charm) => Write("charm_added", Name(charm.Config));
    private void CharmRemoved(CharmBase charm) => Write("charm_removed", Name(charm.Config));
    private void TokensChanged(int count) => Write("tokens_changed", $"balance={count}");
    private void Repaired(int id, int cost) => Write("repair", $"dice={id}; cost={cost}");
    private void Upgraded(int id, int face, int bonus, int cost) => Write("upgrade", $"dice={id}; face_index={face}; bonus={bonus}; cost={cost}");

    private void Scored(ScoreSequencePlan plan, List<Dice> dice)
    {
        var steps = new List<string>();
        foreach (var step in plan.Steps)
        {
            if (step.Type != ScoreStepType.CharmTrigger) continue;
            var charm = _charms.ActiveCharms.FirstOrDefault(c => c.View != null && c.View.transform == step.SourceTransform);
            steps.Add($"{(charm == null ? "unknown" : Name(charm.Config))}:points={step.BonusPoints},mult={step.BonusMultiplier},x={step.XMultiplier}");
        }
        Write("score", $"combination={Name(plan.Combination)}; points={plan.TotalPoints}; multiplier={plan.TotalMultiplier}; score={plan.TotalScore}; triggers=[{string.Join("; ", steps)}]", dice);
    }

    private void DiceChanged()
    {
        if (!_active) return;
        foreach (var dice in _observedDice)
        {
            var current = JsonUtility.ToJson(Snapshot(dice));
            if (_previousDice[dice.Id] == current) continue;
            var before = _previousDice[dice.Id];
            _previousDice[dice.Id] = current;
            Write("dice_changed", $"before={before}; after={current}");
        }
    }

    private static string Name(UnityEngine.Object obj) => obj == null ? "none" : obj.name;
    private static DiceSnapshot Snapshot(DiceData d) => new DiceSnapshot
    {
        id = d.Id, value = d.RolledValue, face = d.RolledFaceIndex, durability = d.CurrentDurability,
        maxDurability = d.MaxDurability, damage = d.DamageLevel, upgrades = d.UpgradeCount,
        faceBonuses = Enumerable.Range(0, 6).Select(d.GetFaceBonus).ToArray()
    };

    private void Write(string type, string detail, IReadOnlyList<Dice> dice = null)
    {
        if (!_active || _failed) return;
        try
        {
            var entry = new LogEntry
            {
                sequence = ++_sequence, utc = DateTime.UtcNow.ToString("O"), type = type, detail = detail,
                section = _levelService.CurrentSectionIndex, level = _levelService.CurrentLevelIndex,
                score = _score.CurrentScore, quota = _score.ScoreQuota, throwsLeft = _resources.DiceCount,
                rerollsLeft = _resources.RerollsCount, tokens = _tokens.CurrentTokens,
                dice = (dice ?? _table.AllDices).Select(d => Snapshot(d.Data)).ToArray(),
                charms = _charms.ActiveCharms.Select(c => Name(c.Config)).ToArray()
            };
            File.AppendAllText(_path, JsonUtility.ToJson(entry) + "\n", System.Text.Encoding.UTF8);
        }
        catch (Exception ex) { Fail(ex); }
    }

    private void Fail(Exception ex)
    {
        _failed = true;
        _active = false;
        Debug.LogError($"[Playtest] Could not write playtest log '{_path}': {ex}");
    }

    [Serializable] private class DiceSnapshot
    {
        public int id, value, face, durability, maxDurability, damage, upgrades;
        public int[] faceBonuses;
    }
    [Serializable] private class LogEntry
    {
        public int sequence, section, level, score, quota, throwsLeft, rerollsLeft, tokens;
        public string utc, type, detail;
        public DiceSnapshot[] dice;
        public string[] charms;
    }
}
