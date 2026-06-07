using FruitBlast.Player;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast
{
    public class LevelPowerUpSelector : MonoBehaviour
    {
        [SerializeField] public int id;
        public Image[] images;
        public Sprite[] sprites;
        public TMP_Text[] texts;
        public Color[] colors;

        private void OnEnable()
        {
            if(Time.time > 2)
            {
                used = false;
                var info = EconomyManager.Items[id];
                var ui = EconomyManager.Instance.GetItemData(id);
                int amount = info.item.value;
                bool canUse = info.CanUse();
                texts[0].text = amount.ToString();
                images[0].sprite = ui.icon;
                if (canUse)
                {
                    images[1].sprite = sprites[0];
                    images[1].color = Color.white;
                    images[2].color = Color.clear;
                }
                else
                {
                    images[1].color = Color.clear;
                    images[2].color = colors[0];
                }
            }
        }
        bool used;
        public void Use()
        {
            if(!used)
            {
                var info = EconomyManager.Items[id];
                int amount = info.item.value;
                bool canUse = amount > 0;
                images[1].sprite = sprites[1];
                if (canUse)
                {
                    info.Use();
                    texts[0].text = info.item.value.ToString();
                }
                used = true;
            }
        }
    }
}