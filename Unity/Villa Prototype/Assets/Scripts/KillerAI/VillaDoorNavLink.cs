using UnityEngine;
using FamiliarDread;

/// <summary>Verknüpft einen NavMeshLink mit der Tür, die beim Durchqueren geöffnet werden soll.</summary>
public class VillaDoorNavLink : MonoBehaviour
{
    [Tooltip("Die Tür, die dieser NavMeshLink überquert.")]
    public VillaDoor door;
}
