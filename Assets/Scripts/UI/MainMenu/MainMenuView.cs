using _Scripts.Dices;
using _Scripts.Managers;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VContainer;

namespace _Scripts.UI.MainMenu
{
    public sealed class MainMenuView : MonoBehaviour
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        [SerializeField] private CanvasGroup _cg;
        [SerializeField] private CanvasGroup _actions;
        [SerializeField] private Button _playButton;
        [SerializeField] private Button _settingsButton;
        [SerializeField] private Button _exitButton;
        [SerializeField] private StaggeredRevealView _entrance;
        [SerializeField] private MenuDiceShowcase _showcase;
        [SerializeField] private CanvasGroup _fog;
        [SerializeField] private MainMenuSequenceConfig _sequenceConfig;

        [Header("Web start screen")]
        [SerializeField] private GameObject _webStartScreen;
        [SerializeField] private Button _webStartButton;
        [SerializeField] private CanvasGroup _webStartPrompt;
        [SerializeField] private TextRevealView _webStartText;
        [SerializeField] private CanvasGroup _webStartSubPrompt;
        [SerializeField] private TextRevealView _webStartSubText;

        [Header("Quit dialog")]
        [SerializeField] private CanvasGroup _quitDialog;
        [SerializeField] private RectTransform _quitCard;
        [SerializeField] private Button _backButton;
        [SerializeField] private Button _confirmExitButton;

        [Header("Fade transition")] 
        [SerializeField] private float _inTime = 0.5f;
        [SerializeField] private Ease _inEase = Ease.InOutCubic;
        [Space]
        [SerializeField] private float _outTime = 2f;
        [SerializeField] private Ease _outEase = Ease.OutQuad;
        
        
        private GameStateManager _gameStateManager;
        private Bootstrap _bootstrap;
        private SettingsMenuView _settings;
        private ScreenFadeView _screenFade;
        private ISfxPlayer _sfx;
        private MusicPlayer _musicPlayer;
        private Sequence _dialogTween;
        private Sequence _menuEntrance;
        private Tween _menuScreenFade;
        private double? _menuStartTime;
        private Vector2 _quitCardPosition;
        private bool _starting;
        private bool _settingsActive;
        private bool _waitingForWebStart;
        private bool _webStartAccepted;
        private Tween _webPromptTween;

        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        [Inject]
        public void Construct(GameStateManager gameStateManager, Bootstrap bootstrap,
            SettingsMenuView settings, ScreenFadeView screenFade, ISfxPlayer sfx, MusicPlayer musicPlayer)
        {
            _gameStateManager = gameStateManager;
            _bootstrap = bootstrap;
            _settings = settings;
            _screenFade = screenFade;
            _sfx = sfx;
            _musicPlayer = musicPlayer;
            _gameStateManager.StateChanged += OnStateChanged;
            _playButton.onClick.AddListener(Play);
            _settingsButton.onClick.AddListener(OpenSettings);
            _exitButton.onClick.AddListener(OpenQuit);
            _backButton.onClick.AddListener(CloseQuit);
            _confirmExitButton.onClick.AddListener(Quit);
            _webStartButton.onClick.AddListener(StartWebMenu);
        }

        private void Awake()
        {
            _quitCardPosition = _quitCard.anchoredPosition;
            _fog.alpha = 0f;
        }

        private void OnDisable()
        {
            _dialogTween?.Kill();
            _menuEntrance?.Kill();
            _menuScreenFade?.Kill();
            _webPromptTween?.Kill();
        }

        private void OnDestroy()
        {
            if (_gameStateManager != null)
                _gameStateManager.StateChanged -= OnStateChanged;
            _playButton.onClick.RemoveListener(Play);
            _settingsButton.onClick.RemoveListener(OpenSettings);
            _exitButton.onClick.RemoveListener(OpenQuit);
            _backButton.onClick.RemoveListener(CloseQuit);
            _confirmExitButton.onClick.RemoveListener(Quit);
            _webStartButton.onClick.RemoveListener(StartWebMenu);
        }

