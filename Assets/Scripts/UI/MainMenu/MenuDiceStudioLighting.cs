using DG.Tweening;
using UnityEngine;

namespace _Scripts.UI.MainMenu
{
    public sealed class MenuDiceStudioLighting : MonoBehaviour
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        [SerializeField] private Light[] _lights;
        [SerializeField] private Light _accentLight;
        [SerializeField, Min(0f)] private float _hoverIntensity = 12f;

        private float[] _intensities;
        private float _reveal;
        private float _accent;
        private Tween _revealTween;
        private Tween _accentTween;
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

        private void Awake()
        {
            _intensities = new float[_lights.Length];
            for (var i = 0; i < _lights.Length; i++)
                _intensities[i] = _lights[i].intensity;
        }

        private void OnDisable()
        {
            _revealTween?.Kill();
            _accentTween?.Kill();
        }

        internal Tween PrepareReveal(float duration, Ease ease)
        {
            _revealTween?.Kill();
            _accentTween?.Kill();
            _reveal = 0f;
            _accent = 0f;
            ApplyIntensity();
            _revealTween = DOTween.To(() => _reveal, value =>
            {
                _reveal = value;
                ApplyIntensity();
            }, 1f, duration).SetEase(ease).SetUpdate(true).SetLink(gameObject);
            return _revealTween;
        }

        internal void SetHover(bool hovered, float duration, Ease ease)
        {
            _accentTween?.Kill();
            _accentTween = DOTween.To(() => _accent, value =>
            {
                _accent = value;
                ApplyIntensity();
            }, hovered ? _hoverIntensity : 0f, duration)
                .SetEase(ease).SetUpdate(true).SetLink(gameObject);
        }

        private void ApplyIntensity()
        {
            for (var i = 0; i < _lights.Length; i++)
                _lights[i].intensity = _intensities[i] * _reveal + (_lights[i] == _accentLight ? _accent : 0f);
        }
    }
}
