using System.Collections.Generic;

using FruitBlast.Quality;

using UnityEngine;
using UnityEngine.SceneManagement;

namespace FruitBlast.FX
{
    /// <summary>
    /// Board effects for Fruit Blast: juice pops, line blasts, bombs, colour-bomb bolts,
    /// fish trails, special-piece fanfare, combo words, score popups and HUD feedback.
    /// <para>
    /// Boots itself after the first scene loads (no scene edits needed) from
    /// <c>Resources/FruitFXSettings</c>, listens to <see cref="CellSlotItem"/> and
    /// <see cref="GameEvents"/>, and draws every board effect through two
    /// <see cref="FXBatch"/> meshes — one draw call behind the pieces, one in front.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-40)]
    [AddComponentMenu("")]
    public sealed partial class FruitFX : MonoBehaviour
    {
        public static FruitFX Instance { get; private set; }

        /// <summary>True while the effect system is alive and drawing.</summary>
        public static bool Running => Instance != null;

        /// <summary>True when the old per-pop ParticleSystem prefabs / trail specials should be skipped.</summary>
        public static bool ReplacesLegacyEffects => Instance != null && Instance.settings.replaceLegacyEffects;

        /// <summary>True when the fish (search special) should turn and wiggle while it swims.</summary>
        public static bool AnimatesFish => Instance != null && Instance.settings.animateFish;

        FruitFXSettings settings;
        Material material;
        FXBatch over, under;
        FXCameraShake shake;
        FXText text;
        FruitHudFX hud;
        FXQuality quality;
        float budget = 1f;
        int popsThisFrame;

        readonly List<FXAction> actions = new List<FXAction>(32);
        readonly Dictionary<string, int> spriteIds = new Dictionary<string, int>(64);

        // Never touch MatchBoard.Instance speculatively: the project's Singleton<T> creates a
        // hidden MatchBoard when none exists. Look it up by type instead.
        MatchBoard board;

        public FruitFXSettings Settings => settings;
        public FXQuality Quality => quality;

        // ─────────────────────────────────────────────────────────── boot

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var s = Resources.Load<FruitFXSettings>(FruitFXSettings.ResourcePath);
            if (s == null || s.particleShader == null || s.sprites == null || s.sprites.Length == 0)
            {
                Debug.LogWarning("[FruitFX] Resources/FruitFXSettings is missing or incomplete; board effects are off.");
                return;
            }
            var go = new GameObject("[FruitFX]");
            DontDestroyOnLoad(go);
            go.AddComponent<FruitFX>().Init(s);
        }

        void Init(FruitFXSettings s)
        {
            Instance = this;
            settings = s;

            Texture tex = s.atlas;
            var rects = new List<Vector4>(s.sprites.Length);
            foreach (var sp in s.sprites)
            {
                if (sp == null) continue;
                if (tex == null) tex = sp.texture;
                var r = sp.textureRect;
                float w = sp.texture.width, h = sp.texture.height;
                spriteIds[sp.name] = rects.Count;
                rects.Add(new Vector4(r.xMin / w, r.yMin / h, r.xMax / w, r.yMax / h));
            }
            CacheSprites();

            material = new Material(s.particleShader) { name = "FruitFX", hideFlags = HideFlags.DontSave };
            material.mainTexture = tex;

            // Auto follows the game-wide quality tier (FarmQuality); a fixed FXQuality in the settings
            // asset still pins the budget, which is handy for profiling one tier.
            quality = ResolveQuality(s.quality);
            float qScale = QualityScale();
            budget = qScale;
            // pools are sized for the richest tier so a tier change never has to reallocate
            int cap = Mathf.Max(256, Mathf.RoundToInt(s.maxParticles * (s.quality == FXQuality.Auto ? 1.3f : qScale)));
            var uv = rects.ToArray();
            int defaultLayer = SortingLayer.NameToID("Default");
            over = new FXBatch("FruitFX Over", material, uv, cap, 512, defaultLayer, s.overSortingOrder, transform);
            under = new FXBatch("FruitFX Under", material, uv, cap / 4, 64, defaultLayer, s.underSortingOrder, transform);
            over.Budget = under.Budget = budget;

            shake = new FXCameraShake { Scale = s.shakeScale, Enabled = s.screenShake && FarmQuality.ShakeAllowed };
            shake.Hook();
            text = new FXText(transform, s.comboFont, s.textFallbackShader, s.textSortingOrder);

            Subscribe();
            SceneManager.sceneLoaded += OnSceneLoaded;
            FindBoard();
        }

