using UnityEngine;

namespace FruitBlast.FX
{
    // Fruit Stand effects: every blocker reacts to every hit in its own material, the jam jar pops
    // its lid, the stitched fruit's seam unzips along the line, and the bee leaves pollen.
    public sealed partial class FruitFX
    {
        static readonly Color WoodColor = new Color(0.72f, 0.47f, 0.25f);
        static readonly Color HoneyColor = new Color(0.96f, 0.68f, 0.16f);
        static readonly Color StoneColor = new Color(0.62f, 0.62f, 0.68f);
        static readonly Color TwineColor = new Color(0.72f, 0.56f, 0.34f);
        static readonly Color PollenColor = new Color(1f, 0.86f, 0.3f);
        static readonly Color ThreadColor = new Color(1f, 0.97f, 0.9f);

        void SubscribeFarm() => Slot.ObstacleHit += OnObstacleHit;

        void UnsubscribeFarm() => Slot.ObstacleHit -= OnObstacleHit;

        /// <summary>A blocker lost a layer but is still standing: a smaller reaction and a wobble.</summary>
        void OnObstacleHit(Slot slot, bool gone)
        {
            if (gone || slot == null || !Live(out var b)) return;
            float k = Cell(b);
            Vector2 p = BoardToWorld(b, slot.pos);
            BlockerBreak(p, ObstacleRules.KindOf(slot.id), k, false);
            if (slot.display != null && slot.display.isActiveAndEnabled)
                slot.display.PlayJuice(slot.display.Wobble(0.32f, 9f));
        }

        /// <summary>A blocker taking a hit, in its own material. <paramref name="gone"/>: the last layer.</summary>
        public void BlockerBreak(Vector2 p, ObstacleKind kind, float k, bool gone)
        {
            float d = Detail();
            float amount = gone ? 1f : 0.45f;
            switch (kind)
            {
                case ObstacleKind.Crate:
                {
                    // splinters: long thin chips that tumble
                    int n = Count(8f * amount, d, 2);
                    for (int i = 0; i < n; i++)
                    {
                        ref var q = ref Emit(over, sChunk, p + RandUnit() * (0.2f * k), R(0.45f, 0.75f), R(0.18f, 0.3f) * k,
                                             0.12f * k, C(WoodColor), C(WoodColor * 0.75f), 0f);
                        q.vel = (RandUnit() * R(2f, 4.5f) + Vector2.up * 2.6f) * k;
                        q.gravity = 18f * k;
                        q.spin = R(-12f, 12f);
                        q.rot = Random.value * Tau;
                        q.aspect = 3.2f;
                        q.flags = FXFlags.LateFade;
                    }
                    ref var dust = ref Emit(over, sSmoke, p, 0.45f, 0.6f * k, 1.3f * k, C(new Color(0.85f, 0.72f, 0.55f), 0.5f * amount), C(WoodColor, 0f), 0f);
                    dust.rot = Random.value * Tau;
                    dust.ease = FXEase.OutQuad;
                    break;
                }
                case ObstacleKind.Honey:
                {
                    // slow golden drips and a sticky splat under the cell
                    int n = Count(7f * amount + 1f, d, 2);
                    for (int i = 0; i < n; i++)
                    {
                        ref var q = ref Emit(over, sDroplet, p + new Vector2(R(-0.4f, 0.4f), R(-0.1f, 0.3f)) * k, R(0.6f, 0.95f),
                                             R(0.16f, 0.26f) * k, 0.1f * k, C(HoneyColor), C(HoneyColor * 0.85f, 0.2f), 0f);
                        q.vel = (new Vector2(R(-0.6f, 0.6f), R(0.6f, 1.6f))) * k;
                        q.gravity = 7f * k;
                        q.drag = 2.5f;
                        q.stretch = 0.08f;
                        q.flags = FXFlags.AlignVelocity;
                    }
                    ref var splat = ref Emit(under, sSplash, p, gone ? 1.2f : 0.7f, 0.8f * k, 1.4f * k, C(HoneyColor, 0.55f), C(HoneyColor, 0f), 0f);
                    splat.rot = Random.value * Tau;
                    splat.ease = FXEase.OutQuad;
                    break;
                }
                case ObstacleKind.Jam:
                {
                    // a jelly wobble ring and berry droplets
                    ref var ring = ref Emit(over, sRingSoft, p, 0.4f, 0.8f * k, 1.9f * k, C(JamColor, 0.8f), C(JamColor, 0f), 0f);
                    ring.ease = FXEase.OutQuad;
                    int n = Count(9f * amount + 1f, d, 2);
                    for (int i = 0; i < n; i++)
                    {
                        ref var q = ref Emit(over, sDroplet, p, R(0.35f, 0.6f), R(0.16f, 0.28f) * k, 0.05f * k, C(JamColor), C(JamColor * 0.8f, 0.2f), 0f);
                        q.vel = (RandUnit() * R(2.5f, 5.5f) + Vector2.up * 1.8f) * k;
                        q.gravity = 16f * k;
                        q.stretch = 0.05f;
                        q.flags = FXFlags.AlignVelocity;
                    }
                    break;
                }
                case ObstacleKind.Stone:
                {
                    if (gone) { Crumble(p, k); break; }
                    int n = Count(4f, d, 2);
                    for (int i = 0; i < n; i++)
                    {
                        ref var q = ref Emit(over, sChunk, p + RandUnit() * (0.3f * k), R(0.35f, 0.55f), R(0.1f, 0.18f) * k,
                                             0.06f * k, C(StoneColor), C(StoneColor * 0.8f), 0f);
                        q.vel = (RandUnit() * R(1.5f, 3.5f) + Vector2.up * 2f) * k;
                        q.gravity = 18f * k;
                        q.spin = R(-10f, 10f);
                        q.flags = FXFlags.LateFade;
                    }
                    break;
                }
                default:
                    Crumble(p, k);
                    break;
            }
            if (gone) Shake(0.06f);
        }

