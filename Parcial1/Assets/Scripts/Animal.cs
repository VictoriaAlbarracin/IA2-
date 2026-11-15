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

    protected virtual void Start()
    {
        InitBrain();
    }

    protected virtual void Update()
    {
        hunger += Time.deltaTime * 3f;
        thirst += Time.deltaTime * 4f;
        energy -= Time.deltaTime * 2f;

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
        if (_actions == null || _actions.Count == 0) return;

        // PARCIAL 1 - Grupo 1 (Where, FirstOrDefault) + Grupo 2 (OrderByDescending)
        _currentAction = _actions
            .Where(action => action.GetScore(this) >= 10f)
            .OrderByDescending(action => action.GetScore(this))
            .FirstOrDefault();

        _currentAction?.Execute(this);
    }

    // =========================================================
    // BÚSQUEDA ESPACIAL CON LINQ (GRUPOS 1, 2, 3) + TUPLA + TIPO ANÓNIMO + AGGREGATE
    // =========================================================
    public GameObject BuscarRecurso<T>(bool evaluateEcosystemFactors, float radius = 15f) where T : Component
    {
        if (spatialGrid == null) return null;

        // TP2 - TUPLA: Límites espaciales (Min y Max) para la consulta AABB
        (Vector3 min, Vector3 max) searchBounds = (
            transform.position + new Vector3(-radius, 0, -radius),
            transform.position + new Vector3(radius, 0, radius)
        );

        var nearbyEntities = spatialGrid.Query(searchBounds.min, searchBounds.max, pos =>
        {
            Vector3 diff = pos - transform.position;
            diff.y = 0;
            return diff.sqrMagnitude <= radius * radius;
        });

        // PARCIAL 1 - Grupo 1 (Where, Select) + Grupo 3 (ToList)
        var filteredResources = nearbyEntities
            .Where(e => e != null && e.gameObject.activeInHierarchy && e.gameObject != this.gameObject)
            .Select(e => e.GetComponent<T>())
            .Where(comp => comp != null)
            .ToList();

        // PARCIAL 1 - Grupo 3 (Any): Verifica si hay al menos un recurso válido
        if (!filteredResources.Any()) return null;

        // Si es una búsqueda simple (ej. agua o descanso), devolvemos el más cercano
        if (!evaluateEcosystemFactors)
        {
            // PARCIAL 1 - Grupo 2 (OrderBy) + Grupo 1 (FirstOrDefault)
            return filteredResources
                .OrderBy(r => Vector3.Distance(transform.position, r.transform.position))
                .FirstOrDefault()?.gameObject;
        }

        // TP2 - TIPO ANÓNIMO + PARCIAL 1 (Grupo 1: Select, Take | Grupo 2: OrderByDescending)
        // Evaluamos hasta los 5 candidatos más prometedores combinando nutrición, distancia y energía
        var evaluatedCandidates = filteredResources
            .Select(res =>
            {
                float dist = Vector3.Distance(transform.position, res.transform.position);
                float nutritionValue = 0f;

                if (res is Food food) nutritionValue = food.nutrition;
                else if (res is Meat meat) nutritionValue = meat.nutrition;
                else if (res is Sheep) nutritionValue = 65f;

                float energyCost = dist * (100f / Mathf.Max(energy, 10f));
                float finalUtility = (nutritionValue * 2f) - dist - (energyCost * 0.5f);

                // Tipo Anónimo con los datos tácticos del recurso
                return new
                {
                    TargetObject = res.gameObject,
                    Distance = dist,
                    Nutrition = nutritionValue,
                    UtilityScore = finalUtility
                };
            })
            .OrderByDescending(c => c.UtilityScore) // Grupo 2
            .Take(5)                               // Grupo 1
            .ToList();                             // Grupo 3

        // TP2 - AGGREGATE: Combina los candidatos evaluados comparando su puntaje compuesto
        var bestCandidate = evaluatedCandidates.Aggregate((bestSoFar, current) =>
            current.UtilityScore > bestSoFar.UtilityScore ? current : bestSoFar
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
        // PARCIAL 1 - Grupo 3 (OfType) + Grupo 1 (FirstOrDefault)
        var patrol = _actions.OfType<PatrolAction>().FirstOrDefault();
        patrol?.Execute(this);
    }

    public virtual void Die()
    {
        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}