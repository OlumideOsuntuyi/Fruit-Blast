// Sandbox-only: the shot list. Each shot is one clip (video + voice log) plus clean stills.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using FruitBlast;
using FruitBlast.UI.Farm;

using UnityEngine;

public partial class TrailerRig
{
    readonly List<(string name, Func<IEnumerator> body)> shots = new List<(string, Func<IEnumerator>)>();

    IEnumerator Run()
    {
        yield return Wait(4f);   // boot, cloud loader, map
        Log($"cam={cam?.name} colorSpace={QualitySettings.activeColorSpace} tier={FruitBlast.Quality.FarmQuality.Tier} unscaledDt={Time.unscaledDeltaTime:0.0000} dt={Time.deltaTime:0.0000}");
        if (Mode == "explore") { yield return Explore(); yield break; }

        UnlockTo(60, 60);
        Define();
        var only = new HashSet<string>((Only ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()));
        foreach (var (name, body) in shots)
        {
            if (only.Count > 0 && !only.Any(o => name.StartsWith(o))) continue;
            Log("=== shot " + name);
            ResetStats();
            yield return Guard(body());
            if (recording != null) EndClip();
            cursorAlphaTarget = 0f;
            yield return Wait(0.3f);
        }
    }

    void Define()
    {
        // irregular boards throughout: blob, donut, diamond, islands, plus, slits, heart, zigzag, steps...
        shots.Add(("S01_map_to_level", S01_MapToLevel));                                                   // 61 blob, river
        shots.Add(("S02_first_matches", () => PlayShot(60, "S02_first_matches", 5)));
        shots.Add(("S03_stitched", () => SpecialShot(27, "S03_stitched", Want.Line)));                     // donut
        shots.Add(("S04_jam_jar", () => SpecialShot(54, "S04_jam_jar", Want.Jar)));                        // diamond, score
        shots.Add(("S05_bee", () => SpecialShot(41, "S05_bee", Want.Bee)));                                // donut, ice goals
        shots.Add(("S06_basket", () => SpecialShot(17, "S06_basket", Want.Basket)));                       // donut, stains
        shots.Add(("S07_combo_line_jar", () => ComboShot(34, "S07_combo_line_jar", MatchItem.Phase.horizontalStriped, MatchItem.Phase.bomb)));        // plus
        shots.Add(("S08_combo_line_line", () => ComboShot(48, "S08_combo_line_line", MatchItem.Phase.horizontalStriped, MatchItem.Phase.verticalStriped))); // donut
        shots.Add(("S09_basket_basket", () => ComboShot(56, "S09_basket_basket", MatchItem.Phase.colorbomb, MatchItem.Phase.colorbomb)));       // slits, stains
        shots.Add(("S10_cascades", S10_Cascades));                                                         // plus / heart / corners
        shots.Add(("S11_liquid", () => PlayShot(95, "S11_liquid", 7, wFire: 10f)));                         // donut
        shots.Add(("S12_obstacles", () => ObstacleShot(74, "S12_obstacles")));                             // zigzag: jam, crates, twine
        shots.Add(("S13_ice", () => ObstacleShot(135, "S13_ice")));                                        // heart: ice, honey
        shots.Add(("S14_conveyor", () => PlayShot(79, "S14_conveyor", 4)));                                // donut conveyor
        shots.Add(("S15_river", () => PlayShot(77, "S15_river", 4)));                                      // islands river
        shots.Add(("S16_gravity", () => PlayShot(106, "S16_gravity", 4)));                                 // islands, rising
        shots.Add(("S17_freedom", () => PlayShot(123, "S17_freedom", 5, wFire: 10f)));                     // slits
        shots.Add(("S18_world_meadow", () => WorldShot(13, "S18_world_meadow")));                          // diamond
        shots.Add(("S18_world_beach", () => WorldShot(105, "S18_world_beach")));                               // heart, fountain
        shots.Add(("S18_world_orchard", () => WorldShot(122, "S18_world_orchard")));                       // steps
        shots.Add(("S18_world_pier", () => WorldShot(73, "S18_world_pier")));                              // heart
        shots.Add(("S19_no_moves", S19_NoMoves));
        shots.Add(("S20_win_frenzy_results", S20_Win));
        shots.Add(("S21_friends", S21_Friends));
        shots.Add(("S22_shop", S22_Shop));
        shots.Add(("S23_area_complete", S23_AreaComplete));
    }

