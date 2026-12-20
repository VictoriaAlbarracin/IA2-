using System;
using System.Collections.Generic;
using UnityEngine;
using IA2;
using System.Linq;

[RequireComponent(typeof(HunterPlanner))]
public class Hunter : Animal
{
    public enum HunterTrigger { Move, Perform, Completed, Failed }

    [Header("Detection and execution")]
    [SerializeField] private float _detectionRadius = 15f;
    [SerializeField] private float _resourceSearchRadius = 100f;
    [SerializeField] private float _interactionRange = 2f;
    [Min(0.1f)]
    [SerializeField] private float _planningInterval = 0.5f;
    [Min(1f)]
    [SerializeField] private float _actionTimeout = 20f;

    [Header("Needs")]
    [SerializeField] private float _hungerThreshold = 30f;
    [SerializeField] private float _thirstThreshold = 40f;
    [SerializeField] private float _criticalThirstThreshold = 60f;
    [SerializeField] private float _emergencyHungerThreshold = 85f;
    [SerializeField] private float _cookedNutrition = 65f;
    [SerializeField] private float _rawNutrition = 45f;
    [SerializeField] private float _sheepMeatNutrition = 45f;
    [Min(0f)]
    [SerializeField] private float _cookingDuration = 2f;
    [Min(0f)]
    [SerializeField] private float _sickEnergyLoss = 3f;
    [SerializeField] private float _medicineHungerReduction = 40f;

    [Header("Rest")]
    [SerializeField] private float _restThreshold = 30f;

    private bool _isResting;
    private GameObject _restTarget;

    [Header("Inventory and health")]
    [SerializeField] private bool _hasWeapon;
    [SerializeField] private bool _hasRawMeat;
    [SerializeField] private bool _hasCookedMeat;
    [SerializeField] private bool _isSick;
    [SerializeField] private GameObject _equippedWeaponVisual;
    [SerializeField] private GameObject _sickVisual;

    [Header("GOAP Debug")]
    [SerializeField] private string _currentGoalName;
    [SerializeField] private string _currentActionName;

    private HunterPlanner _planner;
    private EventFSM<HunterTrigger> _fsm;
    private Queue<GoapAction> _plan = new Queue<GoapAction>();
    private HunterGoal _currentGoal;
    private GoapAction _currentGoapAction;

    private GameObject _currentTarget;
    private GameObject _wolfTarget;
    private GameObject _sheepTarget;
    private GameObject _meatTarget;
    private GameObject _waterTarget;
    private GameObject _weaponTarget;
    private GameObject _campfireTarget;
    private GameObject _medicineTarget;

    // Flags de cumplimiento del plan actual; inventario y salud persisten entre planes.
    private bool _hasEaten;
    private bool _hasDrunk;
    private float _nextPlanningTime;
    private float _nextUrgencyCheckTime;
    private float _actionStartTime;
    private float _performStartTime;

    private PatrolAction _patrolAction;
    private RestAction _restAction;

    private Dictionary<string, Func<GameObject>> _actionTargets;
    private Dictionary<string, Action<GameObject>> _performActions;

    public event Action OnActionCompleted;
    public event Action<string> OnActionFailed;

    #region Debug del GOAP 
    public string DebugGoal =>
    string.IsNullOrEmpty(_currentGoalName)
        ? "Sin objetivo GOAP"
        : _currentGoalName;

    public string DebugAction =>
        _currentGoapAction == null
            ? "Sin accion GOAP"
            : $"{_currentGoapAction.Name} (Costo: {_currentGoapAction.Cost})";

    public string DebugPlan { get; private set; } = "Sin plan";

    public float DebugPlanCost { get; private set; }

    public string DebugPlanStatus { get; private set; } = "Esperando";

