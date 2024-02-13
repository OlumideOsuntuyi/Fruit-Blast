using FruitBlast.Player;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast.Prefab
{
    public class ShopItemPreab : MonoBehaviour
    {
        public Color[] colors;
        public Image icon, canBuy;
        public TMP_Text title;
        public TMP_Text amount;
        public TMP_Text price;
        public ProgressBar capacity;

        private int id;
        public EconomyManager.InventoryItem inventoryItem => EconomyManager.Items[id];

        public void Set(int id)
        {
            this.id = id;
            icon.sprite = EconomyManager.Instance.GetItemData(id).icon;
            int index = (inventoryItem.item.value < inventoryItem.maxAmount && Player.Player.Instance.Coins() >= inventoryItem.price) ? 0 : 1;
            canBuy.color = colors[index];
            canBuy.raycastTarget = index == 0;
            title.text = inventoryItem.name;
            amount.text = inventoryItem.item.value.ToString();
            price.text = inventoryItem.price.ToString();
            capacity.SetMinMax(0, inventoryItem.maxAmount);
            capacity.currentValue = inventoryItem.item.value;
        }
        public void Buy()
        {
            inventoryItem.Buy();
            Set(id);
        }
    }
}