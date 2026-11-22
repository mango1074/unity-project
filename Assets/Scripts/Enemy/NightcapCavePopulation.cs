using UnityEngine;

public sealed class NightcapCavePopulation : MonoBehaviour
{
    private void Start()
    {
        foreach (var spawn in GetComponentsInChildren<EnemySpawnSequence>())
            spawn.TrySpawn();
    }
}
