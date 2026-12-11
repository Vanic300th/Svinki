using FishNet.Object;
using FishNet.Transporting;
using UnityEngine;

public sealed partial class NetworkPlayer
{
    private float nextChatAllowed;
    private VoicePlayback voicePlayback;
    private float voiceBudget=8,voiceBudgetAt,lastVoiceAt=-10;
    private ushort lastVoiceSequence;
    public int RelayedVoiceFrames { get; private set; }
    public void SendVoice(ushort sequence,byte[] packet)
    { if(IsOwner&&IsClientStarted)VoiceServerRpc(sequence,packet); }
    [ServerRpc(RequireOwnership = true)]
    private void VoiceServerRpc(ushort sequence,byte[] packet,Channel channel=Channel.Unreliable)
    {
        if(!VoiceCodec.IsValid(packet)||IsDead||NetworkLobby.Instance?.CanCommunicate(this)!=true)return;
        float now=Time.unscaledTime;
        voiceBudget=Mathf.Min(8,voiceBudget+Mathf.Max(0,now-voiceBudgetAt)*60);voiceBudgetAt=now;
        if(voiceBudget<1||now-lastVoiceAt<.5f&&!VoiceCodec.IsNewer(sequence,lastVoiceSequence))return;
        voiceBudget-=1;lastVoiceAt=now;lastVoiceSequence=sequence;RelayedVoiceFrames++;
        VoiceObserversRpc(sequence,packet);
    }
    [ObserversRpc]
    private void VoiceObserversRpc(ushort sequence,byte[] packet,Channel channel=Channel.Unreliable)
    {
        if(IsOwner||!IsClientStarted)return;
        if(voicePlayback==null)voicePlayback=GetComponent<VoicePlayback>()??gameObject.AddComponent<VoicePlayback>();
        voicePlayback.Receive(sequence,packet);
    }
    private const uint EmoteMask = 15u;
    private float emoteUntil, nextEmoteAllowed;
    public void RequestEmote(PigEmote kind) { if (IsOwner) EmoteServerRpc((byte)kind); }
    private void OnEmoteChanged(uint previous, uint next, bool asServer)
    { if (asServer || !IsServerInitialized) pigMotion?.PlayEmote((PigEmote)(next & EmoteMask)); }
    [ServerRpc(RequireOwnership = true)]
    private void EmoteServerRpc(byte kind)
    {
        if (kind < 1 || kind > (byte)PigEmote.LieBack || Time.time < nextEmoteAllowed || NetworkLobby.Instance?.CanCommunicate(this) != true ||
            !PigMotion.CanEmote(GetComponent<PlayerAvatar>())) return;
        nextEmoteAllowed = Time.time + .8f; emoteUntil = Time.time + PigMotion.Duration((PigEmote)kind);
        if (kind == (byte)PigEmote.Ball) { if (ball.Enter()) ballPose.Value = ball.Capture(); return; }
        emote.Value = ((emote.Value & ~EmoteMask) + (EmoteMask + 1u)) | kind;
    }
    public void SendChat(string message)
    {
        if (IsOwner && IsClientStarted) SendChatServerRpc(message);
    }

    [ServerRpc(RequireOwnership = true)]
    private void SendChatServerRpc(string message)
    {
        if (Time.unscaledTime < nextChatAllowed || NetworkLobby.Instance?.CanCommunicate(this) != true) return;
        string clean = PlayerChat.CleanMessage(message);
        if (clean.Length == 0) return;
        nextChatAllowed = Time.unscaledTime + .5f;
        ShowChatObserversRpc(clean);
    }

    [ObserversRpc]
    private void ShowChatObserversRpc(string message) => PlayerChatBubble.Show(gameObject, message);
}
