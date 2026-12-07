using System;
using System.Threading;
using _Scripts.Dices;
using _Scripts.Managers;
using _Scripts.Utility.Extensions;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;
using VContainer;

namespace _Scripts.UI
{
    public class GameResultsView : MonoBehaviour
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        [SerializeField] private CanvasGroup _cg;
        [SerializeField] private SlidingPanelView _slidingPanel;
        [SerializeField] private VictoryShowcaseAnimationView _showcaseView;
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _subtitleText;
        [SerializeField] private TextRevealView _titleReveal;
        [SerializeField] private StaggeredRevealView _bodyReveal;
        [SerializeField] private TMP_Text _runHighscoreText;
        [SerializeField] private GameObject _recordBadge;
        [SerializeField] private TMP_Text _combinationNameText;
        [SerializeField] private TMP_Text _combinationCountText;
        [SerializeField] private TMP_Text _playedDiceText;
        [SerializeField] private Button _mainMenuButton;
        [SerializeField] private Button _restartButton;
        [SerializeField] private float _delayBeforeShow = 0.8f;
        [SerializeField] private float _delayBeforeShowcase = 0.4f;
        [SerializeField, Min(0f)] private float _contentRevealDelay = 0.2f;

        private GameStateManager _gameStateManager;
        private RunStatisticsService _statistics;
        private TransitionService _transitionService;
        private ScreenFadeView _screenFade;
        private LocalizedString _combinationName;
        private readonly LocalizedString _victoryTitle = new("String Table", "results_victory");
        private readonly LocalizedString _defeatTitle = new("String Table", "results_defeat");
        private readonly LocalizedString _victorySubtitle = new("String Table", "results_victory_subtitle");
        private readonly LocalizedString _defeatSubtitle = new("String Table", "results_defeat_subtitle");
        private LocalizedString _resultTitle;
        private LocalizedString _resultSubtitle;
        private CancellationTokenSource _cts;
        private bool _leaving;

        [Inject]
        public void Construct(GameStateManager gameStateManager, RunStatisticsService statistics,
            TransitionService transitionService, ScreenFadeView screenFade)
        {
            _gameStateManager = gameStateManager;
            _statistics = statistics;
            _transitionService = transitionService;
            _screenFade = screenFade;
            _gameStateManager.StateChanged += OnStateChanged;
        }
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        
        private void OnEnable()
        {
            _mainMenuButton.onClick.AddListener(OpenMainMenu);
            _restartButton.onClick.AddListener(Restart);
        }

        private void OnDisable()
        {
            _mainMenuButton.onClick.RemoveListener(OpenMainMenu);
            _restartButton.onClick.RemoveListener(Restart);
            _cts?.Cancel();
            UnbindCombinationName();
            UnbindResultText();
        }

        private void OnDestroy()
        {
            _gameStateManager.StateChanged -= OnStateChanged;
            _cts?.Dispose();
        }

        private void OnStateChanged(GameState state)
        {
            if (state == GameState.GameResult)
            {
                ResetCts();
                _leaving = false;
                SetupView(_gameStateManager.LastGameResult);
                _cg.Hide();
                _slidingPanel.HideInstant();
                _showcaseView.HideInstant();
                gameObject.SetActive(true);
                _titleReveal.Restore();
                _titleText.enabled = false;
                _bodyReveal.Prepare();
                ShowAsync(_cts.Token).Forget();
            }
            else
            {
                _cts?.Cancel();
                HideInstant();
            }
        }

        private void ResetCts()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = new();
        }

        private void SetupView(GameEndType resultType)
        {
            var victory = resultType == GameEndType.Victory;
            UnbindResultText();
            _resultTitle = victory ? _victoryTitle : _defeatTitle;
            _resultSubtitle = victory ? _victorySubtitle : _defeatSubtitle;
            _resultTitle.StringChanged += SetResultTitle;
            _resultSubtitle.StringChanged += SetResultSubtitle;
            _runHighscoreText.text = _statistics.RunHighscore.ToString("N0");
            _recordBadge.SetActive(_statistics.IsNewHighscore);
            _playedDiceText.text = _statistics.PlayedDiceCount.ToString("N0");
            _combinationNameText.text = "—";
            _combinationCountText.gameObject.SetActive(false);

            UnbindCombinationName();
            var combination = _statistics.MostPlayedCombination;
            if (combination == null) return;

            _combinationCountText.text = $"× {_statistics.MostPlayedCombinationCount:N0}";
            _combinationCountText.gameObject.SetActive(true);
            _combinationName = combination.DisplayName;
            _combinationName.StringChanged += SetCombinationName;
        }

        private void SetCombinationName(string value) => _combinationNameText.text = value;

        private void SetResultTitle(string value) => _titleText.text = value;

        private void SetResultSubtitle(string value) => _subtitleText.text = value;

        private void UnbindResultText()
        {
            if (_resultTitle == null) return;
            _resultTitle.StringChanged -= SetResultTitle;
            _resultSubtitle.StringChanged -= SetResultSubtitle;
            _resultTitle = null;
            _resultSubtitle = null;
        }

        private void UnbindCombinationName()
        {
            if (_combinationName == null) return;
            _combinationName.StringChanged -= SetCombinationName;
            _combinationName = null;
        }

        private async UniTaskVoid ShowAsync(CancellationToken token)
        {
            var isCancelled = await UniTask.Delay(TimeSpan.FromSeconds(_delayBeforeShow), ignoreTimeScale: true,
                cancellationToken: token).SuppressCancellationThrow();
            if (isCancelled) return;

            ShowShowcaseWithDelayAsync(token).Forget();
            _cg.interactable = false;
            var slide = _slidingPanel.ShowAsync(token);
            var content = ShowContentAsync(token);
            if (await UniTask.WhenAll(slide, content).SuppressCancellationThrow()) return;

            _cg.interactable = true;
        }

        private async UniTask ShowContentAsync(CancellationToken token)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(_contentRevealDelay), ignoreTimeScale: true,
                cancellationToken: token);

            _titleText.enabled = true;
            var title = _titleReveal.Show();
            await title.ToUniTask(TweenCancelBehaviour.KillAndCancelAwait, token);

            var body = _bodyReveal.Show(0f);
            await body.ToUniTask(TweenCancelBehaviour.KillAndCancelAwait, token);
        }

        private async UniTaskVoid ShowShowcaseWithDelayAsync(CancellationToken token)
        {
            var isCancelled = await UniTask.Delay(TimeSpan.FromSeconds(_delayBeforeShowcase), ignoreTimeScale: true,
                cancellationToken: token).SuppressCancellationThrow();
            if (isCancelled) return;

            await _showcaseView.PlayShowAsync(token).SuppressCancellationThrow();
        }
        
        private void HideInstant()
        {
            _cg.Hide();
            _slidingPanel.HideInstant();
            _showcaseView.HideInstant();
            gameObject.SetActive(false);
        }

        private void OpenMainMenu()
        {
            if (!TryBeginLeaving()) return;
            _transitionService.TransitionToStateAsync(GameState.MainMenu).Forget();
        }

        private void Restart()
        {
            if (TryBeginLeaving())
                RestartAsync().Forget();
        }

        private bool TryBeginLeaving()
        {
            if (_leaving || !_cg.interactable) return false;
            _leaving = true;
            _cg.interactable = false;
            return true;
        }

        private async UniTaskVoid RestartAsync()
        {
            var token = _cts.Token;
            await _screenFade.FadeInAsync();
            if (!token.IsCancellationRequested)
                Bootstrap.RestartScene();
        }
    }
}
