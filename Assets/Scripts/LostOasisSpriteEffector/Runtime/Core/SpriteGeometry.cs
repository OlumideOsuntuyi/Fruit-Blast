// LostOasis.SpriteEffector — SpriteGeometry.cs
// Source capture and grid subdivision.
//
// Both drivers hand the same thing to the effect stack: a list of quads in local space, in the
// corner order bottom-left, top-left, top-right, bottom-right. A simple Image is one quad, a
// sliced one is nine, a tiled one is however many it generated, and the world-space driver
// always builds exactly one from the sprite rect. Each of those quads is then cut into
// columns x rows independent cells, which is what gives the modules something to deform.
using System.Collections.Generic;
using UnityEngine;
using LostOasis.TextEffector;

namespace LostOasis.SpriteEffector
{
    /// <summary>Quads captured from the source graphic, four vertices each.</summary>
    public class SpriteMeshSource
    {
        public readonly List<Vector3> positions = new List<Vector3>(64);
        public readonly List<Vector2> uvs = new List<Vector2>(64);
        public readonly List<Color32> colors = new List<Color32>(64);

        public int QuadCount => positions.Count >> 2;

        public void Clear()
        {
            positions.Clear();
            uvs.Clear();
            colors.Clear();
        }

        /// <summary>Adds one quad. Corners must be given bottom-left, top-left, top-right, bottom-right.</summary>
        public void AddQuad(Vector3 bl, Vector3 tl, Vector3 tr, Vector3 br,
                            Vector2 uvBL, Vector2 uvTL, Vector2 uvTR, Vector2 uvBR,
                            Color32 color)
        {
            positions.Add(bl); positions.Add(tl); positions.Add(tr); positions.Add(br);
            uvs.Add(uvBL); uvs.Add(uvTL); uvs.Add(uvTR); uvs.Add(uvBR);
            colors.Add(color); colors.Add(color); colors.Add(color); colors.Add(color);
        }

        public void AddVertex(Vector3 p, Vector2 uv, Color32 c)
        {
            positions.Add(p); uvs.Add(uv); colors.Add(c);
        }
    }

    /// <summary>Cuts the captured quads into the grid the effect stack works on.</summary>
    public static class SpriteGrid
    {
        /// <summary>Hard ceiling on cells so a mistyped grid cannot blow up a canvas rebuild.</summary>
        public const int MaxCells = 16384;

