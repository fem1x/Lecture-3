using System;
using _Scripts.Configs;
using _Scripts.Managers;
using _Scripts.UI.Tooltips;
using _Scripts.Utility.Extensions;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.PlayerLoop;
using UnityEngine.UI;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using VContainer;

namespace _Scripts.UI
{
    [Serializable]
    public struct LevelTypeVisuals
    {
        [field: SerializeField] public Color OutlineColor { get; private set; }
        [field: SerializeField] public Color FillColor { get; private set; }
        [field: SerializeField] public Color TextColor { get; private set; }
    }
    
    public class MapCellView : MonoBehaviour
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        [Header("References")]
        [SerializeField] private RectTransform _rect;

        [Header("UI Elements")]
        [SerializeField] private Image _outlineImg;
        [SerializeField] private Image _fillImg;
        [SerializeField] private TMP_Text _text;
        [SerializeField] private Image _crossImg;
        [SerializeField] private BasicTooltipTrigger _tooltipTrigger;
        
        [Header("Level Types")] 
        [SerializeField] private LevelTypeVisuals _defaultLevel;
        [SerializeField] private LevelTypeVisuals _codeLockLevel;

        private int _orderIndex;
        private bool _isCompleted;
        private LevelService _levelService;
        private MapLevelPointerView _pointerView;
        private static readonly LocalizedString QuotaTooltipText = new("String Table", "map_cell_quota");
        private static readonly LocalizedString CodeLockTooltipText = new("String Table", "map_cell_code_lock");
        
        [Inject]
        public void Construct(LevelService levelService, MapLevelPointerView  pointerView)
        {
            _levelService = levelService;
            _pointerView = pointerView;
        }
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

        private void OnEnable() => _levelService.OnLevelChanged += HandleLevelChanged;
        private void OnDisable() => _levelService.OnLevelChanged -= HandleLevelChanged;
        
        public void Setup(LevelConfig config)
        {
            _orderIndex = config.OrderIndex;

            _tooltipTrigger.ContentProvider = () =>
            {
                var culture = LocalizationSettings.SelectedLocale.Identifier.CultureInfo;
                var quota = config.ScoreQuota.ToString("N0", culture);
                var text = QuotaTooltipText.GetLocalizedString(quota);
                if (config.HasLock)
                    text += $"\n{CodeLockTooltipText.GetLocalizedString()}";

                return (null, text);
            };
            
            var visuals = config.HasLock ? _codeLockLevel : _defaultLevel;
            _crossImg.color = visuals.OutlineColor;
            _outlineImg.color = visuals.OutlineColor;
            _fillImg.color = visuals.FillColor;
            _text.color = visuals.TextColor;
            
            _text.text = config.OrderIndex.ToString();
        }

        private void HandleLevelChanged()
        {
            UpdateCompletedState();
            UpdatePointerState();
        }
        
        private void UpdateCompletedState()
        {
            if (_isCompleted) return;
            var newOrderIndex = _levelService.CurrentLevel.OrderIndex;
            _isCompleted = _orderIndex < newOrderIndex;
            if (!_isCompleted) return;
            
            _crossImg.gameObject.SetActive(_isCompleted);
            _crossImg.transform.DoScaleIn(time: 0.5f, ease: Ease.OutBack);
        }

        private void UpdatePointerState()
        {
            var isCurrent = _levelService.CurrentLevel.OrderIndex ==  _orderIndex;
            if (isCurrent)
                _pointerView.MoveToCellAsync(_rect).Forget();
        }
    }
}