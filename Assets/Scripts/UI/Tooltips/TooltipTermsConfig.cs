using System;
using UnityEngine;

namespace _Scripts.UI.Tooltips
{
    [CreateAssetMenu(menuName = "Dice Vice/Tooltip Terms")]
    public sealed class TooltipTermsConfig : ScriptableObject
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

        [Serializable]
        public sealed class Term
        {
            public string Style;
            public string TitleKey;
            public string DescriptionKey;
            public string[] Dependencies = Array.Empty<string>();
        }

        [field: SerializeField] public BasicTooltipView Prefab { get; private set; }
        [field: SerializeField] public Term[] Terms { get; private set; }
        [field: SerializeField, Min(1f)] public float Width { get; private set; } = 300f;
        [field: SerializeField, Min(0f)] public float ShowDelay { get; private set; } = 0.4f;
        [field: SerializeField, Min(0f)] public float Stagger { get; private set; } = 0.12f;
        [field: SerializeField, Min(0f)] public float Gap { get; private set; } = 12f;
        [field: SerializeField, Min(0f)] public float ScreenPadding { get; private set; } = 12f;

        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
    }
}
