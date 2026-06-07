using System.Collections.Generic;

using UnityEngine;

namespace FruitBlast.Effects
{
    public class ParticleManager : MonoBehaviour
    {
        public static ParticleManager Instance { get; private set; }
        [SerializeField] private List<Particle> particles;

        public const int BUBBLES = 0;
        public const int STARS = 1;

        private void Awake()
        {
            Instance = this;
        }


        public static void Spawn(int ID, Transform parent) => Spawn(ID, parent, Vector3.zero);
        public static void Spawn(int ID, Vector3 localPosition) => Spawn(ID, null, localPosition);
        public static void Spawn(int ID, Transform parent, Vector3 localPosition)
        {
            var clone = Instantiate(Instance.particles[ID].prefab, parent);
            clone.transform.localPosition = localPosition;
            clone.Play();
        }

        [System.Serializable]
        private class Particle
        {
            public ParticleSystem prefab;
        }
        
    }
}