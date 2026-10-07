using System.Collections.Generic;
using UnityEngine;

namespace LostOasis.SDF
{
    /// <summary>
    /// Hands out one shared <see cref="Material"/> per distinct look.
    ///
    /// This is the single biggest performance lever in the package. uGUI batches
    /// by material instance, so ten identical star icons that all resolve to the
    /// same Material object are one draw call; ten instanced materials are ten.
    /// Everything that varies per widget - size, animation phase, active blend -
    /// travels in the vertex stream instead, precisely so it does not fragment
    /// the batch.
    /// </summary>
    public static class SDFMaterialCache
    {
        /// <summary>
        /// Lets the editor assembly redirect newly created materials into a
        /// project asset, so shader variants survive the build-time stripper.
        /// </summary>
        public interface IMaterialStore
        {
            bool TryGet(long hash, out Material material);
            void Register(long hash, Material material);
        }

        static readonly Dictionary<long, Material> s_Runtime = new Dictionary<long, Material>(64);
        static IMaterialStore s_Store;
        static Shader s_Shader;

        /// <summary>Soft cap. Exceeding it means something is animating a material property that should live in the mesh.</summary>
        public static int WarnThreshold = 96;
        static bool s_Warned;

        public static int Count => s_Runtime.Count;

        public static void SetStore(IMaterialStore store) => s_Store = store;

        public static Shader Shader
        {
            get
            {
                if (s_Shader == null) s_Shader = UnityEngine.Shader.Find(SDFShaderIDs.ShaderName);
                return s_Shader;
            }
        }

        public static Material Resolve(long hash, SDFPropertyWriter writer)
        {
            if (s_Runtime.TryGetValue(hash, out var cached) && cached != null)
                return cached;

            if (s_Store != null && s_Store.TryGet(hash, out var stored) && stored != null)
            {
                s_Runtime[hash] = stored;
                return stored;
            }

            var shader = Shader;
            if (shader == null)
            {
                Debug.LogError("[LostOasisSDF] Shader '" + SDFShaderIDs.ShaderName +
                               "' not found. Make sure it is in the project and, for runtime-created " +
                               "looks, referenced by a ShaderVariantCollection or an Always Included shader.");
                return null;
            }

            var mat = new Material(shader)
            {
                name = "SDF_" + hash.ToString("X16"),
                hideFlags = HideFlags.DontSave
            };
            writer.Apply(mat);

            s_Runtime[hash] = mat;
            s_Store?.Register(hash, mat);

            if (!s_Warned && s_Runtime.Count > WarnThreshold)
            {
                s_Warned = true;
                Debug.LogWarning("[LostOasisSDF] " + s_Runtime.Count + " distinct SDF materials are alive. " +
                                 "Each distinct look is its own uGUI batch. If this number is climbing every " +
                                 "frame, something is animating a *material* property - move it to the " +
                                 "animation channels (which are GPU driven) instead.");
            }

            return mat;
        }

        /// <summary>Drop runtime-created materials. Editor/store owned materials are left alone.</summary>
        public static void Clear()
        {
            foreach (var kv in s_Runtime)
            {
                var m = kv.Value;
                if (m != null && m.hideFlags == HideFlags.DontSave)
                {
#if UNITY_EDITOR
                    Object.DestroyImmediate(m);
#else
                    Object.Destroy(m);
#endif
                }
            }
            s_Runtime.Clear();
            s_Warned = false;
        }
    }
}