    #endregion
    protected override void InitBrain()
    {
        _planner = GetComponent<HunterPlanner>();
        _currentGoalName = string.Empty;
        _currentActionName = string.Empty;

        _patrolAction = new PatrolAction();
        _restAction = new RestAction();
        _actions = new List<IUtilityAction> { _patrolAction, _restAction };

        ConfigureActions();
        ConfigureFSM();

        OnActionCompleted += CompleteAction;
        OnActionFailed += FailAction;

        SetVisual(_equippedWeaponVisual, _hasWeapon);
        SetVisual(_sickVisual, _isSick);
    }
    private void ConfigureActions()
    {
        // Las acciones con objetivo fisico necesitan desplazamiento.
        // Comer utiliza el inventario y no necesita target.
        _actionTargets = new Dictionary<string, Func<GameObject>>
        {
            { "PickUpWeapon", () => _weaponTarget },
            { "AttackWolf", () => _wolfTarget },
            { "HuntSheep", () => _sheepTarget },
            { "CollectMeat", () => _meatTarget },
            { "CookMeat", () => _campfireTarget },
            { "TakeMedicine", () => _medicineTarget },
            { "DrinkWater", () => _waterTarget }
        };

        _performActions = new Dictionary<string, Action<GameObject>>
        {
            { "PickUpWeapon", PickUpWeapon },
            { "AttackWolf", AttackWolf },
            { "HuntSheep", HuntSheep },
            { "CollectMeat", CollectMeat },
            { "CookMeat", CookMeat },
            { "EatRawMeat", EatRawMeat },
            { "EatCookedMeat", EatCookedMeat },
            { "TakeMedicine", TakeMedicine },
            { "DrinkWater", DrinkWater }
        };
    }
    private void ConfigureFSM()
    {
        var idle = new State<HunterTrigger>("Idle");
        var move = new State<HunterTrigger>("Move");
        var perform = new State<HunterTrigger>("Perform");

        idle.OnUpdate += IdleUpdate;
        move.OnUpdate += MoveUpdate;
        perform.OnEnter += trigger => _performStartTime = Time.time;
        perform.OnUpdate += PerformUpdate;

        StateConfigurer.Create(idle)
            .SetTransition(HunterTrigger.Move, move)
            .SetTransition(HunterTrigger.Perform, perform)
            .Done();

        StateConfigurer.Create(move)
            .SetTransition(HunterTrigger.Perform, perform)
            .SetTransition(HunterTrigger.Failed, idle)
            .Done();

        StateConfigurer.Create(perform)
            .SetTransition(HunterTrigger.Completed, idle)
            .SetTransition(HunterTrigger.Failed, idle)
            .Done();

        _fsm = new EventFSM<HunterTrigger>(idle);
    }

    protected override void EvaluateAction()
    {
        // Consecuencia de estar enfermo.
        if (_isSick)
        {
            energy = Mathf.Max(
                0f,
                energy - _sickEnergyLoss * Time.deltaTime
            );
        }

        // Comprobar necesidades urgentes a intervalos.
        if (Time.time >= _nextUrgencyCheckTime)
        {
            _nextUrgencyCheckTime = Time.time + _planningInterval;

            if (CheckUrgentNeeds())
                return;
        }

        _fsm?.Update();
    }

    private bool CheckUrgentNeeds()
    {
        // No hay un plan activo para cancelar.
        if (string.IsNullOrEmpty(_currentGoalName))
            return false;

        // La sed critica puede interrumpir cualquier otro goal,
        // siempre que haya agua disponible en el entorno.
        if (thirst >= _criticalThirstThreshold &&
            _currentGoal != HunterGoal.SatisfyThirst)
        {
            GameObject water =
                BuscarRecurso<Water>(false, _resourceSearchRadius);

            if (IsValidTarget(water))
            {
                OnActionFailed?.Invoke(
                    "Sed critica: prioridad de supervivencia"
                );

                return true;
            }
        }
        // Cambiar de alimentacion segura a alimentacion de emergencia.
        if (hunger >= _emergencyHungerThreshold &&
            _currentGoal == HunterGoal.SatisfyHunger &&
            !_hasEaten)
        {
            OnActionFailed?.Invoke(
                "Hambre critica: se requiere un nuevo plan"
            );

            return true;
        }

        return false;
    }

