using System.Collections.Generic;
using UnityEngine;

namespace LostOasis.SDF
{
    /// <summary>
    /// Project asset that owns one material per distinct SDF look.
    ///
    /// Two jobs:
    ///  1. Batching. Every widget with the same look points at the same Material
    ///     object, which is what lets uGUI merge them into one draw call.
    ///  2. Shader variants. Runtime-created materials are invisible to the build
    ///     time variant stripper, so a look that only ever appears at runtime can
    ///     come back as magenta on device. Materials that live in this asset are
    ///     seen by the stripper and survive.
    ///
    /// Put the asset in a Resources folder (the create menu does this for you)
    /// and it is loaded automatically on first use.
    /// </summary>
    public class SDFMaterialLibrary : ScriptableObject, SDFMaterialCache.IMaterialStore
    {
        public const string ResourcePath = "LostOasisSDFMaterialLibrary";

        [System.Serializable]
        public struct Entry
        {
            public long hash;
            public Material material;
        }

        [SerializeField] List<Entry> m_Entries = new List<Entry>();

        [System.NonSerialized] Dictionary<long, Material> m_Lookup;

        public IReadOnlyList<Entry> Entries => m_Entries;

        void BuildLookup()
        {
            m_Lookup = new Dictionary<long, Material>(m_Entries.Count);
            for (int i = 0; i < m_Entries.Count; i++)
            {
                var e = m_Entries[i];
                if (e.material != null) m_Lookup[e.hash] = e.material;
            }
        }

        public bool TryGet(long hash, out Material material)
        {
            if (m_Lookup == null) BuildLookup();
            return m_Lookup.TryGetValue(hash, out material) && material != null;
        }

        /// <summary>No-op in a player: the library is read-only outside the editor.</summary>
        public virtual void Register(long hash, Material material) { }

        /// <summary>Editor-side insertion. Returns false when the hash is already present.</summary>
        public bool AddEntry(long hash, Material material)
        {
            if (material == null) return false;
            if (m_Lookup == null) BuildLookup();
            if (m_Lookup.ContainsKey(hash)) return false;

            m_Entries.Add(new Entry { hash = hash, material = material });
            m_Lookup[hash] = material;
            return true;
        }

        public void RemoveMissing()
        {
            m_Entries.RemoveAll(e => e.material == null);
            m_Lookup = null;
        }

        // -------------------------------------------------------------------
        static SDFMaterialLibrary s_Loaded;
        static bool s_Tried;

        public static SDFMaterialLibrary Load()
        {
            if (s_Tried) return s_Loaded;
            s_Tried = true;
            s_Loaded = Resources.Load<SDFMaterialLibrary>(ResourcePath);
            return s_Loaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void InstallAtRuntime()
        {
            var lib = Load();
            if (lib != null) SDFMaterialCache.SetStore(lib);
        }
    }
}