        /// <summary>
        /// A soft juice stain left on the picnic cloth, fading over a few seconds. Specials always leave
        /// one; ordinary pops now and then. Juicy tier and up (it lives in the under-the-fruit batch).
        /// </summary>
        void ClothStain(Vector2 p, int id, float k, bool special)
        {
            if (id <= 0 || FruitBlast.Quality.FarmQuality.Liquid < 2 || !FruitBlast.UI.Farm.FarmTheme.Active.IsStand) return;
            if (!special && Random.value > 0.25f) return;
            Color jc = Juice(id);
            ref var s = ref Emit(under, sSplash, p + RandUnit() * (0.15f * k), R(3.2f, 4.5f), R(0.7f, 1.0f) * k * (special ? 1.6f : 1f),
                                 R(0.8f, 1.1f) * k * (special ? 1.7f : 1f), C(jc, 0.32f), C(jc, 0f), 0f);
            s.rot = Random.value * Tau;
            s.flags = FXFlags.LateFade;
        }

        /// <summary>The jam jar's lid flies off, spinning, as the jam goes everywhere.</summary>
        void JarLid(Vector2 p, int id, float k)
        {
            Color jc = Juice(id);
            ref var lid = ref Emit(over, sChunk, p + Vector2.up * (0.3f * k), 0.8f, 0.5f * k, 0.42f * k, C(Color.Lerp(jc, White, 0.35f)), C(jc), 0f);
            lid.vel = new Vector2(R(-1.5f, 1.5f), R(7f, 9f)) * k;
            lid.gravity = 22f * k;
            lid.spin = R(-16f, 16f);
            lid.aspect = 2.4f;
            lid.flags = FXFlags.LateFade;
            // jam splats left on the cloth around the jar
            int n = Count(5f, Detail(), 2);
            for (int i = 0; i < n; i++)
            {
                ref var s = ref Emit(under, sSplash, p + RandUnit() * (R(0.6f, 1.6f) * k), R(1.2f, 1.8f), R(0.5f, 0.9f) * k,
                                     R(0.7f, 1.1f) * k, C(jc, 0.5f), C(jc, 0f), 0f);
                s.rot = Random.value * Tau;
                s.ease = FXEase.OutQuad;
            }
        }

