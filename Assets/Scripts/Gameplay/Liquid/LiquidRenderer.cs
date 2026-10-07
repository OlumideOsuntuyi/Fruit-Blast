// LiquidRenderer.cs — FruitBlast Liquid mode visual layer controller.
//
// ── Wiring (automatic) ───────────────────────────────────────────────────────────────
//
//   Nothing has to be added to a scene.  LiquidBinder (booted at runtime) creates one
//   LiquidRenderer object, gives it Resources/Liquid/FluidSettings, and binds it to the
//   LevelModeRunner:
//
//     runner.LiquidReady    -> renderer.Bind(system, boardSize, gravity, flavour)
//     runner.GravityShifted -> renderer.SetGravity(gravity)
//     runner.LiquidEnded    -> the renderer stays until the board leaves the screen
//
//   The renderer takes the board from MatchBoard.UI.boardBG (BoardGraphic) when 'board' is
//   not assigned, sorts between the board background and the fruit, and redraws itself from
//   LiquidSystem.Cells on Bind (so a late bind, a pause or a resumed game show the right
//   layout).  To use it by hand: add the component, assign 'settings' and call Bind().

using System.Collections.Generic;
using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// Renders the 2-D animated fluid layer for Liquid-mode levels.
    ///
    /// A single centred quad (one draw call) covers the board footprint.  A small
    /// <c>R8</c> fill-mask texture is updated event-driven (on <see cref="SlotFilled"/>/
    /// <see cref="LiquidSystem.Reset"/>), never per-frame.  All wave, gradient, noise
    /// and corner-SDF animation runs on the GPU.  Bubbles use a fixed-size pool; zero
    /// per-frame GC allocations after <see cref="Bind"/> is called.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class LiquidRenderer : MonoBehaviour
    {
        // ── Inspector ────────────────────────────────────────────────────────────────

        [Tooltip("Visual parameters.  LiquidBinder assigns Resources/Liquid/FluidSettings; " +
                 "hot-swap at runtime via ApplySettings().")]
        public FluidSettings settings;

        [Tooltip("The BoardGraphic used for cell-to-world mapping and resize events. " +
                 "Auto-located (FindAnyObjectByType) if left null.")]
        public BoardGraphic board;

        [Tooltip("Sorting layer name for the fluid quad.  " +
                 "Must sit between the board-background layer and the tile layer.")]
        public string sortingLayerName = "Default";

        [Tooltip("Sorting order for the fluid quad within its layer (see BoardLayers): above the board " +
                 "surface, below stream water, stains and the fruit.  Bubbles render at sortingOrder + 1.")]
        public int sortingOrder = BoardLayers.Liquid;

        [Tooltip("Z offset applied to the quad so it renders in front of the board sprite " +
                 "without z-fighting.")]
        public float zOffset = -0.01f;

        // ── Shader property IDs (cached once) ────────────────────────────────────────

        static readonly int P_FillMask             = Shader.PropertyToID("_FillMask");
        static readonly int P_SurfaceTex           = Shader.PropertyToID("_SurfaceTex");
        static readonly int P_GradientTex          = Shader.PropertyToID("_GradientTex");
        static readonly int P_BoardWidth           = Shader.PropertyToID("_BoardWidth");
        static readonly int P_BoardHeight          = Shader.PropertyToID("_BoardHeight");
        static readonly int P_CornerRadius         = Shader.PropertyToID("_CornerRadius");
        static readonly int P_GravityDir           = Shader.PropertyToID("_GravityDir");
        static readonly int P_WavesEnabled         = Shader.PropertyToID("_WavesEnabled");
        static readonly int P_WaveAmplitude        = Shader.PropertyToID("_WaveAmplitude");
        static readonly int P_WaveWavelength       = Shader.PropertyToID("_WaveWavelength");
        static readonly int P_WaveSpeed            = Shader.PropertyToID("_WaveSpeed");
        static readonly int P_WaveOctaves          = Shader.PropertyToID("_WaveOctaves");
        static readonly int P_NoiseEnabled         = Shader.PropertyToID("_NoiseEnabled");
        static readonly int P_NoiseAmount          = Shader.PropertyToID("_NoiseAmount");
        static readonly int P_NoiseScale           = Shader.PropertyToID("_NoiseScale");
        static readonly int P_NoiseScrollSpeed     = Shader.PropertyToID("_NoiseScrollSpeed");
        static readonly int P_EdgeHighlightEnabled = Shader.PropertyToID("_EdgeHighlightEnabled");
        static readonly int P_EdgeHighlightStrength= Shader.PropertyToID("_EdgeHighlightStrength");
        static readonly int P_Alpha                = Shader.PropertyToID("_Alpha");

        // ── Runtime objects ──────────────────────────────────────────────────────────

        private MeshFilter      _mf;
        private MeshRenderer    _mr;
        private Mesh            _mesh;
        private Material        _mat;

        // Fill mask: R8, one byte per cell (0=empty, 255=full).
        private Texture2D       _fillMask;
        private byte[]          _fillBytes;
        private bool            _fillDirty;

        // Logical fill, one flag per cell (set at once; _fillBytes eases in over the fill animation).
        private bool[]          _filledFlags;

        // Surface texture: RFloat, one float per strip.
        // "Strip" = column for vertical gravity, row for horizontal gravity.
        private Texture2D       _surfaceTex;
        private float[]         _surfaceData;
        private bool            _surfDirty;

        // Gradient texture: RGBA32, 64 × 1, baked from FluidSettings.depthGradient.
        private Texture2D       _gradTex;
        private readonly Color[] _gradPixels = new Color[64];

        // Bubble pool + shared circle sprite.  The bubbles hang off an unscaled root: this object's
        // transform is stretched to the board size, which would scale every bubble with it.
        private LiquidBubblePool _bubblePool;
        private Transform        _bubbleRoot;
        private Sprite           _bubbleSprite;
        private Texture2D        _bubbleTex;

        // ── Bound state ──────────────────────────────────────────────────────────────

        private LiquidSystem      _liquid;
        private Vector2Int        _boardSize;
        private LevelInfo.Gravity _gravity;
        private int               _flavour;
        private BoardGraphic      _hookedBoard;

        // ── Fill-animation ring buffer ────────────────────────────────────────────────
        // Capped at 256 entries (maximum simultaneous animating cells).

        private struct FillAnim
        {
            public int   byteIdx;   // flat index into _fillBytes
            public float t;         // normalised progress [0, 1]
        }

        private const int MaxAnims = 256;
        private readonly FillAnim[] _animBuf   = new FillAnim[MaxAnims];
        private          int        _animCount = 0;

        // ── Ambient bubble timing ─────────────────────────────────────────────────────

        private float _bubbleTimer;
        private float _effBubbleRate;      // viscosity-scaled ambient rate
        private float _effBubbleRiseSpeed; // viscosity-scaled rise speed (stored for Spawn)

        // Filled-cell list for random ambient spawn positions.  Updated on SlotFilled/Reset.
        private readonly List<Vector2Int> _filledCells = new List<Vector2Int>(256);

        // ═════════════════════════════════════════════════════════════════════════════
        #region Unity lifecycle

        private void Awake()
        {
            // Add renderer components.
            _mf = gameObject.AddComponent<MeshFilter>();
            _mr = gameObject.AddComponent<MeshRenderer>();
            _mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _mr.receiveShadows    = false;

            // The material is created on the first Bind, once the settings (and their shader) are known.

            // Build the unit centred quad mesh.
            _mesh = BuildQuadMesh();
            _mf.sharedMesh = _mesh;

            // Procedural bubble sprite (32 × 32 white anti-aliased circle).
            _bubbleTex    = BuildCircleTexture(32);
            _bubbleSprite = Sprite.Create(
                _bubbleTex,
                new Rect(0, 0, 32, 32),
                new Vector2(0.5f, 0.5f),
                32f);   // 32 px/unit → sprite world size = 1 unit; scale via transform

            // Start hidden; shown when Bind() is called.
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            _bubblePool?.Destroy();
            if (_bubbleRoot  != null) Destroy(_bubbleRoot.gameObject);
            if (_mesh        != null) Destroy(_mesh);
            if (_mat         != null) Destroy(_mat);
            if (_fillMask    != null) Destroy(_fillMask);
            if (_surfaceTex  != null) Destroy(_surfaceTex);
            if (_gradTex     != null) Destroy(_gradTex);
            if (_bubbleTex   != null) Destroy(_bubbleTex);
        }

        private void LateUpdate()
        {
            if (_liquid == null || _fillBytes == null || !gameObject.activeSelf) return;

            float dt = Time.deltaTime;

            // ── Advance fill animations ───────────────────────────────────────────────
            float dur = (settings != null) ? Mathf.Max(settings.fillAnimDuration, 0.01f) : 0.4f;
            int writeHead = 0;
            for (int i = 0; i < _animCount; i++)
            {
                ref FillAnim a = ref _animBuf[i];
                a.t += dt / dur;
                _fillBytes[a.byteIdx] = (byte)Mathf.RoundToInt(Mathf.Clamp01(a.t) * 255f);
                _fillDirty = true;
                if (a.t < 1f)
                    _animBuf[writeHead++] = a;  // still in progress: keep
                // else: done – drop from buffer
            }
            _animCount = writeHead;

            // ── Upload dirty CPU textures ─────────────────────────────────────────────
            if (_fillDirty)
            {
                _fillMask.SetPixelData<byte>(_fillBytes, 0);
                _fillMask.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                _fillDirty = false;
            }
            if (_surfDirty)
            {
                _surfaceTex.SetPixelData<float>(_surfaceData, 0);
                _surfaceTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                _surfDirty = false;
            }

            // ── Ambient bubble spawning ───────────────────────────────────────────────
            if (settings != null && settings.bubblesEnabled
                && _effBubbleRate > 0f && _filledCells.Count > 0)
            {
                _bubbleTimer += dt;
                float interval = 1f / _effBubbleRate;
                while (_bubbleTimer >= interval)
                {
                    _bubbleTimer -= interval;
                    SpawnBubbleAt(RandomFilledCellWorld());
                }
            }

            // ── Tick bubble pool ──────────────────────────────────────────────────────
            _bubblePool?.Tick(dt);
        }

        #endregion

        // ═════════════════════════════════════════════════════════════════════════════
        #region Public API

        /// <summary>
        /// Subscribes to <paramref name="system"/>, allocates per-board textures,
        /// sizes the quad and shows the renderer.  Safe to call mid-level.
        /// </summary>
        /// <param name="system">The active <see cref="LiquidSystem"/> for this level.</param>
        /// <param name="boardSize">Board dimensions in cells (width × height).</param>
        /// <param name="gravity">Gravity direction for this level.</param>
        /// <param name="flavour">Juice flavour: 1 orange, 2 berry, 3 apple, 4 grape (0 = the settings' own gradient).</param>
        public void Bind(LiquidSystem system, Vector2Int boardSize, LevelInfo.Gravity gravity, int flavour = 0)
        {
            if (system == null) return;
            Unbind();   // clean up any previous binding
            if (!EnsureMaterial()) return;

            // Resolve board reference.
            if (board == null)
                board = FindAnyObjectByType<BoardGraphic>();

            _liquid    = system;
            _boardSize = boardSize;
            _gravity   = gravity;
            _flavour   = flavour;

            // Subscribe to liquid events.
            _liquid.SlotFilled += OnSlotFilled;
            _liquid.Reset      += OnReset;
            _liquid.Restored   += OnRestored;

            // Subscribe to board resize.
            _hookedBoard = board;
            if (_hookedBoard != null)
                _hookedBoard.onResized.AddListener(OnBoardResized);

            // Allocate / reallocate textures for this board.
            AllocateTextures();

            // Bake gradient (depends on settings and flavour).
            BakeGradient();

            // Recreate bubble pool (pool size may have changed via settings).
            RecreateBubblePool();

            // Push all settings to material.
            PushSettingsToMaterial();

            // Sort between the board background and the fruit, then size and position the quad.
            ApplySorting();
            AlignToBoard();

            // Draw what is already filled (the seed cell is filled before the renderer binds).
            SyncFromLiquid(animate: true);

            gameObject.SetActive(true);
        }

        /// <summary>
        /// Unsubscribes from events and hides the renderer.
        /// The textures and mesh are kept alive for reuse on the next <see cref="Bind"/>.
        /// </summary>
        public void Unbind()
        {
            if (_liquid != null)
            {
                _liquid.SlotFilled -= OnSlotFilled;
                _liquid.Reset      -= OnReset;
                _liquid.Restored   -= OnRestored;
                _liquid = null;
            }

            if (_hookedBoard != null)
                _hookedBoard.onResized.RemoveListener(OnBoardResized);
            _hookedBoard = null;

            _bubblePool?.RecycleAll();
            _bubbleTimer = 0f;
            _animCount   = 0;
            _filledCells.Clear();

            gameObject.SetActive(false);
        }

        /// <summary>True while the renderer is bound to a level's liquid and visible.</summary>
        public bool IsBound => _liquid != null;

        /// <summary>
        /// Turns the fluid to a new gravity direction (gravity-shift modifier): the surface is rebuilt
        /// for the new orientation and bubbles rise the other way.
        /// </summary>
        public void SetGravity(LevelInfo.Gravity gravity)
        {
            if (_liquid == null || gravity == _gravity) return;
            _gravity = gravity;
            _bubblePool?.SetGravity(gravity);
            AllocateSurfaceTexture();          // strips are columns or rows, depending on the axis
            RebuildSurfaceFull();
            if (_mat != null) _mat.SetFloat(P_GravityDir, (float)_gravity);
        }

        /// <summary>Changes the juice flavour of the bound liquid (see <see cref="Bind"/>).</summary>
        public void SetFlavour(int flavour)
        {
            _flavour = flavour;
            if (_liquid != null) BakeGradient();
        }

        /// <summary>Spawns <paramref name="count"/> bubbles at the given board cell.</summary>
        public void SpawnBubbles(Vector2Int cell, int count)
        {
            if (_liquid == null || board == null || count <= 0) return;
            Vector3 worldPos = board.CellToWorld(cell);
            for (int i = 0; i < count; i++) SpawnBubbleAt(worldPos);
        }

        /// <summary>Spawns <paramref name="count"/> bubbles at the given world position.</summary>
        public void SpawnBubbles(Vector3 worldPos, int count)
        {
            if (_liquid == null || count <= 0) return;
            for (int i = 0; i < count; i++) SpawnBubbleAt(worldPos);
        }

        /// <summary>Enables or disables the surface wave at runtime.</summary>
        public void SetWavesEnabled(bool on)
        {
            if (_mat != null) _mat.SetFloat(P_WavesEnabled, on ? 1f : 0f);
        }

        /// <summary>
        /// Hot-swaps the <see cref="FluidSettings"/> asset and immediately applies it.
        /// </summary>
        public void ApplySettings(FluidSettings s)
        {
            settings = s;
            if (_mat != null && s != null && s.shader != null && _mat.shader != s.shader)
                _mat.shader = s.shader;
            if (_liquid == null) return;    // not bound yet; will apply on next Bind
            BakeGradient();
            RecreateBubblePool();
            PushSettingsToMaterial();
        }

        /// <summary>
        /// Clears the fluid immediately (empties the fill mask and recycles bubbles).
        /// Mirrors what happens internally when <see cref="LiquidSystem.Reset"/> fires.
        /// </summary>
        public void Clear()
        {
            OnReset();
        }

        #endregion

        // ═════════════════════════════════════════════════════════════════════════════
        #region Event handlers

        private void OnSlotFilled(Vector2Int pos)
        {
            if (!AddFilled(pos, animate: true)) return;

            // Update surface texture for this strip.
            UpdateSurfaceForStrip(pos);
            _surfDirty = true;
        }

        private void OnReset()
        {
            if (_fillBytes   != null) System.Array.Clear(_fillBytes,   0, _fillBytes.Length);
            if (_filledFlags != null) System.Array.Clear(_filledFlags, 0, _filledFlags.Length);
            if (_surfaceData != null) System.Array.Clear(_surfaceData, 0, _surfaceData.Length);

            _animCount = 0;
            _fillDirty = true;
            _surfDirty = true;
            _filledCells.Clear();
            _bubblePool?.RecycleAll();
            _bubbleTimer = 0f;
        }

        // A resumed game replaced the whole filled set: redraw it at once.
        private void OnRestored()
        {
            SyncFromLiquid(animate: false);
        }

        // Marks a cell filled (at once in the logical flags; the mask byte eases in when animating).
        // False when the cell is outside the board or already filled.
        private bool AddFilled(Vector2Int pos, bool animate)
        {
            if (_fillBytes == null || _filledFlags == null) return false;
            if (pos.x < 0 || pos.y < 0 || pos.x >= _boardSize.x || pos.y >= _boardSize.y)
                return false;

            int flatIdx = pos.y * _boardSize.x + pos.x;
            if (_filledFlags[flatIdx]) return false;
            _filledFlags[flatIdx] = true;

            if (animate && _animCount < MaxAnims)
            {
                _animBuf[_animCount++] = new FillAnim
                {
                    byteIdx = flatIdx,
                    t       = _fillBytes[flatIdx] / 255f,
                };
            }
            else
            {
                // Restoring, or the buffer is full: set the cell to full immediately.
                _fillBytes[flatIdx] = 255;
                _fillDirty = true;
                if (animate)
                    Debug.LogWarning("[LiquidRenderer] Fill-animation buffer full; " +
                                     "cell set to full immediately.");
            }

            // Track for ambient bubble spawning.
            _filledCells.Add(pos);
            return true;
        }

        // Clears the drawn state and redraws it from LiquidSystem.Cells.
        private void SyncFromLiquid(bool animate)
        {
            if (_liquid == null || _fillBytes == null) return;

            System.Array.Clear(_fillBytes,   0, _fillBytes.Length);
            System.Array.Clear(_filledFlags, 0, _filledFlags.Length);
            _animCount = 0;
            _filledCells.Clear();
            _bubblePool?.RecycleAll();
            _bubbleTimer = 0f;

            foreach (var cell in _liquid.Cells)
                AddFilled(cell, animate);

            RebuildSurfaceFull();
            _fillDirty = true;
        }

        private void OnBoardResized()
        {
            AlignToBoard();
        }

        #endregion

        // ═════════════════════════════════════════════════════════════════════════════
        #region Internal setup helpers

        // Creates (or recreates) _fillMask, _surfaceTex for the current _boardSize.
        private void AllocateTextures()
        {
            // Fill mask ── R8, one byte per cell.
            int totalCells = _boardSize.x * _boardSize.y;
            if (_fillMask == null ||
                _fillMask.width != _boardSize.x || _fillMask.height != _boardSize.y)
            {
                if (_fillMask != null) Destroy(_fillMask);
                _fillMask = new Texture2D(_boardSize.x, _boardSize.y,
                                          TextureFormat.R8, mipChain: false)
                {
                    wrapMode   = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,   // smooth fill-animation edges
                    name       = "LiquidFillMask",
                };
            }
            _fillBytes   = new byte[totalCells];  // zero = empty
            _filledFlags = new bool[totalCells];
            _fillMask.SetPixelData<byte>(_fillBytes, 0);
            _fillMask.Apply(false, false);
            _mat.SetTexture(P_FillMask, _fillMask);

            AllocateSurfaceTexture();

            // Gradient texture ── RGBA32, 64 × 1.
            if (_gradTex == null)
            {
                _gradTex = new Texture2D(64, 1, TextureFormat.RGBA32, mipChain: false)
                {
                    wrapMode   = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    name       = "LiquidGradTex",
                };
            }
            _mat.SetTexture(P_GradientTex, _gradTex);
        }

        // Surface texture ── RFloat, one float per strip.
        // For vertical gravity (down/up):   stripCount = boardWidth.
        // For horizontal gravity (left/right): stripCount = boardHeight.
        // Recreated when the gravity axis changes; refill it with RebuildSurfaceFull().
        private void AllocateSurfaceTexture()
        {
            bool isHorizontal = (_gravity == LevelInfo.Gravity.left ||
                                  _gravity == LevelInfo.Gravity.right);
            int stripCount = isHorizontal ? _boardSize.y : _boardSize.x;

            if (_surfaceTex == null || _surfaceTex.width != stripCount)
            {
                if (_surfaceTex != null) Destroy(_surfaceTex);
                _surfaceTex = new Texture2D(stripCount, 1,
                                             TextureFormat.RFloat, mipChain: false)
                {
                    wrapMode   = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Point,   // each strip has its own surface level
                    name       = "LiquidSurfaceTex",
                };
            }
            _surfaceData = new float[stripCount];
            _surfaceTex.SetPixelData<float>(_surfaceData, 0);
            _surfaceTex.Apply(false, false);
            _mat.SetTexture(P_SurfaceTex, _surfaceTex);
        }

        // Creates the material from the settings' shader (or, failing that, a lookup by name).
        // False when the shader cannot be found.
        private bool EnsureMaterial()
        {
            if (_mat != null) return true;

            var shader = settings != null ? settings.shader : null;
            if (shader == null) shader = Shader.Find(FluidSettings.ShaderName);
            if (shader == null)
            {
                Debug.LogError("[LiquidRenderer] Cannot find shader '" + FluidSettings.ShaderName + "'. " +
                               "Assign it to the Shader field of Resources/Liquid/FluidSettings " +
                               "(Tools > Fruit Blast > Liquid > Create Fluid Settings does this).");
                return false;
            }

            // Queue 3000 (the sprite queue) so the sorting layer / order alone decide where the
            // fluid sits relative to the board sprite and the fruit.
            _mat = new Material(shader) { name = "LiquidFluid_Mat", renderQueue = 3000 };
            _mr.sharedMaterial = _mat;
            return true;
        }

        // Bakes the flavour's gradient (FluidSettings.GradientFor) into _gradTex (64 RGBA texels).
        private void BakeGradient()
        {
            if (_gradTex == null || settings == null) return;
            var gradient = settings.GradientFor(_flavour);
            for (int i = 0; i < 64; i++)
                _gradPixels[i] = gradient.Evaluate(i / 63f);
            _gradTex.SetPixels(_gradPixels);
            _gradTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
        }

        // Destroys and recreates the bubble pool when settings change.
        private void RecreateBubblePool()
        {
            _bubblePool?.Destroy();
            _bubblePool = null;
            if (settings == null) return;

            if (_bubbleRoot == null)
            {
                var root = new GameObject("Liquid Bubbles")
                {
                    hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave
                };
                _bubbleRoot = root.transform;
            }
            _bubbleRoot.gameObject.layer = gameObject.layer;

            int cap = Mathf.Max(1, settings.bubblePoolSize);
            _bubblePool = new LiquidBubblePool(
                cap,
                _bubbleSprite,
                _bubbleRoot,
                sortingLayerName,
                sortingOrder + 1);   // render above the fluid quad

            _bubblePool.SetGravity(_gravity);

            // Cache viscosity-scaled derived values.
            float v = settings.viscosity;
            _effBubbleRate      = settings.ambientBubbleRate  * Mathf.Lerp(1f, 0.05f, v);
            _effBubbleRiseSpeed = settings.bubbleRiseSpeed    * Mathf.Lerp(1f, 0.20f, v);
        }

        // Pushes all FluidSettings fields to the material (viscosity-scales wave/noise params).
        private void PushSettingsToMaterial()
        {
            if (_mat == null || settings == null) return;

            float v   = settings.viscosity;
            float spd = settings.waveSpeed        * Mathf.Lerp(1f, 0.10f, v);
            float nsc = settings.noiseScrollSpeed * Mathf.Lerp(1f, 0.05f, v);

            _mat.SetFloat(P_BoardWidth,            _boardSize.x);
            _mat.SetFloat(P_BoardHeight,           _boardSize.y);
            _mat.SetFloat(P_CornerRadius,          Mathf.Clamp(
                              board != null ? board.cornerRadiusRatio : 0.28f,
                              0f, 0.49f));
            _mat.SetFloat(P_GravityDir,            (float)_gravity);

            _mat.SetFloat(P_WavesEnabled,          settings.wavesEnabled         ? 1f : 0f);
            _mat.SetFloat(P_WaveAmplitude,         settings.waveAmplitude);
            _mat.SetFloat(P_WaveWavelength,        settings.waveWavelength);
            _mat.SetFloat(P_WaveSpeed,             spd);
            _mat.SetFloat(P_WaveOctaves,           settings.waveOctaves);

            _mat.SetFloat(P_NoiseEnabled,          settings.noiseEnabled         ? 1f : 0f);
            _mat.SetFloat(P_NoiseAmount,           settings.noiseAmount);
            _mat.SetFloat(P_NoiseScale,            settings.noiseScale);
            _mat.SetFloat(P_NoiseScrollSpeed,      nsc);

            _mat.SetFloat(P_EdgeHighlightEnabled,  settings.edgeHighlightEnabled ? 1f : 0f);
            _mat.SetFloat(P_EdgeHighlightStrength, settings.edgeHighlightStrength);

            _mat.SetFloat(P_Alpha,                 settings.alpha);

            _mat.SetTexture(P_FillMask,    _fillMask);
            _mat.SetTexture(P_SurfaceTex,  _surfaceTex);
            _mat.SetTexture(P_GradientTex, _gradTex);
        }

        // Positions and scales the quad to cover the board footprint exactly.
        private void AlignToBoard()
        {
            if (board == null) return;

            // Cell world size = one local unit × lossyScale.
            float cellWorld = board.transform.lossyScale.x;

            // Board footprint corners.
            Vector3 bl  = board.CellToWorld(0, 0);
            Vector3 tr  = board.CellToWorld(_boardSize.x - 1, _boardSize.y - 1);

            // Expand from cell centres to cell edges.
            float half  = cellWorld * 0.5f;
            bl         -= new Vector3(half, half, 0f);
            tr         += new Vector3(half, half, 0f);

            Vector3 centre = (bl + tr) * 0.5f;
            centre.z       = board.transform.position.z + zOffset;

            transform.position   = centre;
            transform.localScale = new Vector3(tr.x - bl.x, tr.y - bl.y, 1f);

        }

        // Sorting layer / order of the fluid quad (bubbles are sorted by the pool, one above).
        private void ApplySorting()
        {
            _mr.sortingLayerName = sortingLayerName;
            _mr.sortingOrder     = sortingOrder;
        }

        #endregion

        // ═════════════════════════════════════════════════════════════════════════════
        #region Surface texture maintenance

        // Recomputes the surface position for the strip that contains 'pos' and
        // writes it into _surfaceData.  Caller is responsible for setting _surfDirty.
        private void UpdateSurfaceForStrip(Vector2Int pos)
        {
            if (_surfaceData == null || _filledFlags == null) return;

            switch (_gravity)
            {
                case LevelInfo.Gravity.down:
                {
                    // Strip = column; surface = top of highest filled row in that column.
                    int col = pos.x;
                    int top = -1;
                    for (int y = _boardSize.y - 1; y >= 0; y--)
                    {
                        if (_filledFlags[y * _boardSize.x + col])
                        { top = y; break; }
                    }
                    _surfaceData[col] = (top >= 0) ? (top + 1f) / _boardSize.y : 0f;
                    break;
                }
                case LevelInfo.Gravity.up:
                {
                    // Strip = column; surface = bottom of lowest filled row.
                    int col = pos.x;
                    int bot = -1;
                    for (int y = 0; y < _boardSize.y; y++)
                    {
                        if (_filledFlags[y * _boardSize.x + col])
                        { bot = y; break; }
                    }
                    _surfaceData[col] = (bot >= 0) ? bot / (float)_boardSize.y : 1f;
                    break;
                }
                case LevelInfo.Gravity.left:
                {
                    // Strip = row; surface = right edge of rightmost filled column.
                    int row = pos.y;
                    int right = -1;
                    for (int x = _boardSize.x - 1; x >= 0; x--)
                    {
                        if (_filledFlags[row * _boardSize.x + x])
                        { right = x; break; }
                    }
                    _surfaceData[row] = (right >= 0) ? (right + 1f) / _boardSize.x : 0f;
                    break;
                }
                case LevelInfo.Gravity.right:
                {
                    // Strip = row; surface = left edge of leftmost filled column.
                    int row = pos.y;
                    int left = -1;
                    for (int x = 0; x < _boardSize.x; x++)
                    {
                        if (_filledFlags[row * _boardSize.x + x])
                        { left = x; break; }
                    }
                    _surfaceData[row] = (left >= 0) ? left / (float)_boardSize.x : 1f;
                    break;
                }
            }
        }

        // Rebuilds the entire surface texture from the current fill state.
        // Use after Reset or when loading a saved game.
        private void RebuildSurfaceFull()
        {
            if (_surfaceData == null || _filledFlags == null) return;

            bool isHorizontal = (_gravity == LevelInfo.Gravity.left ||
                                  _gravity == LevelInfo.Gravity.right);
            int strips = isHorizontal ? _boardSize.y : _boardSize.x;

            for (int s = 0; s < strips; s++)
            {
                UpdateSurfaceForStrip(isHorizontal
                    ? new Vector2Int(0, s)
                    : new Vector2Int(s, 0));
            }
            _surfDirty = true;
        }

        #endregion

        // ═════════════════════════════════════════════════════════════════════════════
        #region Bubble helpers

        private void SpawnBubbleAt(Vector3 worldPos)
        {
            if (_bubblePool == null || settings == null) return;
            _bubblePool.Spawn(worldPos, settings);
        }

        // Returns the world-centre of a random filled cell (for ambient spawning).
        private Vector3 RandomFilledCellWorld()
        {
            if (board == null || _filledCells.Count == 0) return transform.position;
            int idx  = Random.Range(0, _filledCells.Count);
            return board.CellToWorld(_filledCells[idx]);
        }

        #endregion

        // ═════════════════════════════════════════════════════════════════════════════
        #region Mesh & sprite construction

        // Unit centred quad, UV (0,0)=bottom-left, (1,1)=top-right.
        private static Mesh BuildQuadMesh()
        {
            var m = new Mesh { name = "LiquidFluidQuad" };
            m.vertices  = new Vector3[]
            {
                new Vector3(-0.5f, -0.5f, 0f),   // 0 BL
                new Vector3( 0.5f, -0.5f, 0f),   // 1 BR
                new Vector3(-0.5f,  0.5f, 0f),   // 2 TL
                new Vector3( 0.5f,  0.5f, 0f),   // 3 TR
            };
            m.uv = new Vector2[]
            {
                new Vector2(0f, 0f),   // BL
                new Vector2(1f, 0f),   // BR
                new Vector2(0f, 1f),   // TL
                new Vector2(1f, 1f),   // TR
            };
            m.triangles = new int[] { 0, 2, 1,   2, 3, 1 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            m.UploadMeshData(markNoLongerReadable: true);
            return m;
        }

        // 32 × 32 RGBA32 texture with a white anti-aliased circle (used for bubbles).
        private static Texture2D BuildCircleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                wrapMode   = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name       = "LiquidBubbleCircle",
            };

            float half   = (size - 1) * 0.5f;
            float outer  = half;
            float inner  = half - 2f;   // 2-pixel soft anti-alias ring

            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half));
                float a = Mathf.Clamp01((outer - d) / (outer - inner));
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(px);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        #endregion
    }
}
