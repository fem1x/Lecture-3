using System.Threading;
using _Scripts.UI;
using _Scripts.UI.Tooltips;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace _Scripts.Charms
{
    public class CharmCardView : MonoBehaviour
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        [Header("Components")]
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private RectTransform _outline;
        [SerializeField] private RectTransform _fill;
        [SerializeField] private RectTransform _layout;
        [SerializeField] private RectTransform _containerSlot;
        [SerializeField] private RectTransform _container;
        [SerializeField] private CanvasGroup _containerCanvasGroup;
        [SerializeField] private TextRevealView _nameReveal;
        [SerializeField] private TextRevealView _descriptionReveal;
        [SerializeField] private BasicTooltipView _termTooltips;

        [Header("UI Elements")]
        [SerializeField] private TMP_Text _nameText;
        [SerializeField] private TMP_Text _descriptionText;
        [SerializeField] private Image _iconImage;
        [SerializeField] private Button _backdropButton;

        [Header("Show Animation")]
        [SerializeField, Min(0f)] private float _backdropShowDuration = 0.6f;
        [SerializeField] private Ease _backdropShowEase = Ease.OutQuint;
        [SerializeField, Min(0f)] private float _outlineShowDuration = 0.68f;
        [SerializeField] private Ease _outlineShowEase = Ease.OutQuint;
        [SerializeField, Min(0f)] private float _containerShowDelay = 0.1f;
        [SerializeField, Min(0f)] private float _containerShowDuration = 0.58f;
        [SerializeField] private Ease _containerHeightShowEase = Ease.OutQuint;
        [SerializeField] private Ease _containerFadeShowEase = Ease.OutQuint;
        [SerializeField, Min(0f)] private float _iconShowDelay = 0.1f;
        [SerializeField, Min(0f)] private float _iconStartScale = 0f;
        [SerializeField, Min(0f)] private float _iconShowDuration = 0.7f;
        [SerializeField] private Ease _iconShowEase = Ease.OutBack;
        [SerializeField, Min(0f)] private float _nameShowDelay = 0.13f;
        [SerializeField, Min(0f)] private float _descriptionShowDelay = 0.72f;

        [Header("Hide Animation")]
        [SerializeField, Min(0f)] private float _hideDuration = 0.25f;
        [SerializeField] private Ease _backdropHideEase = Ease.InCubic;
        [SerializeField] private Ease _outlineHideEase = Ease.InCubic;
        [SerializeField] private Ease _containerHeightHideEase = Ease.InCubic;
        [SerializeField] private Ease _containerFadeHideEase = Ease.InCubic;

        private ISfxPlayer _sfxPlayer;

        [Inject]
        public void Construct(ISfxPlayer sfxPlayer, IObjectResolver resolver)
        {
            _sfxPlayer = sfxPlayer;
            _termTooltips.Construct(sfxPlayer, resolver);
        }

        private Sequence _sequence;
        private Tween _nameTween;
        private Tween _descriptionTween;
        private Vector3 _iconScale;
        private float _outlineHeight;
        private float _outlineTop;
        private float _containerHeight;
        private bool _isHidden = true;
        private bool _nameStarted;
        private bool _descriptionStarted;

        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        private void Awake()
        {
            _iconScale = _iconImage.rectTransform.localScale;
            _outlineTop = _outline.anchoredPosition.y + _outline.rect.height * 0.5f;
            SetHidden();
        }

        private void OnEnable() => _backdropButton.onClick.AddListener(HandleCloseClicked);

        private void OnDisable()
        {
            _backdropButton.onClick.RemoveListener(HandleCloseClicked);
            _termTooltips.HideExternalTerms();
            StopAnimation();
            SetHidden();
        }

        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        public async UniTask ShowAsync(CharmConfigBase config, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            StopAnimation();
            _termTooltips.HideExternalTerms();
            if (_isHidden) _sfxPlayer.PlayUI("CharmCardOpen", (RectTransform)transform);
            _nameText.text = config.Name.GetLocalizedString();
            _descriptionText.text = config.GetDescription();
            _iconImage.sprite = config.Icon;
            UpdateLayout();

            _isHidden = false;
            _nameStarted = false;
            _descriptionStarted = false;
            _canvasGroup.blocksRaycasts = true;
            _canvasGroup.interactable = true;
            _canvasGroup.alpha = 0f;
            _containerCanvasGroup.alpha = 0f;
            SetHeight(_outline, 0f);
            UpdateContentPosition();
            SetHeight(_container, 0f);
            _iconImage.rectTransform.localScale = _iconScale * _iconStartScale;
            _nameText.maxVisibleCharacters = 0;
            _descriptionText.maxVisibleCharacters = 0;

            _sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            _sequence.Insert(0f, _canvasGroup.DOFade(1f, _backdropShowDuration).SetEase(_backdropShowEase).SetLink(gameObject));
            _sequence.Insert(0f, _outline.DOSizeDelta(new Vector2(_outline.sizeDelta.x, _outlineHeight), _outlineShowDuration).SetEase(_outlineShowEase).OnUpdate(UpdateContentPosition).SetLink(gameObject));
            _sequence.Insert(_containerShowDelay, _container.DOSizeDelta(new Vector2(_container.sizeDelta.x, _containerHeight), _containerShowDuration).SetEase(_containerHeightShowEase).SetLink(gameObject));
            _sequence.Insert(_containerShowDelay, _containerCanvasGroup.DOFade(1f, _containerShowDuration).SetEase(_containerFadeShowEase).SetLink(gameObject));
            _sequence.Insert(_iconShowDelay, _iconImage.rectTransform.DOScale(_iconScale, _iconShowDuration).SetEase(_iconShowEase).SetLink(gameObject));
            _sequence.InsertCallback(_nameShowDelay, () => { _nameStarted = true; _nameTween = _nameReveal.Show(); });
            _sequence.InsertCallback(_descriptionShowDelay, () =>
            {
                _descriptionStarted = true;
                _descriptionTween = _descriptionReveal.Show();
                _termTooltips.ShowExternalTerms(_descriptionText.text);
            });
            await UniTask.Yield(PlayerLoopTiming.Update, ct);
        }

        public async UniTask HideAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (_isHidden) return;

            StopAnimation();
            _termTooltips.HideExternalTerms();
            _sfxPlayer.PlayUI("WindowCloseWhoosh", (RectTransform)transform);
            _canvasGroup.interactable = false;
            if (_nameStarted) _nameTween = _nameReveal.Hide();
            else _nameText.maxVisibleCharacters = 0;
            if (_descriptionStarted) _descriptionTween = _descriptionReveal.Hide();
            else _descriptionText.maxVisibleCharacters = 0;
            var sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            _sequence = sequence;
            sequence.Insert(0f, _canvasGroup.DOFade(0f, _hideDuration).SetEase(_backdropHideEase).SetLink(gameObject));
            sequence.Insert(0f, _outline.DOSizeDelta(new Vector2(_outline.sizeDelta.x, 0f), _hideDuration).SetEase(_outlineHideEase).OnUpdate(UpdateContentPosition).SetLink(gameObject));
            sequence.Insert(0f, _container.DOSizeDelta(new Vector2(_container.sizeDelta.x, 0f), _hideDuration).SetEase(_containerHeightHideEase).SetLink(gameObject));
            sequence.Insert(0f, _containerCanvasGroup.DOFade(0f, _hideDuration).SetEase(_containerFadeHideEase).SetLink(gameObject));
            sequence.OnComplete(SetHidden);
            try
            {
                await sequence.ToUniTask(TweenCancelBehaviour.KillAndCancelAwait, ct);
            }
            finally
            {
                if (_sequence == sequence) SetHidden();
            }
        }

        private void UpdateLayout()
        {
            // Resolve ancestor sizes before TMP measures wrapping at the final width.
            Canvas.ForceUpdateCanvases();
            _layout.ForceUpdateRectTransforms();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_layout);
            var contentHeight = LayoutUtility.GetPreferredHeight(_layout);
            _outlineHeight = contentHeight - _fill.sizeDelta.y;
            var outlinePosition = _outline.anchoredPosition;
            outlinePosition.y = _outlineTop - _outlineHeight * 0.5f;
            _outline.anchoredPosition = outlinePosition;
            SetHeight(_outline, _outlineHeight);
            UpdateContentPosition();
            SetHeight(_layout, contentHeight);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_layout);
            _containerHeight = _containerSlot.rect.height;
        }

        private void UpdateContentPosition()
        {
            // Keep the final top edge of the content fixed while the outline grows around its center.
            var position = _layout.anchoredPosition;
            position.y = (_outlineHeight - _outline.rect.height) * 0.5f;
            _layout.anchoredPosition = position;
        }

        private static void SetHeight(RectTransform rect, float height) => rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);

        private void StopAnimation()
        {
            _sequence?.Kill();
            _nameTween?.Kill();
            _descriptionTween?.Kill();
            _sequence = null;
            _nameTween = null;
            _descriptionTween = null;
            _nameReveal.Restore();
            _descriptionReveal.Restore();
        }

        private void SetHidden()
        {
            _isHidden = true;
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.interactable = false;
            _containerCanvasGroup.alpha = 0f;
            SetHeight(_outline, 0f);
            UpdateContentPosition();
            SetHeight(_container, 0f);
            _iconImage.rectTransform.localScale = _iconScale * _iconStartScale;
        }

        private void HandleCloseClicked() => HideAsync(destroyCancellationToken).Forget();
    }
}
