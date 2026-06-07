using System.Collections.Generic;

using UnityEngine;

namespace FruitBlast.Data
{
    public class MatchItemData : Singleton<MatchItemData>
    {
        public List<PhaseTrailInfo> phaseTrainInfo = new();
        public List<IDTrailInfo> iDTrailInfos = new();
        public List<TargetInfo> targetInfos = new();
        public List<SpecialEffectTrail> specialEffectTrails = new();


        public (float curveWidth, float duration, Gradient colorGradient) GetTrailInfo(Slot slot)
        {
            var phaseInfo = phaseTrainInfo.Find(p => p.phase == slot.phase);
            var idInfo = iDTrailInfos.Find(i => i.id == slot.id);
            Gradient gradient = new Gradient();
            var keys = phaseInfo.gradient.colorKeys.Clone() as GradientColorKey[];
            var alphas = phaseInfo.gradient.alphaKeys.Clone() as GradientAlphaKey[];
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i].color *= idInfo.color;
            }
            gradient.SetKeys(keys, alphas);
            return (phaseInfo.curveWidth, phaseInfo.duration, gradient);
        }


        [System.Serializable]
        public class PhaseTrailInfo
        {
            public MatchItem.Phase phase;
            public Gradient gradient;
            public float curveWidth = .5f;
            public float duration = .2f;
        }

        [System.Serializable]
        public class IDTrailInfo
        {
            public int id;
            public Color color;
        }

        [System.Serializable]
        public class BreakableInfo
        {
            public Sprite icon;
            public float sizeMultiplier = 1;
            public AudioClip[] onBreak;
        }

        [System.Serializable]
        public class SpecialEffectTrail
        {
            public MatchItem.Phase phase;
            public TrailRenderer trail;
        }
    }
}