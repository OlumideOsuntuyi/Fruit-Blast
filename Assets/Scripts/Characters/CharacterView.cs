using FruitBlast.UI.Farm;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast.Characters
{
    /// <summary>
    /// Shows a farm friend in the UI. <see cref="Framing.Portrait"/> uses the bundled head-and-shoulders
    /// picture; <see cref="Framing.Full"/> shows the whole creature, animated through
    /// <see cref="CharacterStudio"/> when online characters are on, with the bundled full-body picture
    /// (and a hand-made hop / squash) until the rig arrives or if it can't be loaded.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class CharacterView : MonoBehaviour
    {
        public enum Framing { Portrait, Full }

        RawImage image;
        RectTransform body;
        FarmCharacter character;
        Framing framing;
        bool animated;
        CharacterStudio.Stage stage;
        bool visibleCounted;

        // hand-made motion for the picture fallback
        UiSpring jump, squash = new UiSpring(0f);
        float hopsLeft, droopUntil, idlePhase;
        CharacterMood pendingMood = CharacterMood.Idle;

        public FarmCharacter Character => character;
        public RectTransform rectTransform => (RectTransform)transform;

        public static CharacterView Create(Transform parent, string name, float size, Framing framing, bool animated)
        {
            var rt = FarmUi.Rect(parent, name);
            rt.sizeDelta = new Vector2(size, size);
            var body = FarmUi.Rect(rt, "Body");
            FarmUi.Stretch(body);
            body.pivot = new Vector2(0.5f, 0f);
            body.anchoredPosition = Vector2.zero;
            var img = body.gameObject.AddComponent<RawImage>();
            img.raycastTarget = false;
            var view = rt.gameObject.AddComponent<CharacterView>();
            view.image = img;
            view.body = body;
            view.framing = framing;
            view.animated = animated && framing == Framing.Full;
            view.idlePhase = Random.value * 6f;
            return view;
        }

        public void Show(FarmCharacter c)
        {
            if (c == character && image.texture != null) return;
            ReleaseStage();
            character = c;
            if (c == null)
            {
                image.enabled = false;
                return;
            }
            image.enabled = true;
            var tex = Resources.Load<Texture2D>(framing == Framing.Portrait ? c.PortraitResource : c.FullResource);
            if (tex != null) tex.wrapMode = TextureWrapMode.Clamp;
            image.texture = tex;
            image.uvRect = new Rect(0f, 0f, 1f, 1f);
            if (animated && FarmPrefs.OnlineCharacters)
            {
                stage = CharacterStudio.Acquire(c);
                if (isActiveAndEnabled) CountVisible(true);
            }
        }

        /// <summary>Plays a reaction: an avatar clip when the rig is loaded, a hop / droop otherwise.</summary>
        public void React(CharacterMood mood)
        {
            if (stage != null && stage.ready)
            {
                stage.React(mood);
                return;
            }
            pendingMood = mood;
            switch (mood)
            {
                case CharacterMood.Happy: hopsLeft = 1; break;
                case CharacterMood.Cheer: hopsLeft = 3; break;
                case CharacterMood.Love: squash.velocity += 3f; break;
                case CharacterMood.Surprised: jump.velocity += 900f; squash.velocity -= 4f; break;
                case CharacterMood.Sad: droopUntil = Time.unscaledTime + 1.4f; break;
                case CharacterMood.Talk: squash.velocity += 1.5f; break;
            }
        }

        void OnEnable() => CountVisible(true);
        void OnDisable() => CountVisible(false);
        void OnDestroy() => ReleaseStage();

        void CountVisible(bool on)
        {
            if (stage == null || visibleCounted == on) return;
            visibleCounted = on;
            CharacterStudio.SetVisible(stage, on);
        }

        void ReleaseStage()
        {
            if (stage == null) return;
            CountVisible(false);
            CharacterStudio.Release(stage);
            stage = null;
        }

        void Update()
        {
            if (image == null || character == null) return;
            if (stage != null && stage.ready)
            {
                if (image.texture != stage.texture)
                {
                    image.texture = stage.texture;
                    image.uvRect = new Rect(0f, 0f, 1f, 1f);
                    body.anchoredPosition = Vector2.zero;
                    body.localScale = Vector3.one;
                    CharacterStudio.SetVisible(stage, false);   // re-sync the camera now the rig exists
                    CharacterStudio.SetVisible(stage, true);
                    if (pendingMood != CharacterMood.Idle) stage.React(pendingMood);
                }
                return;
            }
            AnimatePicture();
        }

        void AnimatePicture()
        {
            float dt = FarmMotion.Delta;
            float h = rectTransform.rect.height;
            // hops: each one is a kick upward, gravity brings it back
            if (hopsLeft > 0 && jump.value <= 0.01f && Mathf.Abs(jump.velocity) < 30f)
            {
                hopsLeft--;
                jump.velocity = h * 2.4f;
                squash.velocity -= 2.5f;
            }
            jump.velocity -= h * 9f * dt;
            jump.value = Mathf.Max(0f, jump.value + jump.velocity * dt);
            if (jump.value <= 0f && jump.velocity < 0f)
            {
                if (jump.velocity < -h * 0.8f) squash.velocity += 3f;   // land squish
                jump.velocity = 0f;
            }
            squash.Step(0f, 3.2f, 0.3f, dt);

            bool calm = FarmTheme.Active.MotionReduced;
            float breath = calm ? 0f : Mathf.Sin((Time.unscaledTime + idlePhase) * 2.2f) * 0.025f;
            float droop = Time.unscaledTime < droopUntil ? 0.08f : 0f;
            float q = Mathf.Clamp(squash.value * 0.12f + breath, -0.25f, 0.25f);
            body.localScale = new Vector3(1f + q + droop * 0.5f, 1f - q - droop, 1f);
            body.anchoredPosition = new Vector2(0f, jump.value);
        }
    }
}
