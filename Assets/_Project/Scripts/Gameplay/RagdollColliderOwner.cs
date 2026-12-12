using UnityEngine;

public sealed class RagdollColliderOwner : MonoBehaviour
{
    [SerializeField] private GameObject owner;
    public GameObject Owner => owner;
}
