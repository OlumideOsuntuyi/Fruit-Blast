using System;
using System.Runtime.InteropServices;

using Unity.Collections;

using UnityEngine;
using UnityEngine.Rendering;

namespace FruitBlast.FX
{
    /// <summary>Size-over-life curve for a particle.</summary>
    public enum FXEase : byte
    {
        Linear,
        /// <summary>Fast start, soft landing.</summary>
        OutQuad,
        /// <summary>Overshoots the end size, then settles.</summary>
        OutBack,
        /// <summary>Slow start.</summary>
        InQuad,
        /// <summary>Grows to 120% by 25% of life, then shrinks to the end size.</summary>
        Pop
    }

    [Flags]
    public enum FXFlags : byte
    {
        None = 0,
        /// <summary>Rotate the quad to face the velocity and stretch it by speed.</summary>
        AlignVelocity = 1,
        /// <summary>Fade in over the first 12% of life instead of popping on.</summary>
        FadeIn = 2,
        /// <summary>Hold full alpha until 60% of life, then fade (good for debris).</summary>
        LateFade = 4
    }

    /// <summary>
    /// One simulated quad. Positions and sizes are in world units. Colours are sRGB;
    /// <see cref="additive"/> blends between alpha-blended (0) and additive (1) light.
    /// </summary>
    public struct FXParticle
    {
        public Vector2 pos, vel;
        public float gravity, drag;
        public float rot, spin;
        public float size0, size1;
        /// <summary>Extra length along the velocity, in seconds of travel (AlignVelocity only).</summary>
        public float stretch;
        /// <summary>Quad width / height. 1 = square.</summary>
        public float aspect;
        public Color32 color0, color1;
        public float additive;
        /// <summary>Negative age = start delay.</summary>
        public float age;
        public float life;
        public ushort sprite;
        public FXEase ease;
        public FXFlags flags;
    }

    /// <summary>
    /// Colour is the sRGB tint + alpha, uv.z the additive amount. The shader linearises the
    /// tint and premultiplies afterwards; premultiplying here, in gamma space, would crush
    /// fading particles toward black in a linear-space project.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    struct FXVertex
    {
        public Vector3 pos;
        public Color32 color;
        public Vector3 uv;
    }

    /// <summary>
    /// A fixed-capacity particle pool rendered as ONE dynamic mesh with ONE material.
    /// Simulated particles and immediate-mode quads (beams, bolts) share the buffer,
    /// so a whole layer of effects costs a single draw call. Nothing allocates after
    /// construction: particles live in a struct array and die by swap-remove.
    /// </summary>
    public sealed class FXBatch : IDisposable
    {
        const MeshUpdateFlags UploadFlags = MeshUpdateFlags.DontRecalculateBounds
                                          | MeshUpdateFlags.DontValidateIndices
                                          | MeshUpdateFlags.DontNotifyMeshUsers
                                          | MeshUpdateFlags.DontResetBoneBounds;

        readonly FXParticle[] particles;
        readonly int maxQuads;
        int count;

        NativeArray<FXVertex> vertices;
        int quadCount;

        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        readonly Vector4[] uvRects;     // xMin, yMin, xMax, yMax per sprite
        float z;

        public int Count => count;
        public int Capacity => particles.Length;
        public Transform Transform => renderer.transform;

        /// <summary>Global particle-count multiplier applied by the quality setting.</summary>
        public float Budget { get; set; } = 1f;

