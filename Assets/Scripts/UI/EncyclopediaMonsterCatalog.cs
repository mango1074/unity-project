using System;
using UnityEngine;

public sealed class EncyclopediaMonsterCatalog : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        public EnemyData data;
        public Sprite icon;
    }

    [SerializeField] private Entry[] entries = Array.Empty<Entry>();
    [SerializeField] private Item[] monsterIngredients = Array.Empty<Item>();

    public Entry[] Entries => entries;
    internal Item[] MonsterIngredients => monsterIngredients;
    internal bool IsMonsterIngredient(Item item) => Array.IndexOf(monsterIngredients, item) >= 0;
}
