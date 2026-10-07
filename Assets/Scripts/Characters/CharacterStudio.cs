using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using ArkPlay.Avatars;

using UnityEngine;

namespace FruitBlast.Characters
{
    /// <summary>
    /// Renders animated ArkPlay creature rigs for the UI. The avatar SDK builds its rigs out of
    /// SpriteRenderers, which an overlay canvas can't show, so each character gets a small stage far
    /// below the play area with its own orthographic camera drawing into a transparent
    /// RenderTexture; UI shows that texture on a RawImage.
    /// <para>
    /// Stages are shared by share code and reference-counted: the map, the HUD and a popup showing the
    /// same friend use one rig. A stage's camera only renders while something that shows it is
    /// visible. Downloads go through the SDK's client (disk-cached, batched, retried).
    /// </para>
    /// </summary>
    [AddComponentMenu("")]
    public sealed class CharacterStudio : MonoBehaviour
    {
        static readonly Vector3 Origin = new Vector3(0f, -5000f, 0f);
        const float Spacing = 40f;
        const int Pixels = 512;

        public sealed class Stage
        {
            public string code;
            public GameObject root;
            public Camera camera;
            public RenderTexture texture;
            public AvatarRig rig;
            public AvatarRigAnimator animator;
            public bool ready, failed;
            public int users, visible;
            public int slot;
            internal Task loading;

            /// <summary>Plays a mood's clip (returning to idle after one-shots) and holds its face briefly.</summary>
            public void React(CharacterMood mood)
            {
                if (animator == null) return;
                string clip = CharacterRoster.ClipFor(mood);
                if (!Has(clip)) clip = Has("hop") && mood != CharacterMood.Idle ? "hop" : "idle";
                animator.Play(clip, 0.12f, clip == "idle" ? null : "idle", restart: true);
                animator.SetFace(CharacterRoster.FaceFor(mood));
                faceUntil = Time.unscaledTime + 1.6f;
            }

            internal float faceUntil;

            public bool Has(string clip)
            {
                if (animator == null) return false;
                foreach (var n in animator.ClipNames())
                    if (n == clip) return true;
                return false;
            }
        }

        static CharacterStudio instance;
        readonly Dictionary<string, Stage> stages = new Dictionary<string, Stage>();
        readonly List<int> freeSlots = new List<int>();
        int nextSlot;

        static CharacterStudio Instance
        {
            get
            {
                if (instance != null) return instance;
                var go = new GameObject("Character Studio") { hideFlags = HideFlags.DontSave };
                DontDestroyOnLoad(go);
                go.transform.position = Origin;
                instance = go.AddComponent<CharacterStudio>();
                return instance;
            }
        }

        /// <summary>Takes a reference on the stage for this character, starting the download if needed.</summary>
        public static Stage Acquire(FarmCharacter character)
        {
            if (character == null) return null;
            var studio = Instance;
            if (!studio.stages.TryGetValue(character.code, out var stage))
            {
                stage = studio.Create(character.code);
                studio.stages[character.code] = stage;
            }
            stage.users++;
            return stage;
        }

        public static void Release(Stage stage)
        {
            if (stage == null || instance == null) return;
            stage.users = Mathf.Max(0, stage.users - 1);
            if (stage.users > 0) return;
            instance.stages.Remove(stage.code);
            instance.Dispose(stage);
        }

        /// <summary>Counts a visible viewer; the camera renders only while at least one is visible.</summary>
        public static void SetVisible(Stage stage, bool visible)
        {
            if (stage == null) return;
            stage.visible = Mathf.Max(0, stage.visible + (visible ? 1 : -1));
            if (stage.camera != null) stage.camera.enabled = stage.ready && stage.visible > 0;
        }

        Stage Create(string code)
        {
            int slot;
            if (freeSlots.Count > 0)
            {
                slot = freeSlots[freeSlots.Count - 1];
                freeSlots.RemoveAt(freeSlots.Count - 1);
            }
            else slot = nextSlot++;

            var stage = new Stage { code = code, slot = slot };
            stage.root = new GameObject("Stage " + slot) { hideFlags = HideFlags.DontSave };
            stage.root.transform.SetParent(transform, false);
            stage.root.transform.localPosition = new Vector3(slot * Spacing, 0f, 0f);

            stage.texture = new RenderTexture(Pixels, Pixels, 16, RenderTextureFormat.ARGB32)
            {
                name = "Character " + slot,
                antiAliasing = 1,
                useMipMap = false,
                autoGenerateMips = false,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            stage.texture.Create();

            var camGo = new GameObject("Camera") { hideFlags = HideFlags.DontSave };
            camGo.transform.SetParent(stage.root.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0.9f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 1.1f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 30f;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.targetTexture = stage.texture;
            cam.depth = -50;
            cam.enabled = false;
            stage.camera = cam;

            stage.loading = Load(stage);
            return stage;
        }

        async Task Load(Stage stage)
        {
            try
            {
                var rig = await ArkPlayAvatars.Client.GetRigAsync(AvatarRef.FromCode(stage.code),
                    new AvatarRigOptions { Clips = CharacterRoster.Clips, View = AvatarView.Side, Scale = 1f });
                if (stage.root == null)
                {
                    rig.Release();   // released while downloading
                    return;
                }
                stage.rig = rig;
                stage.animator = AvatarRigAnimator.Build(rig, stage.root.transform);
                stage.animator.Play("idle", 0f);
                Frame(stage);
                stage.ready = true;
                stage.camera.enabled = stage.visible > 0;
            }
            catch (Exception e)
            {
                stage.failed = true;
                Debug.LogWarning("[Characters] Couldn't load an animated friend, showing the picture instead: " + e.Message);
            }
        }

        /// <summary>Fits the camera around the rig with a little headroom for hops.</summary>
        static void Frame(Stage stage)
        {
            var b = stage.animator.GetBounds();
            var local = stage.root.transform.InverseTransformPoint(b.center);
            float half = Mathf.Max(b.extents.y, b.extents.x) * 1.22f;
            stage.camera.orthographicSize = Mathf.Max(0.2f, half);
            stage.camera.transform.localPosition = new Vector3(local.x, local.y + half * 0.08f, -10f);
        }

        void Update()
        {
            float now = Time.unscaledTime;
            foreach (var s in stages.Values)
                if (s.animator != null && s.faceUntil > 0f && now > s.faceUntil)
                {
                    s.faceUntil = 0f;
                    s.animator.SetFace(null);
                }
        }

        void Dispose(Stage stage)
        {
            if (stage.root != null) UnityEngine.Object.Destroy(stage.root);
            stage.root = null;
            if (stage.texture != null)
            {
                stage.texture.Release();
                UnityEngine.Object.Destroy(stage.texture);
            }
            stage.rig?.Release();
            stage.rig = null;
            stage.animator = null;
            freeSlots.Add(stage.slot);
        }

        void OnDestroy()
        {
            foreach (var s in stages.Values)
            {
                if (s.texture != null) s.texture.Release();
                s.rig?.Release();
            }
            stages.Clear();
            if (instance == this) instance = null;
        }
    }
}