    // ── Shot bodies ────────────────────────────────────────────────────────────

    IEnumerator S01_MapToLevel()
    {
        if (Root.Current == FarmUiRoot.Mode.Game) Root.QuitToMap();
        Root.ShowMap(false);
        yield return Wait(2.5f);
        yield return CleanStill("S01_map");
        var node = FindNode(60);
        BeginClip("S01_map_to_level");
        yield return ShowCursor(true, new Vector2(W * 0.82f, H * 0.18f));
        yield return Wait(0.6f);
        if (node != null) yield return TapUi(node);
        else Root.OpenLevel(60);
        yield return Wait(1.6f);
        yield return CleanStillDuring("S01_level_start");
        var play = FindButton(Root.LevelStart.transform, s => s.ToUpperInvariant().Contains("PLAY"));
        GiveLives();
        if (play != null) yield return TapUi(play);
        else Root.PlayLevel(60);
        yield return MoveTo(new Vector2(W * 0.9f, H * 0.1f), 0.5f);
        cursorAlphaTarget = 0f;
        yield return WaitUntil(() => Info != null && Info.state == GameData.GameState.running, 20f, "running");
        yield return WaitIntroDone(0.4f);
        EndClip();
        SetMoves(30);
        yield return CleanStill("S01_board");
    }

    IEnumerator PlayShot(int level, string name, int moves, float wFire = 8f)
    {
        yield return EnsureLevel(level);
        yield return CleanStill(name + "_a");
        BeginClip(name);
        yield return ShowCursor(true, new Vector2(W * 0.75f, H * 0.2f));
        yield return PlayMoves(moves, () => PickMove(wFire: wFire), gap: 0.15f);
        yield return WaitSettled(0.4f);
        yield return CleanStillDuring(name + "_b");
        yield return Wait(0.4f);
        EndClip();
    }

    IEnumerator SpecialShot(int level, string name, Want want)
    {
        yield return EnsureLevel(level, fresh: true);
        var st = Stage(want, new Vector2Int(W_ / 2, H_ / 2 - 1));
        Log($"{name}: staged {st}");
        if (!st.HasValue) yield break;
        yield return Wait(0.1f);
        BeginClip(name);
        yield return ShowCursor(true, new Vector2(W * 0.78f, H * 0.22f));
        yield return Swipe(st.Value.from, st.Value.to);
        yield return WaitSettled(0.35f);
        yield return Wait(0.35f);
        yield return CleanStillDuring(name + "_made");
        // fire it: the best move that uses the new special
        var phase = want switch { Want.Line => -1, Want.Jar => (int)MatchItem.Phase.bomb, Want.Bee => (int)MatchItem.Phase.search, _ => (int)MatchItem.Phase.colorbomb };
        Vector2Int? sp = phase >= 0 ? FindPhase((MatchItem.Phase)phase) : (FindPhase(MatchItem.Phase.horizontalStriped) ?? FindPhase(MatchItem.Phase.verticalStriped));
        MoveEval fire = null;
        if (sp.HasValue)
        {
            if (want == Want.Basket)
            {
                // swap the basket with the neighbour colour that has the most fruit on the board
                var n = Neighbours(sp.Value).Where(p => Board.CanSwapCell(p) && Board.Get(p).phase == MatchItem.Phase.normal)
                    .OrderByDescending(p => Board.OfSameID(Board.Get(p).id).Count).FirstOrDefault();
                fire = new MoveEval { a = sp.Value, b = n };
            }
            else fire = AllMoves().Where(m => m.a == sp.Value || m.b == sp.Value)
                    .OrderByDescending(m => m.matched + m.firesSpecial * 5).FirstOrDefault();
        }
        fire ??= PickMove(wFire: 20f);
        if (fire != null)
        {
            var (a, b) = sp.HasValue && fire.b == sp.Value ? (fire.b, fire.a) : (fire.a, fire.b);
            yield return Swipe(a, b);
            yield return Wait(0.5f);
            yield return CleanStillDuring(name + "_fire");
            yield return WaitSettled(0.4f);
        }
        yield return Wait(0.5f);
        EndClip();
    }

