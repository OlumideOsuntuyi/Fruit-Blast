// LostOasis.SpriteEffector — SpriteEffectorMeshBuilder.cs
//
// Assembles the final geometry for one frame: every layer pass plus the sprite itself, merged
// into one vertex / index stream.
//
// The Text Effector needs a whole renderer for this because TMP splits its glyphs across several
// materials and needs sibling GameObjects to get behind and in front of the text. A sprite is a
// single texture drawn by a single component, so the entire stack collapses into one stream that
// the UGUI path hands to a VertexHelper and the world path uploads to a Mesh. Painter order is
// simply append order, and the whole thing stays at one draw call.
using System.Collections.Generic;
using UnityEngine;

namespace LostOasis.SpriteEffector
{
    public class SpriteEffectorMeshBuilder
    {
        public readonly List<Vector3> vertices = new List<Vector3>(512);
        public readonly List<Color32> colors = new List<Color32>(512);
        public readonly List<Vector2> uvs = new List<Vector2>(512);
        public readonly List<int> triangles = new List<int>(1024);

        /// <summary>Copies of the sprite mesh emitted this frame, the sprite itself included.</summary>
        public int PassCount { get; private set; }

        public int VertexCount => vertices.Count;

        public void Begin()
        {
            vertices.Clear();
            colors.Clear();
            uvs.Clear();
            triangles.Clear();
            PassCount = 0;
        }

        /// <summary>Appends the deformed sprite exactly as the modules left it.</summary>
        public void DrawBase(SpriteEffectContext ctx)
        {
            var d = SpriteLayerDraw.Default;
            Draw(ctx, d);
        }

        /// <summary>Appends one transformed, recoloured copy of the deformed sprite mesh.</summary>
        public void Draw(SpriteEffectContext ctx, in SpriteLayerDraw d)
        {
            int n = ctx.vertexCount;
            if (n <= 0 || ctx.vertices == null) return;

            PassCount++;

            bool grad = d.gradMaxY > d.gradMinY + 1e-5f;
            float invGrad = grad ? 1f / (d.gradMaxY - d.gradMinY) : 0f;
            int baseIndex = vertices.Count;

            for (int i = 0; i < n; i++)
            {
                Vector3 p = ctx.vertices[i];
                if (d.useMatrix) p = d.pivot + d.matrix.MultiplyPoint3x4(p - d.pivot);
                p += d.offset;

                Color c = ctx.colors[i];
                if (d.solidAmount > 0f)
                {
                    c.r = Mathf.Lerp(c.r, d.solid.r, d.solidAmount);
                    c.g = Mathf.Lerp(c.g, d.solid.g, d.solidAmount);
                    c.b = Mathf.Lerp(c.b, d.solid.b, d.solidAmount);
                }
                c.r *= d.tint.r; c.g *= d.tint.g; c.b *= d.tint.b;

                float a = c.a * d.tint.a * d.alpha;
                if (grad)
                {
                    float g = Mathf.Clamp01((p.y - d.gradMinY) * invGrad);
                    a *= Mathf.Lerp(d.gradAlphaMin, d.gradAlphaMax, g);
                }
                c.a = a;

                vertices.Add(p);
                colors.Add(c);
                uvs.Add(ctx.uv0[i]);
            }

            for (int cell = 0; cell < ctx.cellCount; cell++)
            {
                int v = baseIndex + cell * 4;
                triangles.Add(v + 0); triangles.Add(v + 1); triangles.Add(v + 2);
                triangles.Add(v + 2); triangles.Add(v + 3); triangles.Add(v + 0);
            }
        }
    }
}
