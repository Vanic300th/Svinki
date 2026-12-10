using FishNet;
using UnityEngine;

public sealed class RoomPhysics : MonoBehaviour
{
    private void OnEnable()
    {
        if (InstanceFinder.TimeManager != null)
            InstanceFinder.TimeManager.OnPrePhysicsSimulation += Simulate;
    }

    private void OnDisable()
    {
        if (InstanceFinder.TimeManager != null)
            InstanceFinder.TimeManager.OnPrePhysicsSimulation -= Simulate;
    }

    private void Simulate(float deltaTime)
    {
        if (InstanceFinder.IsServerStarted)
        {
            var physicsScene = gameObject.scene.GetPhysicsScene();
            if (physicsScene.IsValid() && physicsScene != Physics.defaultPhysicsScene) physicsScene.Simulate(deltaTime);
        }
    }
}