        /// <summary>
        /// Rebuilds the context arrays from the captured source. Returns true when the cell count
        /// changed, i.e. when the buffers were reallocated rather than refilled.
        /// </summary>
        public static bool Build(SpriteMeshSource src, int columns, int rows, int seed,
                                 SpriteEffectContext ctx)
        {
            int quads = src.QuadCount;
            columns = Mathf.Max(1, columns);
            rows = Mathf.Max(1, rows);

            // Clamp the grid instead of refusing to draw: a 64x64 grid on a nine-sliced image is
            // 36 864 cells, which would silently blow past the 65k vertex limit of a UI batch.
            while (quads * columns * rows > MaxCells && (columns > 1 || rows > 1))
            {
                if (columns >= rows) columns--;
                else rows--;
            }

            int cellCount = quads * columns * rows;
            int vertCount = cellCount * 4;

            bool structureChanged = ctx.cellCount != cellCount ||
                                    ctx.columns != columns || ctx.rows != rows ||
                                    ctx.quadCount != quads ||
                                    ctx.baseVertices == null || ctx.baseVertices.Length != vertCount;

            if (structureChanged)
            {
                ctx.baseVertices = new Vector3[vertCount];
                ctx.baseColors = new Color32[vertCount];
                ctx.vertices = new Vector3[vertCount];
                ctx.colors = new Color32[vertCount];
                ctx.uv0 = new Vector2[vertCount];
                ctx.cells = new LOCellInfo[Mathf.Max(1, cellCount)];
            }

            ctx.columns = columns;
            ctx.rows = rows;
            ctx.quadCount = quads;
            ctx.cellCount = cellCount;
            ctx.vertexCount = vertCount;

            if (cellCount == 0)
            {
                ctx.bounds = new Bounds(Vector3.zero, Vector3.zero);
                ctx.unitSize = 1f;
                return structureChanged;
            }

            var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

            float invC = 1f / columns;
            float invR = 1f / rows;
            int cell = 0;

            for (int q = 0; q < quads; q++)
            {
                int s = q * 4;
                Vector3 pBL = src.positions[s + SpriteEffectContext.BL];
                Vector3 pTL = src.positions[s + SpriteEffectContext.TL];
                Vector3 pTR = src.positions[s + SpriteEffectContext.TR];
                Vector3 pBR = src.positions[s + SpriteEffectContext.BR];

                Vector2 tBL = src.uvs[s + SpriteEffectContext.BL];
                Vector2 tTL = src.uvs[s + SpriteEffectContext.TL];
                Vector2 tTR = src.uvs[s + SpriteEffectContext.TR];
                Vector2 tBR = src.uvs[s + SpriteEffectContext.BR];

                Color cBL = src.colors[s + SpriteEffectContext.BL];
                Color cTL = src.colors[s + SpriteEffectContext.TL];
                Color cTR = src.colors[s + SpriteEffectContext.TR];
                Color cBR = src.colors[s + SpriteEffectContext.BR];

                for (int r = 0; r < rows; r++)
                {
                    float v0 = r * invR, v1 = (r + 1) * invR;
                    for (int c = 0; c < columns; c++, cell++)
                    {
                        float u0 = c * invC, u1 = (c + 1) * invC;
                        int vi = cell * 4;

                        WriteCorner(ctx, vi + SpriteEffectContext.BL, u0, v0, pBL, pTL, pTR, pBR, tBL, tTL, tTR, tBR, cBL, cTL, cTR, cBR);
                        WriteCorner(ctx, vi + SpriteEffectContext.TL, u0, v1, pBL, pTL, pTR, pBR, tBL, tTL, tTR, tBR, cBL, cTL, cTR, cBR);
                        WriteCorner(ctx, vi + SpriteEffectContext.TR, u1, v1, pBL, pTL, pTR, pBR, tBL, tTL, tTR, tBR, cBL, cTL, cTR, cBR);
                        WriteCorner(ctx, vi + SpriteEffectContext.BR, u1, v0, pBL, pTL, pTR, pBR, tBL, tTL, tTR, tBR, cBL, cTL, cTR, cBR);

                        Vector3 a = ctx.baseVertices[vi];
                        Vector3 b = ctx.baseVertices[vi + 1];
                        Vector3 d = ctx.baseVertices[vi + 2];
                        Vector3 e = ctx.baseVertices[vi + 3];

                        ref var info = ref ctx.cells[cell];
                        info.index = cell;
                        info.quad = q;
                        info.row = r;
                        info.column = c;
                        info.vertexIndex = vi;
                        info.center = (a + b + d + e) * 0.25f;
                        info.size = new Vector2(Mathf.Abs(e.x - a.x), Mathf.Abs(b.y - a.y));
                        info.rnd = LORandom.Value01(seed, cell);

                        min = Vector3.Min(min, Vector3.Min(a, d));
                        max = Vector3.Max(max, Vector3.Max(a, d));
                        min = Vector3.Min(min, Vector3.Min(b, e));
                        max = Vector3.Max(max, Vector3.Max(b, e));
                    }
                }
            }

            ctx.bounds = new Bounds((min + max) * 0.5f, max - min);
            ctx.unitSize = Mathf.Max(1e-4f, ctx.bounds.size.y);

            Vector3 size = ctx.bounds.size;
            float invW = size.x > 1e-5f ? 1f / size.x : 0f;
            float invH = size.y > 1e-5f ? 1f / size.y : 0f;

            for (int i = 0; i < cellCount; i++)
            {
                ref var info = ref ctx.cells[i];
                info.t = cellCount <= 1 ? 0f : i / (float)(cellCount - 1);
                info.tx = Mathf.Clamp01((info.center.x - min.x) * invW);
                info.ty = Mathf.Clamp01((info.center.y - min.y) * invH);
            }

            return structureChanged;
        }

        static void WriteCorner(SpriteEffectContext ctx, int index, float u, float v,
                                Vector3 pBL, Vector3 pTL, Vector3 pTR, Vector3 pBR,
                                Vector2 tBL, Vector2 tTL, Vector2 tTR, Vector2 tBR,
                                Color cBL, Color cTL, Color cTR, Color cBR)
        {
            Vector3 bottom = Vector3.LerpUnclamped(pBL, pBR, u);
            Vector3 top = Vector3.LerpUnclamped(pTL, pTR, u);
            ctx.baseVertices[index] = Vector3.LerpUnclamped(bottom, top, v);

            Vector2 uvBottom = Vector2.LerpUnclamped(tBL, tBR, u);
            Vector2 uvTop = Vector2.LerpUnclamped(tTL, tTR, u);
            ctx.uv0[index] = Vector2.LerpUnclamped(uvBottom, uvTop, v);

            Color colBottom = Color.LerpUnclamped(cBL, cBR, u);
            Color colTop = Color.LerpUnclamped(cTL, cTR, u);
            ctx.baseColors[index] = Color.LerpUnclamped(colBottom, colTop, v);
        }
    }
}
