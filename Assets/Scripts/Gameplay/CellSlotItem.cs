using System;
using System.Collections;
using System.Collections.Generic;

using FruitBlast;
using FruitBlast.Data;
using FruitBlast.Effects;

using UnityEngine;

/// <summary>
/// Visual representation of a single board tile (a <see cref="Slot"/>).
/// Handles its own movement, swap-fail bounce, and pop animation, and broadcasts a
/// <see cref="PopContext"/> whenever it leaves the board.
/// <para>
/// Backwards-compatible: the type name, every serialized field name
/// (<c>moveTime</c>, <c>icon</c>, <c>trail</c>, <c>particle</c>) and every public/internal
/// method used by <c>BoardContent</c>/<c>MatchBoard</c>/<c>Slot</c> are preserved.
/// </para>
/// </summary>
public class CellSlotItem : MonoBehaviour
{
    // ── Serialized (names preserved so existing prefab references survive) ──────
    [Header("Movement")]
    [SerializeField] private float moveTime = 0.3f;

    [Header("Visuals")]
    [SerializeField] private SpriteRenderer icon;
    [SerializeField] private TrailRenderer trail;
    [SerializeField] private ParticleSystem particle;

    [Header("Pop animation")]
    [Tooltip("Animation used when no explicit style is supplied to Pop().")]
    [SerializeField] private ItemPopAnimation defaultPopAnimation = ItemPopAnimation.Shrink;
    [Tooltip("Duration of scale-based pop animations (Fall ignores this).")]
    [SerializeField] private float popDuration = 0.22f;
    [Tooltip("Optional easing/scale curve for pop animations. Leave empty for smooth defaults.")]
    [SerializeField] private AnimationCurve popCurve = null;
    [Tooltip("Peak jitter amplitude for the Shake animation, in world units.")]
    [SerializeField] private float shakeStrength = 0.15f;

    // ── Public/runtime state (preserved) ────────────────────────────────────────
    internal AudioSource create, destroy, use;
    public Slot slot;
    public Vector2Int Position => slot.pos;
    internal bool popped;

    // ── Callbacks ────────────────────────────────────────────────────────────────
    /// <summary>Raised on this tile the moment it begins popping.</summary>
    public event Action<PopContext> Popped;
    /// <summary>Raised for every tile that pops, board-wide. Handy for scoring, objectives, audio, FX.</summary>
    public static event Action<PopContext> AnyPopped;

    // ── Sizing ────────────────────────────────────────────────────────────────────
    static readonly HashSet<CellSlotItem> Active = new();
    float baseSizeMultiplier = 1f;   // from PhaseDetails.sizeMultiplier
    float sizeMultiplier = 1f;       // runtime override applied on top of the base

    // ── Internal animation/motion bookkeeping ──────────────────────────────────────
    Coroutine motion;                // movement / swap-fail (non-terminal)
    MatchItem.Phase lastPhase = MatchItem.Phase.normal;
    bool spawned;

    // ── Lifecycle ──────────────────────────────────────────────────────────────────
    void Awake()
    {
        create = gameObject.AddComponent<AudioSource>();
        destroy = gameObject.AddComponent<AudioSource>();
        use = gameObject.AddComponent<AudioSource>();
        create.playOnAwake = false;
        create.volume = 0.4f;
        destroy.playOnAwake = false;
        use.playOnAwake = false;
        Active.Add(this);

        ApplyScale();
    }

    void OnDestroy() => Active.Remove(this);

    // ── Setup / refresh ──────────────────────────────────────────────────────────
    /// <summary>
    /// Binds this view to a slot and refreshes all visuals (sprite, colour, particles,
    /// trail). The spawn sound now plays only on first appearance or when the tile becomes
    /// a special — it no longer re-fires on every gravity/refresh call.
    /// </summary>
    public void Set(Slot slot)
    {
        this.slot = slot;
        var details = slot.details;

        bool becameSpecial = spawned && slot.phase != lastPhase && MatchBoard.specials.Contains(slot.phase);

        if (slot.id > 0 && details != null)
        {
            if (slot.phase is not MatchItem.Phase.target && (!spawned || becameSpecial))
                create.clip = details.oncreate;

            destroy.clip = details.ondestroy;
            use.clip = details.onUse;

            if (slot.phase is not MatchItem.Phase.target && (!spawned || becameSpecial) && create.clip != null)
                create.Play();

            ApplyIcon(details);
            spawned = true;
        }
        else if (slot.id < 0)
        {
            ApplyIcon(details);
        }
        else
        {
            icon.color = Color.clear;
        }

        // Particles
        if (slot.phase is MatchItem.Phase.colorbomb)
            ParticleManager.Spawn(ParticleManager.BUBBLES, transform);
        else if (slot.phase is not MatchItem.Phase.normal)
            ParticleManager.Spawn(ParticleManager.STARS, transform);

        if (slot.phase is not MatchItem.Phase.normal) particle.Play();
        else particle.Stop();

        // Trail
        if (slot.id > 0)
        {
            trail.enabled = true;
            (float curveWidth, float duration, Gradient colorGradient) = MatchItemData.Instance.GetTrailInfo(slot);
            trail.startWidth = curveWidth;
            trail.time = duration;
            trail.colorGradient = colorGradient;
        }
        else
        {
            trail.enabled = false;
        }

        lastPhase = slot.phase;
        Move();
    }

