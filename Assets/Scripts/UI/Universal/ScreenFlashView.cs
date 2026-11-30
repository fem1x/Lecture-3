using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace _Scripts.UI
{
    public class ScreenFlashView : MonoBehaviour
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        [SerializeField] private Image _image;
        [SerializeField] private Ease _inEase = Ease.OutCubic;
        [SerializeField] private Ease _outEase = Ease.OutCubic;
        [SerializeField] private Color _colorDefault = Color.white;
        [SerializeField, Range(0f, 1f)] private float _alpha = 0.5f;
        [SerializeField, Min(0f)] private float _inTime = 0.02f;
        [SerializeField, Min(0f)] private float _outTime = 0.75f;
        private Sequence _flash;
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

        private void OnDisable()
        {
            _flash?.Kill();
            var color = _image.color;
            color.a = 0f;
            _image.color = color;
        }

        public void FlashConfigured()
        {
            gameObject.SetActive(true);
            DoFlash(_colorDefault, _alpha, _inTime, _outTime, true);
        }
        
        public void DoFlash(Color color=default, float alpha=0.5f, float inTime=0.02f, float outTime=0.75f, bool unscaledTime=false)
        {
            _flash?.Kill();
            var flashColor = color == default ? _colorDefault : color;
            flashColor.a = 0;
            _image.color = flashColor;

            _flash = DOTween.Sequence().SetUpdate(unscaledTime).SetLink(gameObject)
                .Append(_image.DOFade(alpha, inTime).SetEase(_inEase).SetLink(gameObject))
                .Append(_image.DOFade(0, outTime).SetEase(_outEase).SetLink(gameObject))
                .OnComplete(() => gameObject.SetActive(false));
        }
    }
}
