
using System;
using System.Collections.Generic;
using UnityEngine;
using IA2;

[RequireComponent(typeof(HunterPlanner))]
public class Hunter : Animal
{
    public enum HunterTrigger
    {
        Move,
        Perform,
        Completed,
        Failed
    }

    [Header("Hunter Settings")]
    [SerializeField] private float _detectionRadius = 15f;
    [SerializeField] private float _resourceSearchRadius = 50f;
    [SerializeField] private float _interactionRange = 1.5f;
    [SerializeField] private float _planningInterval = 0.5f;
    [SerializeField] private float _actionTimeout = 12f;

    [Header("Needs Thresholds")]
    [SerializeField] private float _hungerThreshold = 30f;
    [SerializeField] private float _thirstThreshold = 65f;

    private HunterPlanner _planner;

    private EventFSM<HunterTrigger> _fsm;

    private Queue<GoapAction> _plan = new Queue<GoapAction>();

    private GoapAction _currentGoapAction;

    private GameObject _currentTarget;

    private GameObject _wolfTarget;
    private GameObject _meatTarget;
    private GameObject _sheepTarget;
    private GameObject _waterTarget;

    [Header("GOAP Debug")]
    [SerializeField] private string _currentGoalName;
    [SerializeField] private string _currentActionName;

    private float _nextPlanningTime;
    private float _actionStartTime;

    private PatrolAction _patrolAction;
    private RestAction _restAction;

    private Dictionary<string, Func<GameObject>> _actionTargets;

    private Dictionary<string, Action<GameObject>> _performActions;

    // CALLBACKS
    public event Action OnActionCompleted;
    public event Action<string> OnActionFailed;

    protected override void InitBrain()
    {
        _planner = GetComponent<HunterPlanner>();

        _patrolAction = new PatrolAction();
        _restAction = new RestAction();

        _actions = new List<IUtilityAction>()
        {
            _patrolAction,
            _restAction
        };

        ConfigureActions();
        ConfigureFSM();

        OnActionCompleted += CompleteAction;
        OnActionFailed += FailAction;
    }

    // CONFIGURACION DE ACCIONES

    private void ConfigureActions()
    {
        // Relacion entre cada accion y su objetivo
        _actionTargets = new Dictionary<string, Func<GameObject>>()
        {
            { "ApproachWolf", () => _wolfTarget },
            { "AttackWolf", () => _wolfTarget },

            { "ApproachMeat", () => _meatTarget },
            { "EatMeat", () => _meatTarget },

            { "ApproachSheep", () => _sheepTarget },
            { "HuntSheep", () => _sheepTarget },

            { "ApproachWater", () => _waterTarget },
            { "DrinkWater", () => _waterTarget }
        };

        // Acciones de interaccion
        _performActions = new Dictionary<string, Action<GameObject>>()
        {
            { "AttackWolf", AttackWolf },
            { "EatMeat", EatMeat },
            { "HuntSheep", HuntSheep },
            { "DrinkWater", DrinkWater }
        };
    }

    // FSM ORIENTADA A EVENTOS

    private void ConfigureFSM()
    {
        var idle = new State<HunterTrigger>("Idle");
        var move = new State<HunterTrigger>("MoveToTarget");
        var perform = new State<HunterTrigger>("PerformAction");

        idle.OnUpdate += IdleUpdate;

        move.OnUpdate += MoveUpdate;

        perform.OnUpdate += PerformUpdate;

        StateConfigurer.Create(idle)
            .SetTransition(HunterTrigger.Move, move)
            .SetTransition(HunterTrigger.Perform, perform)
            .Done();

        StateConfigurer.Create(move)
            .SetTransition(HunterTrigger.Completed, idle)
            .SetTransition(HunterTrigger.Failed, idle)
            .Done();

        StateConfigurer.Create(perform)
            .SetTransition(HunterTrigger.Completed, idle)
            .SetTransition(HunterTrigger.Failed, idle)
            .Done();

        _fsm = new EventFSM<HunterTrigger>(idle);
    }

    // UPDATE DE LA IA

