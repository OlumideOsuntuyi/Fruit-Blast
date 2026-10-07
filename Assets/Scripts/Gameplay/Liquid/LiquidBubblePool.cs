// LiquidBubblePool.cs — FruitBlast Liquid mode bubble system.
// Plain C# class (not MonoBehaviour); owned and ticked by LiquidRenderer.
// Pre-allocates all GameObjects at construction time so Tick() never allocates.

using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// Fixed-capacity pool of animated rising bubbles.  Bubbles are pre-instantiated
    /// <see cref="SpriteRenderer"/> GameObjects parented to the scene.  Calling
    /// <see cref="Tick"/> every frame updates positions and fades; no GC allocations
    /// occur after construction.
    /// </summary>
    public sealed class LiquidBubblePool
    {
        // ── Pool slot (struct keeps allocations to a single array) ──────────────────
        private struct Slot
        {
            public GameObject       go;
            public SpriteRenderer   sr;
            public bool             active;

            // Per-bubble runtime state (reset on each Spawn call)
            public float    age;
            public float    lifetime;
            public Vector3  origin;         // world position at spawn
            public float    riseSpeed;      // world units / sec along rise axis
            public float    wobbleAmp;      // horizontal wobble amplitude (world units)
            public float    wobbleFreq;     // wobble cycles / sec
            public float    wobblePhase;    // random phase offset (radians)
            public Color    baseColor;      // colour before fade
        }

        // ── State ────────────────────────────────────────────────────────────────────
        private readonly Slot[]   _slots;
        private readonly int      _capacity;
        private          int      _evictNext;     // round-robin index for full-pool eviction

        private LevelInfo.Gravity _gravity = LevelInfo.Gravity.down;

        // Alpha fade starts at this fraction of lifetime (e.g. 0.65 → fades over last 35 %).
        private const float FadeStartFrac = 0.65f;

        // ── Constructor ──────────────────────────────────────────────────────────────

        /// <summary>
        /// Allocates the pool.  All GameObjects are created immediately so there is
        /// no instantiation cost during gameplay.
        /// </summary>
        /// <param name="capacity">Maximum simultaneous bubbles.</param>
        /// <param name="sprite">Shared bubble sprite (typically a white circle).</param>
        /// <param name="parent">Parent transform; bubbles are children of this.</param>
        /// <param name="sortingLayerName">Sorting layer — should be above the fluid quad.</param>
        /// <param name="sortingOrder">Sorting order within the layer.</param>
        public LiquidBubblePool(int capacity, Sprite sprite, Transform parent,
                                 string sortingLayerName, int sortingOrder)
        {
            _capacity = Mathf.Max(1, capacity);
            _slots    = new Slot[_capacity];

            for (int i = 0; i < _capacity; i++)
            {
                var go = new GameObject($"LiquidBubble_{i:D2}")
                {
                    hideFlags = HideFlags.HideInHierarchy,
                    layer = parent.gameObject.layer   // same camera layer as the fluid quad
                };
                go.transform.SetParent(parent, worldPositionStays: false);
                go.SetActive(false);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite           = sprite;
                sr.sortingLayerName = sortingLayerName;
                sr.sortingOrder     = sortingOrder;

                _slots[i] = new Slot { go = go, sr = sr };
            }
        }

        // ── Public API ───────────────────────────────────────────────────────────────

        /// <summary>Sets the gravity direction so bubbles rise on the correct axis.</summary>
        public void SetGravity(LevelInfo.Gravity gravity) => _gravity = gravity;

        /// <summary>
        /// Activates a bubble at <paramref name="worldPos"/> using parameters from
        /// <paramref name="s"/>.  Viscosity is applied here so callers pass raw settings.
        /// If the pool is full the oldest active bubble is evicted (round-robin).
        /// </summary>
        public void Spawn(Vector3 worldPos, FluidSettings s)
        {
            if (s == null) return;

            // Find a free slot; fall back to eviction.
            int idx = -1;
            for (int i = 0; i < _capacity; i++)
            {
                if (!_slots[i].active) { idx = i; break; }
            }
            if (idx < 0)
            {
                idx        = _evictNext;
                _evictNext = (_evictNext + 1) % _capacity;
            }

            // Compute viscosity-scaled values.
            float v         = s.viscosity;
            float rise      = s.bubbleRiseSpeed  * Mathf.Lerp(1f, 0.20f, v);
            float lifetime  = s.bubbleLifetime   * Mathf.Lerp(1f, 2.00f, v);
            float size      = Random.Range(s.bubbleSizeMin, s.bubbleSizeMax);

            ref Slot slot = ref _slots[idx];
            slot.active       = true;
            slot.age          = 0f;
            slot.lifetime     = Mathf.Max(lifetime, 0.05f);
            slot.origin       = worldPos;
            slot.riseSpeed    = rise;
            slot.wobbleAmp    = s.bubbleWobbleAmplitude;
            slot.wobbleFreq   = s.bubbleWobbleFrequency;
            slot.wobblePhase  = Random.value * Mathf.PI * 2f;
            slot.baseColor    = new Color(1f, 1f, 1f, 0.70f);

            slot.go.transform.position   = worldPos;
            slot.go.transform.localScale = Vector3.one * size;
            slot.sr.color                = slot.baseColor;
            slot.go.SetActive(true);
        }

        /// <summary>
        /// Advances all active bubbles by <paramref name="dt"/> seconds.
        /// Must be called every frame (typically from <c>LateUpdate</c>).
        /// Zero allocations.
        /// </summary>
        public void Tick(float dt)
        {
            Vector3 riseAxis   = RiseAxis();
            Vector3 wobbleAxis = WobbleAxis();

            for (int i = 0; i < _capacity; i++)
            {
                ref Slot slot = ref _slots[i];
                if (!slot.active) continue;

                slot.age += dt;
                if (slot.age >= slot.lifetime)
                {
                    Deactivate(ref slot);
                    continue;
                }

                // Rise: uniform acceleration (constant speed; feels lighter at low viscosity).
                Vector3 riseVec = riseAxis * (slot.riseSpeed * slot.age);

                // Wobble: sinusoidal perpendicular to rise.
                float wobble    = slot.wobbleAmp
                                * Mathf.Sin(slot.wobbleFreq * slot.age * Mathf.PI * 2f
                                            + slot.wobblePhase);
                Vector3 wobVec  = wobbleAxis * wobble;

                slot.go.transform.position = slot.origin + riseVec + wobVec;

                // Alpha fade: stays at full until FadeStartFrac, then linearly fades to 0.
                float t = slot.age / slot.lifetime;
                float a = t < FadeStartFrac
                    ? slot.baseColor.a
                    : Mathf.Lerp(slot.baseColor.a, 0f,
                                 (t - FadeStartFrac) / (1f - FadeStartFrac));

                Color c = slot.baseColor;
                c.a         = a;
                slot.sr.color = c;
            }
        }

        /// <summary>Immediately deactivates all active bubbles.</summary>
        public void RecycleAll()
        {
            for (int i = 0; i < _capacity; i++)
            {
                if (_slots[i].active) Deactivate(ref _slots[i]);
            }
        }

        /// <summary>
        /// Destroys all pooled GameObjects.  Call when the pool owner is destroyed
        /// (e.g., in <c>OnDestroy</c>).  The pool must not be used after this call.
        /// </summary>
        public void Destroy()
        {
            for (int i = 0; i < _capacity; i++)
            {
                if (_slots[i].go != null)
                    Object.Destroy(_slots[i].go);
            }
        }

        // ── Internals ────────────────────────────────────────────────────────────────

        private static void Deactivate(ref Slot slot)
        {
            slot.active = false;
            slot.go.SetActive(false);
        }

        // Bubbles rise opposite to the gravity pull direction.
        private Vector3 RiseAxis() =>
            _gravity switch
            {
                LevelInfo.Gravity.down  => Vector3.up,
                LevelInfo.Gravity.up    => Vector3.down,
                LevelInfo.Gravity.left  => Vector3.right,
                LevelInfo.Gravity.right => Vector3.left,
                _                       => Vector3.up,
            };

        // Wobble axis is perpendicular to rise (and stays in the 2D plane).
        private Vector3 WobbleAxis() =>
            _gravity switch
            {
                LevelInfo.Gravity.down  => Vector3.right,
                LevelInfo.Gravity.up    => Vector3.right,
                LevelInfo.Gravity.left  => Vector3.up,
                LevelInfo.Gravity.right => Vector3.up,
                _                       => Vector3.right,
            };
    }
}
