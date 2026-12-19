using UnityEngine;

[RequireComponent(typeof(GridEntity))]
public class HunterMedicine : MonoBehaviour
{
    [Min(0f)] public float respawnDelay = 15f;
}