    IEnumerator ComboShot(int level, string name, MatchItem.Phase p1, MatchItem.Phase p2)
    {
        yield return EnsureLevel(level, fresh: true);
        var a = new Vector2Int(W_ / 2 - 1, H_ / 2 - 1);
        var b = a + Vector2Int.right;
        for (int tries = 0; tries < 40 && !(Plain(a) && Plain(b)); tries++)
        {
            a = new Vector2Int(UnityEngine.Random.Range(1, W_ - 2), UnityEngine.Random.Range(1, H_ - 2));
            b = a + Vector2Int.right;
        }
        int idA = Board.Get(a).id, idB = Board.Get(b).id;
        if (p1 == MatchItem.Phase.colorbomb && p2 == MatchItem.Phase.colorbomb) { PlaceSpecial(a, p1); PlaceSpecial(b, p2); }
        else
        {
            PlaceSpecial(a, p1, idA);
            PlaceSpecial(b, p2, idA == idB ? idB : idB);
        }
        yield return Wait(0.1f);
        BeginClip(name);
        yield return ShowCursor(true, new Vector2(W * 0.8f, H * 0.25f));
        yield return Wait(0.3f);
        yield return Swipe(a, b, hover: 0.25f);
        yield return Wait(0.45f);
        yield return CleanStillDuring(name + "_blast");
        yield return WaitSettled(0.5f, 16f);
        yield return Wait(0.6f);
        EndClip();
    }

    IEnumerator S10_Cascades()
    {
        // up to three takes; keep the first with a chain of 3+ (the combo words show from the third link)
        for (int take = 0; take < 3; take++)
        {
            yield return EnsureLevel(new[] { 10, 46, 33 }[take], fresh: true);
            ResetStats();
            BeginClip("S10_cascades");
            yield return ShowCursor(true, new Vector2(W * 0.75f, H * 0.2f));
            yield return PlayMoves(6, () => PickMove(wSpecial: 4f, wFire: 6f, preferLow: true), gap: 0.1f);
            yield return WaitSettled(0.4f);
            EndClip();
            Log($"cascade take {take}: maxCombo={maxCombo}");
            if (maxCombo >= 3) yield break;
        }
    }

    IEnumerator ObstacleShot(int level, string name)
    {
        yield return EnsureLevel(level, fresh: true);
        // a jam jar ready near the blockers makes the obstacles react on camera
        var st = Stage(Want.Jar, new Vector2Int(W_ / 2, H_ / 2));
        BeginClip(name);
        yield return ShowCursor(true, new Vector2(W * 0.75f, H * 0.2f));
        if (st.HasValue)
        {
            yield return Swipe(st.Value.from, st.Value.to);
            yield return WaitSettled(0.3f);
        }
        yield return PlayMoves(4, () => PickMove(wFire: 14f), gap: 0.15f);
        yield return WaitSettled(0.4f);
        yield return CleanStillDuring(name + "_b");
        EndClip();
    }

