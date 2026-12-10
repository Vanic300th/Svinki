using UnityEngine;

public static class WindowInput
{
    private static int escapeFrame = -1;

    public static bool EscapeConsumed => escapeFrame == Time.frameCount;

    public static bool OverlayBlocksInput =>
        HowToPlay.BlocksInput || PhotoAlbum.BlocksInput || PlayerChat.BlocksInput || EmoteWheel.BlocksInput;

    public static void ConsumeEscape() => escapeFrame = Time.frameCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => escapeFrame = -1;
}
