using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

[Serializable]
public class PurchasableTable
{
    [SerializeField] private GameObject tableRoot;
    [Min(0)]
    [SerializeField] private int price;

    public GameObject TableRoot => tableRoot;
    public int Price => price;

    public void SetPurchased(bool purchased)
    {
        if (tableRoot != null)
        {
            tableRoot.SetActive(purchased);
        }
    }
}

public class StoreStageLayout : MonoBehaviour
{
    [Min(1)]
    [SerializeField] private int stageNumber = 1;
    [SerializeField] private PurchasableTable[] tables;
    [SerializeField] private Tilemap collisionTilemap;
    [SerializeField] private StoreBedroom bedroom;
    internal StoreBedroom Bedroom => bedroom;

    private Tilemap placementFloor;
    internal Tilemap PlacementFloor
    {
        get
        {
            if (placementFloor == null)
                foreach (var map in GetComponentsInChildren<Tilemap>(true))
                    if (map.name == "Ground_Tilemap") { placementFloor = map; break; }
            return placementFloor;
        }
    }

    internal Transform GetTableRoot(int index) =>
        tables != null && index >= 0 && index < tables.Length ? tables[index]?.TableRoot?.transform : null;

    internal bool TryGetTableRoot(TableSlot slot, out Transform root, out int index)
    {
        for (index = 0; index < TableCapacity; index++)
        {
            root = GetTableRoot(index);
            if (root != null && root.gameObject.activeInHierarchy && slot.transform.IsChildOf(root)) return true;
        }
        root = null;
        index = -1;
        return false;
    }

    public int StageNumber => stageNumber;
    public int TableCapacity => tables != null ? tables.Length : 0;
    public Tilemap CollisionTilemap
    {
        get
        {
            if (collisionTilemap == null)
            {
                foreach (Tilemap tilemap in GetComponentsInChildren<Tilemap>(true))
                {
                    if (tilemap.GetComponent<TilemapCollider2D>() != null)
                    {
                        collisionTilemap = tilemap;
                        break;
                    }
                }
            }

            return collisionTilemap;
        }
    }

    public void ApplyPurchasedTableCount(int purchasedTableCount)
    {
        if (tables == null)
        {
            return;
        }

        for (int i = 0; i < tables.Length; i++)
        {
            tables[i]?.SetPurchased(i < purchasedTableCount);
        }
    }

    public bool TryGetNextTablePrice(int purchasedTableCount, out int price)
    {
        price = 0;

        if (tables == null || purchasedTableCount < 0 || purchasedTableCount >= tables.Length)
        {
            return false;
        }

        PurchasableTable nextTable = tables[purchasedTableCount];

        if (nextTable == null)
        {
            return false;
        }

        price = nextTable.Price;
        return true;
    }

    public TableSlot[] GetPurchasedTableSlots()
    {
        List<TableSlot> result = new List<TableSlot>();

        if (tables == null)
        {
            return result.ToArray();
        }

        foreach (PurchasableTable table in tables)
        {
            if (table?.TableRoot == null || !table.TableRoot.activeInHierarchy)
            {
                continue;
            }

            result.AddRange(table.TableRoot.GetComponentsInChildren<TableSlot>(false));
        }

        return result.ToArray();
    }
}
