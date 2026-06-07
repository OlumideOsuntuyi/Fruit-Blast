using System.Collections;
using System.Collections.Generic;
using System.IO;

using FruitBlast.Prefab;

using TMPro;

using UnityEngine;


namespace FruitBlast.Player
{
    public class EconomyManager : Singleton<EconomyManager>
    {
        public UIElements UI;
        [SerializeField] private List<InventoryItemData> items = new();
        public static Dictionary<int, InventoryItem> Items;
        private void Awake()
        {
            Items = new()
            {
            {0, new InventoryItem(Instance.items[0].name, 0, 5, 100) },
            {1, new InventoryItem(Instance.items[1].name, 1, 5, 30) },
            {2, new InventoryItem(Instance.items[2].name, 2, 5, 80) },
            {3, new InventoryItem(Instance.items[3].name, 3, 5, 90) },
            {4, new InventoryItem(Instance.items[4].name, 4, 5, 80) },
            };
            foreach (var item in Items)
            {
                item.Value.Load();
            }
            InvokeRepeating(nameof(Save), 2, 2);
        }
        void Save()
        {
            foreach (var item in Items)
            {
                item.Value.Save();
            }
        }
        private void Update()
        {
            if(UI.content.gameObject.activeInHierarchy)
            {
                UI.coins.text = MegaUtils.AddCommasToNumber(Player.Instance.Coins());
            }
        }
        void Clear()
        {
            MegaUtils.ClearChildren(UI.content);
        }
        public void OnOpen()
        {
            Clear();
            foreach(var i in Items)
            {
                var clone = Instantiate(UI.prefab, UI.content);
                clone.Set(i.Key);
            }
        }
        public void OnClose()
        {
            Clear();
        }
        public InventoryItemData GetItemData(int id)
        {
            return items.Find(i => i.name == Items[id].name);
        }
        [System.Serializable]
        public class InventoryItemData
        {
            public string name;
            public Sprite icon;
        }
        public class InventoryItem
        {
            public readonly string name;
            public readonly int id;
            public readonly int maxAmount;
            public readonly int price;
            public InventoryValue item;
            private string SavePath => Path.Combine(Application.persistentDataPath, "Save", "Player", "Inventory", $"{id}.bin");
            public InventoryItem(string name, int id, int maxAmount, int price)
            {
                this.name = name;
                this.id = id;
                this.maxAmount = maxAmount;
                this.price = price;
                item = new InventoryValue(0);
            }
            public void Load()
            {
                item = FileHandler.LoadObject<InventoryValue>(SavePath, false);
            }
            public void Save()
            {
                FileHandler.SaveObject(item, SavePath, false);
            }
            public void Buy()
            {
                if(Player.Instance.Purchase(id))
                {
                    item.value++;
                }
            }
            public bool CanUse()
            {
                return Player.Instance.CanUseItem(this);
            }
            public void Use()
            {
                Player.Instance.UseItem(this);
                item.value--;
            }
            [System.Serializable]
            public struct InventoryValue
            {
                public int value;
                public InventoryValue(int value)
                {
                    this.value = value;
                }
            }
        }
        [System.Serializable]
        public class UIElements
        {
            public TMP_Text coins;
            public Transform content;
            public ShopItemPreab prefab;
        }
    }
}
