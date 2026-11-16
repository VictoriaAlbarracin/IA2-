using UnityEngine;

public class EatAction : IUtilityAction
{
    public string Name => "Eat";

    public float GetScore(Animal animal) => animal.hunger;

    public void Execute(Animal animal)
    {
        GameObject targetFood = animal.BuscarRecurso<Food>(true);

        if (targetFood == null)
        {
            animal.ExecuteFallbackPatrol();
            return;
        }

        if (Vector3.Distance(animal.transform.position, targetFood.transform.position) < 1.5f)
        {
            Food food = targetFood.GetComponent<Food>();
            if (food != null)
            {
                animal.hunger -= food.nutrition;
                animal.hunger = Mathf.Max(animal.hunger, 0f);
                Debug.Log("(OVEJA) ya comi ñamñam");
            }

            //oculta la comida y la reactiva dsp de 5 segundos
            if (ResourceRespawner.Instance != null)
                ResourceRespawner.Instance.RespawnAfterDelay(targetFood, 5f);
            else
                targetFood.SetActive(false);
        }
        else
        {
            animal.Movement(targetFood.transform.position);
        }
    }
}