    private void IdleUpdate()
    {
        if (_plan.Count > 0)
        {
            StartNextAction();
            return;
        }

        // Mantener el descanso hasta recuperar energia
        if (TryRest())
            return;

        if (Time.time >= _nextPlanningTime)
        {
            _nextPlanningTime = Time.time + _planningInterval;

            if (TryCreatePlan())
            {
                StartNextAction();
                return;
            }
        }

        _patrolAction.Execute(this);
    }
    private void ObserveWorld()
    {
        _wolfTarget = BuscarRecurso<Wolf>(false, _detectionRadius);
        _sheepTarget = BuscarRecurso<Sheep>(false, _resourceSearchRadius);
        _meatTarget = BuscarRecurso<Meat>(false, _resourceSearchRadius);
        _waterTarget = BuscarRecurso<Water>(false, _resourceSearchRadius);
        _weaponTarget = BuscarRecurso<HunterWeapon>(false, _resourceSearchRadius);
        _campfireTarget = BuscarRecurso<HunterCampfire>(false, _resourceSearchRadius);
        _medicineTarget = BuscarRecurso<HunterMedicine>(false, _resourceSearchRadius);
    }

    private GoapState CaptureWorldState()
    {
        var state = new GoapState();

        state.worldState.values = new Dictionary<string, bool>
        {
            { "HasWeapon", _hasWeapon },
            { "WeaponAvailable", IsValidTarget(_weaponTarget) },
            { "WolfDetected", IsValidTarget(_wolfTarget) },
            { "SheepAvailable", IsValidTarget(_sheepTarget) },
            { "MeatAvailable", IsValidTarget(_meatTarget) },
            { "CampfireAvailable", IsValidTarget(_campfireTarget) },
            { "MedicineAvailable", IsValidTarget(_medicineTarget) },
            { "WaterAvailable", IsValidTarget(_waterTarget) },
            { "Hungry", hunger >= _hungerThreshold },
            { "Thirsty", thirst >= _thirstThreshold },
            { "HasRawMeat", _hasRawMeat },
            { "HasCookedMeat", _hasCookedMeat },
            { "HasEaten", _hasEaten },
            { "HasDrunk", _hasDrunk },
            { "IsSick", _isSick }
        };

        return state;
    }

    // El orden de prioridad selecciona el goal; A* elige las acciones para cumplirlo.
    private IEnumerable<HunterGoal> SelectGoals()
    {
        bool canAcquireWeapon = _hasWeapon || IsValidTarget(_weaponTarget);
        bool foodAvailable = _hasRawMeat || _hasCookedMeat
            || IsValidTarget(_meatTarget)
            || (canAcquireWeapon && IsValidTarget(_sheepTarget));

        bool thirsty = thirst >= _thirstThreshold && IsValidTarget(_waterTarget);
        bool criticalHunger = hunger >= _emergencyHungerThreshold && foodAvailable;
        bool hungry = hunger >= _hungerThreshold && foodAvailable;

        if (thirsty && thirst >= _criticalThirstThreshold)
            yield return HunterGoal.SatisfyThirst;

        if (criticalHunger)
            yield return HunterGoal.EmergencyHunger;

        if (thirsty && thirst < _criticalThirstThreshold)
            yield return HunterGoal.SatisfyThirst;

        if (hungry && !criticalHunger && hunger >= 70f)
            yield return HunterGoal.SatisfyHunger;

        if (_isSick && IsValidTarget(_medicineTarget))
            yield return HunterGoal.RecoverHealth;

        if (IsValidTarget(_wolfTarget) && canAcquireWeapon)
            yield return HunterGoal.ProtectTerritory;

        if (hungry && !criticalHunger && hunger < 70f)
            yield return HunterGoal.SatisfyHunger;
    }

    private bool TryCreatePlan()
    {
        ObserveWorld();
        _hasEaten = false;
        _hasDrunk = false;

        GoapState initial = CaptureWorldState();

        // Si no existe plan para un goal, permite intentar el siguiente.
        foreach (HunterGoal goal in SelectGoals())
        {
            Queue<GoapAction> candidate = _planner.BuildPlan(initial, goal);

            if (candidate == null || candidate.Count == 0)
                continue;

            _plan = candidate;
            _currentGoal = goal;
            _currentGoalName = goal.ToString();
            DebugPlan = string.Join("\n", candidate.Select(action => $"{action.Name} - Costo: {action.Cost}"
            ));

            DebugPlanCost = candidate.Sum(action => action.Cost);

            DebugPlanStatus = "En ejecucion";
            return true;
        }

        return false;
    }

