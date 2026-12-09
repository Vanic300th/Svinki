using UnityEngine;

[DisallowMultipleComponent]
public sealed class ProjectSvinSpin : MonoBehaviour
{
    [SerializeField, Tooltip("Seconds for one full turn. The part turns clockwise while this component is enabled.")] private float secondsPerTurn = 1;

    private void Update()
    {
        if (secondsPerTurn <= 0) return;
        transform.Rotate(0, 0, -360f / secondsPerTurn * Time.unscaledDeltaTime);
    }
}
