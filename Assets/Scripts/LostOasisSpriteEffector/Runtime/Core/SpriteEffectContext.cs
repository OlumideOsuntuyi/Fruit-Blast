// LostOasis.SpriteEffector — SpriteEffectContext.cs
// The per-frame working set handed to every module, mirroring TextEffectContext.
//
// Where the Text Effector works on glyph quads, this works on GRID CELLS: the source sprite
// quad is subdivided into columns x rows independent quads, so the same two families of effect
// are possible — per-cell transforms (jitter, shatter, scale) and per-vertex field deformation
// (wave, ripple, twist, noise). The cells are independent quads that start out sharing their
// edges, so any displacement driven by vertex POSITION moves coincident vertices identically
// and the sprite stays watertight; anything driven by cell index deliberately tears it apart.
//
// The stateless helpers LOMath / LONoise / LORandom and the LOEase / LOUpdateMode / LOTimeSource
// enums are shared with the Text Effector rather than duplicated, so easing curves, hashes and
// time handling behave identically across both components.
using System.Runtime.CompilerServices;
using UnityEngine;
using LostOasis.TextEffector;

namespace LostOasis.SpriteEffector
{
    /// <summary>How a value is spread across the cells of the sprite.</summary>
    public enum LOSpriteSpread
    {
        /// <summary>Running cell index, bottom-left to top-right.</summary>
        CellIndex,
        /// <summary>Running cell index, reversed.</summary>
        ReverseIndex,
        /// <summary>Outward from the middle cell.</summary>
        FromCenter,
        /// <summary>Inward towards the middle cell.</summary>
        ToCenter,
        /// <summary>Horizontal position, 0 at the left edge.</summary>
        PositionX,
        /// <summary>Vertical position, 0 at the bottom edge.</summary>
        PositionY,
        /// <summary>Distance from the centre, 0 in the middle.</summary>
        Radial,
        /// <summary>Angle around the centre, 0..1 for a full turn.</summary>
        Angular,
        /// <summary>Grid row, bottom to top.</summary>
        RowIndex,
        /// <summary>Grid column, left to right.</summary>
        ColumnIndex,
        /// <summary>Alternating 0 / 1 checkerboard.</summary>
        Checker,
        /// <summary>Deterministic pseudo random per cell.</summary>
        Random
    }

    /// <summary>Cached, per-cell layout information. Rebuilt whenever the source geometry changes.</summary>
    public struct LOCellInfo
    {
        public int index;         // running cell index
        public int row;           // grid row, 0 at the bottom
        public int column;        // grid column, 0 at the left
        public int quad;          // which source quad this cell was cut from (sliced / tiled Images)
        public int vertexIndex;   // first of the 4 vertices belonging to this cell

        public Vector3 center;    // cell centre in local space (pre-effect)
        public Vector2 size;      // cell width / height
        public float t;           // 0..1 across all cells
        public float tx;          // 0..1 horizontal position inside the sprite bounds
        public float ty;          // 0..1 vertical position inside the sprite bounds
        public float rnd;         // deterministic 0..1 per cell
    }

    /// <summary>
    /// Working buffers + helpers for one evaluation pass. Reused every frame; nothing here
    /// allocates once the grid has settled.
    /// </summary>
    public class SpriteEffectContext
    {
        /// <summary>Corner order used everywhere: 0 = bottom-left, 1 = top-left, 2 = top-right, 3 = bottom-right.</summary>
        public const int BL = 0, TL = 1, TR = 2, BR = 3;

        /// <summary>Vertex positions. Modules mutate these in place.</summary>
        public Vector3[] vertices;
        /// <summary>Vertex colours. Modules mutate these in place.</summary>
        public Color32[] colors;
        /// <summary>Vertex UVs. Read-only for almost every module.</summary>
        public Vector2[] uv0;

        /// <summary>Untouched copy of the subdivided source geometry. Never written by modules.</summary>
        public Vector3[] baseVertices;
        public Color32[] baseColors;

        public LOCellInfo[] cells;
        public int cellCount;
        public int vertexCount;

        public int columns = 1;
        public int rows = 1;
        public int quadCount = 1;

        /// <summary>Local-space bounds of the whole sprite, before effects.</summary>
        public Bounds bounds;

        /// <summary>Reference size in local units — the height of the sprite. Sizes expressed as a
        /// fraction of this survive a resize instead of falling apart.</summary>
        public float unitSize = 1f;

        /// <summary>True when the driver is the UGUI component, false for the world-space one.</summary>
        public bool isUI;

        /// <summary>Set by the driver. True when running outside play mode.</summary>
        public bool isEditMode;

        public float time;
        public float deltaTime;
        public int seed;

        // ---------------------------------------------------------------- vertex access

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector3 GetVertex(in LOCellInfo c, int corner) => vertices[c.vertexIndex + corner];

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetVertex(in LOCellInfo c, int corner, Vector3 v) => vertices[c.vertexIndex + corner] = v;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector3 GetBaseVertex(in LOCellInfo c, int corner) => baseVertices[c.vertexIndex + corner];

        /// <summary>Live centre of the cell, after whatever modules ran before this one.</summary>
        public Vector3 LiveCenter(in LOCellInfo c)
        {
            int i = c.vertexIndex;
            return (vertices[i] + vertices[i + 1] + vertices[i + 2] + vertices[i + 3]) * 0.25f;
        }

        /// <summary>Centre of the whole sprite in local space.</summary>
        public Vector3 Center => bounds.center;

