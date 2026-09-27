using UnityEngine;
using UnityEngine.Rendering;

namespace FruitBlast.FX
{
    /// <summary>
    /// Trauma-based camera shake that gameplay never sees. The offset is applied to the
    /// main camera only while it renders (<see cref="RenderPipelineManager.beginCameraRendering"/>)
    /// and removed straight after, so raycasts, UI and any camera scripts keep the real pose.
    /// </summary>
    sealed class FXCameraShake
    {
        const float Decay = 2.4f;          // trauma per second
        const float MaxOffset = 0.32f;     // world units at full trauma
        const float MaxRoll = 1.4f;        // degrees at full trauma
        const float Frequency = 26f;

        float trauma;
        float time;
        readonly float seed = Random.value * 100f;

        Camera applied;
        Vector3 appliedOffset;
        float appliedRoll;
        bool hooked;

        public float Scale = 1f;
        public bool Enabled = true;

        public void Add(float amount)
        {
            if (!Enabled) return;
            trauma = Mathf.Clamp01(trauma + amount * Scale);
        }

        public void Hook()
        {
            if (hooked) return;
            RenderPipelineManager.beginCameraRendering += Begin;
            RenderPipelineManager.endCameraRendering += End;
            hooked = true;
        }

        public void Unhook()
        {
            if (!hooked) return;
            RenderPipelineManager.beginCameraRendering -= Begin;
            RenderPipelineManager.endCameraRendering -= End;
            hooked = false;
            if (applied != null) Restore(applied);
        }

        public void Tick(float dt)
        {
            time += dt;
            trauma = Mathf.Max(0f, trauma - Decay * dt);
        }

        void Begin(ScriptableRenderContext _, Camera cam)
        {
            if (trauma <= 0f || applied != null || cam != Camera.main) return;
            float s = trauma * trauma;
            float t = time * Frequency;
            var off = new Vector3(Mathf.PerlinNoise(seed, t) * 2f - 1f,
                                  Mathf.PerlinNoise(seed + 7.3f, t) * 2f - 1f, 0f) * (MaxOffset * s);
            float roll = (Mathf.PerlinNoise(seed + 13.1f, t) * 2f - 1f) * MaxRoll * s;

            var tr = cam.transform;
            tr.position += tr.rotation * off;
            tr.rotation *= Quaternion.Euler(0f, 0f, roll);
            applied = cam;
            appliedOffset = off;
            appliedRoll = roll;
        }

        void End(ScriptableRenderContext _, Camera cam)
        {
            if (cam == applied) Restore(cam);
        }

        void Restore(Camera cam)
        {
            var tr = cam.transform;
            tr.rotation *= Quaternion.Euler(0f, 0f, -appliedRoll);
            tr.position -= tr.rotation * appliedOffset;
            applied = null;
        }
    }
}
