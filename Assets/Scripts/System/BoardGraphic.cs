using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// Controls whether the outline is drawn outside (in empty/hole space)
    /// or inside (within each active slot's fill area).
    /// </summary>
    public enum OutlineMode { Outside, Inside }

    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class BoardGraphic : MonoBehaviour
    {
        // ── Inspector ─────────────────────────────────────────────────────────

        [Header("Slots")]
        [Tooltip("Pixels per slot. Also used as Pixels Per Unit → 1 slot = 1 world unit.")]
        public int slotSize = 80;
        public Color slotColorA = Color.white;
        public Color slotColorB = new Color(.86f, .86f, .86f, 1f);

        [Header("Rounded Corners")]
        [Tooltip("Radius as a fraction of slotSize. Only corners where BOTH " +
                 "orthogonal neighbours are inactive get rounded.")]
        [Range(0f, .49f)]
        public float cornerRadiusRatio = 0.12f;

        [Header("Outline")]
        public bool showOutline = true;
        public int outlineWidth = 3;
        public Color outlineColor = new Color(.15f, .15f, .15f, 1f);

        [Tooltip("Outside → outline drawn in empty space beyond the board edge / inside holes.\n" +
                 "Inside  → outline drawn within each active slot on its exposed faces.")]
        public OutlineMode outlineMode = OutlineMode.Outside;

        [Header("Grid")]
        [Tooltip("Separator lines between adjacent active slots only (holes are skipped).")]
        public bool showGrid = false;
        public int gridWidth = 1;
        public Color gridColor = new Color(.38f, .38f, .38f, .28f);

        // ── Private state ─────────────────────────────────────────────────────

        SpriteRenderer _sr;
        bool[,] _active;
        Vector2Int _size;

        // ── Unity ─────────────────────────────────────────────────────────────

        void Awake() => _sr = GetComponent<SpriteRenderer>();

#if UNITY_EDITOR
        void OnValidate()
        {
            if (_active != null && _size.x > 0 && _size.y > 0) Rebuild();
        }
#endif

        // ── Public API ────────────────────────────────────────────────────────

        /// <summary>
        /// Regenerates the board sprite and assigns it to the SpriteRenderer.
        /// Returns the Sprite so callers can also assign it to a SpriteMask.
        /// </summary>
        public Sprite SetBoard(Vector2Int size, bool[,] activeSlots)
        {
            _size = size;
            _active = activeSlots;
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (activeSlots == null || size.x <= 0 || size.y <= 0)
            {
                _sr.sprite = null;
                return null;
            }
            return Rebuild();
        }

        // ── Texture generation ────────────────────────────────────────────────

        Sprite Rebuild()
        {
            int tw = _size.x * slotSize;
            int th = _size.y * slotSize;
            float r = Mathf.Min(cornerRadiusRatio * slotSize, slotSize * .5f);
            float ow = outlineWidth;

            var px = new Color[tw * th];   // all Color.clear by default

            // ── Pass 1 : Outside outline ──────────────────────────────────────
            //
            // For every active slot draw an expanded rounded rect (hw+ow, r+ow)
            // with outlineColor.  Adjacent active-slot fills (pass 2) cover the
            // parts that bleed into neighbours, leaving outlines only where
            // empty space / holes exist.
            //
            // Hole inner corners: the two perpendicular strips meeting at a hole
            // corner create a filled ow×ow square.  We soften this with a small
            // quarter-circle clear centred at the inner corner of that square.
            // The clear radius is clamped to min(r, ow) so it never exceeds the
            // overlap area.
            //
            if (showOutline && ow > 0 && outlineMode == OutlineMode.Outside)
            {
                // Expanded rects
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

                // Hole inner corner rounding
                // For each empty slot, wherever two active neighbours meet at one
                // of its corners, carve a quarter-circle from the ow×ow overlap
                // square so the corner of the hole looks rounded rather than square.
                float rc = Mathf.Min(r, ow);   // clear-circle radius

                for (int hx = 0; hx < _size.x; hx++)
                    for (int hy = 0; hy < _size.y; hy++)
                    {
                        if (IsActive(hx, hy)) continue;

                        // Each corner: the clear centre sits at the inner corner of
                        // the ow×ow overlap square, i.e. ow pixels into the hole from
                        // the shared edge on each axis.
                        if (IsActive(hx - 1, hy) && IsActive(hx, hy - 1))
                            ClearCornerArc(px, tw, th,
                                hx * slotSize + ow, hy * slotSize + ow, rc, -1, -1);

                        if (IsActive(hx + 1, hy) && IsActive(hx, hy - 1))
                            ClearCornerArc(px, tw, th,
                                (hx + 1) * slotSize - ow, hy * slotSize + ow, rc, +1, -1);

                        if (IsActive(hx - 1, hy) && IsActive(hx, hy + 1))
                            ClearCornerArc(px, tw, th,
                                hx * slotSize + ow, (hy + 1) * slotSize - ow, rc, -1, +1);

                        if (IsActive(hx + 1, hy) && IsActive(hx, hy + 1))
                            ClearCornerArc(px, tw, th,
                                (hx + 1) * slotSize - ow, (hy + 1) * slotSize - ow, rc, +1, +1);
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

            // ── Pass 3 : Inside outline ───────────────────────────────────────
            //
            // Drawn ON TOP of the fill, only on exposed faces.
            //
            // The Inside() test clips each strip to the fill shape, so near a
            // rounded outer corner the strip naturally follows the arc — no
            // special corner code required.
            //
            // Holes: adjacent active slots each draw their inside strip on the
            // face pointing into the hole.  The outline is visible as a border
            // *inside* each surrounding slot.  Hole corners are square (no single
            // active slot owns both faces of a hole corner).
            //
            if (showOutline && ow > 0 && outlineMode == OutlineMode.Inside)
            {
                for (int x = 0; x < _size.x; x++)
                    for (int y = 0; y < _size.y; y++)
                    {
                        if (!IsActive(x, y)) continue;
                        CornerFlags(x, y, out bool bl, out bool br, out bool tl, out bool tr);

                        bool el = !IsActive(x - 1, y), er = !IsActive(x + 1, y);
                        bool ed = !IsActive(x, y - 1), eu = !IsActive(x, y + 1);
                        if (!el && !er && !ed && !eu) continue;   // no exposed face → skip

                        float cx = (x + .5f) * slotSize;
                        float cy = (y + .5f) * slotSize;
                        float hw = slotSize * .5f;
                        float L = x * slotSize;    // left boundary (pixels)
                        float R = (x + 1) * slotSize;    // right
                        float Bot = y * slotSize;    // bottom
                        float Top = (y + 1) * slotSize;    // top

                        for (int a = x * slotSize; a < (x + 1) * slotSize; a++)
                            for (int b = y * slotSize; b < (y + 1) * slotSize; b++)
                            {
                                float p = a + .5f, q = b + .5f;
                                if (!Inside(p, q, cx, cy, hw, r, bl, br, tl, tr)) continue;

                                // Within ow pixels of any exposed edge?
                                if ((el && p - L < ow) ||
                                    (er && R - p < ow) ||
                                    (ed && q - Bot < ow) ||
                                    (eu && Top - q < ow))
                                    px[b * tw + a] = outlineColor;
                            }
                    }
            }

            // ── Pass 4 : Grid lines ───────────────────────────────────────────
            //
            // Only drawn between two adjacent ACTIVE slots.
            // Empty slots and holes are skipped automatically by the IsActive
            // checks — no grid line is ever drawn across a hole.
            //
            if (showGrid && gridWidth > 0)
            {
                int gHalf = gridWidth / 2;

                // Vertical separators (between column x-1 and column x)
                for (int x = 1; x < _size.x; x++)
                    for (int y = 0; y < _size.y; y++)
                    {
                        if (!IsActive(x - 1, y) || !IsActive(x, y)) continue;
                        int gx = x * slotSize;
                        for (int a = gx - gHalf; a < gx - gHalf + gridWidth; a++)
                            for (int b = y * slotSize; b < (y + 1) * slotSize; b++)
                                if ((uint)a < (uint)tw) px[b * tw + a] = Blend(px[b * tw + a], gridColor);
                    }

                // Horizontal separators (between row y-1 and row y)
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
            var texture = new Texture2D(tw, th, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Bilinear;
            texture.SetPixels(px);
            texture.Apply();

            var sprite = Sprite.Create(texture,
                new Rect(0f, 0f, tw, th), new Vector2(.5f, .5f), slotSize);
            _sr.sprite = sprite;
            return sprite;
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        /// <summary>
        /// Clears a quarter-circle of radius <paramref name="rc"/> from the pixel
        /// array, centred at (<paramref name="acx"/>, <paramref name="acy"/>).
        ///
        /// <paramref name="dx"/> / <paramref name="dy"/> ∈ {-1, +1} select which
        /// quadrant is cleared (the quadrant that points toward the hole interior).
        ///
        /// Used to soften the square joint where two outside-outline strips overlap
        /// at a hole corner.
        /// </summary>
        void ClearCornerArc(Color[] px, int tw, int th,
                            float acx, float acy, float rc, int dx, int dy)
        {
            if (rc <= 0f) return;

            // Only process pixels in the correct quadrant (toward the overlap square).
            int aMin = Mathf.Max(0, dx < 0 ? Mathf.FloorToInt(acx - rc) : Mathf.FloorToInt(acx));
            int aMax = Mathf.Min(tw, dx < 0 ? Mathf.CeilToInt(acx) : Mathf.CeilToInt(acx + rc));
            int bMin = Mathf.Max(0, dy < 0 ? Mathf.FloorToInt(acy - rc) : Mathf.FloorToInt(acy));
            int bMax = Mathf.Min(th, dy < 0 ? Mathf.CeilToInt(acy) : Mathf.CeilToInt(acy + rc));

            for (int a = aMin; a < aMax; a++)
                for (int b = bMin; b < bMax; b++)
                {
                    float ddx = a + .5f - acx, ddy = b + .5f - acy;
                    if (ddx * ddx + ddy * ddy < rc * rc)
                        px[b * tw + a] = Color.clear;
                }
        }

        /// <summary>
        /// Per-quadrant rounded-rect test (squared-distance SDF, no sqrt).
        /// A corner uses radius <paramref name="r"/> when its flag is true,
        /// radius 0 (square) otherwise.
        /// </summary>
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

        /// <summary>
        /// A corner is rounded only when BOTH orthogonal neighbours are inactive
        /// (true outer corner of the board shape).
        /// </summary>
        void CornerFlags(int x, int y,
                         out bool bl, out bool br, out bool tl, out bool tr)
        {
            bool left = !IsActive(x - 1, y);
            bool right = !IsActive(x + 1, y);
            bool down = !IsActive(x, y - 1);
            bool up = !IsActive(x, y + 1);
            bl = left && down; br = right && down;
            tl = left && up; tr = right && up;
        }

        /// <summary>Alpha-over composite: blend src on top of dst.</summary>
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
    }
}