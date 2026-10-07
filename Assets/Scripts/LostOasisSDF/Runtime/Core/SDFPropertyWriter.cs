using System.Collections.Generic;
using UnityEngine;

namespace LostOasis.SDF
{
    /// <summary>
    /// Collects every material property and keyword a graphic wants, hashes them
    /// as it goes, and can then stamp them onto a <see cref="Material"/>.
    ///
    /// One traversal does double duty: the hash is the material-cache key, and
    /// the recorded values are what gets applied if the cache misses. The
    /// backing lists are pooled and reused, so a rebuild allocates nothing after
    /// the first frame.
    /// </summary>
    public sealed class SDFPropertyWriter
    {
        struct FloatEntry { public int id; public float v; }
        struct VecEntry   { public int id; public Vector4 v; }

        readonly List<FloatEntry>  m_Floats   = new List<FloatEntry>(96);
        readonly List<VecEntry>    m_Vectors  = new List<VecEntry>(48);
        readonly List<string>      m_Keywords = new List<string>(16);

        ulong m_Hash;

        // FNV-1a 64
        const ulong FnvOffset = 14695981039346656037UL;
        const ulong FnvPrime  = 1099511628211UL;

        public long Hash => unchecked((long)m_Hash);
        public IReadOnlyList<string> Keywords => m_Keywords;

        public void Begin()
        {
            m_Floats.Clear();
            m_Vectors.Clear();
            m_Keywords.Clear();
            m_Hash = FnvOffset;
        }

        void Mix(uint x)
        {
            unchecked
            {
                m_Hash ^= x & 0xFF;          m_Hash *= FnvPrime;
                m_Hash ^= (x >> 8)  & 0xFF;  m_Hash *= FnvPrime;
                m_Hash ^= (x >> 16) & 0xFF;  m_Hash *= FnvPrime;
                m_Hash ^= (x >> 24) & 0xFF;  m_Hash *= FnvPrime;
            }
        }

        static uint Bits(float f)
        {
            // Quantise to 1/4096 before hashing so imperceptible float noise from
            // e.g. a layout pass does not spawn a brand new material.
            int q = Mathf.RoundToInt(f * 4096f);
            return unchecked((uint)q);
        }

        public void Float(int id, float v)
        {
            m_Floats.Add(new FloatEntry { id = id, v = v });
            Mix(unchecked((uint)id));
            Mix(Bits(v));
        }

        public void Vector(int id, Vector4 v)
        {
            m_Vectors.Add(new VecEntry { id = id, v = v });
            Mix(unchecked((uint)id));
            Mix(Bits(v.x)); Mix(Bits(v.y)); Mix(Bits(v.z)); Mix(Bits(v.w));
        }

        public void Vector(int id, Vector2 v) => Vector(id, new Vector4(v.x, v.y, 0f, 0f));

        /// <summary>
        /// Colours go through <see cref="Vector(int, Vector4)"/> (SetVector), which, unlike
        /// Material.SetColor, does not convert from gamma: in a linear-colour-space project every
        /// colour would render lighter and greyer than authored. Convert here, once, for all of them.
        /// </summary>
        public void Color(int id, Color c)
        {
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) c = c.linear;
            Vector(id, new Vector4(c.r, c.g, c.b, c.a));
        }

        /// <summary>Enable a keyword. Null or empty is ignored (that is the "off" state).</summary>
        public void Keyword(string kw)
        {
            if (string.IsNullOrEmpty(kw)) return;
            m_Keywords.Add(kw);
            // keyword names are literals, so hashing the string is cheap and
            // stable across runs (no string.GetHashCode randomisation used).
            unchecked
            {
                for (int i = 0; i < kw.Length; i++)
                {
                    m_Hash ^= kw[i];
                    m_Hash *= FnvPrime;
                }
                m_Hash ^= 0x5Du;
                m_Hash *= FnvPrime;
            }
        }

        public void Keyword(bool on, string kw) { if (on) Keyword(kw); }

        /// <summary>Enable exactly one keyword out of a mutually exclusive set.</summary>
        public void KeywordSet(string[] set, int index)
        {
            if (set == null || set.Length == 0) return;
            index = Mathf.Clamp(index, 0, set.Length - 1);
            Keyword(set[index]);
            Mix(unchecked((uint)(index + 0x9E37)));
        }

        public void Apply(Material m)
        {
            if (m == null) return;

            m.shaderKeywords = null;
            for (int i = 0; i < m_Keywords.Count; i++)
                m.EnableKeyword(m_Keywords[i]);

            for (int i = 0; i < m_Floats.Count; i++)
                m.SetFloat(m_Floats[i].id, m_Floats[i].v);

            for (int i = 0; i < m_Vectors.Count; i++)
                m.SetVector(m_Vectors[i].id, m_Vectors[i].v);
        }
    }
}
