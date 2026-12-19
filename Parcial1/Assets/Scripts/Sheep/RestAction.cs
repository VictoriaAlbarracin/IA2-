using UnityEngine;

public class RestAction : IUtilityAction
{
    public string Name => "Rest";

    public float GetScore(Animal animal)
    {
        // Priorizar necesidades urgentes
        if (animal.thirst >= 70f || animal.hunger >= 85f)
            return 0f;

        // Mantener la accion hasta recuperar la energia
        if (animal.CurrentAction == this && animal.energy < 99f)
            return 1000f;

        if (animal.energy <= 30f)
            return 1000f;

        return 100f - animal.energy;
    }

    public void Execute(Animal animal)
    {
        GameObject restZone =
            animal.BuscarRecurso<RestZone>(false, 50f);

        if (restZone == null)
        {
            animal.ExecuteFallbackPatrol();
            return;
        }

        Vector3 targetPosition = restZone.transform.position;
        targetPosition.y = animal.transform.position.y;

        if (Vector3.Distance(animal.transform.position, targetPosition) > 2f)
        {
            animal.Movement(targetPosition);
        }
        else
        {
            RestZone zone = restZone.GetComponent<RestZone>();

            zone.RecoverEnergy(animal);

            if (animal.energy >= 99f)
            {
                animal.energy = 100f;
                Debug.Log("[Sheep] Energia recuperada");
            }
        }
    }
}