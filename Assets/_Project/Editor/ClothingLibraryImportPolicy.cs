using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Svinki/Clothing import policy")]
public sealed class ClothingLibraryImportPolicy : ScriptableObject
{
    [Tooltip("Only these definitions are rebuilt and admitted to the player catalog automatically.")]
    public ClothingDefinition[] approvedDefinitions = Array.Empty<ClothingDefinition>();

    [Tooltip("Allow deliberately selected unrigged models. Existing compatibility IDs do not need this enabled.")]
    public bool allowLegacyModels;
}
