using UnityEngine;
using UnityEngine.UI;

namespace _Scripts.UI.MainMenu
{
    public sealed class MenuFogParticles : RawImage
    {
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====
        private const int Columns = 6;
        private const int Rows = 4;
        private static readonly Particle[] Particles = CreateParticles();

        private struct Particle
        {
            public Vector2 Center;
            public Vector2 Drift;
            public float Size;
            public float Lifetime;
            public float StartPhase;
        }
        // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

        private void Update()
        {
            if (Application.isPlaying)
                SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var bounds = GetPixelAdjustedRect();
            var size = bounds.size;
            var baseHalfSize = Vector2.Scale(size, new Vector2(0.23f, 0.31f));
            var uv = uvRect;
            var time = Application.isPlaying ? Time.unscaledTimeAsDouble : 0d;
            for (var i = 0; i < Particles.Length; i++)
            {
                var particle = Particles[i];
                var phase = (float)((time / particle.Lifetime + particle.StartPhase) % 1d);
                var center = bounds.min + Vector2.Scale(size, particle.Center + particle.Drift * (phase - 0.5f));
                var halfSize = baseHalfSize * (particle.Size * Mathf.Lerp(0.85f, 1.15f, phase));
                var opacity = Mathf.Sin(phase * Mathf.PI);
                var tint = color;
                tint.a *= opacity * opacity;

                var left = i % 2 == 0 ? uv.xMin : uv.xMax;
                var right = i % 2 == 0 ? uv.xMax : uv.xMin;
                var start = mesh.currentVertCount;
                mesh.AddVert(center - halfSize, tint, new Vector2(left, uv.yMin));
                mesh.AddVert(center + new Vector2(-halfSize.x, halfSize.y), tint, new Vector2(left, uv.yMax));
                mesh.AddVert(center + halfSize, tint, new Vector2(right, uv.yMax));
                mesh.AddVert(center + new Vector2(halfSize.x, -halfSize.y), tint, new Vector2(right, uv.yMin));
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start, start + 2, start + 3);
            }
        }

        private static Particle[] CreateParticles()
        {
            var random = new System.Random(479);
            float Between(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

            var particles = new Particle[Columns * Rows];
            for (var i = 0; i < particles.Length; i++)
            {
                particles[i] = new Particle
                {
                    Center = new Vector2(
                        (i % Columns + Between(0.1f, 0.9f)) / Columns,
                        (i / Columns + Between(0.1f, 0.9f)) / Rows),
                    Drift = new Vector2(Between(0.18f, 0.34f), Between(0.02f, 0.12f)),
                    Size = Between(0.8f, 1.2f),
                    Lifetime = Between(17f, 32f),
                    StartPhase = Between(0f, 1f)
                };
            }

            return particles;
        }
    }
}
