using System.Collections.Generic;

using UnityEngine;
using UnityEngine.Events;

namespace FruitBlast
{
    // ── Shared event / enum types ─────────────────────────────────────────────

    /// <summary>Whether the outline is drawn outside the board shape or inside each slot.</summary>
    public enum OutlineMode { Outside, Inside }

    /// <summary>
    /// Serialisable UnityEvent that carries a grid coordinate.
    /// Used for every cell pointer event so all six are wirable in the Inspector.
    /// </summary>
    [System.Serializable]
    public sealed class CellEvent : UnityEvent<Vector2Int> { }

    // ─────────────────────────────────────────────────────────────────────────
    // BoardGraphic
    // ─────────────────────────────────────────────────────────────────────────

    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class BoardGraphic : Singleton<BoardGraphic>
    {
        // ── Inspector : Slots ─────────────────────────────────────────────────

        [Header("Slots")]
        [Tooltip("Pixels per slot.  Also Pixels Per Unit → 1 slot = 1 local world unit.")]
        public int slotSize = 80;
        public Color slotColorA = Color.white;
        public Color slotColorB = new Color(.86f, .86f, .86f, 1f);

        // ── Inspector : Rounded Corners ───────────────────────────────────────

        [Header("Rounded Corners")]
        [Tooltip("Radius as a fraction of slotSize.  " +
                 "Only outer corners where BOTH orthogonal neighbours are inactive are rounded.\n" +
                 "Inner (concave) corners at hole boundaries are also rounded with the same radius.")]
        [Range(0f, .49f)]
        public float cornerRadiusRatio = 0.12f;

        // ── Inspector : Outline ───────────────────────────────────────────────

        [Header("Outline")]
        public bool showOutline = true;
        public int outlineWidth = 3;
        public Color outlineColor = new Color(.15f, .15f, .15f, 1f);
        [Tooltip("Outside → drawn in empty space / hole interiors.\n" +
                 "Inside  → drawn within each slot on its exposed faces.")]
        public OutlineMode outlineMode = OutlineMode.Outside;

        // ── Inspector : Grid ──────────────────────────────────────────────────

        [Header("Grid")]
        [Tooltip("Lines are drawn only between two adjacent active slots; holes are skipped.")]
        public bool showGrid = false;
        public int gridWidth = 1;
        public Color gridColor = new Color(.38f, .38f, .38f, .28f);

        // ── Inspector : Input ─────────────────────────────────────────────────

        [Header("Input")]
        [Tooltip("Camera for screen→world conversion.  Falls back to Camera.main.")]
        public Camera inputCamera;

        [Tooltip("Master switch for all pointer events.  " +
                 "Disabling mid-hover fires OnCellExit for the current cell.")]
        public bool enableCellSelect = true;

        [Tooltip("Maximum seconds between two presses on the same cell " +
                 "for OnCellDoubleClick to fire.")]
        public float doubleClickInterval = 0.3f;

        // ── Inspector : Cell Events ───────────────────────────────────────────

        [Header("Cell Events")]

        [Tooltip("Pointer pressed down on an active cell.  " +
                 "Fires on BOTH single and double-click presses.")]
        public CellEvent onCellClick = new CellEvent();

        [Tooltip("Two presses on the same cell within doubleClickInterval.  " +
                 "OnCellClick also fires on both presses.")]
        public CellEvent onCellDoubleClick = new CellEvent();

        [Tooltip("Pointer entered an active cell (from off-board or from another cell).")]
        public CellEvent onCellEnter = new CellEvent();

        [Tooltip("Pointer left an active cell (board exit, lifted finger, or moved to another cell).")]
        public CellEvent onCellExit = new CellEvent();

        [Tooltip("Fires every frame the pointer is over an active cell.\n" +
                 "Desktop: fires with no button held (true hover).\n" +
                 "Mobile:  fires while a touch is active over the cell.")]
        public CellEvent onCellHover = new CellEvent();

        [Tooltip("Pointer dragged from one active cell to a different active cell.  " +
                 "Carries the newly-entered cell.  Fires after OnCellExit / OnCellEnter.")]
        public CellEvent onCellMove = new CellEvent();

        // ── Inspector : Board Events ──────────────────────────────────────────

        [Header("Board Events")]
        [Tooltip("Fired after SetBoard changes content, or FitToRectTransform changes scale.")]
        public UnityEvent onResized = new UnityEvent();

        // ── Private state ─────────────────────────────────────────────────────

        SpriteRenderer _sr;
        bool[,] _active;
        Vector2Int _size;
        Texture2D _texture;   // the last painted board, freed on the next rebuild
        Sprite _sprite;

        /// <summary>The board's size in cells (zero when no board is set).</summary>
        public Vector2Int Size => _size;

        /// <summary>True when the cell is a playable slot.</summary>
        public bool IsCellActive(int x, int y) => IsActive(x, y);

        // Highlight overlay rendered as a child SpriteRenderer on its own layer.
        SpriteRenderer _highlightSr;
        HashSet<Vector2Int> _selectedCells = new HashSet<Vector2Int>();

        // ── Pointer tracking ──────────────────────────────────────────────────

        Vector2Int _hoverCell;                               // cell under pointer
        bool _hoverActive;                             // pointer over an active cell
        float _lastClickTime = float.NegativeInfinity; // Time.unscaledTime of last press
        Vector2Int _lastClickCell;                           // cell of last press

        // ─────────────────────────────────────────────────────────────────────
        // Public API — board dimensions
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Total board width in pixels (columns × slotSize).
        /// Returns 0 if no board has been set.
        /// </summary>
        public int BoardWidthPx => _size.x > 0 ? _size.x * slotSize : 0;

        /// <summary>
        /// Total board height in pixels (rows × slotSize).
        /// Returns 0 if no board has been set.
        /// </summary>
        public int BoardHeightPx => _size.y > 0 ? _size.y * slotSize : 0;

        /// <summary>
        /// Logs the board dimensions to the Unity console, e.g. "Board: 640 × 480 px".
        /// </summary>
        public void LogBoardDimensions() =>
            Debug.Log($"Board: {BoardWidthPx} × {BoardHeightPx} px  ({_size.x} × {_size.y} slots @ {slotSize} px/slot)");

        // ─────────────────────────────────────────────────────────────────────
        // Unity lifecycle
        // ─────────────────────────────────────────────────────────────────────

        void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            if (_sr != null) _sr.sortingOrder = BoardLayers.Board;
        }