        private void Update()
        {
            UpdateEntrance();

            if (_settingsActive && !SettingsMenuView.BlocksGameplayInput)
            {
                _settingsActive = false;
                SetActionsEnabled(true);
                Select(_settingsButton);
            }

            if (_quitDialog.gameObject.activeSelf && _quitDialog.interactable &&
                Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                CloseQuit();

            if (!_actions.interactable || Mouse.current == null)
            {
                _showcase.SetButtonHover(false, false);
                return;
            }

            var pointer = Mouse.current.position.ReadValue();
            _showcase.SetButtonHover(IsHovered(_playButton, pointer), IsHovered(_exitButton, pointer));
        }

        private static bool IsHovered(Button button, Vector2 pointer) =>
            button.isActiveAndEnabled && button.IsInteractable() &&
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)button.transform, pointer);

        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        private void OnStateChanged(GameState state)
        {
            var visible = state == GameState.MainMenu;
            if (!visible)
            {
                _waitingForWebStart = false;
                _webPromptTween?.Kill();
                _webStartScreen.SetActive(false);
                if (gameObject.activeSelf && !_starting)
                {
                    _musicPlayer.FadeOutMenu(_inTime);
                    if (_menuScreenFade != null)
                        _screenFade.FadeOutAsync().Forget();
                }

                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            _starting = false;
            _settingsActive = false;
            _dialogTween?.Kill();
            _quitDialog.gameObject.SetActive(false);
            _cg.interactable = true;
            _cg.blocksRaycasts = true;
            SetActionsEnabled(true);
            _playButton.interactable = false;
            _settingsButton.interactable = false;
            _exitButton.interactable = false;
            _musicPlayer.FadeOutGameplay(_screenFade.FadeInDuration);
            PrepareEntrance();
            _waitingForWebStart = !_webStartAccepted;
            if (_waitingForWebStart)
            {
                _webStartScreen.SetActive(true);
                _webStartPrompt.alpha = 1f;
                _webStartSubPrompt.alpha = 1f;
                _webPromptTween = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                    .Append(_webStartText.Show())
                    .Insert(0.2f, _webStartSubText.Show())
                    .OnComplete(() =>
                    {
                        _webPromptTween = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                            .Join(_webStartPrompt.DOFade(0.45f, 1.1f).SetEase(Ease.InOutSine).SetUpdate(true).SetLink(gameObject))
                            .Join(_webStartSubPrompt.DOFade(0.45f, 1.1f).SetEase(Ease.InOutSine).SetUpdate(true).SetLink(gameObject))
                            .SetLoops(-1, LoopType.Yoyo);
                    });
            }
            Select(null);
        }

        private void StartWebMenu()
        {
            if (!_waitingForWebStart || _webStartAccepted) return;
            _webStartAccepted = true;
            _sfx.Play("WebStart");
            _webPromptTween?.Kill();
            _webPromptTween = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Join(_webStartText.Hide())
                .Join(_webStartSubText.Hide())
                .OnComplete(() =>
                {
                    _webStartScreen.SetActive(false);
                    _waitingForWebStart = false;
                });
        }

        private void PrepareEntrance()
        {
            _menuEntrance?.Kill();
            _menuStartTime = null;
            _fog.alpha = 0f;
            _menuEntrance = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .SetAutoKill(false).Pause().OnKill(() => _menuEntrance = null);
            _menuEntrance.Join(_showcase.Show(_sequenceConfig));
            _menuEntrance.Join(_entrance.Show(_sequenceConfig.ElementsDelay, OnElementReveal, duration: _sequenceConfig.ElementsDuration,
                stagger: _sequenceConfig.ElementsStagger, fadeEase: _sequenceConfig.ElementsFadeEase,
                scaleEase: _sequenceConfig.ElementsScaleEase));
            _menuEntrance.Insert(_sequenceConfig.BackgroundDelay, _fog.DOFade(1f, _sequenceConfig.BackgroundDuration)
                .SetEase(_sequenceConfig.BackgroundEase).SetUpdate(true).SetLink(_fog.gameObject));
            _menuScreenFade = _screenFade.CreateFadeOutTween().SetAutoKill(false).Pause()
                .OnKill(() => _menuScreenFade = null);
        }

        private void OnElementReveal(RectTransform element)
        {
            if (_playButton.transform.IsChildOf(element))
            {
                _playButton.interactable = true;
                if (_actions.interactable)
                    Select(_playButton);
            }
            else if (_settingsButton.transform.IsChildOf(element))
                _settingsButton.interactable = true;
            else if (_exitButton.transform.IsChildOf(element))
                _exitButton.interactable = true;
        }

        private void UpdateEntrance()
        {
            if (_waitingForWebStart || (_menuEntrance == null && _menuScreenFade == null)) return;

            // Schedule on the first update so scene initialization cannot consume the music intro.
            _menuStartTime ??= _starting ? AudioSettings.dspTime : _musicPlayer.ScheduleMenu();
            var elapsed = (float)(AudioSettings.dspTime - _menuStartTime.Value);
            if (elapsed <= 0f) return;

            SeekEntrance(_menuEntrance, elapsed);
            SeekEntrance(_menuScreenFade, elapsed);
        }

        private static void SeekEntrance(Tween tween, float elapsed)
        {
            if (tween == null) return;

            tween.GotoWithCallbacks(elapsed);
            if (tween.IsComplete())
                tween.Kill();
        }

        private void Play()
        {
            if (!_actions.interactable || _starting) return;
            _starting = true;
            _musicPlayer.FadeOutMenu(_inTime);
            SetActionsEnabled(false);
            Select(null);

            // Finish the reveal before its timeline can overwrite the roll pose.
            _menuEntrance?.Complete(withCallbacks: false);
            _menuEntrance?.Kill();
            _showcase.PlayRoll();
            PlayAsync().Forget();
        }

        private async UniTaskVoid PlayAsync()
        {
            var token = this.GetCancellationTokenOnDestroy();
            var game = _bootstrap;
            var fade = _screenFade;
            await fade.FadeInAsync(time: _inTime, ease: _inEase);
            if (token.IsCancellationRequested) return;
            if (isActiveAndEnabled && _gameStateManager.CurrentState == GameState.MainMenu)
            {
                game.StartGame();
            }
            await fade.FadeOutAsync(time: _outTime, ease: _outEase);
        }

        private void OpenSettings()
        {
            if (!_actions.interactable) return;
            _settingsActive = true;
            _settings.Show();
            SetActionsEnabled(false);
        }

        private void OpenQuit()
        {
            if (!_actions.interactable) return;
            SetActionsEnabled(false);
            _quitDialog.gameObject.SetActive(true);
            _quitDialog.alpha = 0f;
            _quitDialog.interactable = false;
            _quitCard.anchoredPosition = _quitCardPosition + Vector2.down * 16f;
            Select(null);

            _dialogTween?.Kill();
            _dialogTween = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            _dialogTween.Join(_quitDialog.DOFade(1f, 0.24f).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(gameObject));
            _dialogTween.Join(_quitCard.DOAnchorPos(_quitCardPosition, 0.24f).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject));
            _dialogTween.OnComplete(() =>
            {
                _quitDialog.interactable = true;
                Select(_backButton);
            });
        }

        private void CloseQuit()
        {
            if (!_quitDialog.interactable) return;
            _quitDialog.interactable = false;
            Select(null);

            _dialogTween?.Kill();
            _dialogTween = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            _dialogTween.Join(_quitDialog.DOFade(0f, 0.16f).SetEase(Ease.InQuad).SetUpdate(true).SetLink(gameObject));
            _dialogTween.Join(_quitCard.DOAnchorPos(_quitCardPosition + Vector2.down * 8f, 0.16f)
                .SetEase(Ease.InQuad).SetUpdate(true).SetLink(gameObject));
            _dialogTween.OnComplete(() =>
            {
                _quitDialog.gameObject.SetActive(false);
                SetActionsEnabled(true);
                Select(_exitButton);
            });
        }

        private void Quit()
        {
            if (_quitDialog.interactable)
                Application.Quit();
        }

        private void SetActionsEnabled(bool enabled)
        {
            _actions.interactable = enabled;
            _actions.blocksRaycasts = enabled;
            _showcase.SetInteractionEnabled(enabled);
        }

        private static void Select(Button button)
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(button != null ? button.gameObject : null);
        }

    }
}