    IEnumerator WorldShot(int level, string name)
    {
        yield return EnsureLevel(level, fresh: true);
        yield return CleanStill(name);
        BeginClip(name);
        yield return ShowCursor(true, new Vector2(W * 0.75f, H * 0.2f));
        yield return PlayMoves(2, () => PickMove(), gap: 0.1f);
        yield return WaitSettled(0.3f);
        EndClip();
    }

    IEnumerator S19_NoMoves()
    {
        yield return EnsureLevel(3, fresh: true);
        if (!StageNoMoves()) { Log("could not stage a stuck board"); yield break; }
        yield return Wait(0.1f);
        BeginClip("S19_no_moves");
        yield return ShowCursor(true, new Vector2(W * 0.75f, H * 0.2f));
        var a = new Vector2Int(W_ / 2, H_ / 2);
        while (!Board.CanSwapCell(a) || !Board.CanSwapCell(a + Vector2Int.right)) a += Vector2Int.down;
        yield return Swipe(a, a + Vector2Int.right, hover: 0.2f);
        yield return Wait(1.3f);
        yield return CleanStillDuring("S19_shuffle");
        yield return WaitSettled(0.5f, 10f);
        yield return Wait(0.4f);
        EndClip();
    }

    IEnumerator S20_Win()
    {
        yield return EnsureLevel(27, fresh: true, moves: 14);
        // a reachable score so the win lands with most moves left: a big Fruit Frenzy
        Info.data.targetScore = Info.CurrentScore + 1200;
        BeginClip("S20_win_frenzy_results");
        yield return ShowCursor(true, new Vector2(W * 0.75f, H * 0.2f));
        for (int i = 0; i < 14 && Info.state == GameData.GameState.running; i++)
            yield return PlayMoves(1, () => PickMove(wTarget: 12f, wFire: 6f), gap: 0.1f);
        cursorAlphaTarget = 0f;
        yield return WaitUntil(() => Root.Results.IsOpen, 40f, "results");
        Mark("results open");
        yield return Wait(4.5f);
        yield return CleanStillDuring("S20_results");
        yield return Wait(0.5f);
        EndClip();
    }

    IEnumerator S21_Friends()
    {
        yield return ToMap();
        BeginClip("S21_friends");
        yield return ShowCursor(true, new Vector2(W * 0.7f, H * 0.3f));
        var paw = FindButton(Root.Map.transform, s => s.ToLowerInvariant().Contains("friend")) ;
        if (paw != null) yield return TapUi(paw); else Root.Friends.Open();
        yield return Wait(1.6f);
        yield return CleanStillDuring("S21_friends");
        var pet = Root.Friends.GetComponentsInChildren<UiPet>(false).FirstOrDefault();
        if (pet != null) { yield return TapUi((RectTransform)pet.transform); yield return Wait(1.2f); }
        yield return Wait(0.6f);
        EndClip();
        Root.Friends.Close();
        yield return Wait(0.5f);
    }

    IEnumerator S22_Shop()
    {
        yield return ToMap();
        BeginClip("S22_shop");
        yield return ShowCursor(true, new Vector2(W * 0.4f, H * 0.3f));
        var basket = FindButton(Root.Map.transform, s => s.ToLowerInvariant().Contains("shop"));
        if (basket != null) yield return TapUi(basket); else Root.Shop.Open();
        yield return Wait(1.8f);
        yield return CleanStillDuring("S22_shop");
        yield return Wait(0.6f);
        EndClip();
        Root.Shop.Close();
        yield return Wait(0.5f);
    }

    IEnumerator S23_AreaComplete()
    {
        yield return ToMap();
        BeginClip("S23_area_complete");
        Root.AreaComplete.Show(1);
        yield return Wait(3.2f);
        yield return CleanStillDuring("S23_area_complete");
        yield return Wait(0.8f);
        EndClip();
        Root.AreaComplete.Close();
        yield return Wait(0.5f);
    }

    // ── Shot plumbing ──────────────────────────────────────────────────────────

    int currentLevel = -1;