        float QualityScale()
        {
            if (settings.quality == FXQuality.Auto) return FarmQuality.Particles;
            return quality == FXQuality.Low ? 0.5f : quality == FXQuality.Medium ? 0.75f : 1f;
        }

        void OnQualityChanged()
        {
            quality = ResolveQuality(settings.quality);
            budget = QualityScale();
            if (over != null) over.Budget = budget;
            if (under != null) under.Budget = budget;
            if (shake != null) shake.Enabled = settings.screenShake && FarmQuality.ShakeAllowed;
        }

        /// <summary>A fixed setting wins; Auto maps the game-wide tier onto the three FX tiers.</summary>
        static FXQuality ResolveQuality(FXQuality q)
        {
            if (q != FXQuality.Auto) return q;
            switch (FarmQuality.Tier)
            {
                case QualityTier.Saver: return FXQuality.Low;
                case QualityTier.Balanced: return FXQuality.Medium;
                default: return FXQuality.High;
            }
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            Unsubscribe();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            shake?.Unhook();
            over?.Dispose();
            under?.Dispose();
            text?.Dispose();
            if (material != null) Destroy(material);
            Instance = null;
        }

        void OnSceneLoaded(Scene _, LoadSceneMode __) => FindBoard();

        void FindBoard()
        {
            board = FindAnyObjectByType<MatchBoard>();
            if (board != null && settings.hudEffects && hud == null)
                hud = FruitHudFX.Attach(this, board);
        }

        bool TryBoard(out MatchBoard b)
        {
            if (board == null) FindBoard();
            b = board;
            return b != null && b._info != null;
        }

        /// <summary>Effects only play once the level is live, not while the board settles behind the loading screen.</summary>
        bool Live(out MatchBoard b)
        {
            if (!TryBoard(out b)) return false;
            var st = b._info.state;
            return st is GameData.GameState.running or GameData.GameState.paused
                      or GameData.GameState.target_reached or GameData.GameState.target_failed
                      or GameData.GameState.using_last_moves;
        }

        // ─────────────────────────────────────────────────────────── frame

        void Update()
        {
            float dt = Time.deltaTime;
            popsThisFrame = 0;
            shake.Tick(dt);

            for (int i = actions.Count - 1; i >= 0; i--)
            {
                var a = actions[i];
                if (!a.Tick(this, dt))
                {
                    actions.RemoveAt(i);
                    a.Release();
                }
            }
            text.Tick(dt);
            hud?.Tick(dt);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (board != null && board.UI.content != null)
            {
                float z = board.UI.content.position.z - 0.01f;
                over.Z = z;
                under.Z = z;
            }
            over.Build(dt);
            under.Build(dt);
        }

        internal void Run(FXAction a) => actions.Add(a);

        /// <summary>Stops every running effect (e.g. when leaving a level).</summary>
        public void ClearAll()
        {
            for (int i = 0; i < actions.Count; i++) actions[i].Cancel(this);
            for (int i = 0; i < actions.Count; i++) actions[i].Release();
            actions.Clear();
            over.Clear();
            under.Clear();
            text.HideAll();
        }

        // ─────────────────────────────────────────────────────────── geometry

        float Cell(MatchBoard b)
        {
            if (b == null || b.UI.content == null) return 1f;
            return Mathf.Abs(b.UI.itemDistance * b.UI.content.lossyScale.x);
        }

        Vector3 BoardToWorld(MatchBoard b, Vector2 boardPos) => b.UI.content.TransformPoint(b.GetPosition(boardPos));

        /// <summary>World-space centre of the board.</summary>
        Vector3 BoardCenter(MatchBoard b)
        {
            var size = b._info.size;
            return BoardToWorld(b, new Vector2((size.x - 1) * 0.5f, (size.y - 1) * 0.5f));
        }

        // ─────────────────────────────────────────────────────────── sprites

        int Sid(string name) => spriteIds.TryGetValue(name, out int id) ? id : 0;

        ushort sGlow, sGlowCore, sSpark, sTwinkle, sStar, sRing, sRingSoft, sSmoke, sSplash, sFlash, sRays,
               sBurst, sBeam, sBolt, sBeamHead, sSwirl, sDroplet, sBubble, sCircle, sHeart, sChunk, sLeaf,
               sConfetti, sDot, sSeed;
        readonly ushort[] sBits = new ushort[7];