        public FXBatch(string name, Material material, Vector4[] uvRects, int capacity, int immediateQuads,
                       int sortingLayerId, int sortingOrder, Transform parent)
        {
            this.uvRects = uvRects;
            particles = new FXParticle[capacity];
            maxQuads = Mathf.Min(capacity + immediateQuads, 16000); // 16-bit indices
            vertices = new NativeArray<FXVertex>(maxQuads * 4, Allocator.Persistent,
                                                 NativeArrayOptions.UninitializedMemory);

            mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(maxQuads * 4,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 3));
            mesh.SetIndexBufferParams(maxQuads * 6, IndexFormat.UInt16);
            var indices = new NativeArray<ushort>(maxQuads * 6, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            for (int q = 0; q < maxQuads; q++)
            {
                int v = q * 4, i = q * 6;
                indices[i] = (ushort)v;
                indices[i + 1] = (ushort)(v + 1);
                indices[i + 2] = (ushort)(v + 2);
                indices[i + 3] = (ushort)(v + 2);
                indices[i + 4] = (ushort)(v + 3);
                indices[i + 5] = (ushort)v;
            }
            mesh.SetIndexBufferData(indices, 0, 0, indices.Length, UploadFlags);
            indices.Dispose();
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, 0), UploadFlags);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(100000f, 100000f, 100000f));

            var go = new GameObject(name);
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.allowOcclusionWhenDynamic = false;
            renderer.sortingLayerID = sortingLayerId;
            renderer.sortingOrder = sortingOrder;
            renderer.enabled = false;
        }

        /// <summary>World Z the quads are written at (the board plane).</summary>
        public float Z { get => z; set => z = value; }

        public void SetSorting(int layerId, int order)
        {
            renderer.sortingLayerID = layerId;
            renderer.sortingOrder = order;
        }

        public void Clear()
        {
            count = 0;
            quadCount = 0;
            renderer.enabled = false;
        }

        /// <summary>
        /// Reserves a particle and returns it by reference for the caller to fill in.
        /// When the pool is full the oldest-looking slot is recycled, so effects degrade
        /// instead of failing.
        /// </summary>
        public ref FXParticle Spawn()
        {
            int i;
            if (count < particles.Length) i = count++;
            else i = UnityEngine.Random.Range(0, particles.Length);
            ref var p = ref particles[i];
            p = default;
            p.aspect = 1f;
            p.life = 1f;
            p.color0 = p.color1 = new Color32(255, 255, 255, 255);
            return ref p;
        }

        /// <summary>Should an optional particle be spawned under the current budget?</summary>
        public bool Allow(float weight = 1f) => UnityEngine.Random.value <= Budget * weight;

        /// <summary>Scales a requested particle count by the budget, keeping at least <paramref name="min"/>.</summary>
        public int Scaled(int n, int min = 1) => Mathf.Max(min, Mathf.RoundToInt(n * Budget));

        // ─────────────────────────────────────────────────────────── immediate quads

        /// <summary>
        /// Queues a quad for THIS frame only (beams, bolts, anything an action animates
        /// by hand). Call from an action's update; the buffer is rebuilt every frame.
        /// </summary>
        public void Quad(Vector2 center, float angleRad, float width, float height, int sprite, Color32 tint,
                         float alpha, float additive, float uStart = 0f, float uEnd = 1f)
        {
            if (quadCount >= maxQuads) return;
            WriteQuad(quadCount++, center, angleRad, width * 0.5f, height * 0.5f, sprite, tint, alpha, additive,
                      uStart, uEnd);
        }

        /// <summary>Queues a quad stretched from <paramref name="a"/> to <paramref name="b"/>.</summary>
        public void Line(Vector2 a, Vector2 b, float thickness, int sprite, Color32 tint, float alpha,
                         float additive, float uStart = 0f, float uEnd = 1f)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 1e-5f) return;
            Quad((a + b) * 0.5f, Mathf.Atan2(d.y, d.x), len, thickness, sprite, tint, alpha, additive, uStart, uEnd);
        }

        // ─────────────────────────────────────────────────────────── simulation

        /// <summary>Simulates particles and uploads the mesh. Call once per frame, after actions.</summary>
        public void Build(float dt)
        {
            int immediate = quadCount;
            int q = immediate;

            for (int i = 0; i < count;)
            {
                ref var p = ref particles[i];
                p.age += dt;
                if (p.age >= p.life)
                {
                    particles[i] = particles[--count];
                    continue;
                }
                if (p.age < 0f) { i++; continue; }  // delayed start

                p.vel.y -= p.gravity * dt;
                if (p.drag > 0f) p.vel *= 1f / (1f + p.drag * dt);
                p.pos += p.vel * dt;
                p.rot += p.spin * dt;

                if (q < maxQuads)
                {
                    float t = p.age / p.life;
                    float size = Mathf.LerpUnclamped(p.size0, p.size1, Ease(p.ease, t));
                    float fade = 1f;
                    if ((p.flags & FXFlags.FadeIn) != 0) fade = Mathf.Min(1f, t * 8.3f);
                    if ((p.flags & FXFlags.LateFade) != 0) fade *= t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                    Color32 c = Color32.Lerp(p.color0, p.color1, t);
                    float hy = size * 0.5f;
                    float hx = hy * p.aspect;
                    float ang = p.rot;
                    if ((p.flags & FXFlags.AlignVelocity) != 0)
                    {
                        float sp = p.vel.magnitude;
                        if (sp > 1e-4f) ang = Mathf.Atan2(p.vel.y, p.vel.x);
                        hx += sp * p.stretch * 0.5f;
                    }
                    WriteQuad(q++, p.pos, ang, hx, hy, p.sprite, c, fade * c.a / 255f, p.additive, 0f, 1f);
                }
                i++;
            }

            quadCount = 0;   // immediate quads are consumed each frame
            Upload(q);
        }

        void Upload(int quads)
        {
            renderer.enabled = quads > 0;
            if (quads == 0) return;
            mesh.SetVertexBufferData(vertices, 0, 0, quads * 4, 0, UploadFlags);
            // Bounds are not recalculated, so fill the vertex range in by hand: GLES range draws use it.
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, quads * 6)
            {
                firstVertex = 0,
                vertexCount = quads * 4,
                bounds = mesh.bounds
            }, UploadFlags);
        }

        void WriteQuad(int q, Vector2 c, float ang, float hx, float hy, int sprite, Color32 tint, float alpha,
                       float additive, float u0, float u1)
        {
            var col = new Color32(tint.r, tint.g, tint.b, (byte)(255f * Mathf.Clamp01(alpha)));
            float add = Mathf.Clamp01(additive);

            Vector4 r = (uint)sprite < (uint)uvRects.Length ? uvRects[sprite] : new Vector4(0, 0, 1, 1);
            float ua = Mathf.LerpUnclamped(r.x, r.z, u0);
            float ub = Mathf.LerpUnclamped(r.x, r.z, u1);

            float cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
            float ax = hx * cs, ay = hx * sn;   // half-width axis
            float bx = -hy * sn, by = hy * cs;  // half-height axis

            int v = q * 4;
            vertices[v] = new FXVertex { pos = new Vector3(c.x - ax - bx, c.y - ay - by, z), color = col, uv = new Vector3(ua, r.y, add) };
            vertices[v + 1] = new FXVertex { pos = new Vector3(c.x + ax - bx, c.y + ay - by, z), color = col, uv = new Vector3(ub, r.y, add) };
            vertices[v + 2] = new FXVertex { pos = new Vector3(c.x + ax + bx, c.y + ay + by, z), color = col, uv = new Vector3(ub, r.w, add) };
            vertices[v + 3] = new FXVertex { pos = new Vector3(c.x - ax + bx, c.y - ay + by, z), color = col, uv = new Vector3(ua, r.w, add) };
        }

        static float Ease(FXEase e, float t)
        {
            switch (e)
            {
                case FXEase.OutQuad: return 1f - (1f - t) * (1f - t);
                case FXEase.InQuad: return t * t;
                case FXEase.OutBack:
                {
                    const float s = 1.70158f;
                    float u = t - 1f;
                    return 1f + (s + 1f) * u * u * u + s * u * u;
                }
                case FXEase.Pop:
                    // 0 → -0.2 (i.e. 120% of size0 when shrinking) → 1
                    return t < 0.25f ? -0.2f * (t / 0.25f) : Mathf.Lerp(-0.2f, 1f, (t - 0.25f) / 0.75f);
                default: return t;
            }
        }

        public void Dispose()
        {
            if (vertices.IsCreated) vertices.Dispose();
            if (mesh != null) UnityEngine.Object.Destroy(mesh);
            if (renderer != null) UnityEngine.Object.Destroy(renderer.gameObject);
        }
    }
}