        void OnEnable()
        {
            _hoverActive = false;
        }

        void OnDisable()
        {
            ClearHover();
        }

        void Update()
        {

            if (!enableCellSelect || _active == null || _size.x <= 0)
            {
                ClearHover();
                return;
            }

            if (Input.touchCount > 0)
            {
                var touch = Input.GetTouch(0);

                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                    ClearHover();
                else
                    PointerUpdate(touch.position, touch.phase == TouchPhase.Began);
            }
            else if (SystemInfo.deviceType != DeviceType.Handheld)
            {
                PointerUpdate(Input.mousePosition, Input.GetMouseButtonDown(0));
            }
            else
            {
                ClearHover();
            }
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            if (_active != null && _size.x > 0 && _size.y > 0) Rebuild();
        }
#endif

        // ─────────────────────────────────────────────────────────────────────
        // Public API — board setup
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Rebuilds the board sprite and fires <see cref="onResized"/>.
        /// Returns the Sprite for optional assignment to a SpriteMask.
        /// </summary>
        public Sprite SetBoard(Vector2Int size, bool[,] activeSlots)
        {
            _size = size;
            _active = activeSlots;
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();

            if (activeSlots == null || size.x <= 0 || size.y <= 0)
            {
                _sr.sprite = null;
                onResized.Invoke();
                return null;
            }
            var sprite = Rebuild();
            onResized.Invoke();
            return sprite;
        }

        // ─────────────────────────────────────────────────────────────────────
        // Public API — cell highlight selection
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>Marks <paramref name="cell"/> as selected and refreshes the highlight overlay.</summary>
        public void SelectCell(Vector2Int cell)
        {
            if (!IsActive(cell.x, cell.y)) return;
            _selectedCells.Add(cell);
        }

        /// <summary>Removes <paramref name="cell"/> from the selection and refreshes the overlay.</summary>
        public void DeselectCell(Vector2Int cell)
        {
            _selectedCells.Remove(cell);
        }