        void CacheSprites()
        {
            sGlow = (ushort)Sid("glow");
            sGlowCore = (ushort)Sid("glow_core");
            sSpark = (ushort)Sid("spark");
            sTwinkle = (ushort)Sid("twinkle");
            sStar = (ushort)Sid("star");
            sRing = (ushort)Sid("ring");
            sRingSoft = (ushort)Sid("ring_soft");
            sSmoke = (ushort)Sid("smoke");
            sSplash = (ushort)Sid("splash");
            sFlash = (ushort)Sid("flash");
            sRays = (ushort)Sid("rays");
            sBurst = (ushort)Sid("burst");
            sBeam = (ushort)Sid("beam");
            sBolt = (ushort)Sid("bolt");
            sBeamHead = (ushort)Sid("beam_head");
            sSwirl = (ushort)Sid("swirl");
            sDroplet = (ushort)Sid("droplet");
            sBubble = (ushort)Sid("bubble");
            sCircle = (ushort)Sid("circle");
            sHeart = (ushort)Sid("heart");
            sChunk = (ushort)Sid("chunk");
            sLeaf = (ushort)Sid("leaf");
            sConfetti = (ushort)Sid("confetti");
            sDot = (ushort)Sid("dot");
            sSeed = (ushort)Sid("seed");
            string[] bits = { "chunk", "bit_blueberry", "bit_cucumber", "bit_orange", "bit_grape", "bit_apple", "bit_pineapple" };
            for (int i = 0; i < bits.Length; i++) sBits[i] = (ushort)Sid(bits[i]);
        }

        /// <summary>UV rect (xMin, yMin, xMax, yMax) of an atlas sprite, for UI effects.</summary>
        internal Vector4 UV(string name)
        {
            foreach (var sp in settings.sprites)
            {
                if (sp == null || sp.name != name) continue;
                var r = sp.textureRect;
                float w = sp.texture.width, h = sp.texture.height;
                return new Vector4(r.xMin / w, r.yMin / h, r.xMax / w, r.yMax / h);
            }
            return new Vector4(0, 0, 1, 1);
        }

        internal Texture AtlasTexture => material != null ? material.mainTexture : null;

        // ─────────────────────────────────────────────────────────── events

        void Subscribe()
        {
            FarmQuality.Changed += OnQualityChanged;
            SubscribeFarm();
            CellSlotItem.AnyPopped += OnAnyPopped;
            CellSlotItem.SpecialFormed += OnSpecialFormed;
            CellSlotItem.SearchLaunched += OnSearchLaunched;
            GameEvents.Cascade += OnCascade;
            GameEvents.BonusRound += OnBonusRound;
            GameEvents.SpecialsCombined += OnSpecialsCombined;
            GameEvents.GameOver += OnGameOver;
            GameEvents.OverlayHit += OnOverlayHit;
            GameEvents.FloorCleaned += OnFloorCleaned;
            GameEvents.JamSpread += OnJamSpread;
        }

        void Unsubscribe()
        {
            FarmQuality.Changed -= OnQualityChanged;
            UnsubscribeFarm();
            CellSlotItem.AnyPopped -= OnAnyPopped;
            CellSlotItem.SpecialFormed -= OnSpecialFormed;
            CellSlotItem.SearchLaunched -= OnSearchLaunched;
            GameEvents.Cascade -= OnCascade;
            GameEvents.BonusRound -= OnBonusRound;
            GameEvents.SpecialsCombined -= OnSpecialsCombined;
            GameEvents.GameOver -= OnGameOver;
            GameEvents.OverlayHit -= OnOverlayHit;
            GameEvents.FloorCleaned -= OnFloorCleaned;
            GameEvents.JamSpread -= OnJamSpread;
        }

        void OnOverlayHit(Vector2Int cell, OverlayKind kind, int left)
        {
            if (!Live(out var b)) return;
            float k = Cell(b);
            Vector2 p = BoardToWorld(b, cell);
            if (kind == OverlayKind.Ice) IceShatter(p, k, left == 0);
            else if (kind == OverlayKind.Chain)
            {
                // the Fruit Stand ties fruit up with twine instead of chains
                if (FruitBlast.UI.Farm.FarmTheme.Active.IsStand) TwineSnap(p, k, left == 0);
                else ChainBreak(p, k, left == 0);
            }
        }