    void ApplyIcon(MatchItem.PhaseDetails details)
    {
        icon.sprite = details.icon;
        icon.color = Color.white;
        baseSizeMultiplier = details.sizeMultiplier;
        ApplyScale();
    }

    // ── Resizing ──────────────────────────────────────────────────────────────────
    /// <summary>
    /// Sets a runtime scale multiplier layered on top of the item's base size.
    /// 1 = the item's authored size.
    /// </summary>
    public void SetScaleMultiplier(float multiplier)
    {
        sizeMultiplier = Mathf.Max(0f, multiplier);
        ApplyScale();
    }

    /// <summary>
    /// Resizes this tile so its sprite renders at <paramref name="worldSize"/> world units
    /// on its largest axis, regardless of source sprite resolution.
    /// </summary>
    public void SetWorldSize(float worldSize)
    {
        if (icon == null || icon.sprite == null) return;
        Vector2 s = icon.sprite.bounds.size;
        float max = Mathf.Max(s.x, s.y);
        if (max <= 0f) return;
        icon.transform.localScale = Vector3.one * (worldSize / max);
    }

    void ApplyScale()
    {
        transform.localScale = .3f * Vector3.one;
        if (icon != null)
        {
            //BoardGraphic.Instance.ResizeToCell(transform, 10f);
            //BoardGraphic.Instance.FitSpriteToCell(icon, Vector2Int.zero, 10f);
        }
    }

    /// <summary>Applies a runtime scale multiplier to every live tile on the board.</summary>
    public static void SetAllScaleMultipliers(float multiplier)
    {
        foreach (var m in Active) m.SetScaleMultiplier(multiplier);
    }

    /// <summary>Resizes every live tile to render at a uniform world size.</summary>
    public static void SetAllItemSizes(float worldSize)
    {
        foreach (var m in Active) m.SetWorldSize(worldSize);
    }

    // ── Movement (single cancellable handle) ────────────────────────────────────
    /// <summary>Smoothly slides the tile to its current board position.</summary>
    internal void Move() => RunMotion(MoveRoutine());

    /// <summary>Plays the rejected-swap nudge toward <paramref name="target"/> and back.</summary>
    internal void OnFailedSwap(Vector3 target) => RunMotion(FailSwapRoutine(target));

    void RunMotion(IEnumerator routine)
    {
        if (motion != null) StopCoroutine(motion);
        motion = StartCoroutine(routine);
    }

    IEnumerator MoveRoutine()
    {
        Vector3 pos = MatchBoard.Instance.GetPosition(slot.pos);
        trail.enabled = slot.id > 0;
        if (slot.id > 0) trail.colorGradient = slot.details.trailGradient;

        if (pos != transform.localPosition)
        {
            float time = 0f;
            while (time < moveTime)
            {
                time += Time.deltaTime;
                transform.localPosition = Vector3.Lerp(transform.localPosition, pos, time / moveTime);
                yield return null;
            }
            transform.localPosition = pos;
        }
        motion = null;
    }

    IEnumerator FailSwapRoutine(Vector3 target)
    {
        Vector3 original = MatchBoard.Instance.GetPosition(slot.pos);
        float half = moveTime * 0.5f;

        float time = 0f;
        while (time < half)
        {
            time += Time.deltaTime;
            transform.localPosition = Vector3.Lerp(transform.localPosition, target, time / half);
            yield return null;
        }
        time = 0f;
        while (time < half)
        {
            time += Time.deltaTime;
            transform.localPosition = Vector3.Lerp(target, original, time / half);
            yield return null;
        }
        transform.localPosition = original;
        motion = null;
    }

