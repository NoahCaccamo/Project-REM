using System;
using UnityEngine;

public class ItemPickup : MonoBehaviour
{
    [SerializeField] private ItemObject itemData;
    public ItemObject ItemData => itemData; // read only version

    /// <summary>Raised right before this pickup is destroyed by a hand picking it up.</summary>
    public event Action<ItemPickup> PickedUp;

    public void SetItemData(ItemObject item) => itemData = item;

    public void OnPickedUp()
    {
        PickedUp?.Invoke(this);
        Destroy(gameObject);
    }
}