using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace _Scripts.UI.Workshop
{
    public enum FaceUpgradeRarity { Unlucky, Normal, Lucky }

    public class FaceUpgradeFeedbackView : MonoBehaviour
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        [SerializeField] private RectTransform _rectTransform;
        [SerializeField] private TMP_Text _text;
        [SerializeField] private Image _background;
        [Tooltip("Показывать локализованное обозначение очков после значения.")]
        [SerializeField] private bool _includePointsText = true;
        [Header("Rarity Colors")]
        [SerializeField] private Color _unluckyColor = new(0.7f, 0.72f, 0.85f);
        [SerializeField] private Color _normalColor = new(1f, 0.85f, 0.55f);
        [SerializeField] private Color _luckyColor = new(1f, 0.42f, 0.2f);
        [Tooltip("Множитель размера текста и плашки для удачного результата. 1 — обычный размер.")]
        [SerializeField, Min(0f)] private float _luckyScaleMultiplier = 1.3f;
        [Header("Movement")]
        [Tooltip("Начальное смещение текста по вертикали от центра грани в единицах UI: положительное значение — вверх, отрицательное — вниз.")]
        [SerializeField] private float _startY;
        [Tooltip("Расстояние от начальной до конечной точки в единицах UI: X — в сторону, Y — вверх.")]
        [SerializeField] private Vector2 _travel = new(12f, 90f);
        [Tooltip("Время перемещения до конечной точки в секундах.")]
        [SerializeField, Min(0.01f)] private float _travelDuration = 0.85f;
        [Tooltip("Кривая скорости перемещения.")]
        [SerializeField] private Ease _travelEase = Ease.OutCubic;

        [Header("Scale: Pop")]
        [Tooltip("Размер текста при появлении. 1 — исходный размер префаба.")]
        [SerializeField] private float _startScale = 0.35f;
        [Tooltip("Размер, до которого текст вырастает при появлении. 1 — исходный размер.")]
        [SerializeField] private float _peakScale = 1.3f;
        [Tooltip("Время увеличения от начального размера до пикового в секундах.")]
        [SerializeField, Min(0.01f)] private float _popDuration = 0.18f;
        [Tooltip("Кривая скорости увеличения текста.")]
        [SerializeField] private Ease _popEase = Ease.OutBack;

        [Header("Scale: Settle")]
        [Tooltip("Размер текста после уменьшения от пикового. 1 — исходный размер.")]
        [SerializeField] private float _endScale = 1f;
        [Tooltip("Время перехода от пикового размера к конечному после появления, в секундах.")]
        [SerializeField, Min(0.01f)] private float _settleDuration = 0.67f;
        [Tooltip("Кривая скорости перехода к конечному размеру.")]
        [SerializeField] private Ease _settleEase = Ease.OutQuad;

        [Header("Random Rotation")]
        [Tooltip("Максимальный начальный наклон в градусах. Угол и направление выбираются случайно; 0 отключает этот наклон.")]
        [SerializeField, Min(0f)] private float _rotationStrength = 12f;
        [Tooltip("Время поворота от случайного начального наклона к меньшему наклону в другую сторону, в секундах.")]
        [SerializeField, Min(0.01f)] private float _rotationDuration = 0.85f;
        [Tooltip("Кривая скорости вращения.")]
        [SerializeField] private Ease _rotationEase = Ease.OutCubic;

        [Header("Tilt Shake")]
        [Tooltip("Максимальный наклон при колебании в градусах. 0 отключает колебание.")]
        [SerializeField, Min(0f)] private float _tiltShakeAmplitude = 5f;
        [Tooltip("Частота колебания в полных циклах в секунду. Колебание затухает за время Rotation Duration.")]
        [SerializeField, Min(0f)] private float _tiltShakeFrequency = 8f;

        [Header("Fade Out")]
        [Tooltip("Задержка от начала эффекта до начала исчезновения текста, в секундах.")]
        [SerializeField, Min(0f)] private float _fadeDelay = 0.45f;
        [Tooltip("Время исчезновения текста в секундах.")]
        [SerializeField, Min(0.01f)] private float _fadeDuration = 0.4f;
        [Tooltip("Кривая скорости исчезновения.")]
        [SerializeField] private Ease _fadeEase = Ease.InQuad;
        [Tooltip("Конечный множитель размера во время Fade Out: 0 полностью сжимает эффект, 1 сохраняет размер.")]
        [SerializeField, Min(0f)] private float _scaleOutMultiplier = 0f;
        [Tooltip("Кривая скорости сжатия во время Fade Out.")]
        [SerializeField] private Ease _scaleOutEase = Ease.InBack;

        private static readonly System.Random RotationRandom = new();
        private readonly LocalizedString _format = new("String Table", "upgrade_face_bonus_feedback");
        private Sequence _sequence;
        private float _backgroundAlpha;
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

        private void Awake() => _backgroundAlpha = _background.color.a;

        public void Show(int bonus, FaceUpgradeRarity rarity, Vector3 origin)
        {
            _sequence?.Kill();
            gameObject.SetActive(true);
            origin.y += _startY;
            _rectTransform.localPosition = origin;
            var scaleMultiplier = rarity == FaceUpgradeRarity.Lucky ? _luckyScaleMultiplier : 1f;
            _rectTransform.localScale = Vector3.one * (_startScale * scaleMultiplier);
            var startRotation = ((float)RotationRandom.NextDouble() * 2f - 1f) * _rotationStrength;
            _rectTransform.localRotation = Quaternion.Euler(0f, 0f, startRotation);
            var backgroundColor = _background.color;
            backgroundColor.a = _backgroundAlpha;
            _background.color = backgroundColor;
            _text.text = _includePointsText ? _format.GetLocalizedString(bonus) : $"+{bonus}";
            _text.color = rarity switch
            {
                FaceUpgradeRarity.Unlucky => _unluckyColor,
                FaceUpgradeRarity.Lucky => _luckyColor,
                _ => _normalColor
            };

            _sequence = DOTween.Sequence().SetLink(gameObject);
            _sequence.Join(_rectTransform.DOLocalMove(origin + (Vector3)_travel, _travelDuration).SetEase(_travelEase).SetLink(gameObject));
            _sequence.Join(DOVirtual.Float(0f, 1f, _rotationDuration, progress =>
            {
                var easedProgress = DOVirtual.EasedValue(0f, 1f, progress, _rotationEase);
                var rotation = Mathf.LerpUnclamped(startRotation, -startRotation * 0.4f, easedProgress);
                var shake = Mathf.Sin(progress * _rotationDuration * _tiltShakeFrequency * 2f * Mathf.PI)
                    * _tiltShakeAmplitude * (1f - progress);
                _rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotation + shake);
            }).SetEase(Ease.Linear).SetLink(gameObject));
            _sequence.Insert(0f, _rectTransform.DOScale(_peakScale * scaleMultiplier, _popDuration).SetEase(_popEase).SetLink(gameObject));
            _sequence.Insert(_popDuration, _rectTransform.DOScale(_endScale * scaleMultiplier, _settleDuration).SetEase(_settleEase).SetLink(gameObject));
            _sequence.Insert(_fadeDelay, _text.DOFade(0f, _fadeDuration).SetEase(_fadeEase).SetLink(gameObject));
            _sequence.Insert(_fadeDelay, _background.DOFade(0f, _fadeDuration).SetEase(_fadeEase).SetLink(gameObject));
            _sequence.Insert(_fadeDelay, _rectTransform.DOScale(_endScale * scaleMultiplier * _scaleOutMultiplier, _fadeDuration).SetEase(_scaleOutEase).SetLink(gameObject));
            _sequence.OnComplete(() => gameObject.SetActive(false));
        }

        public void Hide()
        {
            _sequence?.Kill();
            gameObject.SetActive(false);
        }

        private void OnDisable() => _sequence?.Kill();
    }
}