        /// <summary>The stitched fruit's seam unzips: thread stitches pop off along the whole line.</summary>
        void SeamUnzip(Vector2 origin, Vector2 endA, Vector2 endB, float k)
        {
            float d = Detail();
            for (int side = 0; side < 2; side++)
            {
                Vector2 end = side == 0 ? endA : endB;
                Vector2 dir = (end - origin);
                float len = dir.magnitude;
                if (len < 0.01f) continue;
                dir /= len;
                Vector2 perp = new Vector2(-dir.y, dir.x);
                int n = Mathf.Max(2, Mathf.RoundToInt(len / (0.35f * k) * Mathf.Clamp01(d + 0.3f)));
                for (int i = 0; i < n; i++)
                {
                    float t = (i + 0.5f) / n;
                    Vector2 at = Vector2.Lerp(origin, end, t);
                    ref var q = ref Emit(over, sDot, at, R(0.35f, 0.55f), 0.22f * k, 0.05f * k, C(ThreadColor), C(ThreadColor, 0f), 0f);
                    q.age = -t * 0.18f;                       // pops in sequence, like a zip opening
                    q.vel = (perp * R(-2.5f, 2.5f) + Vector2.up * R(1f, 2.5f)) * k;
                    q.gravity = 10f * k;
                    q.spin = R(-8f, 8f);
                    q.rot = Mathf.Atan2(perp.y, perp.x);
                    q.aspect = 3f;
                }
            }
        }

        /// <summary>Pollen puffs behind a flying bee.</summary>
        internal void Pollen(Vector2 p, Vector2 vel, float k)
        {
            if (!over.Allow()) return;
            ref var q = ref Emit(over, sDot, p + RandUnit() * (0.1f * k), R(0.4f, 0.7f), R(0.08f, 0.14f) * k, 0.02f * k,
                                 C(PollenColor), C(PollenColor, 0f), 0.4f);
            q.vel = (-vel.normalized * R(0.3f, 0.9f) + RandUnit() * 0.4f) * k;
            q.drag = 2f;
        }

        /// <summary>A bee arriving at its goal: a pollen burst.</summary>
        internal void PollenBurst(Vector2 p, int id, float k)
        {
            JuicePop(p, id, k, 1.1f);
            int n = Count(10f, Detail(), 3);
            for (int i = 0; i < n; i++)
            {
                ref var q = ref Emit(over, sDot, p, R(0.4f, 0.7f), R(0.1f, 0.16f) * k, 0.02f * k, C(PollenColor), C(PollenColor, 0f), 0.5f);
                q.vel = RandUnit() * (R(1.5f, 4f) * k);
                q.drag = 2.5f;
            }
            Shake(0.1f);
        }

        /// <summary>Twine giving way: fibres and, for the last tie, a spinning snipped end.</summary>
        void TwineSnap(Vector2 p, float k, bool gone)
        {
            float d = Detail();
            int n = Count(gone ? 12f : 6f, d, 3);
            for (int i = 0; i < n; i++)
            {
                ref var q = ref Emit(over, sDot, p, R(0.3f, 0.5f), 0.14f * k, 0.03f * k, C(TwineColor), C(TwineColor, 0f), 0f);
                q.vel = RandUnit() * (R(2.5f, 5.5f) * k);
                q.drag = 3f;
                q.gravity = 6f * k;
                q.stretch = 0.08f;
                q.flags = FXFlags.AlignVelocity;
            }
            int c = gone ? 2 : 1;
            for (int i = 0; i < c; i++)
            {
                ref var q = ref Emit(over, sChunk, p, R(0.5f, 0.7f), 0.3f * k, 0.2f * k, C(TwineColor), C(TwineColor * 0.8f), 0f);
                q.vel = (RandUnit() * R(1.5f, 3f) + Vector2.up * 2.5f) * k;
                q.gravity = 18f * k;
                q.spin = R(-14f, 14f);
                q.aspect = 3.5f;
                q.flags = FXFlags.LateFade;
            }
            Shake(gone ? 0.06f : 0.02f);
        }
    }
}