    protected override void EvaluateAction()
    {
        _fsm?.Update();
    }

    // ESTADO IDLE

    private void IdleUpdate()
    {
        // Si quedan acciones, ejecutar la siguiente
        if (_plan.Count > 0)
        {
            StartNextAction();
            return;
        }

        // Buscar un nuevo plan cada cierto tiempo
        if (Time.time >= _nextPlanningTime)
        {
            _nextPlanningTime = Time.time + _planningInterval;

            if (TryCreatePlan())
                return;
        }

        // Comportamiento cuando no hay un goal pendiente
        if (energy <= 30f)
        {
            _restAction.Execute(this);
        }
        else
        {
            _patrolAction.Execute(this);
        }
    }

    // PERCEPCION DEL ECOSISTEMA

    private void ObserveWorld()
    {
        _wolfTarget = BuscarRecurso<Wolf>(
            false, _detectionRadius);

        _meatTarget = BuscarRecurso<Meat>(
            false, _resourceSearchRadius);

        _sheepTarget = BuscarRecurso<Sheep>(
            false, _resourceSearchRadius);

        _waterTarget = BuscarRecurso<Water>(
            false, _resourceSearchRadius);
    }

    // SELECCION DE GOAL Y PLANIFICACION

    private bool TryCreatePlan()
    {
        ObserveWorld();

        bool hungry = hunger >= _hungerThreshold;
        bool thirsty = thirst >= _thirstThreshold;

        bool foodAvailable =
            IsValidTarget(_meatTarget) ||
            IsValidTarget(_sheepTarget);

        HunterGoal goal;

        // Prioridad: necesidades urgentes
        if (thirsty && IsValidTarget(_waterTarget))
        {
            goal = HunterGoal.SatisfyThirst;
        }
        else if (hunger >= 70f && foodAvailable)
        {
            goal = HunterGoal.SatisfyHunger;
        }

        // Proteger el territorio
        else if (IsValidTarget(_wolfTarget))
        {
            goal = HunterGoal.ProtectTerritory;
        }

        // Alimentarse
        else if (hungry && foodAvailable)
        {
            goal = HunterGoal.SatisfyHunger;
        }
        else
        {
            return false;
        }

        GoapState initial = _planner.CreateInitialState(
            wolfDetected: IsValidTarget(_wolfTarget),
            meatAvailable: IsValidTarget(_meatTarget),
            sheepAvailable: IsValidTarget(_sheepTarget),
            waterAvailable: IsValidTarget(_waterTarget),
            hungry: hungry,
            thirsty: thirsty
        );

        var newPlan = _planner.BuildPlan(initial, goal);

        if (newPlan == null || newPlan.Count == 0)
            return false;

        _plan = newPlan;
        _currentGoalName = goal.ToString();

        return true;
    }

    // OBTENER LA SIGUIENTE ACCION DE LA COLA

    private void StartNextAction()
    {
        if (_plan.Count == 0)
            return;

        _currentGoapAction = _plan.Dequeue();

        _currentActionName = _currentGoapAction.Name;

        _actionStartTime = Time.time;

        if (!_actionTargets.TryGetValue(
            _currentGoapAction.Name, out var getTarget))
        {
            OnActionFailed?.Invoke("Accion desconocida");
            return;
        }

        _currentTarget = getTarget();

        if (!IsValidTarget(_currentTarget))
        {
            OnActionFailed?.Invoke("Objetivo no disponible");
            return;
        }

        Debug.Log("[Hunter] Ejecutando: " +
            _currentGoapAction.Name +
            " | Costo: " + _currentGoapAction.Cost);

        // Determinar si debe moverse o interactuar
        if (_performActions.ContainsKey(_currentGoapAction.Name))
        {
            _fsm.Feed(HunterTrigger.Perform);
        }
        else
        {
            _fsm.Feed(HunterTrigger.Move);
        }
    }

    // ESTADO MOVE TO TARGET

