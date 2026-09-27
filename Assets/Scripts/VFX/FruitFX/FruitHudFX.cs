using System.Collections.Generic;

using LostOasis.SpriteEffector;
using LostOasis.TextEffector;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast.FX
{
    /// <summary>
    /// HUD feedback, attached at runtime to the HUD references the <see cref="MatchBoard"/>
    /// already drives (no scene edits):
    /// <list type="bullet">
    /// <item>collected target pieces fly from the board into the objective icon, which pulses;</item>
    /// <item>a star burst + punch whenever a new score star is earned;</item>
    /// <item>the score text bumps as points land;</item>
    /// <item>the moves counter pulses red (LostOasis TextEffector) when five or fewer remain;</item>
    /// <item>the objective icon idles with a gentle float + glint (LostOasis SpriteEffector).</item>
    /// </list>
    /// All HUD sparkles share one <see cref="UIParticleLayer"/> on its own nested canvas, so
    /// they cost one extra UI batch and never force the main HUD canvas to rebuild.
    /// </summary>
    sealed class FruitHudFX
    {
        const int LowMoves = 5;

        readonly FruitFX fx;
        readonly MatchBoard board;
        readonly UIParticleLayer layer;
        readonly RectTransform layerRect;
        readonly Canvas layerCanvas;
        readonly Stack<Image> flyers = new Stack<Image>();

        GameData lastInfo;
        int lastStars;
        int lastScore;
        float scorePunchCooldown;
        TextEffector movesFx;
        bool addedMovesFx;

        FruitHudFX(FruitFX fx, MatchBoard board, UIParticleLayer layer)
        {
            this.fx = fx;
            this.board = board;
            this.layer = layer;
            layerRect = (RectTransform)layer.transform;
            layerCanvas = layer.GetComponent<Canvas>();
            SetupMovesWarning();
            SetupTargetIdle();
        }

        public static FruitHudFX Attach(FruitFX fx, MatchBoard board)
        {
            var ui = board.UI;
            Graphic anchor = ui.targetItem != null ? ui.targetItem : (Graphic)(ui.moves as TextMeshProUGUI);
            if (anchor == null || anchor.canvas == null) return null;
            var root = anchor.canvas.rootCanvas;

            var go = new GameObject("FruitFX HUD Layer", typeof(RectTransform));
            go.hideFlags = HideFlags.DontSave;
            go.layer = root.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(root.transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.SetAsLastSibling();

            // own canvas: animating sparkles only rebuilds this batch, never the HUD
            var canvas = go.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingLayerID = root.sortingLayerID;
            canvas.sortingOrder = root.sortingOrder + 50;

            var layer = go.AddComponent<UIParticleLayer>();
            layer.Setup(fx.AtlasTexture, fx.UV("twinkle"), fx.UV("star"), fx.UV("glow"));
            return new FruitHudFX(fx, board, layer);
        }

        // ─────────────────────────────────────────────────────────── setup

        void SetupMovesWarning()
        {
            var moves = board.UI.moves;
            if (moves == null) return;
            movesFx = moves.GetComponent<TextEffector>();
            if (movesFx != null) return;          // the scene already styles this text; leave it alone
            movesFx = moves.gameObject.AddComponent<TextEffector>();
            addedMovesFx = true;
            movesFx.hideFlags = HideFlags.DontSave;

            var pulse = movesFx.AddModule<PulseEffect>();
            pulse.amount = new Vector2(0.18f, 0.18f);
            var tm = LOTimeSettings.Default;
            tm.speed = 2f;
            tm.perCharacterOffset = 0f;
            pulse.timing = tm;
            pulse.positiveOnly = true;

            var flash = movesFx.AddModule<FlashEffect>();
            flash.color = new Color(1f, 0.28f, 0.28f, 1f);
            flash.timing = tm;
            flash.duty = 0.5f;
            flash.blend = LOColorBlend.Lerp;
            flash.Weight = 0.75f;

            movesFx.enabled = false;
        }

        void SetupTargetIdle()
        {
            var icon = board.UI.targetItem;
            if (icon == null || icon.GetComponent<SpriteEffectorUI>() != null) return;
            var se = icon.gameObject.AddComponent<SpriteEffectorUI>();
            se.hideFlags = HideFlags.DontSave;
            var f = se.AddModule<SpriteFloatEffect>();
            f.amplitude = new Vector2(0.015f, 0.04f);
            f.rotation = 4f;
            var g = se.AddModule<SpriteGlintEffect>();
            g.width = 0.2f;
            g.speed = 0.35f;
            g.interval = 0.7f;
            g.intensity = 0.9f;
            se.Refresh();
        }

        // ─────────────────────────────────────────────────────────── tick

        public void Tick(float dt)
        {
            var info = board._info;
            if (info == null) return;
            var st = info.state;
            bool live = st is GameData.GameState.running or GameData.GameState.using_last_moves
                           or GameData.GameState.target_reached;

            int stars = LevelInfo.CalculateStars(info.CurrentScore, info.data.targetScore);
            if (!ReferenceEquals(info, lastInfo))
            {
                lastInfo = info;
                lastStars = stars;
                lastScore = info.CurrentScore;
            }

            if (live && stars > lastStars && board.UI.stars != null)
            {
                for (int i = lastStars; i < stars && i < board.UI.stars.Length; i++)
                    StarEarned(board.UI.stars[i], i);
            }
            lastStars = stars;

            scorePunchCooldown -= dt;
            if (live && info.CurrentScore > lastScore && scorePunchCooldown <= 0f && board.UI.currentScore != null)
            {
                fx.Run(PunchAction.Get(board.UI.currentScore.transform, null, 0.28f, 0.14f));
                scorePunchCooldown = 0.12f;
            }
            lastScore = info.CurrentScore;

            if (movesFx != null && addedMovesFx)
            {
                bool warn = st is GameData.GameState.running && info.MovesLeft > 0 && info.MovesLeft <= LowMoves;
                if (movesFx.enabled != warn) movesFx.enabled = warn;
            }
        }

        void StarEarned(Image star, int index)
        {
            if (star == null) return;
            fx.Run(PunchAction.Get(star.transform, null, 0.55f, 0.55f));
            layer.Burst(RectToLayer((RectTransform)star.transform), new Color(1f, 0.85f, 0.25f), 16, 1f + index * 0.15f);
        }

        // ─────────────────────────────────────────────────────────── target flyer

        public void FlyTarget(Vector3 worldFrom, Sprite sprite, float cellWorld, Color color)
        {
            var icon = board.UI.targetItem;
            var cam = Camera.main;
            if (icon == null || !icon.isActiveAndEnabled || cam == null) return;

            Vector2 from = WorldToLayer(worldFrom, cam);
            Vector2 to = RectToLayer(icon.rectTransform);
            Vector3 a = cam.WorldToScreenPoint(worldFrom);
            Vector3 b = cam.WorldToScreenPoint(worldFrom + Vector3.right * cellWorld);
            float scale = layerCanvas != null ? Mathf.Max(0.01f, layerCanvas.rootCanvas.scaleFactor) : 1f;
            float startSize = Mathf.Abs(b.x - a.x) / scale;
            Vector2 endSize = icon.rectTransform.rect.size;

            var img = flyers.Count > 0 ? flyers.Pop() : NewFlyer();
            img.sprite = sprite;
            img.color = Color.white;
            img.gameObject.SetActive(true);
            fx.Run(FlyerAction.Get(this, img, from, to, new Vector2(startSize, startSize),
                                   endSize * 0.9f, color));
        }

        Image NewFlyer()
        {
            var go = new GameObject("FruitFX Flyer", typeof(RectTransform));
            go.hideFlags = HideFlags.DontSave;
            go.layer = layer.gameObject.layer;
            go.transform.SetParent(layer.transform, false);
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = true;
            return img;
        }

        internal void FlyerArrived(Image img, Vector2 at, Color color)
        {
            ReleaseFlyer(img);
            var icon = board.UI.targetItem;
            if (icon != null) fx.Run(PunchAction.Get(icon.transform, null, 0.4f, 0.35f));
            layer.Burst(at, Color.Lerp(color, Color.white, 0.35f), 10, 0.8f);
        }

        internal void ReleaseFlyer(Image img)
        {
            if (img == null) return;
            img.gameObject.SetActive(false);
            flyers.Push(img);
        }

        // ─────────────────────────────────────────────────────────── coordinate helpers

        static Camera CanvasCamera(Canvas c) =>
            c == null || c.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.worldCamera;

        Vector2 WorldToLayer(Vector3 world, Camera cam)
        {
            Vector2 sp = cam.WorldToScreenPoint(world);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layerRect, sp, CanvasCamera(layerCanvas), out var local);
            return local;
        }

        Vector2 RectToLayer(RectTransform rt)
        {
            var canvas = rt.GetComponentInParent<Canvas>();
            Vector2 sp = RectTransformUtility.WorldToScreenPoint(CanvasCamera(canvas), rt.TransformPoint(rt.rect.center));
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layerRect, sp, CanvasCamera(layerCanvas), out var local);
            return local;
        }
    }

    // ─────────────────────────────────────────────────────────────── flyer action

    sealed class FlyerAction : FXAction
    {
        static readonly Stack<FlyerAction> Pool = new Stack<FlyerAction>();
        const float Duration = 0.62f;

        FruitHudFX hud;
        Image img;
        Vector2 from, to, control, size0, size1;
        Color color;
        float t;

        public static FlyerAction Get(FruitHudFX hud, Image img, Vector2 from, Vector2 to, Vector2 size0, Vector2 size1, Color color)
        {
            var a = Pool.Count > 0 ? Pool.Pop() : new FlyerAction();
            a.hud = hud;
            a.img = img;
            a.from = from;
            a.to = to;
            a.size0 = size0;
            a.size1 = size1;
            a.color = color;
            a.t = 0f;
            // arc up and outward
            Vector2 mid = (from + to) * 0.5f;
            Vector2 d = to - from;
            a.control = mid + new Vector2(-d.y, d.x).normalized * (d.magnitude * 0.25f) + Vector2.up * (d.magnitude * 0.2f);
            var rt = img.rectTransform;
            rt.anchoredPosition = from;
            rt.sizeDelta = size0;
            rt.localScale = Vector3.one;
            return a;
        }

        public override void Release()
        {
            hud = null;
            img = null;
            Pool.Push(this);
        }

        public override bool Tick(FruitFX fx, float dt)
        {
            if (img == null) return false;
            t += dt;
            float u = Mathf.Clamp01(t / Duration);
            // ease in-out, with a little pop at the start
            float e = u * u * (3f - 2f * u);
            Vector2 p = (1 - e) * (1 - e) * from + 2 * (1 - e) * e * control + e * e * to;
            var rt = img.rectTransform;
            rt.anchoredPosition = p;
            float pop = u < 0.15f ? 1f + Mathf.Sin(u / 0.15f * Mathf.PI) * 0.25f : 1f;
            rt.sizeDelta = Vector2.Lerp(size0, size1, e) * pop;
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(u * Mathf.PI) * 18f);
            if (u >= 1f)
            {
                hud.FlyerArrived(img, to, color);
                return false;
            }
            return true;
        }

        public override void Cancel(FruitFX fx) => hud?.ReleaseFlyer(img);
    }

    // ─────────────────────────────────────────────────────────────── UI particles

    /// <summary>
    /// Canvas-native sparkle bursts for the HUD. One graphic hosts every burst; it only
    /// rebuilds its mesh while particles are alive, and sits on its own nested canvas.
    /// </summary>
    [AddComponentMenu("")]
    sealed class UIParticleLayer : MaskableGraphic
    {
        struct P
        {
            public Vector2 pos, vel;
            public float rot, spin, size0, size1, age, life;
            public Color32 color;
            public byte sprite;
        }

        readonly P[] ps = new P[192];
        int count;
        Texture tex;
        readonly Vector4[] uvs = new Vector4[3];

        public override Texture mainTexture => tex != null ? tex : s_WhiteTexture;

        public void Setup(Texture texture, Vector4 uvTwinkle, Vector4 uvStar, Vector4 uvGlow)
        {
            tex = texture;
            uvs[0] = uvTwinkle;
            uvs[1] = uvStar;
            uvs[2] = uvGlow;
            raycastTarget = false;
            SetAllDirty();
        }

        /// <summary>Radial burst of twinkles and stars around <paramref name="local"/> (layer space).</summary>
        public void Burst(Vector2 local, Color color, int n, float scale)
        {
            Spawn(local, Vector2.zero, 0f, 0f, 90f * scale, 160f * scale, 0.35f, Color.Lerp(color, Color.white, 0.5f), 2);
            for (int i = 0; i < n; i++)
            {
                float ang = (i / (float)n) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                bool star = (i % 3) == 0;
                Spawn(local, dir * Random.Range(160f, 360f) * scale, Random.Range(0f, 6.28f), Random.Range(-6f, 6f),
                      (star ? 30f : 36f) * scale, 0f, Random.Range(0.45f, 0.7f),
                      star ? color : Color.Lerp(color, Color.white, 0.6f), (byte)(star ? 1 : 0));
            }
            enabled = true;
            SetVerticesDirty();
        }

        void Spawn(Vector2 pos, Vector2 vel, float rot, float spin, float s0, float s1, float life, Color c, byte sprite)
        {
            int i = count < ps.Length ? count++ : Random.Range(0, ps.Length);
            ps[i] = new P
            {
                pos = pos, vel = vel, rot = rot, spin = spin, size0 = s0, size1 = s1, age = 0f, life = life,
                color = c, sprite = sprite
            };
        }

        void Update()
        {
            if (count == 0) return;
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < count;)
            {
                ref var p = ref ps[i];
                p.age += dt;
                if (p.age >= p.life)
                {
                    ps[i] = ps[--count];
                    continue;
                }
                p.vel *= 1f / (1f + 3.5f * dt);
                p.vel.y -= 260f * dt;
                p.pos += p.vel * dt;
                p.rot += p.spin * dt;
                i++;
            }
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            for (int i = 0; i < count; i++)
            {
                ref var p = ref ps[i];
                float t = p.age / p.life;
                float size = Mathf.Lerp(p.size0, p.size1, t) * 0.5f;
                if (size <= 0.01f) continue;
                var c = p.color;
                c.a = (byte)(c.a * (t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f));
                var uv = uvs[p.sprite];
                float cs = Mathf.Cos(p.rot) * size, sn = Mathf.Sin(p.rot) * size;
                int v = vh.currentVertCount;
                vh.AddVert(new Vector3(p.pos.x - cs + sn, p.pos.y - sn - cs), c, new Vector2(uv.x, uv.y));
                vh.AddVert(new Vector3(p.pos.x + cs + sn, p.pos.y + sn - cs), c, new Vector2(uv.z, uv.y));
                vh.AddVert(new Vector3(p.pos.x + cs - sn, p.pos.y + sn + cs), c, new Vector2(uv.z, uv.w));
                vh.AddVert(new Vector3(p.pos.x - cs - sn, p.pos.y - sn + cs), c, new Vector2(uv.x, uv.w));
                vh.AddTriangle(v, v + 1, v + 2);
                vh.AddTriangle(v + 2, v + 3, v);
            }
        }
    }
}
