using DG.Tweening;
using UnityEngine;

namespace _Scripts.UI.MainMenu
{
    [CreateAssetMenu(menuName = "Game/Main Menu Sequence")]
    public sealed class MainMenuSequenceConfig : ScriptableObject
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        [Header("Dice Entrance")]
        [Min(0f)] public float DiceDelay = 0.8f;
        [Min(0f)] public float DiceDuration = 1.88f;
        [Min(0f)] public float DiceStagger = 0.602f;
        public Ease DiceEase = Ease.OutBack;
        [Header("Background Reveal")]
        [Min(0f)] public float BackgroundDelay = 0.35f;
        [Min(0f)] public float BackgroundDuration = 0.8f;
        public Ease BackgroundEase = Ease.OutQuad;
        [Min(0f)] public float FlashDelay;
        [Header("Dice Reveal Impact")]
        [Range(0.5f, 1f)] public float DiceRevealStartScale = 0.9f;
        [Min(0f)] public float DiceRevealRotationStrength = 12f;
        [Min(0.01f)] public float DiceRevealRotationDuration = 0.45f;
        public Ease DiceRevealRotationEase = Ease.OutQuad;
        [Min(0.01f)] public float DiceRevealDuration = 0.45f;
        public Ease DiceRevealEase = Ease.OutQuad;
        [Header("Menu Elements")]
        [Min(0f)] public float ElementsDelay = 3.1f;
        [Min(0f)] public float ElementsDuration = 3.18f;
        [Min(0f)] public float ElementsStagger = 0.07f;
        public Ease ElementsFadeEase = Ease.InOutSine;
        public Ease ElementsScaleEase = Ease.OutBack;
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
    }
}
