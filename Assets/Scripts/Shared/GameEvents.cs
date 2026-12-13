using System;

// Shared game-flow events (contract owned by Claude, see COLLABORATION.md).
// Static: subscribe in OnEnable and unsubscribe in OnDisable, or a scene reload leaks dead listeners.
public static class GameEvents
{
    public static event Action<int> WaveStarted; // wave number, 1-based
    public static event Action EnemyKilled;
    public static event Action PlayerDied;

    public static void RaiseWaveStarted(int wave) => WaveStarted?.Invoke(wave);
    public static void RaiseEnemyKilled() => EnemyKilled?.Invoke();
    public static void RaisePlayerDied() => PlayerDied?.Invoke();
}
