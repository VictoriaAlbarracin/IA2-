using UnityEngine;

[RequireComponent(typeof(GridEntity))]
public class RestZone : MonoBehaviour
{
    [Header("RestZone")]
    public float restBonus = 1.5f;
    public float recoverySpeed = 15f;

    public void RecoverEnergy(Animal animal)
    {
        animal.energy = Mathf.Clamp(
            animal.energy + recoverySpeed * restBonus * Time.deltaTime,
            0f,
            100f
        );
    }
}