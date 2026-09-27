using System.Collections.Generic;

using UnityEngine;

namespace FruitBlast.FX
{
    /// <summary>
    /// A small piece of time-based effect logic (a travelling beam, a trail that follows a
    /// transform...). Actions are pooled per type, so running one allocates nothing once
    /// the pool is warm.
    /// </summary>
    abstract class FXAction
    {
        /// <summary>Advance the action. Return false when it has finished.</summary>
        public abstract bool Tick(FruitFX fx, float dt);

        /// <summary>Put anything the action touched back the way it was (scene transforms etc).</summary>
        public virtual void Cancel(FruitFX fx) { }

        /// <summary>Return the instance to its pool.</summary>
        public abstract void Release();

        protected static Color32 C(Color c, float a = 1f) =>
            new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f),
                        (byte)(Mathf.Clamp01(c.b) * 255f), (byte)(Mathf.Clamp01(a) * 255f));
    }

    // ─────────────────────────────────────────────────────────────── line blast

    /// <summary>Two glowing heads race from the striped piece to both board edges, leaving a beam.</summary>
    sealed class LineBlastAction : FXAction
    {
        static readonly Stack<LineBlastAction> Pool = new Stack<LineBlastAction>();

        const float Speed = 26f;      // cells per second
        const float FadeTime = 0.24f;

        Vector2 origin, endA, endB;
        Color color;
        float k, t, sparkClock;

        public static LineBlastAction Get(Vector2 origin, Vector2 endA, Vector2 endB, Color color, float k)
        {
            var a = Pool.Count > 0 ? Pool.Pop() : new LineBlastAction();
            a.origin = origin;
            a.endA = endA;
            a.endB = endB;
            a.color = color;
            a.k = k;
            a.t = 0f;
            a.sparkClock = 0f;
            return a;
        }

        public override void Release() => Pool.Push(this);

        public override bool Tick(FruitFX fx, float dt)
        {
            t += dt;
            float travel = t * Speed * k;
            float distA = Vector2.Distance(origin, endA);
            float distB = Vector2.Distance(origin, endB);
            Vector2 dirA = distA > 1e-4f ? (endA - origin) / distA : Vector2.left;
            Vector2 dirB = distB > 1e-4f ? (endB - origin) / distB : Vector2.right;
            Vector2 headA = origin + dirA * Mathf.Min(travel, distA);
            Vector2 headB = origin + dirB * Mathf.Min(travel, distB);

            float reach = Mathf.Max(distA, distB) / (Speed * k);
            float fade = t < reach ? 1f : 1f - (t - reach) / FadeTime;
            if (fade <= 0f) return false;

            var over = fx.Over;
            float w = k * (0.42f + 0.3f * fade);
            Color light = Color.Lerp(color, Color.white, 0.55f);
            over.Line(headA, headB, w * 2.1f, fx.SpriteBeam, C(color), 0.85f * fade, 0.85f);
            over.Line(headA, headB, w * 0.75f, fx.SpriteBeam, C(Color.white), fade, 1f);

            if (travel < distA) Head(over, fx, headA, dirA, light);
            if (travel < distB) Head(over, fx, headB, dirB, light);

            sparkClock += dt;
            while (sparkClock > 0.018f)
            {
                sparkClock -= 0.018f;
                if (travel < distA) fx.BlastSparks(headA, dirA, color, k);
                if (travel < distB) fx.BlastSparks(headB, dirB, color, k);
            }
            return true;
        }

        void Head(FXBatch over, FruitFX fx, Vector2 p, Vector2 dir, Color light)
        {
            float ang = Mathf.Atan2(dir.y, dir.x);
            over.Quad(p - dir * (0.3f * k), ang, 1.6f * k, 0.9f * k, fx.SpriteBeamHead, C(light), 1f, 1f);
            over.Quad(p, 0f, 1.1f * k, 1.1f * k, fx.SpriteGlow, C(Color.white), 0.9f, 1f);
        }
    }

    // ─────────────────────────────────────────────────────────────── colour bomb

    /// <summary>Crackling bolts from the colour bomb to every piece of the chosen colour, staggered.</summary>
    sealed class ColorBombAction : FXAction
    {
        static readonly Stack<ColorBombAction> Pool = new Stack<ColorBombAction>();

        const float Stagger = 0.02f;
        const float Life = 0.42f;

        Vector2 origin;
        readonly List<Vector2> targets = new List<Vector2>(48);
        readonly List<bool> hit = new List<bool>(48);
        Color color;
        float k, t;

        public static ColorBombAction Get(Vector2 origin, List<Vector2> targets, Color color, float k)
        {
            var a = Pool.Count > 0 ? Pool.Pop() : new ColorBombAction();
            a.origin = origin;
            a.targets.Clear();
            a.targets.AddRange(targets);
            a.hit.Clear();
            for (int i = 0; i < targets.Count; i++) a.hit.Add(false);
            a.color = color;
            a.k = k;
            a.t = 0f;
            return a;
        }

        public override void Release() => Pool.Push(this);

        public override bool Tick(FruitFX fx, float dt)
        {
            t += dt;
            bool alive = t < 0.12f;
            var over = fx.Over;
            int frame = Time.frameCount;
            for (int i = 0; i < targets.Count; i++)
            {
                float lt = t - i * Stagger;
                if (lt < 0f) { alive = true; continue; }
                if (lt > Life) continue;
                alive = true;
                float fade = lt < 0.06f ? lt / 0.06f : 1f - (lt - 0.06f) / (Life - 0.06f);
                Vector2 tp = targets[i];
                over.Line(origin, tp, 0.8f * k, fx.SpriteBeam, C(color), 0.65f * fade, 0.9f);
                // flicker the bolt by flipping it every few frames
                bool flip = ((frame + i) % 3) == 0;
                over.Line(origin, tp, (flip ? -0.55f : 0.55f) * k, fx.SpriteBolt, C(Color.white), fade, 1f,
                          flip ? 1f : 0f, flip ? 0f : 1f);
                over.Quad(tp, 0f, 1.2f * k * fade, 1.2f * k * fade, fx.SpriteGlowCore, C(color), fade, 1f);
                if (!hit[i])
                {
                    hit[i] = true;
                    fx.BoltImpact(tp, color, k);
                }
            }
            return alive;
        }
    }

    // ─────────────────────────────────────────────────────────────── fish trail

    /// <summary>Bubbles and juice behind the flying fish, a wiggle while it swims, a splash when it lands.</summary>
    sealed class FishTrail : FXAction
    {
        static readonly Stack<FishTrail> Pool = new Stack<FishTrail>();

        Transform tr;
        int id;
        float k, t, emit;
        Vector3 last;
        Quaternion baseRot;

        public static FishTrail Get(Transform tr, int id, float k)
        {
            var a = Pool.Count > 0 ? Pool.Pop() : new FishTrail();
            a.tr = tr;
            a.id = id;
            a.k = k;
            a.t = 0f;
            a.emit = 0f;
            a.last = tr.position;
            a.baseRot = tr.localRotation;
            return a;
        }

        public override void Release()
        {
            tr = null;
            Pool.Push(this);
        }

        public override bool Tick(FruitFX fx, float dt)
        {
            if (tr == null) return false;
            t += dt;
            Vector3 pos = tr.position;
            if (tr.localScale.x < 1e-4f || t > 3f)
            {
                // PopSearchRoutine zeroes the scale on arrival
                fx.FishSplash(last, id, k);
                tr.localRotation = baseRot;
                return false;
            }
            Vector2 vel = dt > 0f ? (Vector2)(pos - last) / dt : Vector2.zero;
            last = pos;
            emit += dt;
            while (emit > 0.035f)
            {
                emit -= 0.035f;
                if (vel.sqrMagnitude > 1e-4f) fx.FishBubbles(pos, vel, id, k);
            }
            if (FruitFX.AnimatesFish)
                tr.localRotation = baseRot * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 26f) * 11f);
            return true;
        }

        public override void Cancel(FruitFX fx)
        {
            if (tr != null) tr.localRotation = baseRot;
        }
    }

    // ─────────────────────────────────────────────────────────────── scale punch

    /// <summary>Springy scale-up on a transform, restored exactly afterwards.</summary>
    sealed class PunchAction : FXAction
    {
        static readonly Stack<PunchAction> Pool = new Stack<PunchAction>();
        static readonly Dictionary<Transform, PunchAction> Active = new Dictionary<Transform, PunchAction>();

        Transform tr;
        CellSlotItem item;
        Vector3 baseScale;
        float t, duration, amount;

        /// <summary>
        /// Punches <paramref name="tr"/>. If it is already punching, the running punch is restarted
        /// instead (so the base scale is never captured mid-animation).
        /// </summary>
        public static FXAction Get(Transform tr, CellSlotItem item, float duration, float amount)
        {
            if (Active.TryGetValue(tr, out var running) && ReferenceEquals(running.tr, tr))
            {
                running.t = 0f;
                running.duration = duration;
                running.amount = Mathf.Max(running.amount, amount);
                return NoOp.Instance;
            }
            var a = Pool.Count > 0 ? Pool.Pop() : new PunchAction();
            a.tr = tr;
            a.item = item;
            a.baseScale = tr.localScale;
            a.t = 0f;
            a.duration = duration;
            a.amount = amount;
            Active[tr] = a;
            return a;
        }

        public override void Release()
        {
            // compare the C# reference: a destroyed Transform still has to leave the table
            if (!ReferenceEquals(tr, null) && Active.TryGetValue(tr, out var a) && a == this) Active.Remove(tr);
            tr = null;
            item = null;
            Pool.Push(this);
        }

        public override bool Tick(FruitFX fx, float dt)
        {
            if (tr == null) return false;
            if (item != null && item.popped) return false;   // pop animation owns the scale now
            t += dt;
            float u = t / duration;
            if (u >= 1f)
            {
                tr.localScale = baseScale;
                return false;
            }
            float s = 1f + amount * Mathf.Sin(u * Mathf.PI * 2.6f) * (1f - u) * (1f - u);
            tr.localScale = baseScale * s;
            return true;
        }

        public override void Cancel(FruitFX fx)
        {
            if (tr != null && (item == null || !item.popped)) tr.localScale = baseScale;
        }

        /// <summary>Returned when a running punch was restarted; finishes immediately.</summary>
        sealed class NoOp : FXAction
        {
            public static readonly NoOp Instance = new NoOp();
            public override bool Tick(FruitFX fx, float dt) => false;
            public override void Release() { }
        }
    }

    // ─────────────────────────────────────────────────────────────── combo banner backdrop

    sealed class BannerAction : FXAction
    {
        static readonly Stack<BannerAction> Pool = new Stack<BannerAction>();
        const float Life = 1.7f;

        Vector2 center;
        Color burst;
        float k, scale, t;

        /// <summary>True while the banner is on screen; a new combo word restarts it instead of stacking.</summary>
        public bool Alive { get; private set; }

        public static BannerAction Get(Vector2 center, Color burst, float k, float scale)
        {
            var a = Pool.Count > 0 ? Pool.Pop() : new BannerAction();
            a.Restart(center, burst, k, scale);
            return a;
        }

        public void Restart(Vector2 center, Color burst, float k, float scale)
        {
            this.center = center;
            this.burst = burst;
            this.k = k;
            this.scale = scale;
            t = 0f;
            Alive = true;
        }

        public override void Release()
        {
            Alive = false;
            Pool.Push(this);
        }

        public override bool Tick(FruitFX fx, float dt)
        {
            t += dt;
            if (t >= Life)
            {
                Alive = false;
                return false;
            }
            fx.BannerQuads(center, t, Life, burst, k, scale);
            return true;
        }
    }
}