    private void MoveUpdate()
    {
        if (!IsValidTarget(_currentTarget))
        {
            OnActionFailed?.Invoke("El objetivo desaparecio");
            return;
        }

        if (Time.time - _actionStartTime >= _actionTimeout)
        {
            OnActionFailed?.Invoke("Tiempo de movimiento agotado");
            return;
        }

        if (DistanceToTarget() <= _interactionRange)
        {
            OnActionCompleted?.Invoke();
        }
        else
        {
            Movement(_currentTarget.transform.position);
        }
    }

    // ESTADO PERFORM ACTION

    private void PerformUpdate()
    {
        if (!IsValidTarget(_currentTarget))
        {
            OnActionFailed?.Invoke("Objetivo no disponible");
            return;
        }

        if (DistanceToTarget() > _interactionRange)
        {
            OnActionFailed?.Invoke("Objetivo fuera de rango");
            return;
        }

        if (_performActions.TryGetValue(
            _currentGoapAction.Name, out var action))
        {
            action.Invoke(_currentTarget);

            OnActionCompleted?.Invoke();
        }
        else
        {
            OnActionFailed?.Invoke("Accion no implementada");
        }
    }

    // INTERACCIONES REALES

    private void AttackWolf(GameObject target)
    {
        Wolf wolf = target.GetComponent<Wolf>();

        if (wolf != null)
            wolf.Die();

        Debug.Log("[Hunter] Lobo eliminado");
    }

    private void EatMeat(GameObject target)
    {
        Meat meat = target.GetComponent<Meat>();

        hunger = Mathf.Max(0f, hunger - meat.nutrition);

        if (ResourceRespawner.Instance != null)
        {
            ResourceRespawner.Instance.RespawnAfterDelay(
                target, 5f);
        }
        else
        {
            target.SetActive(false);
        }

        Debug.Log("[Hunter] Comi carne");
    }

    private void HuntSheep(GameObject target)
    {
        Sheep sheep = target.GetComponent<Sheep>();

        if (sheep != null)
            sheep.Die();

        hunger = Mathf.Max(0f, hunger - 65f);

        Debug.Log("[Hunter] Cace una oveja");
    }

    private void DrinkWater(GameObject target)
    {
        Water water = target.GetComponent<Water>();

        thirst = Mathf.Max(
            0f, thirst - water.hydrationAmount);

        Debug.Log("[Hunter] Tome agua");
    }

    // CALLBACK DE ACCION COMPLETADA

    private void CompleteAction()
    {
        Debug.Log("[Hunter] Accion completada: " +
            _currentActionName);

        _currentGoapAction = null;
        _currentTarget = null;

        _currentActionName = "";

        if (_plan.Count == 0)
        {
            Debug.Log("[Hunter] Goal completado: " +
                _currentGoalName);

            _currentGoalName = "";

            _nextPlanningTime = Time.time + _planningInterval;
        }

        _fsm.Feed(HunterTrigger.Completed);
    }

    // CALLBACK DE ACCION FALLIDA / REPLANIFICACION

    private void FailAction(string reason)
    {
        Debug.LogWarning("[Hunter] Plan invalidado: " + reason);

        _plan.Clear();

        _currentGoapAction = null;
        _currentTarget = null;

        _currentActionName = "";
        _currentGoalName = "";

        // Permite generar un nuevo plan inmediatamente
        _nextPlanningTime = Time.time;

        _fsm.Feed(HunterTrigger.Failed);
    }

    // METODOS AUXILIARES

    private bool IsValidTarget(GameObject target)
    {
        return target != null &&
               target.activeInHierarchy;
    }

    private float DistanceToTarget()
    {
        Vector3 difference =
            _currentTarget.transform.position - transform.position;

        difference.y = 0f;

        return difference.magnitude;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;

        Gizmos.DrawWireSphere(
            transform.position, _detectionRadius);

        Gizmos.color = Color.red;

        Gizmos.DrawWireSphere(
            transform.position, _interactionRange);

        if (IsValidTarget(_currentTarget))
        {
            Gizmos.color = Color.cyan;

            Gizmos.DrawLine(
                transform.position,
                _currentTarget.transform.position);
        }
    }
}
