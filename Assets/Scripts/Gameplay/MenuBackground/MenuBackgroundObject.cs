using System.Collections;
using System.Collections.Generic;

using FruitBlast.Background;

using UnityEngine;

namespace FruitBlast.Prefab
{
    public class MenuBackgroundObject : MonoBehaviour
    {
        public List<Container> containers = new();
        public float camDistance;

        private void Start()
        {
            foreach (var container in containers)
            {
                container.Start();
            }
        }
        private void Update()
        {
            foreach(var container in containers)
            {
                container.Update();
            }
            if (transform.position.x < (camDistance - MenuBackgroundManager.Instance.moduleSize) * 2)
            {
                Destroy(gameObject);
            }
        }
        [System.Serializable]
        public class Container
        {
            public SpriteRenderer renderer;
            public Object data;

            [Header("Animate")]
            public bool animate;
            public Vector3[] scaleRange;
            public Vector3[] positionRange;
            public bool slerpPScale;
            public bool slerpPosition;
            public float scaleTime;
            public float positionTime;


            float scaleT = 0f;
            float positionT = 0f;
            int scaleDir = 1;
            int positionDir = 1;
            public void Start()
            {
                renderer.sprite = data.sprite;
                if (scaleDir == 0)
                {
                    scaleDir = 1;
                }
                if (positionDir == 0)
                {
                    positionDir = 1;
                }
            }
            public void Update()
            {
                if(animate)
                {
                    bool sca = scaleTime > 0;
                    bool pos = positionTime > 0;

                    if(sca)
                    {
                        scaleT += scaleDir * Time.deltaTime;
                        scaleDir = scaleT <= 0 ? 1 : scaleT >= scaleTime ? -1 : scaleDir;
                        renderer.transform.localScale = slerpPosition ? Vector3.Slerp(scaleRange[0], scaleRange[^1], scaleT / scaleTime) : Vector3.Lerp(scaleRange[0], scaleRange[^1], scaleT / scaleTime);
                    }
                    if (pos)
                    {
                        positionT += positionDir * Time.deltaTime;
                        positionDir = positionT <= 0 ? 1 : positionT >= positionTime ? -1 : positionDir;
                        renderer.transform.localPosition = slerpPosition ? Vector3.Slerp(positionRange[0], positionRange[^1], positionT / positionTime) : Vector3.Lerp(positionRange[0], positionRange[^1], positionT / positionTime);
                    }
                }
                else
                {

                }

            }
        }
        [System.Serializable]
        public class Object
        {
            public string name;
            public int id;
            public Sprite sprite;
        }
    }
}
