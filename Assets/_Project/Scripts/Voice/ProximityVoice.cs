using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-150)]
public sealed class ProximityVoice : MonoBehaviour
{
    public static ProximityVoice Instance { get; private set; }
#if UNITY_EDITOR || DEBUG
    public bool TestCaptureSuppressed { get; set; }
#endif
    private const string PushIdle = "HOLD B · VOICE · 25 m", ActivationIdle = "VOICE ACTIVATION · 25 m";
    private const float ActivationLevel = .015f, ActivationHold = .5f, RetrySeconds = 3f;
    public bool IsTransmitting => microphone != null && live;
    public string Status { get; private set; } = PushIdle;
    private static string IdleStatus => VoiceSettings.Activation ? ActivationIdle : PushIdle;
    private float openUntil, nextAttempt;
    private bool live;
    private AudioClip microphone;
    private string device;
    private int cursor, stepIndex;
    private ushort sequence;
    private float lastAdvance, lastPump;
    private int lastPosition;
    private bool requesting;
    private float[] captured;
    private int captureFrames;
    private readonly float[] frame = new float[VoiceCodec.FrameSamples];
    [SerializeField, Tooltip("Push-to-talk status in the corner of the screen. May stay empty when a shared key hint row shows it.")] private TMP_Text label;
    [SerializeField] private Color idleColor = new Color(.76f, .85f, .89f);
    [SerializeField] private Color liveColor = new Color(.4f, 1, .73f);
    private NetworkPlayer speaker;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public static bool CanTransmit(NetworkPlayer player)
    {
        var lobby = NetworkLobby.Instance;
        return player != null && player.IsOwner && player.IsClientStarted && !player.IsDead && lobby != null && !lobby.Offline
            && (lobby.Snapshot.phase == SessionPhase.Round || lobby.Snapshot.phase == SessionPhase.Lobby) && lobby.Results == null
            && !WindowInput.OverlayBlocksInput && !lobby.IsSpectator && !lobby.MenuVisible;
    }

    private void Update()
    {
        NetworkPlayer local = null;
        foreach (var avatar in PlayerRegistry.Players)
            if (avatar != null && avatar.IsLocal)
            {
                local = avatar.GetComponent<NetworkPlayer>();
                break;
            }
        bool push = Keyboard.current?.bKey.isPressed == true;
        bool wanted = (push || VoiceSettings.Activation) && CanTransmit(local) && Application.isFocused;
#if UNITY_EDITOR || DEBUG
        wanted &= !TestCaptureSuppressed;
#endif
        if (speaker != local)
        {
            StopCapture();
            speaker = local;
        }
        if (!wanted)
        {
            StopCapture();
            if (Keyboard.current?.bKey.wasReleasedThisFrame == true || Status == PushIdle || Status == ActivationIdle) Status = IdleStatus;
        }
        else if (microphone == null && !requesting && (Time.unscaledTime >= nextAttempt || Keyboard.current?.bKey.wasPressedThisFrame == true))
        {
            nextAttempt = Time.unscaledTime + RetrySeconds;
            StartCoroutine(BeginCapture());
        }
        if (wanted && microphone != null) Pump(push);
        if (label == null) return;
        bool visible = local != null && NetworkLobby.Instance != null && NetworkLobby.Instance.Results == null
            && !NetworkLobby.Instance.MenuVisible && !PlayerChat.IsOpen && !EmoteWheel.IsOpen;
        if (label.gameObject.activeSelf != visible) label.gameObject.SetActive(visible);
        GameLanguage.Set(label, local != null && local.IsDead ? "VOICE MUTED · SPECTATING" : Status);
        label.color = IsTransmitting ? liveColor : idleColor;
    }

