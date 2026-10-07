using System;
using System.Collections;
using System.Collections.Generic;

using FruitBlast;
using FruitBlast.Audio;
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
    // The item's own clips (legacy per-item sounds). They play on the shared SFX voices; pieces
    // no longer carry AudioSources of their own.
    AudioClip createClip, destroyClip, useClip;
    public Slot slot;
    public Vector2Int Position => slot.pos;
    internal bool popped;

    // ── Callbacks ────────────────────────────────────────────────────────────────
    /// <summary>Raised on this tile the moment it begins popping.</summary>
    public event Action<PopContext> Popped;
    /// <summary>Raised for every tile that pops, board-wide. Handy for scoring, objectives, audio, FX.</summary>
    public static event Action<PopContext> AnyPopped;
    /// <summary>Raised when a tile appears as, or turns into, a special (striped, bomb, fish, colour bomb).</summary>
    public static event Action<CellSlotItem> SpecialFormed;
    /// <summary>Raised when a fish (search special) sets off; the vector is its target in world space.</summary>
    public static event Action<CellSlotItem, Vector3> SearchLaunched;

    // ── Sizing ────────────────────────────────────────────────────────────────────
    static readonly HashSet<CellSlotItem> Active = new();
    float baseSizeMultiplier = 1f;   // from PhaseDetails.sizeMultiplier
    float sizeMultiplier = 1f;       // runtime override applied on top of the base

    // ── Internal animation/motion bookkeeping ──────────────────────────────────────
    Coroutine motion;                // movement / swap-fail (non-terminal)
    MatchItem.Phase lastPhase = MatchItem.Phase.normal;
    bool spawned;
    CellSlotItemStateController stateController;

    // Animation node between the root and the icon: squash, hops and wiggles play here so
    // they never fight the root's movement / scale or the state controller's icon scale.
    Transform juice;
    SpriteRenderer overlayView;
    Coroutine juiceRoutine;
    bool selectedLoop;
    bool swapArc;
    float arcSign;

    /// <summary>The animation node the icon hangs from (for effects that want to move the art).</summary>
    public Transform Juice => juice;

    // ── Lifecycle ──────────────────────────────────────────────────────────────────
    void Awake()
    {
        juice = new GameObject("juice").transform;
        juice.SetParent(transform, false);
        if (icon != null)
        {
            icon.transform.SetParent(juice, false);
            iconScale = icon.transform.localScale;
            iconPosition = icon.transform.localPosition;
            iconRotation = icon.transform.localRotation;
        }

        // The prefab's particle field points at a prefab asset, which can never play. FruitFX
        // draws the special-piece sparkle now, so drop the dead reference.
        if (particle != null && !particle.gameObject.scene.IsValid()) particle = null;

        stateController = GetComponent<CellSlotItemStateController>();
        ApplyScale();
    }

    void OnEnable() => Active.Add(this);

    void OnDisable() => Active.Remove(this);

    // ── Pooling ──────────────────────────────────────────────────────────────────
    Vector3 iconScale = Vector3.one, iconPosition;
    Quaternion iconRotation = Quaternion.identity;

    /// <summary>True while the piece still owns its art (a bomb pop detaches and destroys the icon).</summary>
    internal bool CanRecycle => icon != null && icon.transform.IsChildOf(transform);

    /// <summary>Puts a pooled piece back to its freshly-instantiated state before <see cref="Set"/>.</summary>
    internal void ResetForReuse()
    {
        StopAllCoroutines();
        motion = null;
        juiceRoutine = null;
        selectedLoop = false;
        swapArc = false;
        popped = false;
        spawned = false;
        lastPhase = MatchItem.Phase.normal;
        slot = null;
        transform.localRotation = Quaternion.identity;
        ApplyScale();
        ResetJuice();
        if (icon != null)
        {
            icon.transform.localScale = iconScale;
            icon.transform.localPosition = iconPosition;
            icon.transform.localRotation = iconRotation;
            icon.color = Color.white;
        }
        if (overlayView != null) overlayView.enabled = false;
        if (trail != null) { trail.Clear(); trail.enabled = false; }
        if (stateController != null) stateController.ResetForReuse();
    }

    /// <summary>
    /// Clears every grid reference to this piece. Gravity, shuffles and refills can move or
    /// re-point a piece mid-animation, so its own slot position is not trusted here.
    /// </summary>
    internal void DetachFromBoard()
    {
        var items = MatchBoard.Instance != null ? MatchBoard.Instance.board?.boardItems : null;
        if (items == null) return;
        for (int x = 0; x < items.GetLength(0); x++)
            for (int y = 0; y < items.GetLength(1); y++)
                if (items[x, y] == this) items[x, y] = null;
    }

    IEnumerator RecycleAfter(float seconds)
    {
        if (seconds > 0f) yield return new WaitForSeconds(seconds);
        CellSlotItemPool.Release(this);
    }

    /// <summary>Per-piece motion trails cost a draw call each while moving: Juicy tier and up only.</summary>
    static bool TrailsOn => FruitBlast.Quality.FarmQuality.Tier >= FruitBlast.Quality.QualityTier.Juicy;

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
        bool formedSpecial = slot.id > 0 && IsSpecialPiece(slot.phase) && (!spawned || slot.phase != lastPhase);

        if (slot.id > 0 && details != null)
        {
            if (slot.phase is not MatchItem.Phase.target && (!spawned || becameSpecial))
                createClip = details.oncreate;

            destroyClip = details.ondestroy;
            useClip = details.onUse;

            if (slot.phase is not MatchItem.Phase.target && (!spawned || becameSpecial) && createClip != null
                && !(IsSpecialPiece(slot.phase) && Sfx.Has(CreatedCue(slot.phase))))
            {
                Sfx.PlayClip(createClip, 0.4f);
            }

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

        // Particles (FruitFX pools its own effects; the legacy prefabs are instantiated per call)
        if (!FruitBlast.FX.FruitFX.ReplacesLegacyEffects)
        {
            if (slot.phase is MatchItem.Phase.colorbomb)
                ParticleManager.Spawn(ParticleManager.BUBBLES, transform);
            else if (slot.phase is not MatchItem.Phase.normal)
                ParticleManager.Spawn(ParticleManager.STARS, transform);
        }

        if (particle != null)
        {
            if (slot.phase is not MatchItem.Phase.normal) particle.Play();
            else particle.Stop();
        }

        // Trail
        if (slot.id > 0)
        {
            trail.enabled = TrailsOn;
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

        if (stateController != null) stateController.Refresh();
        RefreshOverlay();
        if (formedSpecial) SpecialFormed?.Invoke(this);
    }

    /// <summary>Shows the ice / chain layer for the slot's current overlay (or hides it).</summary>
    public void RefreshOverlay()
    {
        var sprite = slot != null && slot.HasOverlay
            ? TileArt.OverlaySprite((OverlayKind)slot.overlay, slot.overlayHp)
            : null;
        if (sprite == null)
        {
            if (overlayView != null) overlayView.enabled = false;
            return;
        }
        if (overlayView == null)
        {
            var go = new GameObject("overlay") { layer = gameObject.layer };
            go.transform.SetParent(juice, false);
            overlayView = go.AddComponent<SpriteRenderer>();
            overlayView.maskInteraction = icon.maskInteraction;
            overlayView.sortingLayerID = icon.sortingLayerID;
        }
        overlayView.sortingOrder = icon.sortingOrder + 2;
        overlayView.sprite = sprite;
        overlayView.transform.localScale = icon.transform.localScale;
        overlayView.enabled = true;
    }

    // ── Legacy sounds vs the sound bank ──────────────────────────────────────────
    /// <summary>The bank cue that announces a special of this phase being formed.</summary>
    static string CreatedCue(MatchItem.Phase phase) => phase switch
    {
        MatchItem.Phase.horizontalStriped or MatchItem.Phase.verticalStriped => Cue.BoardLineCreated,
        MatchItem.Phase.bomb => Cue.BoardBombCreated,
        _ => Cue.BoardRainbowCreated
    };

    /// <summary>True when the sound bank has a clip for a pop in this phase, so the tile's own clip stays silent.</summary>
    static bool BankCoversPop(MatchItem.Phase phase) => phase switch
    {
        MatchItem.Phase.horizontalStriped or MatchItem.Phase.verticalStriped => Sfx.Has(Cue.BoardLineBlast),
        MatchItem.Phase.bomb => Sfx.Has(Cue.BoardBomb),
        MatchItem.Phase.colorbomb or MatchItem.Phase.search => Sfx.Has(Cue.BoardRainbow),
        _ => Sfx.Has(Cue.BoardMatch)
    };

    /// <summary>Plays the tile's own destroy clip at the pop volume, unless the sound bank covers it.</summary>
    void PlayDestroy(MatchItem.Phase phase)
    {
        if (BankCoversPop(phase)) return;
        Sfx.PlayClip(destroyClip, phase == MatchItem.Phase.normal ? 0.2f : 0.85f);
    }

    static bool IsSpecialPiece(MatchItem.Phase phase) =>
        phase is MatchItem.Phase.horizontalStriped or MatchItem.Phase.verticalStriped
              or MatchItem.Phase.bomb or MatchItem.Phase.search or MatchItem.Phase.colorbomb;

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

    /// <summary>The next move is a player swap: travel on an arc (sign picks the side).</summary>
    internal void PrepareSwap(float sign)
    {
        swapArc = true;
        arcSign = sign;
    }

    IEnumerator MoveRoutine()
    {
        Vector3 pos = MatchBoard.Instance.GetPosition(slot.pos);
        trail.enabled = slot.id > 0 && TrailsOn;
        if (slot.id > 0) trail.colorGradient = slot.details.trailGradient;

        Vector3 start = transform.localPosition;
        float cell = Mathf.Max(0.0001f, MatchBoard.Instance.UI.itemDistance);
        float cells = Vector3.Distance(start, pos) / cell;
        bool arc = swapArc;
        float sign = arcSign;
        swapArc = false;

        if (cells > 0.001f)
        {
            // swaps glide on a small arc; everything else accelerates like a fall
            float speed = moveTime / 0.3f;
            float duration = arc ? 0.22f * speed : Mathf.Clamp(0.09f + 0.07f * cells, 0.12f, 0.5f) * speed;
            Vector3 dir = (pos - start) / (cells * cell);
            Vector3 perp = new Vector3(-dir.y, dir.x, 0f);
            bool stand = FruitBlast.UI.Farm.FarmTheme.Active.IsStand && !FruitBlast.Quality.FarmQuality.CalmMotion;
            // a one-cell sideways move (streams) glides like a conveyor instead of falling
            bool glide = stand && !arc && cells < 1.2f && Mathf.Abs(dir.x) > 0.9f;
            if (stand && !arc && !glide && cells > 0.6f)
            {
                // falls start column by column and row by row, so the board pours in rather than dropping as one slab
                float delay = Mathf.Min(0.12f, slot.pos.x * 0.018f + slot.pos.y * 0.010f);
                if (delay > 0f) yield return new WaitForSeconds(delay);
            }
            float time = 0f;
            while (time < duration)
            {
                time += Time.deltaTime;
                float k = Mathf.Clamp01(time / duration);
                if (arc)
                {
                    float e = k * k * (3f - 2f * k);
                    float lift = Mathf.Sin(k * Mathf.PI);
                    transform.localPosition = Vector3.LerpUnclamped(start, pos, e) + perp * (lift * 0.2f * cell * sign);
                    if (juiceRoutine == null && juice != null)
                        juice.localScale = Vector3.one * (1f + lift * (sign > 0 ? 0.14f : -0.06f));
                }
                else if (glide)
                {
                    transform.localPosition = Vector3.LerpUnclamped(start, pos, k * k * (3f - 2f * k));
                }
                else
                {
                    transform.localPosition = Vector3.LerpUnclamped(start, pos, k * k);
                }
                yield return null;
            }
            if (stand && !arc && !glide && cells > 0.6f)
            {
                // a little past the cell (6%) and back before the landing squash
                Vector3 past = pos + dir * (0.06f * cell);
                for (float o = 0f; o < 0.1f; o += Time.deltaTime)
                {
                    float q = o / 0.1f;
                    transform.localPosition = Vector3.LerpUnclamped(pos, past, Mathf.Sin(q * Mathf.PI));
                    yield return null;
                }
            }
            transform.localPosition = pos;
            if (arc && juiceRoutine == null && juice != null) juice.localScale = Vector3.one;
            if (!arc && !glide && cells > 0.6f) PlayJuice(Land(Mathf.Clamp01(cells / 4f)));
        }
        motion = null;
    }

    IEnumerator FailSwapRoutine(Vector3 target)
    {
        Vector3 original = MatchBoard.Instance.GetPosition(slot.pos);
        // only go 40% of the way, then wobble back: reads as "that doesn't fit"
        target = Vector3.Lerp(original, target, 0.4f);
        PlayJuice(Wobble(0.35f, 14f));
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

        PlayDestroy(ctx.phase);

        var curve = popCurve;
        if (FruitBlast.UI.Farm.FarmTheme.Active.IsStand && !FruitBlast.Quality.FarmQuality.CalmMotion && ctx.animation == ItemPopAnimation.Shrink)
        {
            // pops chain along the match (25 ms apart) and each fruit swells before it goes
            float chain = ((ctx.boardPosition.x + ctx.boardPosition.y) % 4) * 0.025f;
            if (chain > 0f) yield return new WaitForSeconds(chain);
            Vector3 s0 = transform.localScale;
            for (float t = 0f; t < 0.06f; t += Time.deltaTime)
            {
                transform.localScale = s0 * (1f + 0.12f * Mathf.Sin(t / 0.06f * Mathf.PI * 0.5f));
                yield return null;
            }
            curve = EaseInBack;
        }
        yield return ItemAnimator.Play(ctx.animation, transform, popDuration, curve, shakeStrength);
        yield return new WaitForSeconds(0.05f);
        CellSlotItemPool.Release(this);
    }

    /// <summary>Shrink progress that dips below zero first (a tiny swell) and then accelerates away.</summary>
    static readonly AnimationCurve EaseInBack = MakeEaseInBack();

    static AnimationCurve MakeEaseInBack()
    {
        var keys = new Keyframe[9];
        for (int i = 0; i < keys.Length; i++)
        {
            float t = i / (keys.Length - 1f);
            const float c1 = 1.70158f, c3 = c1 + 1f;
            keys[i] = new Keyframe(t, c3 * t * t * t - c1 * t * t);
        }
        var c = new AnimationCurve(keys);
        for (int i = 0; i < keys.Length; i++) c.SmoothTangents(i, 0f);
        return c;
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

        // The fish art faces right: mirror it when it swims left. (Scale, not flipX: the
        // custom item shader does not receive the sprite flip under URP.)
        if (FruitBlast.FX.FruitFX.AnimatesFish && icon != null && end.x < start.x)
        {
            var s = icon.transform.localScale;
            s.x = -Mathf.Abs(s.x);
            icon.transform.localScale = s;
        }
        SearchLaunched?.Invoke(this, transform.parent != null ? transform.parent.TransformPoint(end) : end);

        if (!Sfx.Has(Cue.BoardRainbow)) Sfx.PlayClip(useClip, 1f);

        const float searchTime = 0.75f;
        float time = 0f;
        while (time < searchTime)
        {
            time += Time.deltaTime;
            transform.localPosition = Vector3.Lerp(start, end, time / searchTime);
            yield return null;
        }
        transform.localScale = Vector3.zero;

        board.Pop(targetSlot);
        PlayDestroy(slot.phase);

        slot.id = 0;
        slot.phase = MatchItem.Phase.normal;
        // Already flagged popped, so the clear pass skips it: leave the grid here or gravity
        // reuses this piece after it has gone back to the pool.
        DetachFromBoard();
        MatchBoard.Instance.queuedPops.Add(slot.pos);

        AnyPopped?.Invoke(new PopContext(transform.position, slot.pos, 0,
                          MatchItem.Phase.search, PopMethod.Search, ItemPopAnimation.Shrink, 1));

        yield return new WaitForSeconds(0.5f);
        CellSlotItemPool.Release(this);
    }

    // ── Streams ────────────────────────────────────────────────────────────────────
    /// <summary>
    /// A stream carries this fruit off the board: it leaves the grid now (like a pop, but it
    /// scores nothing) and drifts toward <paramref name="exitLocal"/> as it shrinks away.
    /// </summary>
    internal void WashAway(Vector3 exitLocal)
    {
        if (popped) return;
        popped = true;
        var ctx = new PopContext(transform.position, slot.pos, slot.id, slot.phase,
                                 PopMethod.Washed, ItemPopAnimation.Shrink, combo: 1);
        slot.id = 0;
        slot.phase = MatchItem.Phase.normal;
        MatchBoard.Instance.board.boardItems[slot.pos.x, slot.pos.y] = null;
        Popped?.Invoke(ctx);
        AnyPopped?.Invoke(ctx);
        if (motion != null) StopCoroutine(motion);
        StartCoroutine(WashRoutine(exitLocal));
    }

    IEnumerator WashRoutine(Vector3 exitLocal)
    {
        trail.enabled = false;
        Vector3 start = transform.localPosition;
        Vector3 startScale = transform.localScale;
        const float duration = 0.5f;
        float time = 0f;
        while (time < duration)
        {
            time += Time.deltaTime;
            float k = Mathf.Clamp01(time / duration);
            transform.localPosition = Vector3.Lerp(start, exitLocal, k);
            transform.localScale = startScale * (1f - k * k);
            if (juice != null) juice.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(k * 18f) * 20f);
            yield return null;
        }
        CellSlotItemPool.Release(this);
    }

    // ── Juice: small feedback animations on the art ──────────────────────────────
    /// <summary>Plays a feedback animation on the art, replacing any that is running.</summary>
    public void PlayJuice(IEnumerator routine)
    {
        if (juice == null || !isActiveAndEnabled) return;
        if (juiceRoutine != null) StopCoroutine(juiceRoutine);
        ResetJuice();
        juiceRoutine = StartCoroutine(RunJuice(routine));
    }

    IEnumerator RunJuice(IEnumerator routine)
    {
        yield return routine;
        ResetJuice();
        juiceRoutine = null;
        if (selectedLoop) juiceRoutine = StartCoroutine(SelectedPulse());
    }

    void ResetJuice()
    {
        if (juice == null) return;
        juice.localPosition = Vector3.zero;
        juice.localRotation = Quaternion.identity;
        juice.localScale = Vector3.one;
    }

    /// <summary>One board cell in the art's local units (the root sits in the board content, scaled).</summary>
    float Cell => MatchBoard.Instance != null ? MatchBoard.Instance.UI.itemDistance / Mathf.Max(0.0001f, transform.localScale.x) : 1f;

    /// <summary>Squash on landing, then a springy settle.</summary>
    public IEnumerator Land(float strength)
    {
        float a = Mathf.Lerp(0.08f, 0.2f, strength);
        const float duration = 0.26f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            float s = a * Mathf.Sin(k * Mathf.PI * 2.2f) * (1f - k) * (1f - k);
            juice.localScale = new Vector3(1f + s, 1f - s, 1f);
            juice.localPosition = new Vector3(0f, -s * 0.5f * Cell * 0.35f, 0f);
            yield return null;
        }
    }

    /// <summary>Side-to-side rotation wobble.</summary>
    public IEnumerator Wobble(float duration, float degrees)
    {
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            juice.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(k * Mathf.PI * 5f) * degrees * (1f - k));
            yield return null;
        }
    }

    /// <summary>Held down under a finger: squished until released.</summary>
    public void SetPressed(bool pressed)
    {
        if (popped) return;
        PlayJuice(pressed ? Press() : Release());
    }

    IEnumerator Press()
    {
        for (float t = 0f; t < 0.08f; t += Time.deltaTime)
        {
            float s = Mathf.Lerp(1f, 0.86f, t / 0.08f);
            juice.localScale = new Vector3(1f / s * 0.98f, s, 1f);
            yield return null;
        }
        juice.localScale = new Vector3(1.12f, 0.86f, 1f);
        while (true) yield return null;   // held until the next animation replaces it
    }

    IEnumerator Release()
    {
        const float duration = 0.22f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            float s = 0.14f * Mathf.Cos(k * Mathf.PI * 1.5f) * (1f - k);
            juice.localScale = new Vector3(1f + s, 1f - s, 1f);
            yield return null;
        }
    }

    /// <summary>Tap-selected: a gentle pulse until deselected.</summary>
    public void SetSelected(bool selected)
    {
        selectedLoop = selected;
        if (popped) return;
        if (selected) PlayJuice(SelectedPulse());
        else if (juiceRoutine != null) { StopCoroutine(juiceRoutine); juiceRoutine = null; ResetJuice(); }
    }

    IEnumerator SelectedPulse()
    {
        float t = 0f;
        while (selectedLoop)
        {
            t += Time.deltaTime;
            float s = 1.08f + 0.06f * Mathf.Sin(t * 9f);
            juice.localScale = new Vector3(s, s, 1f);
            juice.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 4.5f) * 5f);
            yield return null;
        }
    }

    /// <summary>Hint: lean toward the neighbour it should swap with, twice.</summary>
    public IEnumerator Hint(Vector2 toward)
    {
        Vector3 d = new Vector3(toward.x, toward.y, 0f).normalized * (0.16f * Cell);
        for (int rep = 0; rep < 2; rep++)
        {
            const float duration = 0.42f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = Mathf.Sin(t / duration * Mathf.PI);
                juice.localPosition = d * k;
                juice.localScale = Vector3.one * (1f + 0.1f * k);
                yield return null;
            }
        }
    }

    /// <summary>"Can't move that": a quick horizontal shake.</summary>
    public IEnumerator Denied()
    {
        const float duration = 0.3f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            juice.localPosition = new Vector3(Mathf.Sin(k * Mathf.PI * 6f) * 0.08f * Cell * (1f - k), 0f, 0f);
            yield return null;
        }
    }

    /// <summary>Level intro: hidden, then pops in after <paramref name="delay"/>.</summary>
    public IEnumerator Intro(float delay)
    {
        juice.localScale = Vector3.zero;
        for (float t = 0f; t < delay; t += Time.deltaTime) yield return null;
        const float duration = 0.34f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            const float c = 2.4f;
            float u = k - 1f;
            float s = 1f + (c + 1f) * u * u * u + c * u * u;
            juice.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
    }

    /// <summary>Hide the art until an intro plays (used while the loading screen is up).</summary>
    public void HideForIntro()
    {
        if (juiceRoutine != null) { StopCoroutine(juiceRoutine); juiceRoutine = null; }
        if (juice != null) juice.localScale = Vector3.zero;
    }

    /// <summary>Pushed by a nearby pop: lean away, then spring back.</summary>
    public IEnumerator Nudge(Vector2 away, float strength)
    {
        Vector3 d = new Vector3(away.x, away.y, 0f).normalized * (0.12f * strength * Cell);
        const float duration = 0.3f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            float s = Mathf.Sin(k * Mathf.PI * 1.6f) * (1f - k);
            juice.localPosition = d * s;
            yield return null;
        }
    }

    /// <summary>Idle life: a little hop with a squash.</summary>
    public IEnumerator IdleHop()
    {
        const float duration = 0.45f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            float h = Mathf.Sin(k * Mathf.PI);
            float squash = k < 0.15f ? Mathf.Sin(k / 0.15f * Mathf.PI) * 0.1f : 0f;
            juice.localPosition = new Vector3(0f, h * 0.14f * Cell, 0f);
            juice.localScale = new Vector3(1f + squash, 1f - squash, 1f);
            yield return null;
        }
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
        yield return RecycleAfter(0.05f);
    }
}
