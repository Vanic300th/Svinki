using UnityEngine;

[CreateAssetMenu(menuName = "Svinki/Game Modes", fileName = "GameModes")]
public sealed class GameModeList : ScriptableObject
{
    [System.Serializable]
    private sealed class Entry
    {
        public SessionGameMode mode;
        [Tooltip("Players see this game in the game choice and can vote for it. Turn off to hide it for a while; its scenes and prefabs stay.")]
        public bool offered = true;
    }

    [SerializeField] private Entry[] modes;

    public bool Offers(SessionGameMode mode)
    {
        foreach (Entry entry in modes)
            if (entry.mode == mode) return entry.offered;
        return false;
    }
}
