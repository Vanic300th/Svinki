using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class PlayerRegistry
{
    private static readonly List<PlayerAvatar> players = new List<PlayerAvatar>();

    public static IReadOnlyList<PlayerAvatar> Players => players;

    public static void Register(PlayerAvatar player)
    {
        if (player != null && !players.Contains(player)) players.Add(player);
    }

    public static void Unregister(PlayerAvatar player) => players.Remove(player);

    public static void GetPlayers(Scene scene, List<PlayerAvatar> results)
    {
        results.Clear();
        foreach (PlayerAvatar player in Players)
            if (player != null && player.IsAlive && player.gameObject.scene == scene)
                results.Add(player);
    }

    public static PlayerAvatar Nearest(Vector3 position, Scene scene, float maxDistance = float.PositiveInfinity)
    {
        PlayerAvatar best = null;
        float bestSqr = maxDistance * maxDistance;
        foreach (PlayerAvatar player in Players)
        {
            if (player == null || !player.IsAlive || player.gameObject.scene != scene) continue;
            Vector3 d = player.Position - position;
            d.y = 0f;
            float sqr = d.sqrMagnitude;
            if (sqr <= bestSqr) { best = player; bestSqr = sqr; }
        }
        return best;
    }

    public static PlayerAvatar FromObject(GameObject source)
    {
        if (source == null) return null;
        PlayerAvatar owner = source.GetComponentInParent<PlayerAvatar>();
        if (owner != null) return owner;
        foreach (PlayerAvatar player in Players)
        {
            if (player == null) continue;
            Camera camera = player.EyeCamera;
            if (camera != null && source.transform.IsChildOf(camera.transform)) return player;
        }
        return null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        players.Clear();
    }
}
