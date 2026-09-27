// LostOasis.TextEffector — TextEffectContext.cs
// The per-frame working set handed to every module. Modules never touch TMP directly;
// they read/write through this so the driver stays in control of caching and write-back.
using System.Runtime.CompilerServices;
using UnityEngine;
using TMPro;

namespace LostOasis.TextEffector
{
    /// <summary>Cached, per-character layout information. Rebuilt only when the text changes.</summary>
    public struct LOCharInfo
    {
        public int charIndex;        // index into textInfo.characterInfo
        public int visibleIndex;     // running index of visible glyphs only
        public int materialIndex;    // which meshInfo this glyph lives in
        public int vertexIndex;      // first of the 4 verts inside that meshInfo
        public int lineIndex;
        public int wordIndex;
        public int pageIndex;
        public bool visible;
        public bool whitespace;
        public char character;

        public Vector3 center;       // quad centre in text local space (pre-effect)
        public Vector3 origin;       // baseline origin (pre-effect)
        public Vector2 size;         // quad width/height
        public float t;              // 0..1 across visible glyphs
        public float tx;             // 0..1 horizontal position inside the text bounds
        public float ty;             // 0..1 vertical position inside the text bounds
        public float rnd;            // deterministic 0..1 per character
    }

    /// <summary>
    /// Working buffers + helpers for one evaluation pass. Reused every frame; nothing here allocates
    /// once the text layout has settled.
    /// </summary>
    public class TextEffectContext
    {
        public TMP_Text text;
        public TMP_TextInfo textInfo;

        /// <summary>Vertex positions, per material index. Modules mutate these in place.</summary>
        public Vector3[][] vertices;
        /// <summary>Vertex colours, per material index. Modules mutate these in place.</summary>
        public Color32[][] colors;
        /// <summary>Untouched copy of the layout produced by TMP. Never written by modules.</summary>
        public Vector3[][] baseVertices;
        public Color32[][] baseColors;

        public LOCharInfo[] chars;
        public int charCount;          // total entries in chars
        public int visibleCount;       // number of visible glyphs
        public int lineCount;
        public int wordCount;

        /// <summary>Local-space bounds of the whole text block, before effects.</summary>
        public Bounds bounds;

        /// <summary>Text local units per em, i.e. the resolved font size. Use it to express sizes
        /// that should track the font instead of being fixed pixel amounts.</summary>
        public float emSize = 1f;

        public float time;
        public float deltaTime;
        public int seed;

        /// <summary>Set by the driver. True when running outside play mode.</summary>
        public bool isEditMode;

        /// <summary>Modules that need extra geometry passes push their requests here.</summary>
        public bool requestLayerRebuild;

        // ---------------------------------------------------------------- vertex access

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector3 GetVertex(in LOCharInfo c, int corner) => vertices[c.materialIndex][c.vertexIndex + corner];

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetVertex(in LOCharInfo c, int corner, Vector3 v) => vertices[c.materialIndex][c.vertexIndex + corner] = v;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector3 GetBaseVertex(in LOCharInfo c, int corner) => baseVertices[c.materialIndex][c.vertexIndex + corner];

        /// <summary>Live centre of the glyph, after whatever modules ran before this one.</summary>
        public Vector3 LiveCenter(in LOCharInfo c)
        {
            var v = vertices[c.materialIndex];
            int i = c.vertexIndex;
            return (v[i] + v[i + 1] + v[i + 2] + v[i + 3]) * 0.25f;
        }

        public void OffsetChar(in LOCharInfo c, Vector3 delta)
        {
            if (!c.visible) return;
            var v = vertices[c.materialIndex];
            int i = c.vertexIndex;
            v[i] += delta; v[i + 1] += delta; v[i + 2] += delta; v[i + 3] += delta;
        }

