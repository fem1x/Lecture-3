using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace _Scripts.UI.Workshop
{
    public class FaceUpgradeButtonView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        [SerializeField] private Button _button;
        [SerializeField] private Image _faceImage;
        [SerializeField] private TMP_Text _bonusText;
        [SerializeField] private Image _background;
        [SerializeField] private FaceUpgradeFeedbackView _feedbackPrefab;

        [SerializeField] private Color _normalColor;
        [SerializeField] private Color _upgradedColor;
        [SerializeField] private Color _normalBonusTextColor = new(0.81886786f, 0.34287488f, 0.32600206f, 1f);
        [SerializeField] private Color _upgradedBonusTextColor = new(1f, 0.84f, 0.45f, 1f);

        private int _faceIndex;
        private readonly List<FaceUpgradeFeedbackView> _feedbackPool = new();
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        public event Action<int> OnFaceHovered;
        public event Action<int> OnFaceUnhovered;
        public event Action<int> OnFaceClicked;
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        private void Awake() => _button.onClick.AddListener(() => OnFaceClicked?.Invoke(_faceIndex));
        private void OnDisable()
        {
            foreach (var feedback in _feedbackPool)
                feedback.Hide();
        }

        private void OnDestroy() => _button.onClick.RemoveAllListeners();

        public void OnPointerEnter(PointerEventData eventData) => OnFaceHovered?.Invoke(_faceIndex);

        public void OnPointerExit(PointerEventData eventData) => OnFaceUnhovered?.Invoke(_faceIndex);

        public void Init(int faceIndex) => _faceIndex = faceIndex;

        public void ShowFeedback(int bonus, FaceUpgradeRarity rarity)
        {
            FaceUpgradeFeedbackView feedback = null;
            foreach (var candidate in _feedbackPool)
            {
                if (candidate.gameObject.activeSelf)
                    continue;

                feedback = candidate;
                break;
            }

            if (feedback == null)
            {
                feedback = Instantiate(_feedbackPrefab, transform);
                _feedbackPool.Add(feedback);
            }

            var origin = transform.InverseTransformPoint(_faceImage.rectTransform.TransformPoint(_faceImage.rectTransform.rect.center));
            feedback.Show(bonus, rarity, origin);
        }

        public void Refresh(Sprite faceSprite, int bonus, bool canAfford)
        {
            _faceImage.sprite = faceSprite;
            _bonusText.text = bonus > 0 ? $"+{bonus}" : "+0";
            _bonusText.color = bonus > 0 ? _upgradedBonusTextColor : _normalBonusTextColor;
            _button.interactable = canAfford;
            _background.color = bonus > 0 ? _upgradedColor : _normalColor;
        }
    }
}
