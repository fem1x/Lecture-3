using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;

namespace _Scripts.UI.Tooltips
{
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class BasicTooltipView : MonoBehaviour, IPointerClickHandler
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

        private const float ShowFadeDurationRatio = 0.36f;
        private const float ShowSlideDistance = 18f;
        private const float HideSlideDistance = 12f;

        [SerializeField] private TMP_Text _content;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TextRevealView _titleReveal;
        [SerializeField] private TextRevealView _textReveal;
        [SerializeField] private RectTransform _arrow;
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private TooltipTermsConfig _termsConfig;
        [SerializeField] private RectTransform _externalTermAnchor;

        [Header("Show Animation")]
        [SerializeField, Min(0f)] private float _showDuration = 0.22f;
        [SerializeField] private Ease _showSlideEase = Ease.OutCubic;
        [SerializeField] private Ease _showFadeEase = Ease.OutQuad;

        [Header("Hide Animation")]
        [SerializeField, Min(0f)] private float _hideDuration = 0.14f;
        [SerializeField] private Ease _hideScaleEase = Ease.InQuad;
        [SerializeField] private Ease _hideSlideEase = Ease.InQuad;
        [SerializeField] private Ease _hideFadeEase = Ease.InQuad;

        private Vector3 _restScale;
        private Vector2 _anchorPosition;
        private Vector2 _direction;
        private float _slideOffset;
        private Tween _transition;
        private Tween _textTransition;
        private Tween _titleTransition;
        private bool _isShowing;
        private bool _isTermTooltip;
        private bool _termsReady;
        private int _shownTermCount;
        private Coroutine _termShowRoutine;
        private readonly List<BasicTooltipView> _termViews = new();
        private readonly List<TooltipTermsConfig.Term> _activeTerms = new();
        private static readonly Regex StyleTag = new(@"<style\s*=\s*[""']?([^""'\s>]+)[""']?\s*>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private readonly Vector3[] _corners = new Vector3[4];
        [Header("SFX")]
        [SerializeField] private string _openSfx = "TooltipOpen";
        [SerializeField] private string _closeSfx = "TooltipClose";

        private ISfxPlayer _sfxPlayer;
        private IObjectResolver _resolver;

        internal event Action DismissRequested;

        [Inject]
        public void Construct(ISfxPlayer sfxPlayer, IObjectResolver resolver)
        {
            _sfxPlayer = sfxPlayer;
            _resolver = resolver;
        }

        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

        private void Awake()
        {
            _restScale = transform.localScale;
            InitializeSpriteAssets(_content.spriteAsset, new HashSet<TMP_SpriteAsset>());
        }

        private static void InitializeSpriteAssets(TMP_SpriteAsset asset, HashSet<TMP_SpriteAsset> initialized)
        {
            if (asset == null || !initialized.Add(asset)) return;

            asset.UpdateLookupTables();
            if (asset.fallbackSpriteAssets == null) return;

            foreach (var fallback in asset.fallbackSpriteAssets)
                InitializeSpriteAssets(fallback, initialized);
        }

        private void OnEnable() => LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;

        private void OnDestroy()
        {
            foreach (var view in _termViews)
                if (view != null) Destroy(view.gameObject);
        }

        private void LateUpdate()
        {
            if (_isShowing && !_isTermTooltip && _activeTerms.Count > 0)
                PositionTermViews();
        }

        private void OnLocaleChanged(Locale locale)
        {
            if (!_isTermTooltip && _isShowing)
                RefreshTermText();
        }

        private void OnDisable()
        {
            _isShowing = false;
            CancelTermShow();
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
            foreach (var view in _termViews)
                view.HideImmediately();
            SetDismissible(false);
            _transition?.Kill();
            _transition = null;
            _textTransition?.Kill();
            _textTransition = null;
            _titleTransition?.Kill();
            _titleTransition = null;
        }

        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

        internal void SetDismissible(bool dismissible) => _canvasGroup.blocksRaycasts = dismissible;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_canvasGroup.blocksRaycasts && eventData.button == PointerEventData.InputButton.Left)
                DismissRequested?.Invoke();
        }

        public void ShowExternalTerms(string text)
        {
            _isShowing = true;
            UpdateTerms(text);
        }

        public void HideExternalTerms()
        {
            _isShowing = false;
            CancelTermShow();
            foreach (var view in _termViews)
            {
                if (view._isShowing) view.Hide();
                else view.HideImmediately();
            }
        }

        public void SetContent(string text, Vector2 direction)
        {
            _content.text = text;
            if (!_isTermTooltip) UpdateTerms(text);
            _direction = direction;

            var nearEdge = (Vector2.one - direction) * 0.5f;
            ((RectTransform)transform).pivot = nearEdge;
            _arrow.anchorMin = nearEdge;
            _arrow.anchorMax = nearEdge;
            _arrow.anchoredPosition = Vector2.zero;
            _arrow.localRotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.up, -direction));
        }

        public void SetTitle(string title)
        {
            if (_title != null)
                _title.text = title;
        }

        public void SetPosition(Vector2 position)
        {
            _anchorPosition = position;
            ApplyPosition();
        }

        public void Show()
        {
            if (_isShowing) return;

            _sfxPlayer.PlayUI(_openSfx, (RectTransform)transform);

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            _isShowing = true;
            ScheduleTermShow();
            _textTransition?.Kill();
            _textTransition = _textReveal.Show().OnComplete(() => _textTransition = null);
            if (_titleReveal != null)
            {
                _titleTransition?.Kill();
                _titleTransition = _titleReveal.Show().OnComplete(() => _titleTransition = null);
            }

            if (_showDuration <= 0f)
            {
                _transition?.Kill();
                _transition = null;
                _canvasGroup.alpha = 1f;
                transform.localScale = _restScale;
                SetSlideOffset(0f);
                return;
            }

            if (_transition == null)
            {
                _canvasGroup.alpha = 0f;
                transform.localScale = _restScale;
                SetSlideOffset(ShowSlideDistance);
            }

            _transition?.Kill();
            var animation = DOTween.Sequence().SetLink(gameObject).SetUpdate(true)
                .Join(DOTween.To(() => _slideOffset, SetSlideOffset, 0f, _showDuration).SetEase(_showSlideEase))
                .Join(_canvasGroup.DOFade(1f, _showDuration * ShowFadeDurationRatio).SetEase(_showFadeEase));

            if (transform.localScale != _restScale)
                animation.Join(transform.DOScale(_restScale, _showDuration).SetEase(Ease.OutCubic));

            _transition = animation.OnComplete(() => _transition = null);
        }

        public void Hide()
        {
            if (!_isShowing) return;

            _sfxPlayer.PlayUI(_closeSfx, (RectTransform)transform);

            _isShowing = false;
            CancelTermShow();
            foreach (var view in _termViews)
            {
                if (view._isShowing) view.Hide();
                else view.HideImmediately();
            }
            SetDismissible(false);
            _textTransition?.Kill();
            _textTransition = null;
            _textReveal.Restore();
            _titleTransition?.Kill();
            _titleTransition = null;
            if (_titleReveal != null)
                _titleReveal.Restore();
            if (_hideDuration <= 0f)
            {
                HideImmediately();
                return;
            }

            _transition?.Kill();
            _transition = DOTween.Sequence().SetLink(gameObject).SetUpdate(true)
                .Join(transform.DOScale(_restScale * 0.93f, _hideDuration).SetEase(_hideScaleEase))
                .Join(DOTween.To(() => _slideOffset, SetSlideOffset, HideSlideDistance, _hideDuration).SetEase(_hideSlideEase))
                .Join(_canvasGroup.DOFade(0f, _hideDuration).SetEase(_hideFadeEase))
                .OnComplete(() =>
                {
                    _transition = null;
                    HideImmediately();
                });
        }

        public void HideImmediately() => gameObject.SetActive(false);

        private void UpdateTerms(string text)
        {
            _activeTerms.Clear();
            foreach (Match match in StyleTag.Matches(text))
            {
                foreach (var term in _termsConfig.Terms)
                {
                    if (!string.Equals(term.Style, match.Groups[1].Value, StringComparison.OrdinalIgnoreCase) ||
                        _activeTerms.Contains(term)) continue;
                    _activeTerms.Add(term);
                    break;
                }
            }

            var directTermCount = _activeTerms.Count;
            for (var i = 0; i < directTermCount; i++)
            {
                foreach (var dependency in _activeTerms[i].Dependencies)
                {
                    var found = false;
                    foreach (var term in _termsConfig.Terms)
                    {
                        if (!string.Equals(term.Style, dependency, StringComparison.OrdinalIgnoreCase)) continue;
                        if (!_activeTerms.Contains(term))
                            _activeTerms.Add(term);
                        found = true;
                        break;
                    }

                    if (!found)
                        throw new InvalidOperationException($"Unknown tooltip term dependency: {dependency}");
                }
            }

            while (_termViews.Count < _activeTerms.Count)
            {
                var parent = _externalTermAnchor != null
                    ? _externalTermAnchor.GetComponentInParent<Canvas>().rootCanvas.transform
                    : transform.parent;
                var view = _resolver.Instantiate(_termsConfig.Prefab, parent);
                view._isTermTooltip = true;
                view.GetComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                ((RectTransform)view.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, _termsConfig.Width);
                _termViews.Add(view);
            }

            RefreshTermText();
            for (var i = _activeTerms.Count; i < _termViews.Count; i++)
                _termViews[i].Hide();
            _shownTermCount = Mathf.Min(_shownTermCount, _activeTerms.Count);
            if (_isShowing)
                ScheduleTermShow();
        }

        private void ScheduleTermShow()
        {
            if (_isTermTooltip || _shownTermCount >= _activeTerms.Count || _termShowRoutine != null) return;
            _termShowRoutine = StartCoroutine(ShowTermsAfterDelay());
        }

        private IEnumerator ShowTermsAfterDelay()
        {
            if (!_termsReady)
            {
                yield return new WaitForSecondsRealtime(_termsConfig.ShowDelay);
                _termsReady = true;
            }
            else
            {
                yield return null;
            }

            while (_shownTermCount < _activeTerms.Count)
            {
                PositionTermViews();
                _termViews[_shownTermCount].Show();
                _shownTermCount++;
                if (_shownTermCount < _activeTerms.Count && _termsConfig.Stagger > 0f)
                    yield return new WaitForSecondsRealtime(_termsConfig.Stagger);
            }
            _termShowRoutine = null;
        }

        private void CancelTermShow()
        {
            if (_termShowRoutine != null)
            {
                StopCoroutine(_termShowRoutine);
                _termShowRoutine = null;
            }
            _termsReady = false;
            _shownTermCount = 0;
        }

        private void RefreshTermText()
        {
            for (var i = 0; i < _activeTerms.Count; i++)
            {
                var term = _activeTerms[i];
                var view = _termViews[i];
                view.gameObject.SetActive(true);
                if (!view._isShowing) view._canvasGroup.alpha = 0f;
                var title = new LocalizedString("String Table", term.TitleKey).GetLocalizedString();
                view.SetTitle($"<style={term.Style}>{title}</style>");
                view.SetContent(new LocalizedString("String Table", term.DescriptionKey).GetLocalizedString(), Vector2.right);
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)view.transform);
            }
        }

        private void PositionTermViews()
        {
            var parent = (RectTransform)_termViews[0].transform.parent;
            var canvas = parent.GetComponent<Canvas>();
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, Vector2.zero, camera, out var screenMin);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, new Vector2(Screen.width, Screen.height), camera, out var screenMax);
            var padding = _termsConfig.ScreenPadding;
            screenMin += Vector2.one * padding;
            screenMax -= Vector2.one * padding;

            var main = _externalTermAnchor != null ? _externalTermAnchor : (RectTransform)transform;
            main.GetWorldCorners(_corners);
            var mainMin = (Vector2)parent.InverseTransformPoint(_corners[0]);
            var mainMax = (Vector2)parent.InverseTransformPoint(_corners[2]);
            var width = 0f;
            var height = _termsConfig.Gap * (_activeTerms.Count - 1);
            for (var i = 0; i < _activeTerms.Count; i++)
            {
                var size = ((RectTransform)_termViews[i].transform).rect.size;
                width = Mathf.Max(width, size.x);
                height += size.y;
            }

            var gap = _termsConfig.Gap;
            var right = mainMax.x + gap;
            var left = mainMin.x - gap - width;
            var preferLeft = _direction.x < 0f;
            var preferredX = preferLeft ? left : right;
            var otherX = preferLeft ? right : left;
            var preferredFits = preferredX >= screenMin.x && preferredX + width <= screenMax.x;
            var aboveFits = mainMax.y + gap + height <= screenMax.y;
            var belowFits = mainMin.y - gap - height >= screenMin.y;
            float x;
            float top;
            Vector2 termDirection;

            if (_externalTermAnchor != null)
            {
                x = left;
                top = Mathf.Clamp((mainMin.y + mainMax.y + height) * 0.5f, Mathf.Min(screenMax.y, screenMin.y + height), screenMax.y);
                termDirection = Vector2.left;
            }
            else if (belowFits || aboveFits)
            {
                x = Mathf.Clamp((mainMin.x + mainMax.x - width) * 0.5f,
                    screenMin.x, Mathf.Max(screenMin.x, screenMax.x - width));
                top = belowFits ? mainMin.y - gap : mainMax.y + gap + height;
                termDirection = belowFits ? Vector2.down : Vector2.up;
            }
            else
            {
                var otherFits = otherX >= screenMin.x && otherX + width <= screenMax.x;
                var fallbackX = preferredFits || !otherFits ? preferredX : otherX;
                x = Mathf.Clamp(fallbackX, screenMin.x, Mathf.Max(screenMin.x, screenMax.x - width));
                termDirection = fallbackX < mainMin.x ? Vector2.left : Vector2.right;
                top = Mathf.Clamp(mainMax.y, Mathf.Min(screenMax.y, screenMin.y + height), screenMax.y);
            }
            for (var i = 0; i < _activeTerms.Count; i++)
            {
                var view = _termViews[i];
                var rect = (RectTransform)view.transform;
                var showArrow = termDirection.y == 0f ||
                                (termDirection.y > 0f ? i == _activeTerms.Count - 1 : i == 0);
                view.SetTermArrow(termDirection, showArrow);
                view.SetPosition(new Vector2(x, top - rect.rect.height * 0.5f));
                top -= rect.rect.height + _termsConfig.Gap;
            }
        }

        private void SetTermArrow(Vector2 direction, bool visible)
        {
            _arrow.gameObject.SetActive(visible);
            var nearEdge = (Vector2.one - direction) * 0.5f;
            _arrow.anchorMin = nearEdge;
            _arrow.anchorMax = nearEdge;
            _arrow.anchoredPosition = Vector2.zero;
            _arrow.localRotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.up, -direction));
        }

        private void SetSlideOffset(float offset)
        {
            _slideOffset = offset;
            ApplyPosition();
        }

        private void ApplyPosition() => transform.localPosition = _anchorPosition - _direction * _slideOffset;
    }
}