        void OnFloorCleaned(Vector2Int cell, int left)
        {
            if (!Live(out var b)) return;
            StainSplash(BoardToWorld(b, cell), Cell(b), left == 0);
        }

        void OnJamSpread(Vector2Int from, Vector2Int to)
        {
            if (!Live(out var b)) return;
            JamSplat(BoardToWorld(b, from), BoardToWorld(b, to), Cell(b));
        }

        void OnAnyPopped(PopContext ctx)
        {
            if (!Live(out var b)) return;
            popsThisFrame++;
            float k = Cell(b);
            Vector2 p = ctx.worldPosition;

            if (ctx.method == PopMethod.Washed)
            {
                WaterSplash(p, ctx.itemId, k);
                return;
            }

            ClothStain(p, ctx.itemId, k, ctx.phase != MatchItem.Phase.normal);
            switch (ctx.phase)
            {
                case MatchItem.Phase.horizontalStriped:
                    JuicePop(p, ctx.itemId, k, 0.8f);
                    LineBlast(b, ctx.boardPosition, true, ctx.itemId, k);
                    break;
                case MatchItem.Phase.verticalStriped:
                    JuicePop(p, ctx.itemId, k, 0.8f);
                    LineBlast(b, ctx.boardPosition, false, ctx.itemId, k);
                    break;
                case MatchItem.Phase.bomb:
                    Bomb(p, ctx.itemId, k, 4);
                    if (FruitBlast.UI.Farm.FarmTheme.Active.IsStand) JarLid(p, ctx.itemId, k);
                    break;
                case MatchItem.Phase.colorbomb:
                    ColorBomb(b, p, ctx.itemId, k);
                    break;
                case MatchItem.Phase.search:
                    // the fish arrived; its own trail action plays the landing splash
                    if (ctx.method != PopMethod.Search) JuicePop(p, ctx.itemId, k, 1f);
                    break;
                case MatchItem.Phase.target:
                    JuicePop(p, ctx.itemId, k, 1.2f);
                    TargetCollected(b, ctx.worldPosition, ctx.itemId);
                    break;
                default:
                    if (ctx.itemId < 0) BlockerBreak(p, ObstacleRules.KindOf(ctx.itemId), k, true);
                    else if (ctx.itemId > 0) JuicePop(p, ctx.itemId, k, 1f);
                    break;
            }
        }

        void OnSpecialFormed(CellSlotItem item)
        {
            if (item == null || item.slot == null || !Live(out var b)) return;
            SpecialFormed(item, b);
        }

        void OnSearchLaunched(CellSlotItem item, Vector3 target)
        {
            if (item == null || !Live(out var b)) return;
            Run(FishTrail.Get(item.transform, item.slot != null ? item.slot.id : 0, Cell(b)));
        }

        void OnCascade(CascadeInfo info)
        {
            if (!Live(out var b)) return;
            float k = Cell(b);
            if (settings.scorePopups && info.scoreGained > 0)
            {
                Color c = Color.Lerp(settings.JuiceColor(info.dominantId), Color.white, 0.12f);
                text.ScorePopup(info.scoreGained, BoardToWorld(b, info.centroid) + Vector3.back * 0.02f, c, k);
            }
            if (settings.comboWords && info.combo >= settings.firstComboWordAt && settings.comboWordList.Length > 0)
            {
                int level = Mathf.Min(info.combo - settings.firstComboWordAt, settings.comboWordList.Length - 1);
                ComboWord(b, settings.comboWordList[level], level, k, 1f + level * 0.06f);
            }
        }

        void OnBonusRound()
        {
            if (!Live(out var b)) return;
            ComboWord(b, settings.bonusRoundText, 99, Cell(b), 1.2f);
        }

        void OnSpecialsCombined(Vector2Int a, Vector2Int bPos)
        {
            if (!Live(out var b)) return;
            float k = Cell(b);
            Vector2 mid = (BoardToWorld(b, a) + BoardToWorld(b, bPos)) * 0.5f;
            SuperFlash(mid, k);
        }

        void OnGameOver(GameOverInfo info)
        {
            if (!info.won || !TryBoard(out var b)) return;
            Celebrate(b, Cell(b));
        }

        // ─────────────────────────────────────────────────────────── helpers used by recipes