    IEnumerator EnsureLevel(int level, bool fresh = false, int moves = 30)
    {
        bool playing = Info != null && Info.state == GameData.GameState.running && Root.Current == FarmUiRoot.Mode.Game;
        if (fresh || !playing || currentLevel != level || Info.ObjectiveProgress() > 0.6f)
        {
            yield return StartLevel(level);
            currentLevel = level;
            yield return WaitIntroDone();
        }
        SetMoves(moves);
        yield return WaitSettled(0.3f);
    }

    IEnumerator ToMap()
    {
        if (Root.Current == FarmUiRoot.Mode.Game)
        {
            Root.QuitToMap();
            currentLevel = -1;
            yield return Wait(1.5f);
        }
    }

    void SetMoves(int n)
    {
        if (Info == null) return;
        typeof(GameData).GetField("moves", Any)?.SetValue(Info, n);
        // the game keeps match sounds quiet until the first move (MovesLeft < maxMoves); keep that true
        if (Info.data.maxMoves <= n) Info.data.maxMoves = n + 1;
    }

    RectTransform FindNode(int level)
    {
        string label = "Level " + (level + 1);
        return Root.Map.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(r => r.name == label);
    }

    Vector2Int? FindPhase(MatchItem.Phase phase)
    {
        for (int x = 0; x < W_; x++)
            for (int y = 0; y < H_; y++)
            {
                var p = new Vector2Int(x, y);
                if (Board.IsSlot(p) && Board.Get(p).phase == phase) return p;
            }
        return null;
    }

    IEnumerable<Vector2Int> Neighbours(Vector2Int p) =>
        new[] { p + Vector2Int.up, p + Vector2Int.down, p + Vector2Int.left, p + Vector2Int.right }.Where(q => Board.IsInBoard(q));

    // ── Clean stills (no cursor), rendered on the side so the clip is untouched ─

    bool stillRendering;
    RenderTexture stillRt;

    IEnumerator CleanStill(string name)
    {
        yield return null;
        RenderStill(name);
    }

    IEnumerator CleanStillDuring(string name)
    {
        RenderStill(name);
        yield break;
    }

    void RenderStill(string name)
    {
        if (cam == null || rt == null) return;
        try
        {
            stillRendering = true;
            if (stillRt == null) { stillRt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear); stillRt.Create(); }
            bool cursorOn = cursorCanvas != null && cursorCanvas.enabled;
            if (cursorCanvas != null) cursorCanvas.enabled = false;
            cam.targetTexture = stillRt;
            cam.Render();
            cam.targetTexture = rt;
            if (cursorCanvas != null) cursorCanvas.enabled = cursorOn;
            var out8 = RenderTexture.GetTemporary(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            dither.SetFloat("_Frame", 1);
            Graphics.Blit(stillRt, out8, dither);
            var prev = RenderTexture.active;
            RenderTexture.active = out8;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(out8);
            Directory.CreateDirectory(Path.Combine(OutDir, "stills"));
            File.WriteAllBytes(Path.Combine(OutDir, "stills", name + ".png"), tex.EncodeToPNG());
            Destroy(tex);
            Log("still " + name);
        }
        catch (Exception e) { Log("still failed " + e.Message); }
        finally { stillRendering = false; }
    }

    // ── Exploration ────────────────────────────────────────────────────────────

    IEnumerator Explore()
    {
        UnlockTo(44, 44);
        Root.ShowMap(false);
        yield return Wait(1.5f);
        DumpUi("ui_map_progress.txt");
        Root.Friends.Open();
        yield return Wait(1.5f);
        DumpUi("ui_friends.txt");
        yield return CleanStill("friends");
        Root.Friends.Close();
        yield return Wait(0.8f);
        Root.Shop.Open();
        yield return Wait(1.5f);
        DumpUi("ui_shop.txt");
        yield return CleanStill("shop");
        Root.Shop.Close();
        yield return Wait(0.8f);
    }
}