    private IEnumerator BeginCapture()
    {
        requesting = true;
#if UNITY_STANDALONE_OSX || UNITY_IOS || UNITY_EDITOR_OSX
        if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
        {
            Status = "ALLOW MICROPHONE ACCESS TO USE VOICE";
            yield return Application.RequestUserAuthorization(UserAuthorization.Microphone);
            if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
            {
                Status = "MICROPHONE PERMISSION REQUIRED";
                requesting = false;
                yield break;
            }
        }
#endif
        requesting = false;
        if (!CanTransmit(speaker) || !VoiceSettings.Activation && Keyboard.current?.bKey.isPressed != true || !Application.isFocused) yield break;
        if (Microphone.devices.Length == 0)
        {
            Status = "NO MICROPHONE FOUND";
            yield break;
        }
        device = Microphone.devices[0];
        Microphone.GetDeviceCaps(device, out int minRate, out int maxRate);
        int rate = VoiceCodec.SampleRate;
        if (minRate > 0) rate = Mathf.Max(rate, minRate);
        if (maxRate > 0) rate = Mathf.Min(rate, maxRate);
        try { microphone = Microphone.Start(device, true, 1, rate); }
        catch (System.Exception) { Status = "MICROPHONE UNAVAILABLE"; }
        if (microphone == null)
        {
            Status = "MICROPHONE UNAVAILABLE";
            yield break;
        }
        if (microphone.channels < 1 || microphone.channels > 8 || microphone.frequency < 8000 || microphone.frequency > 96000)
        {
            StopCapture();
            Status = "MICROPHONE FORMAT UNAVAILABLE";
            yield break;
        }
        captureFrames = Mathf.RoundToInt(microphone.frequency * .02f);
        captured = new float[captureFrames * microphone.channels];
        cursor = stepIndex = lastPosition = 0;
        lastAdvance = lastPump = Time.unscaledTime;
        Status = "STARTING MICROPHONE…";
    }

    private void Pump(bool push)
    {
        int position = Microphone.GetPosition(device);
        if (position < 0)
        {
            StopCapture();
            Status = "MICROPHONE DISCONNECTED";
            return;
        }
        if (position != lastPosition)
        {
            lastAdvance = Time.unscaledTime;
            lastPosition = position;
        }
        if (Time.unscaledTime - lastAdvance > 2)
        {
            StopCapture();
            Status = "NO MICROPHONE INPUT";
            return;
        }
        if (Time.unscaledTime - lastPump > .4f)
        {
            cursor = position;
            stepIndex = 0;
        }
        lastPump = Time.unscaledTime;
        int available = (position - cursor + microphone.samples) % microphone.samples;
        if (available > captureFrames * 5)
        {
            cursor = (position - captureFrames * 5 + microphone.samples) % microphone.samples;
            available = captureFrames * 5;
        }
        int sent = 0;
        while (available >= captureFrames && sent++ < 5)
        {
            if (!microphone.GetData(captured, cursor))
            {
                StopCapture();
                Status = "MICROPHONE READ FAILED";
                return;
            }
            VoiceCodec.DownmixResample(captured, microphone.channels, frame);
            if (push || Loud(frame)) openUntil = Time.unscaledTime + ActivationHold;
            live = Time.unscaledTime < openUntil;
            if (live) speaker.SendVoice(sequence++, VoiceCodec.Encode(frame, ref stepIndex));
            cursor = (cursor + captureFrames) % microphone.samples;
            available -= captureFrames;
            Status = !live ? ActivationIdle : push ? "MIC LIVE · B TO TALK · 25 m" : "MIC LIVE · 25 m";
        }
    }

    private static bool Loud(float[] samples)
    {
        float sum = 0f;
        foreach (float sample in samples) sum += sample * sample;
        return sum > ActivationLevel * ActivationLevel * samples.Length;
    }

    private void StopCapture()
    {
        live = false;
        openUntil = 0f;
        if (microphone == null) return;
        Microphone.End(device);
        Destroy(microphone);
        microphone = null;
        cursor = stepIndex = 0;
        if (Status.StartsWith("MIC LIVE") || Status.StartsWith("STARTING")) Status = IdleStatus;
    }

    private void OnApplicationFocus(bool focus) { if (!focus) StopCapture(); }
    private void OnDisable() => StopCapture();

    private void OnDestroy()
    {
        StopCapture();
        if (Instance == this) Instance = null;
    }
}
