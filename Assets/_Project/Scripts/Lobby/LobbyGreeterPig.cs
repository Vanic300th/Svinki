using UnityEngine;

// Свинка у грузового лифта: стоит лицом к залу и машет, приглашая в лифт.
// Модель та же, что на подиуме итогов (Resources/Pigs/PigAvatar), поза из PigMotion.
[DisallowMultipleComponent]
public sealed class LobbyGreeterPig : MonoBehaviour
{
    private const float PauseSeconds = 1.2f;

    private PigMotion motion;
    private GameObject pig;

    public void Build(long appearance)
    {
        var prefab = Resources.Load<GameObject>("Pigs/PigAvatar");
        if (prefab == null) return;
        pig = Instantiate(prefab, transform, false);
        pig.name = "Greeter pig";
        motion = pig.GetComponent<PigMotion>();
        if (motion != null) motion.enabled = false;
        pig.GetComponent<PigAppearance>()?.Apply(appearance);
        foreach (Transform part in pig.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = gameObject.layer;
    }

    private void LateUpdate()
    {
        if (motion == null) return;
        float wave = PigMotion.Duration(PigEmote.Wave);
        float age = Mathf.Repeat(Time.time, wave + PauseSeconds);
        PigEmote emote = age < wave ? PigEmote.Wave : PigEmote.None;
        motion.ApplyRunwayPose(0f, Vector3.zero, 0f, true, 0f, emote, age, Time.deltaTime, Time.time);
    }
}
