using System.Collections.Generic;

using UnityEngine;

namespace FruitBlast.FX
{
    // Effect recipes. Sizes are multiples of the board cell size `k`, so every effect
    // scales with the board. Counts go through Count()/Detail() so busy frames degrade
    // gracefully on slower devices.
    public sealed partial class FruitFX
    {
        const float Tau = Mathf.PI * 2f;

        static readonly Color White = Color.white;
        static readonly Color[] Rainbow =
        {
            new Color(1f, 0.25f, 0.3f), new Color(1f, 0.62f, 0.12f), new Color(1f, 0.9f, 0.25f),
            new Color(0.35f, 0.88f, 0.35f), new Color(0.3f, 0.52f, 1f), new Color(0.72f, 0.35f, 1f)
        };

        readonly List<Vector2> targetBuffer = new List<Vector2>(96);
        BannerAction banner;

        // ─────────────────────────────────────────────────────────── small helpers

        static float R(float a, float b) => Random.Range(a, b);

        static Vector2 Unit(float ang) => new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));

        static Vector2 RandUnit() => Unit(Random.value * Tau);

        static Color32 C(Color c, float a = 1f) =>
            new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f),
                        (byte)(Mathf.Clamp01(c.b) * 255f), (byte)(Mathf.Clamp01(a) * 255f));

        static ref FXParticle Emit(FXBatch b, ushort sprite, Vector2 pos, float life, float s0, float s1,
                                   Color32 c0, Color32 c1, float additive)
        {
            ref var p = ref b.Spawn();
            p.sprite = sprite;
            p.pos = pos;
            p.life = life;
            p.size0 = s0;
            p.size1 = s1;
            p.color0 = c0;
            p.color1 = c1;
            p.additive = additive;
            return ref p;
        }

        ushort BitFor(int id) => (uint)id < (uint)sBits.Length ? sBits[id] : sBits[0];

        static bool HasLeaf(int id) => id == 1 || id == 4 || id == 5 || id == 6;

        Color Juice(int id) => settings.JuiceColor(id);

        // ─────────────────────────────────────────────────────────── normal pop

        /// <summary>A fruit bursting: flash, ring, juice droplets, fruit bits, a leaf, twinkles.</summary>
        public void JuicePop(Vector2 p, int id, float k, float scale = 1f)
        {
            float d = Detail();
            Color jc = Juice(id);
            Color light = Color.Lerp(jc, White, 0.55f);

            ref var flash = ref Emit(over, sGlow, p, 0.22f, 1f * k * scale, 1.9f * k * scale, C(light, 0.95f), C(jc, 0f), 1f);
            flash.ease = FXEase.OutQuad;

            if (over.Allow(d))
            {
                ref var ring = ref Emit(over, sRing, p, 0.3f, 0.35f * k, 1.5f * k * scale, C(light, 0.9f), C(jc, 0f), 0.6f);
                ring.ease = FXEase.OutQuad;
            }
            if (under.Allow(d))
            {
                ref var splat = ref Emit(under, sSplash, p, 0.55f, 0.7f * k * scale, 1.2f * k * scale, C(jc, 0.75f), C(jc, 0f), 0f);
                splat.rot = Random.value * Tau;
                splat.ease = FXEase.OutQuad;
            }

            int n = Count(10f * scale, d, 2);
            for (int i = 0; i < n; i++)
            {
                Vector2 dir = RandUnit();
                ref var q = ref Emit(over, sDroplet, p + dir * (0.18f * k), R(0.35f, 0.6f), R(0.16f, 0.3f) * k,
                                     0.05f * k, C(jc), C(jc * 0.85f, 0.25f), 0f);
                q.vel = (dir * R(2.2f, 5.4f) + Vector2.up * 1.6f) * k;
                q.gravity = 15f * k;
                q.drag = 1.1f;
                q.stretch = 0.035f;
                q.flags = FXFlags.AlignVelocity;
            }

            int nb = Count(2.4f * scale, d, 1);
            for (int i = 0; i < nb; i++)
            {
                ref var q = ref Emit(over, BitFor(id), p + RandUnit() * (0.1f * k), R(0.5f, 0.75f),
                                     R(0.26f, 0.36f) * k, 0.2f * k, C(White), C(White), 0f);
                q.vel = (RandUnit() * R(1.4f, 3.4f) + Vector2.up * 2.6f) * k;
                q.gravity = 17f * k;
                q.spin = R(-11f, 11f);
                q.rot = Random.value * Tau;
                q.flags = FXFlags.LateFade;
                if (id <= 0 || id >= sBits.Length) { q.color0 = C(jc); q.color1 = C(jc); }
            }

            if (HasLeaf(id) && over.Allow(0.45f * d))
            {
                ref var q = ref Emit(over, sLeaf, p, R(0.7f, 0.95f), 0.32f * k, 0.26f * k, C(White), C(White), 0f);
                q.vel = new Vector2(R(-1.4f, 1.4f), R(2.2f, 3.4f)) * k;
                q.gravity = 6f * k;
                q.drag = 1.6f;
                q.spin = R(-6f, 6f);
                q.rot = Random.value * Tau;
                q.flags = FXFlags.LateFade;
            }

            int ns = Count(3f, d);
            for (int i = 0; i < ns; i++)
            {
                ref var q = ref Emit(over, sTwinkle, p + RandUnit() * (R(0.1f, 0.45f) * k), R(0.25f, 0.4f),
                                     R(0.26f, 0.42f) * k, 0f, C(White), C(light, 0f), 1f);
                q.age = -R(0f, 0.08f);
                q.spin = R(-3f, 3f);
            }
        }

        /// <summary>Small burst used where bolts land and for obstacle chips.</summary>
        void Impact(Vector2 p, Color c, float k)
        {
            Color light = Color.Lerp(c, White, 0.6f);
            ref var g = ref Emit(over, sGlowCore, p, 0.22f, 0.6f * k, 1.5f * k, C(light), C(c, 0f), 1f);
            g.ease = FXEase.OutQuad;
            int n = Count(3f, Detail());
            for (int i = 0; i < n; i++)
            {
                Vector2 dir = RandUnit();
                ref var q = ref Emit(over, sDot, p, R(0.2f, 0.34f), 0.14f * k, 0.03f * k, C(light), C(c, 0f), 1f);
                q.vel = dir * (R(3f, 6f) * k);
                q.drag = 4f;
                q.stretch = 0.05f;
                q.flags = FXFlags.AlignVelocity;
            }
        }

        // ─────────────────────────────────────────────────────────── obstacles

        void Crumble(Vector2 p, float k)
        {
            float d = Detail();
            Color stone = new Color(0.72f, 0.64f, 0.58f);
            ref var puff = ref Emit(over, sSmoke, p, 0.55f, 0.7f * k, 1.5f * k, C(stone, 0.7f), C(stone, 0f), 0f);
            puff.rot = Random.value * Tau;
            puff.spin = R(-1f, 1f);
            puff.ease = FXEase.OutQuad;
            int n = Count(6f, d, 2);
            for (int i = 0; i < n; i++)
            {
                ref var q = ref Emit(over, sChunk, p + RandUnit() * (0.15f * k), R(0.45f, 0.7f), R(0.2f, 0.32f) * k,
                                     0.14f * k, C(stone), C(stone * 0.8f), 0f);
                q.vel = (RandUnit() * R(1.8f, 4f) + Vector2.up * 2.4f) * k;
                q.gravity = 18f * k;
                q.spin = R(-9f, 9f);
                q.rot = Random.value * Tau;
                q.flags = FXFlags.LateFade;
            }
        }

        // ─────────────────────────────────────────────────────────── tiles

        static readonly Color IceColor = new Color(0.78f, 0.94f, 1f);
        static readonly Color ChainColor = new Color(0.72f, 0.74f, 0.8f);
        static readonly Color StainColor = new Color(0.93f, 0.33f, 0.55f);
        static readonly Color JamColor = new Color(0.62f, 0.12f, 0.36f);
        static readonly Color WaterColor = new Color(0.45f, 0.8f, 1f);

        /// <summary>Ice cracking (or shattering completely when <paramref name="gone"/>).</summary>
        public void IceShatter(Vector2 p, float k, bool gone)
        {
            float d = Detail();
            ref var flash = ref Emit(over, sGlowCore, p, 0.25f, 0.6f * k, gone ? 2f * k : 1.4f * k, C(White), C(IceColor, 0f), 1f);
            flash.ease = FXEase.OutQuad;
            ref var ring = ref Emit(over, sRing, p, 0.3f, 0.4f * k, (gone ? 1.8f : 1.2f) * k, C(IceColor), C(IceColor, 0f), 0.8f);
            ring.ease = FXEase.OutQuad;
            int n = Count(gone ? 10f : 5f, d, 2);
            for (int i = 0; i < n; i++)
            {
                ref var q = ref Emit(over, sChunk, p + RandUnit() * (0.2f * k), R(0.45f, 0.7f), R(0.14f, 0.26f) * k,
                                     0.1f * k, C(IceColor), C(IceColor * 0.9f, 0.8f), 0.15f);
                q.vel = (RandUnit() * R(1.8f, 4.2f) + Vector2.up * 2.2f) * k;
                q.gravity = 16f * k;
                q.spin = R(-10f, 10f);
                q.rot = Random.value * Tau;
                q.flags = FXFlags.LateFade;
            }
            int s = Count(4f, d);
            for (int i = 0; i < s; i++)
            {
                ref var q = ref Emit(over, sTwinkle, p + RandUnit() * (R(0.1f, 0.5f) * k), R(0.3f, 0.5f),
                                     R(0.25f, 0.4f) * k, 0f, C(White), C(IceColor, 0f), 1f);
                q.age = -R(0f, 0.1f);
            }
            if (gone) Shake(0.08f);
        }

        /// <summary>Chain link snapping: metal sparks and a spinning link.</summary>
        public void ChainBreak(Vector2 p, float k, bool gone)
        {
            float d = Detail();
            ref var flash = ref Emit(over, sGlowCore, p, 0.2f, 0.5f * k, 1.4f * k, C(new Color(1f, 0.95f, 0.8f)), C(ChainColor, 0f), 1f);
            flash.ease = FXEase.OutQuad;
            int n = Count(gone ? 14f : 8f, d, 3);
            for (int i = 0; i < n; i++)
            {
                ref var q = ref Emit(over, sDot, p, R(0.2f, 0.38f), 0.12f * k, 0.02f * k, C(new Color(1f, 0.9f, 0.6f)), C(new Color(1f, 0.6f, 0.2f), 0f), 1f);
                q.vel = RandUnit() * (R(4f, 8f) * k);
                q.drag = 3f;
                q.gravity = 8f * k;
                q.stretch = 0.06f;
                q.flags = FXFlags.AlignVelocity;
            }
            int c = gone ? 3 : 1;
            for (int i = 0; i < c; i++)
            {
                ref var q = ref Emit(over, sChunk, p, R(0.5f, 0.7f), 0.24f * k, 0.18f * k, C(ChainColor), C(ChainColor), 0f);
                q.vel = (RandUnit() * R(1.5f, 3f) + Vector2.up * 2.5f) * k;
                q.gravity = 18f * k;
                q.spin = R(-14f, 14f);
                q.aspect = 1.6f;
                q.flags = FXFlags.LateFade;
            }
            Shake(gone ? 0.1f : 0.04f);
        }

        /// <summary>A juice stain washing out.</summary>
        public void StainSplash(Vector2 p, float k, bool gone)
        {
            ref var splat = ref Emit(under, sSplash, p, 0.45f, 0.8f * k, (gone ? 1.4f : 1.1f) * k, C(StainColor, 0.6f), C(StainColor, 0f), 0f);
            splat.rot = Random.value * Tau;
            splat.ease = FXEase.OutQuad;
            int n = Count(gone ? 8f : 4f, Detail(), 2);
            for (int i = 0; i < n; i++)
            {
                Vector2 dir = RandUnit();
                ref var q = ref Emit(over, sDroplet, p + dir * (0.2f * k), R(0.35f, 0.55f), R(0.12f, 0.2f) * k, 0.04f * k,
                                     C(StainColor), C(StainColor, 0f), 0f);
                q.vel = (dir * R(2f, 4f) + Vector2.up * 1.5f) * k;
                q.gravity = 14f * k;
                q.stretch = 0.03f;
                q.flags = FXFlags.AlignVelocity;
            }
            if (gone)
            {
                ref var tw = ref Emit(over, sSpark, p, 0.45f, 0.5f * k, 0f, C(White), C(StainColor, 0f), 1f);
                tw.spin = 3f;
            }
        }

        /// <summary>Jam oozing from one cell onto the fruit next to it.</summary>
        public void JamSplat(Vector2 from, Vector2 to, float k)
        {
            ref var blob = ref Emit(over, sSplash, to, 0.45f, 0.5f * k, 1.3f * k, C(JamColor, 0.85f), C(JamColor, 0f), 0f);
            blob.rot = Random.value * Tau;
            blob.ease = FXEase.OutBack;
            int n = Count(6f, 1f, 3);
            for (int i = 0; i < n; i++)
            {
                Vector2 dir = ((to - from).normalized + RandUnit() * 0.6f).normalized;
                ref var q = ref Emit(over, sDroplet, from + (to - from) * 0.5f, R(0.3f, 0.5f), R(0.14f, 0.22f) * k, 0.05f * k,
                                     C(JamColor), C(JamColor, 0f), 0f);
                q.vel = dir * (R(2f, 4f) * k);
                q.gravity = 10f * k;
                q.stretch = 0.03f;
                q.flags = FXFlags.AlignVelocity;
            }
            Shake(0.05f);
        }

        /// <summary>A fruit washed off the board by a stream.</summary>
        public void WaterSplash(Vector2 p, int id, float k)
        {
            float d = Detail();
            ref var ring = ref Emit(over, sRingSoft, p, 0.4f, 0.4f * k, 1.4f * k, C(WaterColor, 0.8f), C(WaterColor, 0f), 0.6f);
            ring.ease = FXEase.OutQuad;
            int n = Count(6f, d, 2);
            for (int i = 0; i < n; i++)
            {
                ref var b = ref Emit(over, sBubble, p + RandUnit() * (0.3f * k), R(0.5f, 0.8f), R(0.14f, 0.26f) * k,
                                     R(0.3f, 0.4f) * k, C(White, 0.9f), C(White, 0f), 0.25f);
                b.vel = (RandUnit() * R(0.5f, 1.4f) + Vector2.up * 1.1f) * k;
                b.drag = 1.8f;
            }
            int m = Count(6f, d, 2);
            Color jc = Juice(id);
            for (int i = 0; i < m; i++)
            {
                Vector2 dir = RandUnit();
                ref var q = ref Emit(over, sDroplet, p, R(0.3f, 0.5f), R(0.12f, 0.2f) * k, 0.04f * k,
                                     C(i % 2 == 0 ? WaterColor : jc), C(WaterColor, 0f), 0f);
                q.vel = (dir * R(2f, 4f) + Vector2.up * 2f) * k;
                q.gravity = 14f * k;
                q.stretch = 0.03f;
                q.flags = FXFlags.AlignVelocity;
            }
        }

        // ─────────────────────────────────────────────────────────── striped

        void LineBlast(MatchBoard b, Vector2Int cell, bool horizontal, int id, float k)
        {
            var size = b._info.size;
            Vector2 origin = BoardToWorld(b, cell);
            Vector2 endA, endB;
            if (horizontal)
            {
                endA = BoardToWorld(b, new Vector2(-0.5f, cell.y));
                endB = BoardToWorld(b, new Vector2(size.x - 0.5f, cell.y));
            }
            else
            {
                endA = BoardToWorld(b, new Vector2(cell.x, -0.5f));
                endB = BoardToWorld(b, new Vector2(cell.x, size.y - 0.5f));
            }
            LineBlast(origin, endA, endB, id, k);
        }

        /// <summary>Line blast from <paramref name="origin"/> out to both ends of its row or column.</summary>
        public void LineBlast(Vector2 origin, Vector2 endA, Vector2 endB, int id, float k)
        {
            Color jc = Juice(id);
            ref var f = ref Emit(over, sGlowCore, origin, 0.3f, 1.2f * k, 2.8f * k, C(White), C(jc, 0f), 1f);
            f.ease = FXEase.OutQuad;
            ref var r = ref Emit(over, sRing, origin, 0.34f, 0.4f * k, 2.4f * k, C(Color.Lerp(jc, White, 0.5f)), C(jc, 0f), 0.8f);
            r.ease = FXEase.OutQuad;
            Run(LineBlastAction.Get(origin, endA, endB, jc, k));
            if (FruitBlast.UI.Farm.FarmTheme.Active.IsStand) SeamUnzip(origin, endA, endB, k);
            Shake(0.22f);
        }

        /// <summary>Called by <see cref="LineBlastAction"/> to scatter sparks behind a travelling head.</summary>
        internal void BlastSparks(Vector2 head, Vector2 dir, Color c, float k)
        {
            Color light = Color.Lerp(c, White, 0.6f);
            Vector2 perp = new Vector2(-dir.y, dir.x);
            for (int i = 0; i < 2; i++)
            {
                if (!over.Allow()) continue;
                float side = Random.value < 0.5f ? -1f : 1f;
                ref var q = ref Emit(over, i == 0 ? sDot : sTwinkle, head + perp * (side * R(0f, 0.25f) * k),
                                     R(0.22f, 0.4f), R(0.12f, 0.3f) * k, 0f, C(light), C(c, 0f), 1f);
                q.vel = (perp * (side * R(0.8f, 2.6f)) - dir * R(0.5f, 2f)) * k;
                q.drag = 3f;
                if (i == 0)
                {
                    q.stretch = 0.05f;
                    q.flags = FXFlags.AlignVelocity;
                }
            }
        }

        // ─────────────────────────────────────────────────────────── bomb (wrapped)

        /// <summary>Wrapped-bomb explosion reaching <paramref name="radius"/> cells.</summary>
        public void Bomb(Vector2 p, int id, float k, int radius)
        {
            float d = Detail();
            Color jc = Juice(id);
            Color light = Color.Lerp(jc, White, 0.5f);
            float reach = (radius * 2 + 1) * k;

            ref var flash = ref Emit(over, sFlash, p, 0.36f, 1.2f * k, 4.6f * k, C(White), C(jc, 0f), 1f);
            flash.spin = R(-1.5f, 1.5f);
            flash.ease = FXEase.OutQuad;
            ref var glow = ref Emit(over, sGlow, p, 0.32f, 2f * k, 4.2f * k, C(jc, 0.9f), C(jc, 0f), 1f);
            glow.ease = FXEase.OutQuad;
            ref var shock = ref Emit(over, sRingSoft, p, 0.46f, 0.6f * k, reach * 1.05f, C(light, 0.95f), C(jc, 0f), 0.5f);
            shock.ease = FXEase.OutQuad;
            ref var ring = ref Emit(over, sRing, p, 0.36f, 0.4f * k, reach * 0.85f, C(White), C(jc, 0f), 1f);
            ring.ease = FXEase.OutQuad;
            ring.age = -0.04f;
            ref var scorch = ref Emit(under, sSplash, p, 0.7f, 1.2f * k, 2.2f * k, C(jc, 0.6f), C(jc, 0f), 0f);
            scorch.rot = Random.value * Tau;
            scorch.ease = FXEase.OutQuad;

            Color smoke = Color.Lerp(jc, new Color(0.86f, 0.82f, 0.9f), 0.65f);
            // a jam jar splashes rather than smokes
            int ns = Count(FruitBlast.UI.Farm.FarmTheme.Active.IsStand ? 2f : 7f, d, 1);
            for (int i = 0; i < ns; i++)
            {
                Vector2 dir = RandUnit();
                ref var q = ref Emit(over, sSmoke, p + dir * (0.35f * k), R(0.45f, 0.7f), R(0.9f, 1.3f) * k,
                                     R(1.8f, 2.4f) * k, C(smoke, 0.6f), C(smoke, 0f), 0f);
                q.vel = dir * (R(0.6f, 1.6f) * k);
                q.drag = 2.2f;
                q.spin = R(-1.2f, 1.2f);
                q.rot = Random.value * Tau;
                q.ease = FXEase.OutQuad;
            }

            int nst = Count(14f, d, 4);
            for (int i = 0; i < nst; i++)
            {
                ref var q = ref Emit(over, sDot, p, R(0.28f, 0.45f), 0.16f * k, 0.04f * k, C(light), C(jc, 0f), 1f);
                q.vel = RandUnit() * (R(6f, 11f) * k);
                q.drag = 3.2f;
                q.stretch = 0.07f;
                q.flags = FXFlags.AlignVelocity;
            }

            int nd = Count(10f, d, 3);
            for (int i = 0; i < nd; i++)
            {
                bool bit = (i & 1) == 0;
                ref var q = ref Emit(over, bit ? BitFor(id) : sChunk, p + RandUnit() * (0.2f * k), R(0.55f, 0.9f),
                                     R(0.28f, 0.4f) * k, 0.22f * k, bit ? C(White) : C(jc), bit ? C(White) : C(jc * 0.8f), 0f);
                q.vel = (RandUnit() * R(3.5f, 7.5f) + Vector2.up * 2f) * k;
                q.gravity = 20f * k;
                q.spin = R(-12f, 12f);
                q.rot = Random.value * Tau;
                q.flags = FXFlags.LateFade;
            }

            int ndr = Count(10f, d, 3);
            for (int i = 0; i < ndr; i++)
            {
                Vector2 dir = RandUnit();
                ref var q = ref Emit(over, sDroplet, p + dir * (0.3f * k), R(0.4f, 0.65f), R(0.18f, 0.3f) * k,
                                     0.05f * k, C(jc), C(jc * 0.85f, 0.2f), 0f);
                q.vel = (dir * R(4f, 8f) + Vector2.up * 1.5f) * k;
                q.gravity = 16f * k;
                q.drag = 1.4f;
                q.stretch = 0.04f;
                q.flags = FXFlags.AlignVelocity;
            }
            Shake(0.5f);
        }

        // ─────────────────────────────────────────────────────────── colour bomb

        void ColorBomb(MatchBoard b, Vector2 p, int id, float k)
        {
            targetBuffer.Clear();
            var grid = b.board != null ? b.board.board : null;
            if (grid != null && id > 0)
            {
                foreach (var s in grid)
                {
                    if (s == null || s.id != id) continue;
                    if (s.phase is MatchItem.Phase.colorbomb or MatchItem.Phase.locked) continue;
                    targetBuffer.Add(BoardToWorld(b, s.pos));
                }
            }
            ColorBomb(p, targetBuffer, id, k);
        }

        /// <summary>Colour bomb at <paramref name="p"/> firing bolts at every point in <paramref name="targets"/>.</summary>
        public void ColorBomb(Vector2 p, List<Vector2> targets, int id, float k)
        {
            // keep the bolt count sane on a full-board clear
            while (targets.Count > 40) targets.RemoveAt(Random.Range(0, targets.Count));

            Color jc = id > 0 ? Juice(id) : White;
            ref var core = ref Emit(over, sGlowCore, p, 0.5f, 1.4f * k, 3.4f * k, C(White), C(jc, 0f), 1f);
            core.ease = FXEase.OutQuad;
            ref var sw = ref Emit(over, sSwirl, p, 0.7f, 1.2f * k, 3f * k, C(White, 0.95f), C(jc, 0f), 1f);
            sw.spin = -7f;
            sw.ease = FXEase.OutQuad;
            for (int i = 0; i < Rainbow.Length; i++)
            {
                ref var r = ref Emit(over, sRing, p, 0.42f, 0.4f * k, (2.6f + i * 0.35f) * k, C(Rainbow[i]), C(Rainbow[i], 0f), 1f);
                r.age = -i * 0.035f;
                r.ease = FXEase.OutQuad;
            }
            int n = Count(12f, Detail(), 4);
            for (int i = 0; i < n; i++)
            {
                ref var q = ref Emit(over, sSpark, p, R(0.4f, 0.6f), R(0.35f, 0.5f) * k, 0f,
                                     C(Rainbow[i % Rainbow.Length]), C(White, 0f), 1f);
                q.vel = Unit(i * Tau / n) * (R(3.5f, 5f) * k);
                q.drag = 3.5f;
                q.spin = R(-4f, 4f);
            }
            Run(ColorBombAction.Get(p, targets, jc, k));
            Shake(0.45f);
        }

        internal void BoltImpact(Vector2 p, Color c, float k) => Impact(p, c, k);

        // ─────────────────────────────────────────────────────────── special created

        void SpecialFormed(CellSlotItem item, MatchBoard b)
        {
            float k = Cell(b);
            SpecialFormed(item.transform.position, item.slot.phase, item.slot.id, k);
            Run(PunchAction.Get(item.transform, item, 0.42f, 0.32f));
        }

        /// <summary>Fanfare for a special piece appearing at <paramref name="p"/>.</summary>
        public void SpecialFormed(Vector2 p, MatchItem.Phase phase, int id, float k)
        {
            bool rainbow = phase == MatchItem.Phase.colorbomb;
            Color jc = rainbow ? White : Juice(id);
            Color light = Color.Lerp(jc, White, 0.6f);

            ref var flash = ref Emit(over, sGlowCore, p, 0.36f, 0.6f * k, 2.4f * k, C(light), C(jc, 0f), 1f);
            flash.ease = FXEase.OutQuad;
            ref var burst = ref Emit(over, sFlash, p, 0.4f, 0.6f * k, 2.3f * k, C(White, 0.9f), C(jc, 0f), 1f);
            burst.spin = R(-2f, 2f);
            burst.rot = Random.value * Tau;
            burst.ease = FXEase.OutQuad;
            ref var ring = ref Emit(over, sRing, p, 0.42f, 0.3f * k, 1.9f * k, C(White), C(jc, 0f), 1f);
            ring.ease = FXEase.OutQuad;

            int n = Count(8f, 1f, 4);
            for (int i = 0; i < n; i++)
            {
                Color c = rainbow ? Rainbow[i % Rainbow.Length] : light;
                ref var q = ref Emit(over, sSpark, p, R(0.45f, 0.65f), R(0.3f, 0.42f) * k, 0f, C(c), C(c, 0f), 1f);
                q.vel = Unit(i * Tau / n + R(-0.2f, 0.2f)) * (R(2.8f, 4f) * k);
                q.drag = 4f;
                q.spin = R(-4f, 4f);
            }
        }

        // ─────────────────────────────────────────────────────────── fish

        internal void FishBubbles(Vector2 p, Vector2 vel, int id, float k)
        {
            if (FruitBlast.UI.Farm.FarmTheme.Active.IsStand) { Pollen(p, vel, k); return; }   // a bee, not a fish
            if (!over.Allow()) return;
            Color jc = Juice(id);
            ref var b = ref Emit(over, sBubble, p + RandUnit() * (0.12f * k), R(0.45f, 0.7f), R(0.12f, 0.22f) * k,
                                 R(0.25f, 0.34f) * k, C(Color.Lerp(jc, White, 0.7f), 0.9f), C(White, 0f), 0.25f);
            b.vel = (-vel.normalized * R(0.4f, 1f) + Vector2.up * R(0.4f, 0.9f)) * k;
            b.drag = 1.5f;
            b.flags = FXFlags.FadeIn;
            if (over.Allow(0.5f))
            {
                ref var q = ref Emit(over, sDroplet, p, R(0.3f, 0.45f), R(0.1f, 0.16f) * k, 0.03f * k, C(jc), C(jc, 0f), 0f);
                q.vel = (-vel.normalized * R(0.5f, 1.5f) + RandUnit() * 0.8f) * k;
                q.gravity = 8f * k;
                q.stretch = 0.03f;
                q.flags = FXFlags.AlignVelocity;
            }
        }

        internal void FishSplash(Vector2 p, int id, float k)
        {
            if (FruitBlast.UI.Farm.FarmTheme.Active.IsStand) { PollenBurst(p, id, k); return; }
            JuicePop(p, id, k, 1.15f);
            int n = Count(7f, Detail(), 3);
            for (int i = 0; i < n; i++)
            {
                ref var b = ref Emit(over, sBubble, p + RandUnit() * (0.25f * k), R(0.5f, 0.8f), R(0.14f, 0.26f) * k,
                                     R(0.3f, 0.4f) * k, C(White, 0.9f), C(White, 0f), 0.25f);
                b.vel = (RandUnit() * R(0.5f, 1.6f) + Vector2.up * 1.2f) * k;
                b.drag = 1.8f;
            }
            Shake(0.12f);
        }

        // ─────────────────────────────────────────────────────────── combos & banners

        static Gradient MakeGradient(Color bottom, Color top)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(bottom, 0f), new GradientColorKey(Color.Lerp(bottom, top, 0.6f), 0.55f), new GradientColorKey(top, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        static Gradient RainbowGradient()
        {
            var g = new Gradient();
            var keys = new GradientColorKey[Rainbow.Length];
            for (int i = 0; i < Rainbow.Length; i++) keys[i] = new GradientColorKey(Color.Lerp(Rainbow[i], White, 0.2f), i / (Rainbow.Length - 1f));
            g.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        void ComboStyle(int level, out Gradient text, out Color burst)
        {
            switch (level)
            {
                case 0: text = MakeGradient(new Color(1f, 0.52f, 0.08f), new Color(1f, 0.97f, 0.6f)); burst = new Color(1f, 0.72f, 0.2f); break;
                case 1: text = MakeGradient(new Color(0.2f, 0.72f, 0.2f), new Color(0.9f, 1f, 0.6f)); burst = new Color(0.5f, 0.86f, 0.34f); break;
                case 2: text = MakeGradient(new Color(1f, 0.22f, 0.52f), new Color(1f, 0.86f, 0.94f)); burst = new Color(1f, 0.45f, 0.7f); break;
                case 3: text = MakeGradient(new Color(0.58f, 0.22f, 0.92f), new Color(0.96f, 0.84f, 1f)); burst = new Color(0.78f, 0.5f, 1f); break;
                default: text = RainbowGradient(); burst = new Color(1f, 0.8f, 0.3f); break;
            }
        }

        void ComboWord(MatchBoard b, string word, int level, float k, float scale) =>
            ComboWord(BoardCenter(b) + Vector3.up * (0.4f * k), word, level, k, scale);

        /// <summary>
        /// Combo word at <paramref name="c"/> with its burst backdrop. <paramref name="level"/> picks
        /// the colour scheme: 0..3 for the word list, anything higher for rainbow.
        /// </summary>
        public void ComboWord(Vector3 c, string word, int level, float k, float scale)
        {
            ComboStyle(level, out var grad, out var burst);
            text.Combo(word, c + Vector3.back * 0.05f, grad, k, scale);
            float bannerScale = scale * Mathf.Clamp(word.Length / 8f, 0.8f, 1.35f);
            // one banner at a time: long cascades restart it rather than stacking bursts
            if (banner != null && banner.Alive) banner.Restart(c, burst, k, bannerScale);
            else Run(banner = BannerAction.Get(c, burst, k, bannerScale));

            int n = Count(18f, 1f, 8);
            for (int i = 0; i < n; i++)
            {
                Color cc = Rainbow[i % Rainbow.Length];
                bool conf = (i & 1) == 0;
                ref var q = ref Emit(over, conf ? sConfetti : sStar, (Vector2)c + RandUnit() * (0.3f * k), R(0.8f, 1.2f),
                                     (conf ? R(0.18f, 0.26f) : R(0.26f, 0.36f)) * k, 0.12f * k, C(cc), C(cc, 0f), 0f);
                q.vel = (RandUnit() * R(3f, 6f) + Vector2.up * 2f) * k;
                q.gravity = 7f * k;
                q.drag = 2f;
                q.spin = R(-8f, 8f);
                q.rot = Random.value * Tau;
                q.aspect = conf ? 1.8f : 1f;
                q.flags = FXFlags.LateFade;
            }
            Shake(level >= 3 ? 0.2f : 0.1f);
        }

        internal void BannerQuads(Vector2 c, float t, float life, Color burst, float k, float scale)
        {
            float pop = t < 0.3f ? OutBack(t / 0.3f) : 1f;
            float fade = t < life - 0.35f ? 1f : Mathf.Clamp01((life - t) / 0.35f);
            float size = 6.2f * k * scale * pop;
            over.Quad(c, t * 0.35f, size * 1.2f, size * 1.2f, sRays, C(Color.Lerp(burst, White, 0.45f)), 0.38f * fade, 1f);
            over.Quad(c, -t * 0.1f, size, size * 0.6f, sBurst, C(burst), 0.95f * fade, 0f);
            over.Quad(c, 0f, size * 0.7f, size * 0.42f, sGlow, C(White), 0.35f * fade, 1f);
        }

        static float OutBack(float t)
        {
            const float s = 2.2f;
            float u = t - 1f;
            return 1f + (s + 1f) * u * u * u + s * u * u;
        }

        /// <summary>Big flash for two specials swapped into each other.</summary>
        public void SuperFlash(Vector2 p, float k)
        {
            ref var f = ref Emit(over, sFlash, p, 0.4f, 1.5f * k, 6.5f * k, C(White), C(White, 0f), 1f);
            f.spin = R(-1f, 1f);
            f.ease = FXEase.OutQuad;
            for (int i = 0; i < 3; i++)
            {
                // thin rings only: a soft ring this large would fog the whole board
                ref var r = ref Emit(over, sRing, p, 0.38f, 0.5f * k, (5.5f + i * 2f) * k,
                                     C(Rainbow[(i * 2) % Rainbow.Length], 0.9f), C(White, 0f), 0.8f);
                r.age = -i * 0.06f;
                r.ease = FXEase.OutQuad;
            }
            Shake(0.65f);
        }

        void Celebrate(MatchBoard b, float k)
        {
            Vector2 c = BoardCenter(b);
            var size = b._info.size;
            float halfW = size.x * 0.5f * k;
            int n = Count(46f, 1f, 16);
            for (int i = 0; i < n; i++)
            {
                Color cc = Rainbow[i % Rainbow.Length];
                ref var q = ref Emit(over, (i % 3 == 0) ? sStar : sConfetti,
                                     c + new Vector2(R(-halfW, halfW), size.y * 0.55f * k), R(1.6f, 2.4f),
                                     R(0.2f, 0.32f) * k, 0.2f * k, C(cc), C(cc, 0f), 0f);
                q.vel = new Vector2(R(-1f, 1f), R(-3f, -1f)) * k;
                q.gravity = 3f * k;
                q.drag = 0.8f;
                q.spin = R(-6f, 6f);
                q.aspect = (i % 3 == 0) ? 1f : 1.8f;
                q.age = -R(0f, 0.6f);
                q.flags = FXFlags.LateFade;
            }
        }

        // ─────────────────────────────────────────────────────────── target collected

        void TargetCollected(MatchBoard b, Vector3 worldPos, int id)
        {
            if (hud == null || id <= 0) return;
            if (!Gameplay.items.TryGetValue(id, out var item)) return;
            var details = item.GetDetails(MatchItem.Phase.target);
            if (details == null || details.icon == null) return;
            hud.FlyTarget(worldPos, details.icon, Cell(b), Juice(id));
        }

        internal ushort SpriteBeam => sBeam;
        internal ushort SpriteBolt => sBolt;
        internal ushort SpriteBeamHead => sBeamHead;
        internal ushort SpriteGlow => sGlow;
        internal ushort SpriteGlowCore => sGlowCore;
        internal ushort SpriteRing => sRing;
    }
}