    private void StartNextAction()
    {
        _currentGoapAction = _plan.Dequeue();
        _currentActionName = _currentGoapAction.Name;
        _actionStartTime = Time.time;

        GoapState current = CaptureWorldState();
        if (!_performActions.ContainsKey(_currentActionName)
            || !HunterPlanner.Matches(current, _currentGoapAction.preconditions)
            || !_currentGoapAction.Preconditions(current))
        {
            OnActionFailed?.Invoke("Precondiciones invalidas: " + _currentActionName);
            return;
        }

        bool needsTarget = _actionTargets.TryGetValue(_currentActionName, out var getTarget);
        _currentTarget = needsTarget ? getTarget() : null;

        if (needsTarget && !IsValidTarget(_currentTarget))
        {
            OnActionFailed?.Invoke("Objetivo no disponible: " + _currentActionName);
            return;
        }

        Debug.Log("[Hunter GOAP] Action: " + _currentActionName
            + " | Costo: " + _currentGoapAction.Cost
            + " | Target: " + (needsTarget ? _currentTarget.name : "Inventario"), this);

        if (needsTarget && DistanceToTarget() > _interactionRange)
            _fsm.Feed(HunterTrigger.Move);
        else
            _fsm.Feed(HunterTrigger.Perform);
    }

    private void MoveUpdate()
    {
        if (!IsValidTarget(_currentTarget))
        {
            OnActionFailed?.Invoke("El objetivo desaparecio durante el movimiento");
            return;
        }

        if (Time.time - _actionStartTime >= _actionTimeout)
        {
            OnActionFailed?.Invoke("Tiempo de movimiento agotado");
            return;
        }

        if (DistanceToTarget() <= _interactionRange)
        {
            _fsm.Feed(HunterTrigger.Perform);
            return;
        }

        Movement(_currentTarget.transform.position);
    }
   private void PerformUpdate()
    {
        if (_currentGoapAction == null)
        {
            OnActionFailed?.Invoke("No hay accion actual");
            return;
        }

        bool needsTarget = _actionTargets.ContainsKey(_currentActionName);

        if (needsTarget && (!IsValidTarget(_currentTarget)
            || DistanceToTarget() > _interactionRange))
        {
            OnActionFailed?.Invoke("Objetivo perdido durante la accion");
            return;
        }

        if (Time.time - _performStartTime >= _actionTimeout)
        {
            OnActionFailed?.Invoke("Tiempo de ejecucion agotado");
            return;
        }

        // Mientras cocina no se mueve ni consume la carne hasta completar la accion.
        if (_currentActionName == "CookMeat"
            && Time.time - _performStartTime < _cookingDuration)
            return;

        GoapState current = CaptureWorldState();
        if (!HunterPlanner.Matches(current, _currentGoapAction.preconditions)
            || !_currentGoapAction.Preconditions(current))
        {
            OnActionFailed?.Invoke("Las precondiciones cambiaron");
            return;
        }

        _performActions[_currentActionName](_currentTarget);
        OnActionCompleted?.Invoke();
    }
    private void PickUpWeapon(GameObject target)
    {
        _hasWeapon = true;
        target.SetActive(false);
        SetVisual(_equippedWeaponVisual, true);
    }

    private void AttackWolf(GameObject target)
    {
        target.GetComponent<Wolf>().KilledByHunter();
    }

    private void HuntSheep(GameObject target)
    {
        target.GetComponent<Sheep>().Die();
        _rawNutrition = _sheepMeatNutrition;
        _hasRawMeat = true;
    }

    private void CollectMeat(GameObject target)
    {
        _rawNutrition = Mathf.Max(0f, target.GetComponent<Meat>().nutrition);
        _hasRawMeat = true;
        ConsumeResource(target, 5f);
    }

    private void CookMeat(GameObject target)
    {
        _hasRawMeat = false;
        _hasCookedMeat = true;
    }
    private void EatRawMeat(GameObject target)
    {
        _hasRawMeat = false;
        hunger = Mathf.Max(0f, hunger - _rawNutrition);
        _hasEaten = true;
        SetSick(true);
    }

