using System.Collections.Generic;

using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// Draws the cell layer under the fruit: juice stains, flowing stream water (with flow
    /// arrows), gravity arrows on cells that don't fall down, and spawner markers. Built when a
    /// level starts, updated as stains wash out. Added to the <see cref="MatchBoard"/> at runtime.
    /// <para>
    /// Every tile uses a shared material and one of a handful of sprites, so the layer batches
    /// into a few draw calls. The water scrolls in its shader: no per-frame CPU work.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class BoardTilesView : MonoBehaviour
    {
        // fruit icons draw at 3 and ice / chain overlays at 5: water and stains sit under the
        // fruit, direction markers sit at the cell edges above it
        const int WaterOrder = BoardLayers.StreamWater;
        const int StainOrder = BoardLayers.FloorStain;
        const int MarkerOrder = BoardLayers.Markers;

        MatchBoard mb;
        GameData built;
        Transform root;
        readonly Dictionary<Vector2Int, SpriteRenderer> stains = new Dictionary<Vector2Int, SpriteRenderer>();
        Material waterMaterial;
        Material arrowMaterial;
        readonly List<SpriteRenderer> arrows = new List<SpriteRenderer>();

        static readonly int ID_Color = Shader.PropertyToID("_Color");

        void Awake() => mb = GetComponent<MatchBoard>();

        void OnEnable()
        {
            GameEvents.FloorCleaned += OnFloorCleaned;
            GameEvents.BoardRestored += Rebuild;
        }

        void OnDisable()
        {
            GameEvents.FloorCleaned -= OnFloorCleaned;
            GameEvents.BoardRestored -= Rebuild;
        }

        void OnDestroy()
        {
            if (waterMaterial != null) Destroy(waterMaterial);
            if (arrowMaterial != null) Destroy(arrowMaterial);
        }

        void Update()
        {
            var game = mb != null ? mb._info : null;
            if (game == null) return;
            bool live = game.state is GameData.GameState.running or GameData.GameState.paused
                        or GameData.GameState.using_last_moves or GameData.GameState.target_reached
                        or GameData.GameState.target_failed;
            if (live && (!ReferenceEquals(game, built) || root == null)) Rebuild();
            if (!live && root != null && game.state is GameData.GameState.none or GameData.GameState.quit
                && !FruitBlast.UI.Farm.FarmUiRoot.BoardOnScreen) Clear();

            // markers breathe together through one shared material
            if (arrowMaterial != null)
                arrowMaterial.SetColor(ID_Color, new Color(1f, 1f, 1f, 0.5f + 0.18f * Mathf.Sin(Time.time * 2.4f)));
        }

        void Clear()
        {
            if (root != null) Destroy(root.gameObject);
            root = null;
            stains.Clear();
            arrows.Clear();
            built = null;
        }

        /// <summary>Rebuilds every tile from the running level's board.</summary>
        public void Rebuild()
        {
            Clear();
            if (mb == null || mb._info == null || mb.UI.content == null || !TileArt.Available) return;
            var game = mb._info;
            built = game;
            root = new GameObject("Board Tiles").transform;
            root.gameObject.hideFlags = HideFlags.DontSave;
            root.SetParent(mb.UI.content, false);

            var size = game.size;
            float cell = mb.UI.itemDistance;
            var level = TileDirs.FromGravity(game.data.gravity);

            for (int x = 0; x < size.x; x++)
                for (int y = 0; y < size.y; y++)
                {
                    var c = game.boardInfo[x, y];
                    if (c.IsHole) continue;
                    var p = new Vector2Int(x, y);
                    Vector3 pos = mb.GetPosition(p);

                    if (c.Current != TileDir.None)
                    {
                        var w = Tile("water", TileArt.Water, pos, cell, c.Current.Angle(), WaterOrder, WaterMaterial());
                        if (w != null) w.color = new Color(1f, 1f, 1f, 0.95f);
                        // a chevron on the edge the stream crosses, like a conveyor belt
                        Vector3 exit = pos + (Vector3)(Vector2)c.Current.ToVector() * (cell * 0.5f);
                        var a = Tile("flow", TileArt.StreamArrow, exit, cell * 0.3f, c.Current.Angle(), MarkerOrder, ArrowMaterial());
                        if (a != null) arrows.Add(a);
                    }
                    if (c.Floor != FloorKind.None)
                        stains[p] = Tile("stain", TileArt.FloorSprite(c.floorHp == 0 ? 1 : c.floorHp), pos, cell, 0f, StainOrder, null);

                    var g = c.Gravity == TileDir.None ? level : c.Gravity;
                    if (c.Current == TileDir.None && c.type == SlotType.normal && ShowGravity(game, p, g, level))
                    {
                        Vector3 lip = pos + (Vector3)(Vector2)g.ToVector() * (cell * 0.4f);
                        var arrow = Tile("gravity", TileArt.GravityArrow, lip, cell * 0.28f, g.Angle(), MarkerOrder, ArrowMaterial());
                        if (arrow != null) arrows.Add(arrow);
                    }
                    if (c.spawner)
                    {
                        Vector3 edge = pos - (Vector3)(Vector2)g.ToVector() * (cell * 0.36f);
                        Tile("spawner", TileArt.Spawner, edge, cell * 0.42f, g.Angle(), MarkerOrder, null);
                    }
                }
        }

        /// <summary>
        /// Gravity markers only where they tell the player something: cells that fall a different
        /// way from the level, and the entry cells of a level that doesn't fall down.
        /// </summary>
        static bool ShowGravity(GameData game, Vector2Int p, TileDir g, TileDir level)
        {
            if (g != level) return true;
            if (level == TileDir.Down) return false;
            var up = p - g.ToVector();
            var size = game.size;
            if (up.x < 0 || up.y < 0 || up.x >= size.x || up.y >= size.y) return true;
            return game.boardInfo[up.x, up.y].IsHole;
        }

        SpriteRenderer Tile(string name, Sprite sprite, Vector3 localPos, float size, float angle, int order, Material mat)
        {
            if (sprite == null) return null;
            var go = new GameObject(name) { layer = mb.gameObject.layer };
            go.transform.SetParent(root, false);
            go.transform.localPosition = localPos + new Vector3(0f, 0f, 0.01f);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            Vector2 b = sprite.bounds.size;
            float s = size / Mathf.Max(0.0001f, Mathf.Max(b.x, b.y));
            go.transform.localScale = new Vector3(s, s, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            if (mat != null) sr.sharedMaterial = mat;
            sr.sortingOrder = order;
            sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            return sr;
        }

        Material WaterMaterial()
        {
            if (waterMaterial == null)
            {
                var shader = Shader.Find("FruitBlast/Stream Tile");
                if (shader != null) waterMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
            }
            return waterMaterial;
        }

        Material ArrowMaterial()
        {
            if (arrowMaterial == null)
            {
                var shader = Shader.Find("FruitBlast/Stream Tile");
                if (shader != null)
                {
                    arrowMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
                    arrowMaterial.SetFloat("_Speed", 0f);
                }
            }
            return arrowMaterial;
        }

        void OnFloorCleaned(Vector2Int p, int left)
        {
            if (!stains.TryGetValue(p, out var sr) || sr == null) return;
            if (left <= 0)
            {
                Destroy(sr.gameObject);
                stains.Remove(p);
            }
            else
            {
                sr.sprite = TileArt.FloorSprite(left);
            }
        }
    }
}