    // ── Popping ──────────────────────────────────────────────────────────────────
    /// <summary>Pops the tile, inferring the cause from its phase and using the default animation.</summary>
    internal void Pop() => Pop(InferMethod(slot.phase), defaultPopAnimation);

    /// <summary>Pops the tile with an explicit cause and the default animation.</summary>
    internal void Pop(PopMethod method) => Pop(method, defaultPopAnimation);

    /// <summary>Pops the tile with an explicit cause and animation, broadcasting a <see cref="PopContext"/>.</summary>
    internal void Pop(PopMethod method, ItemPopAnimation animation)
    {
        if (popped)
        {
            Debug.LogWarning("Cannot pop an already-popped Match");
            return;
        }
        popped = true;

        // Snapshot before we clear the slot so callbacks get accurate data.
        var ctx = new PopContext(transform.position, slot.pos, slot.id, slot.phase,
                                 method, animation, combo: 1);

        // Preserve the original board-state mutation order/contract.
        slot.id = 0;
        slot.phase = MatchItem.Phase.normal;
        MatchBoard.Instance.board.boardItems[slot.pos.x, slot.pos.y] = null;

        Popped?.Invoke(ctx);
        AnyPopped?.Invoke(ctx);

        if (motion != null) StopCoroutine(motion);
        StartCoroutine(PopRoutine(ctx));
    }

    IEnumerator PopRoutine(PopContext ctx)
    {
        trail.enabled = false;
        transform.parent = null;

        destroy.volume = ctx.phase == MatchItem.Phase.normal ? 0.2f : 0.85f;
        destroy.Play();

        yield return ItemAnimator.Play(ctx.animation, transform, popDuration, popCurve, shakeStrength);
        Destroy(gameObject, 0.05f);
    }

    /// <summary>Maps a phase to the pop cause used for callbacks.</summary>
    static PopMethod InferMethod(MatchItem.Phase phase) => phase switch
    {
        MatchItem.Phase.horizontalStriped => PopMethod.Sweep,
        MatchItem.Phase.verticalStriped => PopMethod.Sweep,
        MatchItem.Phase.bomb => PopMethod.Bomb,
        MatchItem.Phase.colorbomb => PopMethod.ColorBomb,
        MatchItem.Phase.search => PopMethod.Search,
        _ => PopMethod.Match
    };

    // ── Search special (behaviour preserved) ────────────────────────────────────
    /// <summary>Runs the "search" special: fly to a same-coloured tile and pop it.</summary>
    internal void PopSearch()
    {
        if (!popped) StartCoroutine(PopSearchRoutine());
    }

    IEnumerator PopSearchRoutine()
    {
        popped = true;
        var board = MatchBoard.Instance;
        var targetSlot = board.ActivateSearch(slot);
        Vector3 start = board.GetPosition(slot.pos);
        Vector3 end = board.GetPosition(targetSlot.pos);

        use.volume = 1f;
        use.loop = true;
        use.Play();

        const float searchTime = 0.75f;
        float time = 0f;
        while (time < searchTime)
        {
            time += Time.deltaTime;
            transform.localPosition = Vector3.Lerp(start, end, time / searchTime);
            yield return null;
        }
        transform.localScale = Vector3.zero;
        use.Stop();

        board.Pop(targetSlot);
        destroy.volume = slot.phase == MatchItem.Phase.normal ? 0.2f : 0.85f;
        destroy.Play();

        slot.id = 0;
        slot.phase = MatchItem.Phase.normal;
        MatchBoard.Instance.queuedPops.Add(slot.pos);

        AnyPopped?.Invoke(new PopContext(transform.position, slot.pos, 0,
                          MatchItem.Phase.search, PopMethod.Search, ItemPopAnimation.Shrink, 1));

        Destroy(gameObject, 0.5f);
    }

    // ── End-of-board sweep (behaviour preserved) ────────────────────────────────
    /// <summary>Slides the tile off-screen during board teardown.</summary>
    internal void End()
    {
        if (!popped)
        {
            popped = true;
            if (motion != null) StopCoroutine(motion);
            StartCoroutine(EndRoutine());
        }
    }

    IEnumerator EndRoutine()
    {
        transform.parent = null;
        Vector3 start = transform.position;
        Vector3 end = start + Vector3.down * 2500f;
        float time = 0f;
        while (time < 2f)
        {
            time += Time.deltaTime;
            transform.position = Vector3.Lerp(start, end, time / 2f);
            yield return null;
        }
        Destroy(gameObject, 0.05f);
    }
}