        /// <summary>Toggles selection of <paramref name="cell"/>.</summary>
        public void ToggleCell(Vector2Int cell)
        {
            if (_selectedCells.Contains(cell)) DeselectCell(cell);
            else SelectCell(cell);
        }

        /// <summary>Clears the entire selection.</summary>
        public void ClearSelection()
        {
            _selectedCells.Clear();
        }

        /// <summary>Returns true when <paramref name="cell"/> is currently selected.</summary>
        public bool IsCellSelected(Vector2Int cell) => _selectedCells.Contains(cell);

        /// <summary>Read-only view of the currently selected cells.</summary>
        public IReadOnlyCollection<Vector2Int> SelectedCells => _selectedCells;

        // ─────────────────────────────────────────────────────────────────────
        // Public API — camera fit
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Sets <paramref name="cam"/>'s orthographic size so the board width
        /// fills the view with <paramref name="paddingPx"/> canvas-pixel margins.
        /// </summary>
        public void FitCameraToWidth(Camera cam, float paddingPx = 0f,
                                     Canvas referenceCanvas = null)
        {
            if (cam == null || !cam.orthographic || _size.x <= 0) return;
            float cW = CanvasWidth(referenceCanvas);
            float divisor = 2f * cam.aspect * (1f - 2f * paddingPx / cW);
            if (divisor <= 0f) return;
            cam.orthographicSize = _size.x / divisor;
        }

        /// <summary>
        /// Sets <paramref name="cam"/>'s orthographic size so the board height
        /// fills the view with <paramref name="paddingPx"/> canvas-pixel margins.
        /// </summary>
        public void FitCameraToHeight(Camera cam, float paddingPx = 0f,
                                      Canvas referenceCanvas = null)
        {
            if (cam == null || !cam.orthographic || _size.y <= 0) return;
            float cH = CanvasHeight(referenceCanvas);
            float divisor = 2f * (1f - 2f * paddingPx / cH);
            if (divisor <= 0f) return;
            cam.orthographicSize = _size.y / divisor;
        }

        // ─────────────────────────────────────────────────────────────────────
        // Public API — RectTransform fit
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Uniformly scales and centres this GameObject to fill <paramref name="rt"/>,
        /// leaving <paramref name="paddingPx"/> canvas-pixel margins on each side.
        /// Fires <see cref="onResized"/> afterwards.
        /// </summary>
        public void FitToRectTransform(RectTransform rt, float paddingPx = 0f)
        {
            if (rt == null || _size.x <= 0 || _size.y <= 0) return;

            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);

            float rtWorldW = (corners[3] - corners[0]).magnitude;
            float rtWorldH = (corners[1] - corners[0]).magnitude;
            float pxToWorld = rt.rect.width > 0f ? rtWorldW / rt.rect.width : 1f;
            float pad = paddingPx * pxToWorld;

            float scale = Mathf.Min(
                Mathf.Max(0f, rtWorldW - pad * 2f) / _size.x,
                Mathf.Max(0f, rtWorldH - pad * 2f) / _size.y);

            transform.localScale = Vector3.one * scale;

            Vector3 rtCenter = (corners[0] + corners[2]) * 0.5f;
            transform.position = new Vector3(rtCenter.x, rtCenter.y, transform.position.z);

