using UnityEngine;

public interface IPlayerViewSource
{
    bool IsLocalPlayer { get; }
    bool HasView { get; }
    Vector3 EyePosition { get; }
    Quaternion EyeRotation { get; }
    float FieldOfView { get; }
    float Aspect { get; }
}

public struct PlayerView
{
    public Vector3 Eye;
    public Quaternion Rotation;
    public float FieldOfView;
    public float Aspect;
    public bool IsRemote;

    public static PlayerView FromCamera(Camera camera) => new PlayerView
    {
        Eye = camera.transform.position,
        Rotation = camera.transform.rotation,
        FieldOfView = camera.fieldOfView,
        Aspect = camera.aspect,
        IsRemote = false
    };
}
