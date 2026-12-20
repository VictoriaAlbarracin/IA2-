
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[RequireComponent(typeof(GridEntity))]
public abstract class Animal : MonoBehaviour
{
    [Header("Necesidades Básicas")]
    public float hunger = 0f;
    public float thirst = 0f;
    public float energy = 100f;

    [Header("Velocidad de Movimiento")]
    public float speed = 3.5f;

    [Header("Comportamiento Autónomo")]
    public Transform[] waypoints;

    public SpatialGrid spatialGrid;

    protected List<IUtilityAction> _actions;
    protected IUtilityAction _currentAction;
    public IUtilityAction CurrentAction => _currentAction;

    protected virtual void Start()
    {
        InitBrain();
    }

    protected virtual void Update()
    {
        hunger += Time.deltaTime * 2f;
        thirst += Time.deltaTime * 3f;
        energy -= Time.deltaTime * 1.5f;

        hunger = Mathf.Clamp(hunger, 0f, 100f);
        thirst = Mathf.Clamp(thirst, 0f, 100f);
        energy = Mathf.Clamp(energy, 0f, 100f);

        if (hunger >= 100f || thirst >= 100f)
        {
            Die();
            return;
        }

        EvaluateAction();
    }

    protected abstract void InitBrain();

    protected virtual void EvaluateAction()
    {
        if (_actions == null || _actions.Count == 0)
            return;

        _currentAction = _actions
            .Where(action => action.GetScore(this) >= 10f)
            .OrderByDescending(action => action.GetScore(this))
            .FirstOrDefault();

        _currentAction?.Execute(this);
    }

    public GameObject BuscarRecurso<T>(
        bool evaluateEcosystemFactors,
        float radius = 15f
    ) where T : Component
    {
        if (spatialGrid == null)
            return null;

        // Tupla con los limites de busqueda
        (Vector3 min, Vector3 max) searchBounds = (
            transform.position + new Vector3(-radius, 0, -radius),
            transform.position + new Vector3(radius, 0, radius)
        );

        var nearbyEntities = spatialGrid.Query(
            searchBounds.min,
            searchBounds.max,
            pos =>
            {
                Vector3 diff = pos - transform.position;
                diff.y = 0;

                return diff.sqrMagnitude <= radius * radius;
            }
        );

        var filteredResources = nearbyEntities
            .Where(e =>
                e != null &&
                e.gameObject.activeInHierarchy &&
                e.gameObject != this.gameObject
            )
            .Select(e => e.GetComponent<T>())
            .Where(comp => comp != null)
            .ToList();

        if (!filteredResources.Any())
            return null;

        if (!evaluateEcosystemFactors)
        {
            return filteredResources
                .OrderBy(r => Vector3.Distance(
                    transform.position,
                    r.transform.position
                ))
                .FirstOrDefault()?.gameObject;
        }

        // Evaluamos los candidatos
        var evaluatedCandidates = filteredResources
            .Select(res =>
            {
                float dist = Vector3.Distance(
                    transform.position,
                    res.transform.position
                );

                float nutritionValue = 0f;

                if (res is Food food)
                    nutritionValue = food.nutrition;

                else if (res is Meat meat)
                    nutritionValue = meat.nutrition;

                else if (res is Sheep)
                    nutritionValue = 65f;

                float energyCost = dist * (100f / Mathf.Max(energy, 10f));

                float finalUtility =
                    (nutritionValue * 2f) - dist - (energyCost * 0.5f);

                // Tipo anonimo con los datos necesarios
                return new
                {
                    TargetObject = res.gameObject,
                    UtilityScore = finalUtility
                };
            })
            .OrderByDescending(c => c.UtilityScore)
            .Take(5)
            .ToList();

        // Aggregate: selecciona el candidato con mayor utilidad
        var bestCandidate = evaluatedCandidates.Aggregate(
            (bestSoFar, current) =>
                current.UtilityScore > bestSoFar.UtilityScore
                    ? current
                    : bestSoFar
        );

        return bestCandidate?.TargetObject;
    }

    public void Movement(Vector3 objective)
    {
        objective.y = transform.position.y;

        transform.position = Vector3.MoveTowards(
            transform.position,
            objective,
            speed * Time.deltaTime
        );
    }

    public void ExecuteFallbackPatrol()
    {
        var patrol = _actions
            .OfType<PatrolAction>()
            .FirstOrDefault();

        patrol?.Execute(this);
    }

    public virtual void Die()
    {
        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}
