using System.Collections.Generic;
using UnityEngine;

public class Sheep : Animal
{
    private Vector3 _initialPosition;

    protected override void Start()
    {
        base.Start();
        _initialPosition = transform.position;
    }

    protected override void InitBrain()
    {
        _actions = new List<IUtilityAction>
        {
            new PatrolAction(),
            new EatAction(),
            new DrinkAction(),
            new RestAction()
        };
    }

    public override void Die()
    {
        //reiniciar las necesidades y posicion cuando reaparezca
        hunger = 0f;
        thirst = 0f;
        energy = 100f;
        transform.position = _initialPosition;

        Debug.Log("[Sheep] me comieron :(");

        if (ResourceRespawner.Instance != null)
        {
            ResourceRespawner.Instance.RespawnAfterDelay(gameObject, 5f);
        }
        else
        {
            base.Die();
        }
    }
}