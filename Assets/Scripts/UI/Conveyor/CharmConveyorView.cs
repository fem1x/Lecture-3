using System.Collections.Generic;
using _Scripts.Charms;
using _Scripts.UI.Charms;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;

namespace _Scripts.UI
{
    public class CharmConveyorView : MonoBehaviour
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        [Header("Charms Spawn")]
        [SerializeField] private CharmDragView _charmPrefab;
        [SerializeField] private ConveyorCellView _cellPrefab;
        [SerializeField] private HorizontalLayoutGroup _containerLayout;
        [SerializeField] private RectTransform _dragLayer;
        [SerializeField] private CharmCardView _charmCardView;
        
        [Header("Conveyor Movement")]
        [SerializeField] private RawImage _belt;
        [SerializeField] private float _moveDuration = 0.8f;
        [SerializeField] private Ease  _moveEase = Ease.OutCubic;
        
        [Header("Buttons")]
        [SerializeField] private Button _nextButton;
        [SerializeField] private Button _reverseButton;
        
        [Header("Index Indicators")]
        [SerializeField] private List<Image> _indicators;
        [SerializeField] private Color _activeColor;
        [SerializeField] private Color _inactiveColor;
        
        [Header("Shutter")]
        [SerializeField] private ConveyorShutterView _shutter;

        private readonly List<ConveyorCellView> _spawnedCellsList = new();
        private RectTransform _containerRect;
        private Rect _beltStartUv;
        private float _conveyorStartX;
        private Tween _moveTween;
        private ConveyorCellView _hintCell;
        
        #region DI
        private CharmsConveyorService  _conveyorService;
        private CharmDragState _dragState;
        private IObjectResolver _resolver;

        [Inject]
        public void Construct(CharmsConveyorService conveyorService, CharmDragState dragState, IObjectResolver resolver)
        {
            _resolver = resolver;
            _conveyorService = conveyorService;
            _dragState = dragState;

            _conveyorService.OnConveyorInitialized += InitializeConveyorView;
            _conveyorService.OnStateChanged += RefreshButtonsState;
            _conveyorService.OnConveyorMoved += MoveToCharm;
            _conveyorService.OnChoiceCompleted += CloseConveyor;
            _dragState.OnDragChanged += HandleDragChanged;

            RefreshButtonsState();
        }
        #endregion
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

        private void Awake()
        {
            _containerRect = (RectTransform)_containerLayout.transform;
            _beltStartUv = _belt.uvRect;
        }
        
        #region Event Subscriptions
        private void OnEnable()
        {
            _nextButton.onClick.AddListener(HandleNextButtonClick);
            _reverseButton.onClick.AddListener(HandleReverseButtonClick);
        }

        private void OnDisable()
        {
            _nextButton.onClick.RemoveListener(HandleNextButtonClick);
            _reverseButton.onClick.RemoveListener(HandleReverseButtonClick);
        }

        private void OnDestroy()
        {
            _conveyorService.OnStateChanged -= RefreshButtonsState;
            _conveyorService.OnConveyorMoved -= MoveToCharm;
            _conveyorService.OnConveyorInitialized -= InitializeConveyorView;
            _conveyorService.OnChoiceCompleted -= CloseConveyor;
            _dragState.OnDragChanged -= HandleDragChanged;
            if (_hintCell != null && _hintCell.CurrentCharm != null)
                _hintCell.CurrentCharm.RevealView.OnRevealShakeFinished -= HandleRevealShakeFinished;
            _moveTween?.Kill();
        }
        #endregion
        
        #region Buttons
        private void HandleNextButtonClick() => _conveyorService.MoveNext();
        private void HandleReverseButtonClick() => _conveyorService.MoveReverse();
        
        private void RefreshButtonsState()
        {
            _nextButton.interactable = _conveyorService.CanMoveNext;
            _reverseButton.interactable = _conveyorService.CanMoveReverse;
        }
        #endregion

        public void InstantCloseShutter() => _shutter.InstantClose();

        private void InitializeConveyorView()
        {
            ClearConveyorView();
            _containerRect.anchoredPosition = Vector2.zero;
    
            foreach (var charm in _conveyorService.Charms)
            {
                var cell = _resolver.Instantiate(_cellPrefab, _containerRect);
                var charmView = _resolver.Instantiate(_charmPrefab, cell.CharmHolder);
                charmView.Setup(charm, _dragLayer, cell.CharmHolder);
                
                charmView.OnClicked += HandleCharmClicked;
                
                cell.AttachCharm(charmView);

                _spawnedCellsList.Add(cell);
            }

            AdjustContainerLayout();
            ResetConveyorPosition();
            
            RevealCharm(0);
            UpdateIndicators(0);
            UpdateDraggableCharm(0);
            
            _shutter.Open();
            ShowHintsFor(0);
        }

