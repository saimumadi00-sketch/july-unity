using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// Run state + persistence. One per scene. HUD reads Instance; spawner/enemies talk through GameEvents.
public class GameManager : MonoBehaviour
{
    [Serializable]
    public class Progress { public int bestWave; }

    public static GameManager Instance { get; private set; }

    public int Wave { get; private set; }
    public int Kills { get; private set; }
    public int BestWave { get; private set; }
    public bool IsGameOver { get; private set; }

    void Awake() => Instance = this;

    async void Start()
    {
        var saved = await PlayerSave.LoadAsync(new Progress());
        if (this) BestWave = Mathf.Max(BestWave, saved?.bestWave ?? 0);
    }

    void OnEnable()
    {
        GameEvents.WaveStarted += OnWaveStarted;
        GameEvents.EnemyKilled += OnEnemyKilled;
        GameEvents.PlayerDied += OnPlayerDied;
    }

    void OnDisable()
    {
        GameEvents.WaveStarted -= OnWaveStarted;
        GameEvents.EnemyKilled -= OnEnemyKilled;
        GameEvents.PlayerDied -= OnPlayerDied;
        if (Instance == this) Instance = null;
    }

    void OnWaveStarted(int wave) => Wave = wave;
    void OnEnemyKilled() => Kills++;

    async void OnPlayerDied()
    {
        if (IsGameOver) return;
        IsGameOver = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        // Best = highest wave reached, including the one the player died in.
        if (Wave > BestWave)
        {
            BestWave = Wave;
            await PlayerSave.SaveAsync(new Progress { bestWave = BestWave });
        }
    }

    public void Restart() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
}