        /// <summary>0.25..1 detail factor that falls off when many pieces pop in the same frame.</summary>
        float Detail()
        {
            int f = Mathf.Max(1, settings.popDetailFalloff);
            if (popsThisFrame <= f) return 1f;
            return Mathf.Clamp(1f - (popsThisFrame - f) / (f * 2f), 0.25f, 1f);
        }

        int Count(float n, float detail, int min = 0) => Mathf.Max(min, Mathf.RoundToInt(n * detail * budget));

        internal void Shake(float amount) => shake.Add(amount);

        internal FXBatch Over => over;
        internal FXBatch Under => under;

        // ─────────────────────────────────────────────────────────── preview / tuning

        /// <summary>Live particles across both layers (for the preview window / profiling).</summary>
        public int ParticleCount => (over?.Count ?? 0) + (under?.Count ?? 0);

        /// <summary>Particle capacity of the layer drawn above the pieces.</summary>
        public int ParticleCapacity => over?.Capacity ?? 0;

        /// <summary>The board centre when a level is loaded, otherwise a point in front of the main camera.</summary>
        public Vector3 PreviewCenter()
        {
            if (TryBoard(out var b)) return BoardCenter(b);
            var cam = Camera.main;
            return cam != null ? cam.transform.position + cam.transform.forward * 10f : Vector3.zero;
        }

        /// <summary>The board cell size in world units (1 when no board is loaded).</summary>
        public float PreviewCellSize() => TryBoard(out var b) ? Cell(b) : 1f;

        /// <summary>
        /// Plays an effect around <paramref name="center"/> without a live board, for the
        /// preview window and for tuning. <paramref name="k"/> is the cell size in world units.
        /// </summary>
        public void Preview(FXPreview kind, Vector3 center, float k = 1f, int fruitId = 0, int boardCells = 9)
        {
            if (fruitId <= 0) fruitId = Random.Range(1, 7);
            Vector2 c = center;
            float half = boardCells * 0.5f * k;
            switch (kind)
            {
                case FXPreview.JuicePop:
                    JuicePop(c, fruitId, k);
                    break;
                case FXPreview.LineBlastHorizontal:
                    JuicePop(c, fruitId, k, 0.8f);
                    LineBlast(c, c + Vector2.left * half, c + Vector2.right * half, fruitId, k);
                    break;
                case FXPreview.LineBlastVertical:
                    JuicePop(c, fruitId, k, 0.8f);
                    LineBlast(c, c + Vector2.down * half, c + Vector2.up * half, fruitId, k);
                    break;
                case FXPreview.Bomb:
                    Bomb(c, fruitId, k, 4);
                    break;
                case FXPreview.ColorBomb:
                    targetBuffer.Clear();
                    for (int i = 0; i < 10; i++)
                        targetBuffer.Add(c + new Vector2(Random.Range(-4, 5), Random.Range(-4, 5)) * k);
                    ColorBomb(c, targetBuffer, fruitId, k);
                    break;
                case FXPreview.SpecialFormed:
                    SpecialFormed(c, MatchItem.Phase.horizontalStriped, fruitId, k);
                    break;
                case FXPreview.ComboWord:
                    ComboWord(center + Vector3.up * (0.4f * k), settings.comboWordList.Length > 0 ? settings.comboWordList[0] : "Juicy!", 0, k, 1f);
                    break;
                case FXPreview.BonusRound:
                    ComboWord(center + Vector3.up * (0.4f * k), settings.bonusRoundText, 99, k, 1.2f);
                    break;
                case FXPreview.SuperFlash:
                    SuperFlash(c, k);
                    break;
                case FXPreview.Crumble:
                    Crumble(c, k);
                    break;
                case FXPreview.ScorePopup:
                    JuicePop(c, fruitId, k);
                    text.ScorePopup(Random.Range(6, 60) * 10, center + Vector3.back * 0.02f,
                                    Color.Lerp(Juice(fruitId), Color.white, 0.12f), k);
                    break;
            }
        }
    }

    /// <summary>Effects that <see cref="FruitFX.Preview"/> can play without a board.</summary>
    public enum FXPreview
    {
        JuicePop,
        LineBlastHorizontal,
        LineBlastVertical,
        Bomb,
        ColorBomb,
        SpecialFormed,
        ComboWord,
        BonusRound,
        SuperFlash,
        Crumble,
        ScorePopup
    }
}
