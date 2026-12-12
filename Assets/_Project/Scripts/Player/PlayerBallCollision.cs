using UnityEngine;

public sealed class PlayerBallCollision : MonoBehaviour
{
    public PlayerBallForm Owner { get; set; }
    private void OnCollisionEnter(Collision collision) => Owner?.Hit(collision);
}
