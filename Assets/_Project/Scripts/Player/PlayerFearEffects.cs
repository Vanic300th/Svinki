using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Local feedback only; damage is still decided by the mannequin on the host.</summary>
[DefaultExecutionOrder(320)]
public sealed class PlayerFearEffects : MonoBehaviour
{
    public const float DangerRadius = 5;
    public static PlayerFearEffects Instance { get; private set; }

    [SerializeField, Tooltip("Looping heartbeat that grows louder and faster near a mannequin.")] private AudioSource heartbeat;
    [SerializeField, Tooltip("Red edges of the screen.")] private Image edge;
    [SerializeField] private Color edgeColor = new Color(.45f, .015f, .025f);

    private MannequinBrain[] mannequins;
    private float danger, sampledDanger, nextSample, scareUntil;
    private Vector3 scareDirection;
    public float Danger => danger;
    public int Scares { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        edge.color = Color.clear;
    }
    private void OnEnable() { SceneManager.sceneLoaded += SceneLoaded; Scan(); }
    private void SceneLoaded(Scene scene, LoadSceneMode mode) => Scan();
    private void Scan() => mannequins = FindObjectsByType<MannequinBrain>(FindObjectsInactive.Exclude);
    public void Hit(Vector3 direction)
    {
        Scares++; scareUntil = Time.unscaledTime + .48f; scareDirection = -direction.normalized;
        sampledDanger = 1;
    }
    private void LateUpdate()
    {
        var eye = Camera.main;
        var player = PlayerRegistry.Players.FirstOrDefault(p => p != null && p.IsLocal && p.IsAlive);
        bool playing = player != null && eye != null && player.gameObject.scene == eye.gameObject.scene && NetworkLobby.Instance?.Results == null && NetworkLobby.Instance?.MenuVisible != true;
        if (Time.unscaledTime >= nextSample)
        {
            nextSample = Time.unscaledTime + .12f; sampledDanger = 0;
            if (playing && mannequins != null) foreach (var m in mannequins)
            {
                if (m == null || m.gameObject.scene != player.gameObject.scene || !m.gameObject.activeInHierarchy ||
                    m.GetComponent<NetworkMannequinAuthority>()?.RoundActive == false || m.GetComponent<MannequinStun>()?.IsStunned == true) continue;
                float distance = Vector3.Distance(player.Position, m.transform.position);
                sampledDanger = Mathf.Max(sampledDanger, 1 - Mathf.Clamp01(distance / DangerRadius));
            }
        }
        danger = Mathf.MoveTowards(danger, playing ? sampledDanger : 0, Time.unscaledDeltaTime * 2);
        heartbeat.volume = danger * .42f; heartbeat.pitch = Mathf.Lerp(.8f, 1.7f, danger);
        if (danger > .02f && !heartbeat.isPlaying) heartbeat.Play(); else if (danger <= .02f && heartbeat.isPlaying) heartbeat.Stop();
        float scare = Mathf.Clamp01((scareUntil - Time.unscaledTime) / .48f);
        var tint = edgeColor; tint.a = Mathf.Clamp01(danger * .48f + scare * .8f); edge.color = tint;
        if (eye != null && (playing || scare > 0))
        {
            float amount = danger * .18f + scare * 1.8f;
            var view = eye.transform;
            view.rotation *= Quaternion.Euler(Mathf.Sin(Time.unscaledTime * 29) * amount, 0, Mathf.Sin(Time.unscaledTime * 37) * amount);
            if (scare > 0 && scareDirection.sqrMagnitude > .1f)
                view.rotation = Quaternion.Slerp(view.rotation, Quaternion.LookRotation(scareDirection + Vector3.up * .12f), scare * .45f);
        }
    }
    private void OnDisable() { SceneManager.sceneLoaded -= SceneLoaded; if (heartbeat != null) heartbeat.Stop(); if (edge != null) edge.color = Color.clear; }
    private void OnDestroy() { if (Instance == this) Instance = null; }
}
