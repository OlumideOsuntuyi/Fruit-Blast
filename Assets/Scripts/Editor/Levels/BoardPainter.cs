using System.Collections.Generic;

using UnityEditor;

using UnityEngine;

namespace FruitBlast.EditorTools
{
    /// <summary>
    /// Draws boards in editor windows with the game's own art: fruit from the pieces atlas, blockers,
    /// ice, chains, stains, stream water and markers from the tile atlas. Row 0 is drawn at the
    /// bottom, like the game.
    /// </summary>
    public static class BoardPainter
    {
        const string PiecesPath = "Assets/Content/FruitArt/FruitPieces.png";
        static readonly string[] FruitNames = { null, "blueberry", "cucumber", "orange", "grapes", "apple", "pineapple" };
        static Dictionary<string, Sprite> pieces;

        public static readonly Color CellA = new Color(0.24f, 0.15f, 0.38f);
        public static readonly Color CellB = new Color(0.21f, 0.13f, 0.34f);
        public static readonly Color HoleColor = new Color(0.07f, 0.05f, 0.1f);
        public static readonly Color WallColor = new Color(0.16f, 0.14f, 0.18f);

        /// <summary>Fruit sprite for item id 1..6 (blueberry, cucumber, orange, grapes, apple, pineapple).</summary>
        public static Sprite Fruit(int id, string variant = "normal")
        {
            if (pieces == null)
            {
                pieces = new Dictionary<string, Sprite>();
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(PiecesPath))
                    if (o is Sprite s) pieces[s.name] = s;
            }
            if (id < 1 || id >= FruitNames.Length) return null;
            return pieces.TryGetValue($"{FruitNames[id]}_{variant}", out var sp) ? sp : null;
        }

        public static string FruitName(int id) => id >= 1 && id < FruitNames.Length ? FruitNames[id] : "random";

        /// <summary>Draws a sprite into a rect, optionally rotated (degrees counter-clockwise, like <see cref="TileDirs.Angle"/>).</summary>
        public static void DrawSprite(Rect r, Sprite s, float angle = 0f, Color? tint = null)
        {
            if (s == null || s.texture == null) return;
            var t = s.texture;
            var tr = s.textureRect;
            var uv = new Rect(tr.x / t.width, tr.y / t.height, tr.width / t.width, tr.height / t.height);
            var old = GUI.color;
            if (tint.HasValue) GUI.color = old * tint.Value;
            if (Mathf.Abs(angle) > 0.01f)
            {
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(-angle, r.center);
                GUI.DrawTextureWithTexCoords(r, t, uv, true);
                GUI.matrix = m;
            }
            else GUI.DrawTextureWithTexCoords(r, t, uv, true);
            GUI.color = old;
        }

        public static Rect CellRect(Rect area, int w, int h, int x, int y)
        {
            float cw = area.width / w, ch = area.height / h;
            return new Rect(area.x + x * cw, area.y + (h - 1 - y) * ch, cw, ch);
        }

        static Rect Shrink(Rect r, float f) =>
            new Rect(r.x + r.width * (1 - f) * 0.5f, r.y + r.height * (1 - f) * 0.5f, r.width * f, r.height * f);

        /// <summary>Draws a whole board. <paramref name="levelGravity"/> decides which gravity marks are worth showing.</summary>
        public static void DrawBoard(Rect area, BoardInfo b, TileDir levelGravity, bool markers = true)
        {
            if (b == null || b.rows == null || b.rows.Count == 0) return;
            int w = b.x, h = b.y;
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                    DrawCell(CellRect(area, w, h, x, y), b[x, y], x, y, levelGravity, markers);
        }

        public static void DrawCell(Rect r, BoardInfo.Row.Column c, int x, int y, TileDir levelGravity, bool markers)
        {
            if (c.type == SlotType.empty)
            {
                EditorGUI.DrawRect(r, HoleColor);
                return;
            }
            if (c.type == SlotType.permanent)
            {
                EditorGUI.DrawRect(r, WallColor);
                return;
            }
            EditorGUI.DrawRect(r, (x + y) % 2 == 0 ? CellA : CellB);

            if (c.Current != TileDir.None)
                DrawSprite(r, TileArt.Water, c.Current.Angle(), new Color(1f, 1f, 1f, 0.9f));
            if (c.Floor != FloorKind.None)
                DrawSprite(r, TileArt.FloorSprite(c.floorHp == 0 ? 1 : c.floorHp));

            if (c.type == SlotType.twoBreak)
            {
                var k = c.Obstacle;
                DrawSprite(Shrink(r, 0.96f), TileArt.ObstacleSprite(k, ObstacleRules.ClampHp(k, c.obstacleHp)));
            }
            else if (c.piece > 0)
                DrawSprite(Shrink(r, 0.92f), Fruit(c.piece));
            else
            {
                // a random fruit: a soft dot keeps the board readable
                var d = Shrink(r, 0.18f);
                EditorGUI.DrawRect(d, new Color(1f, 1f, 1f, 0.12f));
            }

            if (c.Overlay != OverlayKind.None && c.type == SlotType.normal)
            {
                int max = ObstacleRules.MaxOverlayHp(c.Overlay);
                DrawSprite(r, TileArt.OverlaySprite(c.Overlay, c.overlayHp == 0 ? max : c.overlayHp));
            }

            if (!markers) return;
            var g = c.Gravity;
            if (c.Current != TileDir.None)
            {
                var v = (Vector2)c.Current.ToVector();
                var m = new Rect(r.center.x - r.width * 0.16f + v.x * r.width * 0.36f, r.center.y - r.height * 0.16f - v.y * r.height * 0.36f,
                                 r.width * 0.32f, r.height * 0.32f);
                DrawSprite(m, TileArt.StreamArrow, c.Current.Angle());
            }
            else if (g != TileDir.None || levelGravity != TileDir.Down)
            {
                var gd = g == TileDir.None ? levelGravity : g;
                var v = (Vector2)gd.ToVector();
                var m = new Rect(r.center.x - r.width * 0.14f + v.x * r.width * 0.36f, r.center.y - r.height * 0.14f - v.y * r.height * 0.36f,
                                 r.width * 0.28f, r.height * 0.28f);
                DrawSprite(m, TileArt.GravityArrow, gd.Angle(), g == TileDir.None ? new Color(1, 1, 1, 0.45f) : Color.white);
            }
            if (c.spawner)
            {
                var gd = g == TileDir.None ? levelGravity : g;
                var v = (Vector2)gd.ToVector();
                var m = new Rect(r.center.x - r.width * 0.2f - v.x * r.width * 0.3f, r.center.y - r.height * 0.2f + v.y * r.height * 0.3f,
                                 r.width * 0.4f, r.height * 0.4f);
                DrawSprite(m, TileArt.Spawner, gd.Angle());
            }
        }
    }
}
