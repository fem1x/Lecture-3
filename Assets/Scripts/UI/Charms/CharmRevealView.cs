using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace _Scripts.UI.Charms
{
    public class CharmRevealView : MonoBehaviour
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        [SerializeField] private CharmGeneralView _generalView;
        [SerializeField] private Image _unrevealedImage;
        [SerializeField] private RectTransform _revealVisual;
        [SerializeField] private AudioSource _riserSource;
        [SerializeField, Range(0f, 1f)] private float _riserVolume = 0.25f;
        [SerializeField, Min(1f)] private float _riserStartFrequency = 180f;
        [SerializeField, Min(1f)] private float _riserEndFrequency = 900f;
        [SerializeField, Min(0f)] private float _revealShakeDuration = 0.3f;
        [SerializeField, Min(0f)] private float _revealShakeAngle = 8f;
        [SerializeField, Min(0f)] private float _revealShakeFrequency = 12f;
        [SerializeField, Min(0f)] private float _revealFadeDuration = 0.3f;
        [SerializeField] private Ease _revealFadeEase = Ease.InOutQuad;
        [SerializeField, Min(1f)] private float _revealPunchScale = 1.25f;
        [SerializeField, Min(0f)] private float _revealPunchDuration = 0.16f;
        [SerializeField] private Ease _revealPunchEase = Ease.OutBack;
        [SerializeField, Min(0f)] private float _revealSettleDuration = 0.25f;
        [SerializeField] private Ease _revealSettleEase = Ease.OutCubic;

        public bool IsRevealed { get; private set; }
        public bool IsRevealShakeFinished { get; private set; }
        public event Action OnRevealShakeFinished;

        private bool _revealStarted;
        private Vector2 _revealDefaultSize;
        private Quaternion _revealDefaultRotation;
        private Sequence _revealTween;
        private ISfxPlayer _sfxPlayer;
        private AudioClip _riserClip;
        private bool _riserPaused;
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

        [Inject]
        public void Construct(ISfxPlayer sfxPlayer) => _sfxPlayer = sfxPlayer;

        private void OnDisable()
        {
            StopRiser();
            if (_revealStarted && !IsRevealed)
                FinishReveal();
        }

        private void Update()
        {
            if (_riserClip == null) return;
            if (Time.timeScale <= 0f)
            {
                if (!_riserPaused) _riserSource.Pause();
                _riserPaused = true;
                return;
            }

            _riserSource.pitch = Time.timeScale;
            if (_riserPaused) _riserSource.UnPause();
            _riserPaused = false;
        }

        public void Setup()
        {
            var iconColor = _generalView.IconImage.color;
            iconColor.a = 0f;
            _generalView.IconImage.color = iconColor;
            _revealDefaultSize = _revealVisual.sizeDelta;
            _revealDefaultRotation = _revealVisual.localRotation;
            IsRevealed = false;
            IsRevealShakeFinished = false;
            _revealStarted = false;
            var color = _unrevealedImage.color;
            color.a = 1f;
            _unrevealedImage.color = color;
            _unrevealedImage.gameObject.SetActive(true);
        }

        public void Reveal()
        {
            if (_revealStarted) return;
            _revealStarted = true;
            PlayRiser();

            _revealTween = DOTween.Sequence().SetLink(gameObject);
            _revealTween.Append(DOVirtual.Float(0f, 1f, _revealShakeDuration, progress =>
            {
                var phase = progress * _revealShakeDuration * _revealShakeFrequency * 2f * Mathf.PI;
                var angle = Mathf.Sin(phase) * _revealShakeAngle * progress;
                _revealVisual.localRotation = _revealDefaultRotation * Quaternion.Euler(0f, 0f, angle);
            }).SetEase(Ease.Linear));
            _revealTween.AppendCallback(() => _revealVisual.localRotation = _revealDefaultRotation);
            _revealTween.AppendCallback(() =>
            {
                StopRiser();
                _sfxPlayer.PlayUI("CharmRevealEnd", (RectTransform)transform);
                IsRevealShakeFinished = true;
                OnRevealShakeFinished?.Invoke();
            });
            _revealTween.Append(_unrevealedImage.DOFade(0f, _revealFadeDuration).SetEase(_revealFadeEase));
            _revealTween.Insert(_revealShakeDuration,
                _generalView.IconImage.DOFade(1f, _revealFadeDuration).SetEase(_revealFadeEase));
            _revealTween.Insert(_revealShakeDuration,
                _revealVisual.DOSizeDelta(_revealDefaultSize * _revealPunchScale, _revealPunchDuration)
                    .SetEase(_revealPunchEase));
            _revealTween.Insert(_revealShakeDuration + _revealPunchDuration,
                _revealVisual.DOSizeDelta(_revealDefaultSize, _revealSettleDuration).SetEase(_revealSettleEase));
            _revealTween.OnComplete(FinishReveal);
        }

        private void PlayRiser()
        {
            StopRiser();
            if (_revealShakeDuration <= 0f) return;

            const int sampleRate = 44100;
            var samples = new float[Mathf.Max(1, Mathf.CeilToInt(_revealShakeDuration * sampleRate))];
            var phase = 0f;
            var pulsePhase = 0f;
            var filteredNoise = 0f;
            uint noiseState = 0xA341316Cu;
            for (var i = 0; i < samples.Length; i++)
            {
                var progress = (float)i / samples.Length;
                var frequency = Mathf.Lerp(_riserStartFrequency, _riserEndFrequency, progress * progress);
                phase += 2f * Mathf.PI * frequency / sampleRate;
                pulsePhase += 2f * Mathf.PI * Mathf.Lerp(7f, 24f, progress * progress) / sampleRate;
                noiseState ^= noiseState << 13;
                noiseState ^= noiseState >> 17;
                noiseState ^= noiseState << 5;
                var noise = (noiseState / (float)uint.MaxValue) * 2f - 1f;
                filteredNoise += (noise - filteredNoise) * Mathf.Lerp(0.04f, 0.4f, progress);

                var pulse = 0.7f + 0.3f * Mathf.Sin(pulsePhase);
                var tone = Mathf.Sin(phase) * 0.24f
                           + Mathf.Sin(phase * 2.01f) * 0.12f
                           + Mathf.Sin(phase * 3.02f) * 0.05f;
                var air = filteredNoise * Mathf.Lerp(0.08f, 0.38f, progress);
                var envelope = Mathf.SmoothStep(0f, 1f, Mathf.Min(progress * 8f, (1f - progress) * 20f));
                samples[i] = (tone * pulse + air) * envelope * Mathf.Lerp(0.35f, 1f, progress);
            }

            _riserClip = AudioClip.Create("CharmRevealRiser", samples.Length, 1, sampleRate, false);
            _riserClip.SetData(samples, 0);
            _riserSource.clip = _riserClip;
            _riserSource.volume = _riserVolume;
            _riserSource.pitch = Mathf.Max(Time.timeScale, 0.01f);
            _riserSource.Play();
        }

        private void StopRiser()
        {
            _riserSource.Stop();
            _riserPaused = false;
            _riserSource.clip = null;
            if (_riserClip != null)
                Destroy(_riserClip);
            _riserClip = null;
        }

        private void FinishReveal()
        {
            _revealTween?.Kill();
            _revealTween = null;
            _revealVisual.sizeDelta = _revealDefaultSize;
            _revealVisual.localRotation = _revealDefaultRotation;
            _unrevealedImage.gameObject.SetActive(false);
            var iconColor = _generalView.IconImage.color;
            iconColor.a = 1f;
            _generalView.IconImage.color = iconColor;
            IsRevealed = true;
            IsRevealShakeFinished = true;
        }
    }
}