            onResized.Invoke();
        }

        // ─────────────────────────────────────────────────────────────────────
        // Public API — cell world positions
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>World-space centre of cell (x, y).</summary>
        public Vector3 CellToWorld(int x, int y) =>
            transform.TransformPoint(new Vector3(
                x + 0.5f - _size.x * 0.5f,
                y + 0.5f - _size.y * 0.5f,
                0f));

        /// <inheritdoc cref="CellToWorld(int,int)"/>
        public Vector3 CellToWorld(Vector2Int cell) => CellToWorld(cell.x, cell.y);

        /// <summary>
        /// Grid cell that contains <paramref name="worldPos"/>.
        /// Does not verify the cell is active.
        /// </summary>
        public Vector2Int WorldToCell(Vector3 worldPos)
        {
            var local = transform.InverseTransformPoint(worldPos);
            return new Vector2Int(
                Mathf.FloorToInt(local.x + _size.x * 0.5f),
                Mathf.FloorToInt(local.y + _size.y * 0.5f));
        }

        /// <summary>
        /// Converts a world position to a grid cell.
        /// Returns <c>true</c> only when the cell is within bounds and active.
        /// </summary>
        public bool TryWorldToCell(Vector3 worldPos, out Vector2Int cell)
        {
            cell = WorldToCell(worldPos);
            return IsActive(cell.x, cell.y);
        }

        /// <summary>World-space centres of every active cell.</summary>
        public Vector3[] GetActiveCellCenters()
        {
            var list = new List<Vector3>(_size.x * _size.y);
            for (int y = 0; y < _size.y; y++)
                for (int x = 0; x < _size.x; x++)
                    if (IsActive(x, y)) list.Add(CellToWorld(x, y));
            return list.ToArray();
        }

        /// <summary>
        /// World-space centres of every cell (active and inactive) in
        /// row-major order (x varies fastest).  Length = size.x × size.y.
        /// </summary>
        public Vector3[] GetAllCellCenters()
        {
            var arr = new Vector3[_size.x * _size.y];
            for (int y = 0; y < _size.y; y++)
                for (int x = 0; x < _size.x; x++)
                    arr[y * _size.x + x] = CellToWorld(x, y);
            return arr;
        }

        // ─────────────────────────────────────────────────────────────────────
        // Public API — sprite cell fitting
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Uniformly scales <paramref name="sr"/> to fit inside one cell,
        /// then moves it to the cell's world-space centre.
        /// </summary>
        public void FitSpriteToCell(SpriteRenderer sr, Vector2Int cell,
                                    float paddingWorld = 0f)
        {
            if (sr == null || sr.sprite == null) return;
            float cellWorld = transform.lossyScale.x;
            float available = Mathf.Max(0f, cellWorld - paddingWorld * 2f);
            Bounds b = sr.sprite.bounds;
            float maxDim = Mathf.Max(b.size.x, b.size.y);
            if (maxDim < 0.0001f) return;
            float s = available / maxDim;
            sr.transform.localScale = new Vector3(s, s, sr.transform.localScale.z);
            sr.transform.position = CellToWorld(cell);
        }


        /// <summary>
        /// Uniformly scales <paramref name="target"/> so that the combined
        /// axis-aligned bounds of every <see cref="SpriteRenderer"/> on it
        /// and all of its children (including inactive ones) fit inside one
        /// board cell, leaving <paramref name="paddingPx"/> board-pixels of
        /// margin on every side.
        ///
        /// <para>Only the scale is changed; position is left untouched.
        /// Combine with <see cref="CellToWorld"/> to also centre the object.</para>
        ///
        /// <para><paramref name="paddingPx"/> is expressed in the same pixel
        /// space as <see cref="slotSize"/> (e.g. 8 means 8 px on every side
        /// when <c>slotSize</c> is 80).</para>
        /// </summary>
        /// <param name="target">Root transform to scale.</param>
        /// <param name="paddingPx">Margin on each side in board pixels (default 0).</param>
        public void ResizeToCell(Transform target, float paddingPx = 0f)
        {
            if (target == null || _size.x <= 0) return;

            var renderers = target.GetComponentsInChildren<SpriteRenderer>(true);
            if (renderers.Length == 0) return;

            // ── Step 1 : measure natural combined bounds ───────────────────────
            // Temporarily drive localScale to (1, 1, 1) so that sr.bounds (world
            // space) reflects the geometry at unit scale relative to this target.
            // Any parent-space scale cancels out when we back-solve for `s` below.
            Vector3 savedScale = target.localScale;
            target.localScale = Vector3.one;

            Bounds combined = default;
            bool hasSprite = false;

            foreach (var sr in renderers)
            {
                if (sr.sprite == null) continue;

                if (!hasSprite) { combined = sr.bounds; hasSprite = true; }
                else combined.Encapsulate(sr.bounds);
            }

            // Restore before any early-out so the object is never left at (1,1,1).
            target.localScale = savedScale;

            if (!hasSprite) return;

            float naturalMax = Mathf.Max(combined.size.x, combined.size.y);
            if (naturalMax < 1e-5f) return;

            // ── Step 2 : compute target scale ─────────────────────────────────
            // 1 slot  = 1 local unit on the board.
            // lossyScale.x converts local → world (uniform board assumed).
            float cellWorld = transform.lossyScale.x;
            float paddingWorld = paddingPx / slotSize * cellWorld;   // px → world
            float available = Mathf.Max(0f, cellWorld - paddingWorld * 2f);

            float s = available / naturalMax;

            // Preserve z-scale; only touch x/y.
            target.localScale = new Vector3(s, s, savedScale.z);
        }

        // ─────────────────────────────────────────────────────────────────────
        // Input — internal
        // ─────────────────────────────────────────────────────────────────────

        Camera GetInputCamera() =>
            inputCamera != null ? inputCamera : Camera.main;

        void PointerUpdate(Vector2 screenPos, bool pressed)
        {
            var cam = GetInputCamera();
            if (cam == null) return;

            Vector3 world = cam.ScreenToWorldPoint(
                new Vector3(screenPos.x, screenPos.y, cam.nearClipPlane));

            Vector2Int cell = WorldToCell(world);
            bool active = IsActive(cell.x, cell.y);

            bool changed = active != _hoverActive
                        || (active && cell != _hoverCell);

            if (changed)
            {
                if (_hoverActive)
                    onCellExit.Invoke(_hoverCell);

                if (active)
                {
                    onCellEnter.Invoke(cell);

                    if (_hoverActive && _hoverCell != cell)
                        onCellMove.Invoke(cell);
                }

                _hoverActive = active;
                _hoverCell = cell;
            }

            if (active)
                onCellHover.Invoke(cell);

            if (!pressed || !active) return;

            float now = Time.unscaledTime;

            onCellClick.Invoke(cell);

            if (cell == _lastClickCell && now - _lastClickTime <= doubleClickInterval)
            {
                onCellDoubleClick.Invoke(cell);
                _lastClickTime = float.NegativeInfinity;
            }
            else
            {
                _lastClickTime = now;
                _lastClickCell = cell;
            }
        }

        void ClearHover()
        {
            if (!_hoverActive) return;
            onCellExit.Invoke(_hoverCell);
            _hoverActive = false;
        }

        // ─────────────────────────────────────────────────────────────────────
        // Canvas helpers — internal
        // ─────────────────────────────────────────────────────────────────────

        static float CanvasWidth(Canvas c)
        {
            if (c != null)
            {
                var rt = c.GetComponent<RectTransform>();
                if (rt != null && rt.rect.width > 0f) return rt.rect.width;
            }
            return Screen.width;
        }

        static float CanvasHeight(Canvas c)
        {
            if (c != null)
            {
                var rt = c.GetComponent<RectTransform>();
                if (rt != null && rt.rect.height > 0f) return rt.rect.height;
            }
            return Screen.height;
        }

        // ─────────────────────────────────────────────────────────────────────
        // Texture generation — internal
        // ─────────────────────────────────────────────────────────────────────

        Sprite Rebuild()
        {
            int tw = _size.x * slotSize;
            int th = _size.y * slotSize;
            float r = Mathf.Min(cornerRadiusRatio * slotSize, slotSize * .5f);
            float ow = outlineWidth;

            var px = new Color[tw * th];

            // ── Pass 1 : Outside outline ──────────────────────────────────────
            if (showOutline && ow > 0 && outlineMode == OutlineMode.Outside)
            {
                for (int x = 0; x < _size.x; x++)
                    for (int y = 0; y < _size.y; y++)
                    {
                        if (!IsActive(x, y)) continue;
                        CornerFlags(x, y, out bool bl, out bool br, out bool tl, out bool tr);
                        float cx = (x + .5f) * slotSize;
                        float cy = (y + .5f) * slotSize;
                        float hwO = slotSize * .5f + ow;
                        float rO = r + ow;

                        int aMin = Mathf.Max(0, Mathf.FloorToInt(cx - hwO));
                        int aMax = Mathf.Min(tw, Mathf.CeilToInt(cx + hwO));
                        int bMin = Mathf.Max(0, Mathf.FloorToInt(cy - hwO));
                        int bMax = Mathf.Min(th, Mathf.CeilToInt(cy + hwO));

                        for (int a = aMin; a < aMax; a++)
                            for (int b = bMin; b < bMax; b++)
                                if (Inside(a + .5f, b + .5f, cx, cy, hwO, rO, bl, br, tl, tr))
                                    px[b * tw + a] = outlineColor;
                    }

                // ── Concave corner arcs for holes (outside mode) ──────────────
                //
                // When two active slots share a diagonal hole-corner, the outline
                // bleeds into the hole.  ClearCornerArc punches out the bleed.
                // We also want the active-side convex fill to curve into the hole,
                // so after clearing we draw a small filled concave quarter-circle
                // using the slot fill colour of the adjacent active cell.

                float rc = Mathf.Min(r, ow);
                for (int hx = 0; hx < _size.x; hx++)
                    for (int hy = 0; hy < _size.y; hy++)
                    {
                        if (IsActive(hx, hy)) continue;
                        if (IsActive(hx - 1, hy) && IsActive(hx, hy - 1))
                            ClearCornerArc(px, tw, th, hx * slotSize + ow, hy * slotSize + ow, rc, -1, -1);
                        if (IsActive(hx + 1, hy) && IsActive(hx, hy - 1))
                            ClearCornerArc(px, tw, th, (hx + 1) * slotSize - ow, hy * slotSize + ow, rc, +1, -1);
                        if (IsActive(hx - 1, hy) && IsActive(hx, hy + 1))
                            ClearCornerArc(px, tw, th, hx * slotSize + ow, (hy + 1) * slotSize - ow, rc, -1, +1);
                        if (IsActive(hx + 1, hy) && IsActive(hx, hy + 1))
                            ClearCornerArc(px, tw, th, (hx + 1) * slotSize - ow, (hy + 1) * slotSize - ow, rc, +1, +1);
                    }
            }

            // ── Pass 2 : Fill ─────────────────────────────────────────────────
            for (int x = 0; x < _size.x; x++)
                for (int y = 0; y < _size.y; y++)
                {
                    if (!IsActive(x, y)) continue;
                    CornerFlags(x, y, out bool bl, out bool br, out bool tl, out bool tr);
                    Color col = ((x + y) & 1) == 0 ? slotColorA : slotColorB;
                    float cx = (x + .5f) * slotSize;
                    float cy = (y + .5f) * slotSize;
                    float hw = slotSize * .5f;

                    for (int a = x * slotSize; a < (x + 1) * slotSize; a++)
                        for (int b = y * slotSize; b < (y + 1) * slotSize; b++)
                            if (Inside(a + .5f, b + .5f, cx, cy, hw, r, bl, br, tl, tr))
                                px[b * tw + a] = col;
                }

            // ── Pass 2b : Rounded hole corners ─────────────────────────────────
            //
            // A hole corner where both orthogonal neighbours are active is a concave
            // corner of the board. It gets a fillet: the part of an r x r square in the
            // hole's corner that lies outside the circle of radius r centred r inside
            // the hole, painted with the neighbours' colours, so the hole reads as a
            // rounded rectangle. (Each corner is judged from the hole cell that owns it,
            // so the inside of a 2x2 or larger hole stays empty.)

            if (r > 0f)
            {
                for (int hx = 0; hx < _size.x; hx++)
                    for (int hy = 0; hy < _size.y; hy++)
                    {
                        if (IsActive(hx, hy)) continue;

                        bool al = IsActive(hx - 1, hy);
                        bool ar = IsActive(hx + 1, hy);
                        bool ad = IsActive(hx, hy - 1);
                        bool au = IsActive(hx, hy + 1);

                        if (al && ad)
                            PaintHoleFillet(px, tw, th, hx * slotSize, hy * slotSize, +1, +1, r,
                                            SlotColor(hx - 1, hy), SlotColor(hx, hy - 1));
                        if (ar && ad)
                            PaintHoleFillet(px, tw, th, (hx + 1) * slotSize, hy * slotSize, -1, +1, r,
                                            SlotColor(hx + 1, hy), SlotColor(hx, hy - 1));
                        if (al && au)
                            PaintHoleFillet(px, tw, th, hx * slotSize, (hy + 1) * slotSize, +1, -1, r,
                                            SlotColor(hx - 1, hy), SlotColor(hx, hy + 1));
                        if (ar && au)
                            PaintHoleFillet(px, tw, th, (hx + 1) * slotSize, (hy + 1) * slotSize, -1, -1, r,
                                            SlotColor(hx + 1, hy), SlotColor(hx, hy + 1));
                    }
            }

            // ── Pass 3 : Inside outline ───────────────────────────────────────
            if (showOutline && ow > 0 && outlineMode == OutlineMode.Inside)
            {
                for (int x = 0; x < _size.x; x++)
                    for (int y = 0; y < _size.y; y++)
                    {
                        if (!IsActive(x, y)) continue;
                        CornerFlags(x, y, out bool bl, out bool br, out bool tl, out bool tr);
                        bool el = !IsActive(x - 1, y), er = !IsActive(x + 1, y);
                        bool ed = !IsActive(x, y - 1), eu = !IsActive(x, y + 1);
                        if (!el && !er && !ed && !eu) continue;

                        float cx = (x + .5f) * slotSize;
                        float cy = (y + .5f) * slotSize;
                        float hw = slotSize * .5f;
                        float L = x * slotSize, R = (x + 1) * slotSize;
                        float B = y * slotSize, Top = (y + 1) * slotSize;

                        for (int a = x * slotSize; a < (x + 1) * slotSize; a++)
                            for (int b = y * slotSize; b < (y + 1) * slotSize; b++)
                            {
                                float p = a + .5f, q = b + .5f;
                                if (!Inside(p, q, cx, cy, hw, r, bl, br, tl, tr)) continue;
                                if ((el && p - L < ow) || (er && R - p < ow) ||
                                    (ed && q - B < ow) || (eu && Top - q < ow))
                                    px[b * tw + a] = outlineColor;
                            }
                    }
            }

            // ── Pass 4 : Grid lines ───────────────────────────────────────────
            if (showGrid && gridWidth > 0)
            {
                int gHalf = gridWidth / 2;
                for (int x = 1; x < _size.x; x++)
                    for (int y = 0; y < _size.y; y++)
                    {
                        if (!IsActive(x - 1, y) || !IsActive(x, y)) continue;
                        int gx = x * slotSize;
                        for (int a = gx - gHalf; a < gx - gHalf + gridWidth; a++)
                            for (int b = y * slotSize; b < (y + 1) * slotSize; b++)
                                if ((uint)a < (uint)tw) px[b * tw + a] = Blend(px[b * tw + a], gridColor);
                    }
                for (int x = 0; x < _size.x; x++)
                    for (int y = 1; y < _size.y; y++)
                    {
                        if (!IsActive(x, y - 1) || !IsActive(x, y)) continue;
                        int gy = y * slotSize;
                        for (int a = x * slotSize; a < (x + 1) * slotSize; a++)
                            for (int b = gy - gHalf; b < gy - gHalf + gridWidth; b++)
                                if ((uint)b < (uint)th) px[b * tw + a] = Blend(px[b * tw + a], gridColor);
                    }
            }

            // ── Upload ────────────────────────────────────────────────────────
            // every level used to leak the previous board's texture and sprite
            if (_sprite != null) { if (_sr.sprite == _sprite) _sr.sprite = null; Destroy(_sprite); }
            if (_texture != null) Destroy(_texture);
            var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixels(px);
            tex.Apply(false, true);   // the CPU copy is not needed after upload
            var sprite = Sprite.Create(tex, new Rect(0, 0, tw, th), new Vector2(.5f, .5f), slotSize);
            _texture = tex;
            _sprite = sprite;
            _sr.sprite = sprite;
            return sprite;
        }

        // ─────────────────────────────────────────────────────────────────────
        // Pixel helpers — static / internal
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Returns the checkerboard fill colour for slot (x, y) without bounds-checking.
        /// Used when sampling colour from an adjacent active cell.
        /// </summary>
        Color SlotColor(int x, int y) => ((x + y) & 1) == 0 ? slotColorA : slotColorB;

        /// <summary>
        /// Rounds a hole's corner at (<paramref name="cx"/>, <paramref name="cy"/>).
        /// <paramref name="dx"/> / <paramref name="dy"/> point from that corner into the hole.
        /// Pixels of the r x r corner square that lie outside the circle of radius
        /// <paramref name="r"/> centred r inside the hole are filled with the two neighbouring
        /// slot colours; with the outside outline on, the arc itself is outlined.
        /// </summary>
        void PaintHoleFillet(Color[] px, int tw, int th, float cx, float cy, int dx, int dy, float r,
                             Color colorH, Color colorV)
        {
            if (r <= 0f) return;
            Color fill = (colorH + colorV) * 0.5f;
            float ocx = cx + dx * r, ocy = cy + dy * r;          // centre of the rounding circle
            bool outline = showOutline && outlineWidth > 0 && outlineMode == OutlineMode.Outside;
            float ri = outline ? Mathf.Max(0f, r - outlineWidth) : r;
            int aMin = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(cx, ocx)));
            int aMax = Mathf.Min(tw, Mathf.CeilToInt(Mathf.Max(cx, ocx)));
            int bMin = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(cy, ocy)));
            int bMax = Mathf.Min(th, Mathf.CeilToInt(Mathf.Max(cy, ocy)));
            for (int a = aMin; a < aMax; a++)
                for (int b = bMin; b < bMax; b++)
                {
                    float ddx = a + .5f - ocx, ddy = b + .5f - ocy;
                    float d2 = ddx * ddx + ddy * ddy;
                    if (d2 > r * r) px[b * tw + a] = fill;
                    else if (outline && d2 >= ri * ri) px[b * tw + a] = outlineColor;
                }
        }

        void ClearCornerArc(Color[] px, int tw, int th,
                            float acx, float acy, float rc, int dx, int dy)
        {
            if (rc <= 0f) return;
            int aMin = Mathf.Max(0, dx < 0 ? Mathf.FloorToInt(acx - rc) : Mathf.FloorToInt(acx));
            int aMax = Mathf.Min(tw, dx < 0 ? Mathf.CeilToInt(acx) : Mathf.CeilToInt(acx + rc));
            int bMin = Mathf.Max(0, dy < 0 ? Mathf.FloorToInt(acy - rc) : Mathf.FloorToInt(acy));
            int bMax = Mathf.Min(th, dy < 0 ? Mathf.CeilToInt(acy) : Mathf.CeilToInt(acy + rc));
            for (int a = aMin; a < aMax; a++)
                for (int b = bMin; b < bMax; b++)
                {
                    float ddx = a + .5f - acx, ddy = b + .5f - acy;
                    if (ddx * ddx + ddy * ddy < rc * rc) px[b * tw + a] = Color.clear;
                }
        }

        static bool Inside(float px, float py, float cx, float cy, float hw, float r,
                           bool bl, bool br, bool tl, bool tr)
        {
            float dx = px - cx, dy = py - cy;
            float cr;
            if (dx < 0f && dy < 0f) cr = bl ? r : 0f;
            else if (dx >= 0f && dy < 0f) cr = br ? r : 0f;
            else if (dx < 0f && dy >= 0f) cr = tl ? r : 0f;
            else cr = tr ? r : 0f;
            cr = Mathf.Min(cr, hw);
            float ddx = Mathf.Max(Mathf.Abs(dx) - (hw - cr), 0f);
            float ddy = Mathf.Max(Mathf.Abs(dy) - (hw - cr), 0f);
            return ddx * ddx + ddy * ddy <= cr * cr;
        }

        void CornerFlags(int x, int y, out bool bl, out bool br, out bool tl, out bool tr)
        {
            bool left = !IsActive(x - 1, y), right = !IsActive(x + 1, y);
            bool down = !IsActive(x, y - 1), up = !IsActive(x, y + 1);
            bl = left && down; br = right && down;
            tl = left && up; tr = right && up;
        }

        static Color Blend(Color dst, Color src)
        {
            float a = src.a + dst.a * (1f - src.a);
            if (a < 0.0001f) return Color.clear;
            return new Color(
                (src.r * src.a + dst.r * dst.a * (1f - src.a)) / a,
                (src.g * src.a + dst.g * dst.a * (1f - src.a)) / a,
                (src.b * src.a + dst.b * dst.a * (1f - src.a)) / a, a);
        }

        bool IsActive(int x, int y) =>
            _active != null
            && (uint)x < (uint)_size.x
            && (uint)y < (uint)_size.y
            && _active[x, y];

        public void LogEvent(Vector2Int message)
        {
            Debug.Log(message);
        }
    }
}