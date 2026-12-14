using System.Collections.Generic;
using Core;
using Data.Inventory;
using Gameplay.Items;
using UnityEngine;

namespace UI
{
    public class InventoryUI : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private Transform itemsContainer;
        [SerializeField] private GameObject itemSlotPrefab;
    
        [Header("Database")]
        [SerializeField] private ItemDatabase itemDatabase;
    
        [SerializeField] private TMPro.TMP_Text pickupText;
        [SerializeField, Min(.4f)] private float pickupSeconds = 2.2f;
        private readonly Dictionary<ItemType, int> gains = new Dictionary<ItemType, int>();
        private float remaining;
        [SerializeField] private InventorySlotUI[] resourceSlots;
        private bool HasSceneSlots => resourceSlots != null && resourceSlots.Length > 0;

        private void ResetDisplay()
        {
            gains.Clear();
            if (pickupText) pickupText.text = "";
            remaining = 0;
            InitializeUI();
        }

        private void ShowGain(ItemType type, int amount)
        {
            if (!pickupText) return;
            gains.TryGetValue(type, out int previous);
            gains[type] = previous + amount;
            remaining = pickupSeconds;
            pickupText.alpha = 1;
            var text = new System.Text.StringBuilder();
            foreach (var gain in gains)
            {
                if (text.Length > 0) text.Append("    ");
                text.Append(NTO.Frontier.VillageJournal.Text(gain.Key.ToString()));
                text.Append(" <color=#80FFDC>+").Append(gain.Value).Append("</color>");
            }
            pickupText.text = text.ToString();
        }

        private void Update()
        {
            if (!pickupText || remaining <= 0) return;
            remaining -= Time.deltaTime;
            pickupText.alpha = Mathf.Clamp01(remaining / .35f);
            if (remaining > 0) return;
            gains.Clear();
            pickupText.text = "";
        }

        private Dictionary<ItemType, InventorySlotUI> _slotUIs = new();

        private void Start()
        {
            Inventory.Instance.OnInventoryChanged += UpdateItemDisplay;
            Inventory.Instance.Received += ShowGain;
            Inventory.Instance.Cleared += ResetDisplay;
        
            InitializeUI();
        }

        private void OnDestroy()
        {
            if (Inventory.Instance != null)
            {
                Inventory.Instance.OnInventoryChanged -= UpdateItemDisplay;
                Inventory.Instance.Received -= ShowGain;
                Inventory.Instance.Cleared -= ResetDisplay;
            }
        }
    
        private void InitializeUI()
        {
            if (HasSceneSlots)
            {
                _slotUIs.Clear();
                foreach (var slot in resourceSlots)
                {
                    if (!slot) continue;
                    _slotUIs[slot.Resource] = slot;
                    UpdateItemDisplay(slot.Resource, Inventory.Instance.GetItemCount(slot.Resource));
                }
                return;
            }

            foreach (Transform child in itemsContainer)
            {
                Destroy(child.gameObject);
            }
            _slotUIs.Clear();
        
            var allItems = Inventory.Instance.GetAllItems();
            foreach (var item in allItems)
            {
                CreateSlotUI(item.type, item.count);
            }
        }
    
        private void UpdateItemDisplay(ItemType itemType, int count)
        {
            if (HasSceneSlots)
            {
                if (!_slotUIs.TryGetValue(itemType, out var slot)) return;
                slot.UpdateCount(count);
                slot.gameObject.SetActive(count > 0);
                return;
            }

            if (_slotUIs.ContainsKey(itemType))
            {
                if (count <= 0)
                {
                    Destroy(_slotUIs[itemType].gameObject);
                    _slotUIs.Remove(itemType);
                }
                else
                {
                    _slotUIs[itemType].UpdateCount(count);
                }
            }
            else if (count > 0)
            {
                CreateSlotUI(itemType, count);
            }
        }
    
        private void CreateSlotUI(ItemType itemType, int count)
        {
            var slotObject = Instantiate(itemSlotPrefab, itemsContainer);
            var slotUI = slotObject.GetComponent<InventorySlotUI>();
        
            if (slotUI != null && itemDatabase != null)
            {
                var itemData = itemDatabase.GetItemData(itemType);
                var icon = itemData?.icon;
                var color = itemData?.particleColor ?? Color.white;
                var itemName = itemData?.name ?? itemType.ToString();
            
                slotUI.Initialize(itemType, color, count, itemName, icon);
                _slotUIs[itemType] = slotUI;
            }
            else if (itemDatabase == null)
            {
                Debug.LogWarning("ItemDatabase is not assigned in InventoryUI");
            }
        }
    }
}