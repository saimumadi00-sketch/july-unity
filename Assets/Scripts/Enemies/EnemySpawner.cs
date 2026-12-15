using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public sealed class EnemySpawner : MonoBehaviour
{
    [SerializeField] GameObject enemyPrefab;
    [SerializeField] GameObject rangedPrefab;
    [SerializeField] Transform[] spawnPoints;
    int remaining;

    bool? elitesEnabled;

    async void Start()
    {
        if (!enemyPrefab || !enemyPrefab.GetComponent<EnemyAI>() ||
            spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogError("Assign the enemy prefab and arena spawn points.", this);
            return;
        }

        if (rangedPrefab && !rangedPrefab.GetComponent<RangedEnemyAI>())
        {
            Debug.LogError("Ranged prefab needs RangedEnemyAI.", this);
            return;
        }

        // The first four waves can run while Remote Config loads.
        StartCoroutine(RunWaves());
        bool enabledForRun = await LiveOps.IsEnabledAsync();
        if (this) elitesEnabled = enabledForRun;
    }

    IEnumerator RunWaves()
    {
        var game = GameManager.Instance;
        for (int wave = 1; game && !game.IsGameOver; wave++)
        {
            bool eliteWave = wave % 5 == 0;
            if (eliteWave)
            {
                while (!elitesEnabled.HasValue && game && !game.IsGameOver) yield return null;
                if (!game || game.IsGameOver) yield break;
                eliteWave = elitesEnabled.Value;
            }

            GameEvents.RaiseWaveStarted(wave);
            int count = 2 + wave + (eliteWave ? 1 : 0);
            // Shuffle once per wave so reused corners have time to clear.
            for (int i = spawnPoints.Length - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (spawnPoints[i], spawnPoints[j]) = (spawnPoints[j], spawnPoints[i]);
            }
            for (int i = 0; i < count; i++)
            {
                if (!game || game.IsGameOver) yield break;
                var point = spawnPoints[i % spawnPoints.Length];
                if (!point || !NavMesh.SamplePosition(point.position, out var hit, 2f, NavMesh.AllAreas))
                {
                    Debug.LogError("Arena spawn point is missing or outside the NavMesh.", this);
                    yield break;
                }
                bool ranged = rangedPrefab && wave >= 3 && (i + 1) % 3 == 0;
                var enemy = Instantiate(ranged ? rangedPrefab : enemyPrefab, hit.position, point.rotation);
                enemy.GetComponent<EnemyAgent>().JoinWave(eliteWave && i == 0);
                remaining++;
                enemy.GetComponent<Health>().Died.AddListener(OnDefeated);
                // Stagger arrivals so agents can clear reused corners.
                if (i + 1 < count) yield return new WaitForSeconds(0.25f);
            }
            while (remaining > 0 && game && !game.IsGameOver) yield return null;
            if (!game || game.IsGameOver) yield break;
            yield return new WaitForSeconds(3f);
        }
    }

    void OnDefeated() => remaining--;
}
