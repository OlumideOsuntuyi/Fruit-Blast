using System.Collections;
using System.Collections.Generic;

using FruitBlast.Prefab;

using UnityEngine;

namespace FruitBlast.Background
{
    public class MenuBackgroundManager : Singleton<MenuBackgroundManager>
    {
        public List<MenuBackgroundObject> prefabs = new();
        public int current = 0;
        public float moduleSize;
        public float moduleSpeed = 50f;
        float nextPosition;
        private MenuBackgroundObject lastCreated;
        void Update()
        {
            transform.localPosition += Time.deltaTime * moduleSpeed * Vector3.left;
            if (transform.childCount < 5 && prefabs.Count > 0)
            {
                Create();
            }
        }
        void Create()
        {
            MenuBackgroundObject clone = Instantiate(prefabs[current], transform);
            if(lastCreated)
            {
                clone.transform.localPosition = Vector3.right * nextPosition;
            }
            else
            {
                clone.transform.localPosition = new();
            }
            nextPosition += moduleSize;
            lastCreated = clone;
        }
    }
}