    private void EatCookedMeat(GameObject target)
    {
        _hasCookedMeat = false;
        hunger = Mathf.Max(0f, hunger - _cookedNutrition);
        _hasEaten = true;
    }

    private void TakeMedicine(GameObject target)
    {
        float delay = target.GetComponent<HunterMedicine>().respawnDelay;

        SetSick(false);

        hunger = Mathf.Max(0f, hunger - _medicineHungerReduction);

        ConsumeResource(target, delay);
    }
    private void DrinkWater(GameObject target)
    {
        Water water = target.GetComponent<Water>();
        thirst = Mathf.Max(0f, thirst - water.hydrationAmount);
        _hasDrunk = true;
    }

    private void SetSick(bool value)
    {
        _isSick = value;
        SetVisual(_sickVisual, value);
        Debug.Log(value ? "[Hunter] Enfermo" : "[Hunter] Curado", this);
    }

    private static void ConsumeResource(GameObject target, float delay)
    {
        if (ResourceRespawner.Instance != null)
            ResourceRespawner.Instance.RespawnAfterDelay(target, delay);
        else
            target.SetActive(false);
    }

    private bool TryRest()
    {
        // Comprobar si necesita empezar a descansar
        if (!_isResting && energy > _restThreshold)
            return false;

        // Interrumpir el descanso por necesidades prioritarias
        if (thirst >= _thirstThreshold || hunger >= 70f)
        {
            StopRest();
            return false;
        }

        // Buscar una zona y mantenerla como objetivo
        if (!IsValidTarget(_restTarget))
        {
            _restTarget = BuscarRecurso<RestZone>(
                false, _resourceSearchRadius
            );
        }

        if (!IsValidTarget(_restTarget))
        {
            StopRest();
            return false;
        }

        _isResting = true;

        Vector3 targetPosition = _restTarget.transform.position;
        targetPosition.y = transform.position.y;

        // Desplazarse hasta la zona de descanso
        if (Vector3.Distance(transform.position, targetPosition) > 2f)
        {
            Movement(targetPosition);
            return true;
        }

        // Permanecer quieto y recuperar energia
        RestZone zone = _restTarget.GetComponent<RestZone>();

        zone.RecoverEnergy(this);

        if (energy >= 99f)
        {
            energy = 100f;
            StopRest();

            Debug.Log("[Hunter] Energia recuperada");
        }

        return true;
    }

    private void StopRest()
    {
        _isResting = false;
        _restTarget = null;
    }

    private void CompleteAction()
    {
        Debug.Log("[Hunter GOAP] Completed: " + _currentActionName, this);

        _currentGoapAction = null;
        _currentTarget = null;
        _currentActionName = string.Empty;

        if (_plan.Count == 0)
        {
            DebugPlanStatus = "Completado";
            Debug.Log("[Hunter GOAP] Goal completed: " + _currentGoalName, this);
            _currentGoalName = string.Empty;
            _nextPlanningTime = Time.time + _planningInterval;
        }

        _fsm.Feed(HunterTrigger.Completed);
    }

    private void FailAction(string reason)
    {
        DebugPlanStatus = "Cancelado - Replanificando";
        Debug.LogWarning("[Hunter GOAP] Action failed: " + reason
            + " | Replanificando", this);

        _plan.Clear();
        _currentGoapAction = null;
        _currentTarget = null;
        _currentActionName = string.Empty;
        _currentGoalName = string.Empty;
        _nextPlanningTime = Time.time;

        // Si falla desde Idle no hay transicion: ya se encuentra en Idle.
        _fsm.Feed(HunterTrigger.Failed);
    }

    private static bool IsValidTarget(GameObject target)
    {
        return target != null && target.activeInHierarchy;
    }

    private float DistanceToTarget()
    {
        Vector3 delta = _currentTarget.transform.position - transform.position;
        delta.y = 0f;
        return delta.magnitude;
    }

    private static void SetVisual(GameObject visual, bool visible)
    {
        if (visual != null)
            visual.SetActive(visible);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, _detectionRadius);
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, _interactionRange);

        if (_currentTarget != null)
            Gizmos.DrawLine(transform.position, _currentTarget.transform.position);
    }
}