        private void HandleCharmClicked(CharmConfigBase config)
        {
            if (_charmCardView != null && config != null)
                _charmCardView.ShowAsync(config, destroyCancellationToken).Forget();
        }
        
        public void ClearConveyorView()
        {
            _moveTween?.Kill();
            HideHints();
            ResetCharmStates();

            foreach (var cell in _spawnedCellsList)
            {
                if (cell.CurrentCharm != null)
                    cell.CurrentCharm.OnClicked -= HandleCharmClicked;

                cell.transform.SetParent(null);
                Destroy(cell.gameObject);
            }
        
            _spawnedCellsList.Clear();
        }

        private void MoveToCharm(int charmIndex)
        {
            HideHints();
            ResetCharmStates();
            RevealCharm(charmIndex);
            UpdateDraggableCharm(charmIndex);
            
            _moveTween?.Kill();
            var targetX = -_spawnedCellsList[charmIndex].transform.localPosition.x;
            _moveTween = _containerRect
                .DOAnchorPosX(targetX, _moveDuration)
                .SetEase(_moveEase)
                .OnUpdate(UpdateBeltPosition)
                .OnComplete(() => UpdateIndicators(charmIndex));

            ShowHintsFor(charmIndex);
        }

        private void ShowHintsFor(int charmIndex)
        {
            _hintCell = _spawnedCellsList[charmIndex];
            _hintCell.CurrentCharm.RevealView.OnRevealShakeFinished += HandleRevealShakeFinished;
            HandleDragChanged(_dragState.IsDragging);
        }

        private void HideHints()
        {
            if (_hintCell == null) return;
            _hintCell.CurrentCharm.RevealView.OnRevealShakeFinished -= HandleRevealShakeFinished;
            _hintCell.SetHintsVisible(false);
            _hintCell = null;
        }

        private void HandleRevealShakeFinished()
        {
            if (!_dragState.IsDragging)
                _hintCell.SetHintsVisible(true, false);
        }

        private void HandleDragChanged(bool isDragging)
        {
            if (_hintCell != null)
                _hintCell.SetHintsVisible(!isDragging && _hintCell.CurrentCharm.RevealView.IsRevealShakeFinished);
        }

        private void UpdateIndicators(int activeIndex)
        {
            for (var i = 0; i < _indicators.Count; i++)
                _indicators[i].color = activeIndex == i ? _activeColor : _inactiveColor;
        }
        
        private void UpdateDraggableCharm(int activeIndex)
        {
            for (var i = 0; i < _spawnedCellsList.Count; i++)
                _spawnedCellsList[i].SetDraggable(i == activeIndex);
        }

        private void ResetConveyorPosition()
        {
            _moveTween?.Kill();
            var targetX = -_spawnedCellsList[0].transform.localPosition.x;
            _containerRect.anchoredPosition = new Vector2(targetX, _containerRect.anchoredPosition.y);
            _conveyorStartX = targetX;
            UpdateBeltPosition();
        }

        private void UpdateBeltPosition()
        {
            var travel = _containerRect.anchoredPosition.x - _conveyorStartX;
            var uv = _beltStartUv;
            uv.x -= travel * uv.width / _belt.GetPixelAdjustedRect().width;
            _belt.uvRect = uv;
        }

        private void AdjustContainerLayout()
        {
            var cardWidth = ((RectTransform)_spawnedCellsList[0].transform).rect.width;
            var conveyorWidth = ((RectTransform)_containerRect.parent).rect.width;

            _containerLayout.childForceExpandWidth = false;
            _containerLayout.spacing = (conveyorWidth / 2f) - cardWidth;

            _containerRect.offsetMin = new Vector2(-cardWidth / 2f, _containerRect.offsetMin.y);
            _containerRect.offsetMax = new Vector2(cardWidth / 2f, _containerRect.offsetMax.y);

            LayoutRebuilder.ForceRebuildLayoutImmediate(_containerRect);
            Canvas.ForceUpdateCanvases();
        }

        private void ResetCharmStates()
        {
            foreach (var cell in _spawnedCellsList)
            {
                var charm = cell.CurrentCharm;
                if (charm != null)
                    charm.InstantReturnToConveyor();
            }
        }

        private void CloseConveyor()
        {
            HideHints();
            _nextButton.interactable = false;
            _reverseButton.interactable = false;
            UpdateDraggableCharm(-1);
            
            _shutter.Close();
        }

        private void RevealCharm(int charmIndex) => _spawnedCellsList[charmIndex].CurrentCharm.RevealView.Reveal();
    }
}