        /// <summary>Turns a 0..1 point inside the sprite bounds into a local-space position.</summary>
        public Vector3 PointAt(Vector2 normalized) => new Vector3(
            Mathf.Lerp(bounds.min.x, bounds.max.x, normalized.x),
            Mathf.Lerp(bounds.min.y, bounds.max.y, normalized.y), 0f);

        /// <summary>Normalised 0..1 position of a local-space point inside the sprite bounds.</summary>
        public Vector2 Normalize(Vector3 p)
        {
            Vector3 s = bounds.size;
            return new Vector2(s.x > 1e-5f ? (p.x - bounds.min.x) / s.x : 0.5f,
                               s.y > 1e-5f ? (p.y - bounds.min.y) / s.y : 0.5f);
        }

        public void OffsetCell(in LOCellInfo c, Vector3 delta)
        {
            int i = c.vertexIndex;
            vertices[i] += delta; vertices[i + 1] += delta; vertices[i + 2] += delta; vertices[i + 3] += delta;
        }

        public void OffsetAll(Vector3 delta)
        {
            for (int i = 0; i < vertexCount; i++) vertices[i] += delta;
        }

        public void TransformCell(in LOCellInfo c, Vector3 pivot, float degrees, Vector2 scale, Vector2 skew)
        {
            int i = c.vertexIndex;
            vertices[i] = LOMath.TransformAround(vertices[i], pivot, degrees, scale, skew);
            vertices[i + 1] = LOMath.TransformAround(vertices[i + 1], pivot, degrees, scale, skew);
            vertices[i + 2] = LOMath.TransformAround(vertices[i + 2], pivot, degrees, scale, skew);
            vertices[i + 3] = LOMath.TransformAround(vertices[i + 3], pivot, degrees, scale, skew);
        }

        /// <summary>Full 3D matrix applied around a pivot. Used by the 3D rotation / perspective modules.</summary>
        public void MatrixCell(in LOCellInfo c, Vector3 pivot, in Matrix4x4 m)
        {
            int i = c.vertexIndex;
            for (int k = 0; k < 4; k++)
                vertices[i + k] = pivot + m.MultiplyPoint3x4(vertices[i + k] - pivot);
        }

        // ---------------------------------------------------------------- colour access

        public void SetCellColor(in LOCellInfo c, Color32 col)
        {
            int i = c.vertexIndex;
            colors[i] = col; colors[i + 1] = col; colors[i + 2] = col; colors[i + 3] = col;
        }

        public void SetCornerColor(in LOCellInfo c, int corner, Color32 col) => colors[c.vertexIndex + corner] = col;

        public void LerpCellColor(in LOCellInfo c, Color target, float amount)
        {
            if (amount <= 0f) return;
            int i = c.vertexIndex;
            for (int k = 0; k < 4; k++)
            {
                Color cur = colors[i + k];
                colors[i + k] = Color.LerpUnclamped(cur, target, amount);
            }
        }

        public void MultiplyCellColor(in LOCellInfo c, Color mul)
        {
            int i = c.vertexIndex;
            for (int k = 0; k < 4; k++)
            {
                Color cur = colors[i + k];
                colors[i + k] = new Color(cur.r * mul.r, cur.g * mul.g, cur.b * mul.b, cur.a * mul.a);
            }
        }

        public void MultiplyCellAlpha(in LOCellInfo c, float alpha)
        {
            alpha = Mathf.Clamp01(alpha);
            int i = c.vertexIndex;
            for (int k = 0; k < 4; k++)
            {
                Color32 cur = colors[i + k];
                cur.a = (byte)Mathf.RoundToInt(cur.a * alpha);
                colors[i + k] = cur;
            }
        }

        /// <summary>Collapses the cell to a point so it disappears without touching the index buffer.</summary>
        public void HideCell(in LOCellInfo c)
        {
            int i = c.vertexIndex;
            Vector3 z = vertices[i];
            vertices[i + 1] = z; vertices[i + 2] = z; vertices[i + 3] = z;
        }

        // ---------------------------------------------------------------- spread helper

        /// <summary>Resolves the 0..1 driver value for a cell under the chosen spread mode.</summary>
        public float Spread(in LOCellInfo c, LOSpriteSpread mode)
        {
            switch (mode)
            {
                case LOSpriteSpread.CellIndex: return c.t;
                case LOSpriteSpread.ReverseIndex: return 1f - c.t;
                case LOSpriteSpread.FromCenter: return Mathf.Abs(c.t - 0.5f) * 2f;
                case LOSpriteSpread.ToCenter: return 1f - Mathf.Abs(c.t - 0.5f) * 2f;
                case LOSpriteSpread.PositionX: return c.tx;
                case LOSpriteSpread.PositionY: return c.ty;
                case LOSpriteSpread.Radial:
                {
                    float dx = c.tx - 0.5f, dy = c.ty - 0.5f;
                    return Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) * 2f);
                }
                case LOSpriteSpread.Angular:
                {
                    float a = Mathf.Atan2(c.ty - 0.5f, c.tx - 0.5f);
                    return LOMath.Repeat01(a / LOMath.Tau + 1f);
                }
                case LOSpriteSpread.RowIndex: return rows <= 1 ? 0f : c.row / (float)(rows - 1);
                case LOSpriteSpread.ColumnIndex: return columns <= 1 ? 0f : c.column / (float)(columns - 1);
                case LOSpriteSpread.Checker: return ((c.row + c.column) & 1) == 0 ? 0f : 1f;
                case LOSpriteSpread.Random: return c.rnd;
                default: return c.t;
            }
        }
    }
}
