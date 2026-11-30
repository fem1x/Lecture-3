using UnityEngine;
using UnityEngine.UI;

namespace _Scripts.UI.MainMenu
{
    public sealed class MenuGeometryBackground : MaskableGraphic
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        [SerializeField, Range(1, 80)] private int _count = 32;
        [SerializeField] private Color _accent = new(1f, 0.72f, 0.38f, 0.32f);
        [SerializeField] private float _speed = 12f;
        [SerializeField, Range(3, 12)] private int _minSides = 3;
        [SerializeField, Range(3, 12)] private int _maxSides = 5;
        [SerializeField, Min(0.1f)] private float _minRadius = 5f;
        [SerializeField, Min(0.1f)] private float _maxRadius = 20f;
        [SerializeField, Min(0.1f)] private float _lineThickness = 1.6f;
        [SerializeField, Min(0f)] private float _rotationSpeed = 0.1f;
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

        private void Update()
        {
            if (Application.isPlaying && (_speed != 0f || _rotationSpeed != 0f))
                SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            var time = Application.isPlaying ? Time.unscaledTime : 0f;
            for (var i = 0; i < _count; i++)
            {
                var seed = i * 13.17f;
                var x = Mathf.Repeat(seed * 73.31f, 1f);
                var y = Mathf.Repeat(seed * 29.13f + time * _speed / Mathf.Max(rect.height, 1f), 1.12f) - 0.06f;
                var center = new Vector2(rect.xMin + x * rect.width, rect.yMin + y * rect.height);
                var radius = Mathf.Lerp(_minRadius, Mathf.Max(_minRadius, _maxRadius), Mathf.Repeat(seed * 31.1f, 1f));
                var sides = _minSides + i % (Mathf.Max(_minSides, _maxSides) - _minSides + 1);
                var angle = seed + time * _rotationSpeed * (i % 2 == 0 ? 1f : -1f);
                var fade = Mathf.Clamp01(Mathf.Min(y, 1f - y) * 9f);
                var tint = _accent * color;
                tint.a *= fade * (0.45f + 0.55f * Mathf.Repeat(seed * 4.13f, 1f));
                for (var j = 0; j < sides; j++)
                {
                    var a = angle + j * Mathf.PI * 2f / sides;
                    var b = angle + (j + 1) * Mathf.PI * 2f / sides;
                    var p1 = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                    var p2 = center + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius;
                    var normal = new Vector2(-(p2 - p1).y, (p2 - p1).x).normalized * (_lineThickness * 0.5f);
                    var start = mesh.currentVertCount;
                    mesh.AddVert(p1 - normal, tint, Vector2.zero);
                    mesh.AddVert(p1 + normal, tint, Vector2.zero);
                    mesh.AddVert(p2 + normal, tint, Vector2.zero);
                    mesh.AddVert(p2 - normal, tint, Vector2.zero);
                    mesh.AddTriangle(start, start + 1, start + 2);
                    mesh.AddTriangle(start, start + 2, start + 3);
                }
            }
        }
    }
}