        public void TransformChar(in LOCharInfo c, Vector3 pivot, float degrees, Vector2 scale, Vector2 skew)
        {
            if (!c.visible) return;
            var v = vertices[c.materialIndex];
            int i = c.vertexIndex;
            v[i] = LOMath.TransformAround(v[i], pivot, degrees, scale, skew);
            v[i + 1] = LOMath.TransformAround(v[i + 1], pivot, degrees, scale, skew);
            v[i + 2] = LOMath.TransformAround(v[i + 2], pivot, degrees, scale, skew);
            v[i + 3] = LOMath.TransformAround(v[i + 3], pivot, degrees, scale, skew);
        }

        /// <summary>Full 3D matrix applied around a pivot. Used by 3D rotation / perspective modules.</summary>
        public void MatrixChar(in LOCharInfo c, Vector3 pivot, in Matrix4x4 m)
        {
            if (!c.visible) return;
            var v = vertices[c.materialIndex];
            int i = c.vertexIndex;
            for (int k = 0; k < 4; k++)
                v[i + k] = pivot + m.MultiplyPoint3x4(v[i + k] - pivot);
        }

        // ---------------------------------------------------------------- colour access

        public void SetCharColor(in LOCharInfo c, Color32 col)
        {
            if (!c.visible) return;
            var a = colors[c.materialIndex];
            int i = c.vertexIndex;
            a[i] = col; a[i + 1] = col; a[i + 2] = col; a[i + 3] = col;
        }

        public void SetCornerColor(in LOCharInfo c, int corner, Color32 col)
        {
            if (!c.visible) return;
            colors[c.materialIndex][c.vertexIndex + corner] = col;
        }

        public void LerpCharColor(in LOCharInfo c, Color target, float amount)
        {
            if (!c.visible || amount <= 0f) return;
            var a = colors[c.materialIndex];
            int i = c.vertexIndex;
            for (int k = 0; k < 4; k++)
            {
                Color cur = a[i + k];
                a[i + k] = Color.LerpUnclamped(cur, target, amount);
            }
        }

        public void MultiplyCharColor(in LOCharInfo c, Color mul)
        {
            if (!c.visible) return;
            var a = colors[c.materialIndex];
            int i = c.vertexIndex;
            for (int k = 0; k < 4; k++)
            {
                Color cur = a[i + k];
                a[i + k] = new Color(cur.r * mul.r, cur.g * mul.g, cur.b * mul.b, cur.a * mul.a);
            }
        }

        public void MultiplyCharAlpha(in LOCharInfo c, float alpha)
        {
            if (!c.visible) return;
            alpha = Mathf.Clamp01(alpha);
            var a = colors[c.materialIndex];
            int i = c.vertexIndex;
            for (int k = 0; k < 4; k++)
            {
                Color32 cur = a[i + k];
                cur.a = (byte)Mathf.RoundToInt(cur.a * alpha);
                a[i + k] = cur;
            }
        }

        public void HideChar(in LOCharInfo c)
        {
            if (!c.visible) return;
            var v = vertices[c.materialIndex];
            int i = c.vertexIndex;
            Vector3 z = v[i];
            v[i] = z; v[i + 1] = z; v[i + 2] = z; v[i + 3] = z;
        }

        // ---------------------------------------------------------------- spread helper

        /// <summary>Resolves the 0..1 driver value for a character under the chosen spread mode.</summary>
        public float Spread(in LOCharInfo c, LOSpread mode)
        {
            switch (mode)
            {
                case LOSpread.CharacterIndex: return c.t;
                case LOSpread.ReverseIndex: return 1f - c.t;
                case LOSpread.FromCenter: return Mathf.Abs(c.t - 0.5f) * 2f;
                case LOSpread.ToCenter: return 1f - Mathf.Abs(c.t - 0.5f) * 2f;
                case LOSpread.PositionX: return c.tx;
                case LOSpread.PositionY: return c.ty;
                case LOSpread.Radial:
                {
                    float dx = c.tx - 0.5f, dy = c.ty - 0.5f;
                    return Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) * 2f);
                }
                case LOSpread.LineIndex: return lineCount <= 1 ? 0f : c.lineIndex / (float)(lineCount - 1);
                case LOSpread.WordIndex: return wordCount <= 1 ? 0f : c.wordIndex / (float)(wordCount - 1);
                case LOSpread.Random: return c.rnd;
                default: return c.t;
            }
        }
    }
}
