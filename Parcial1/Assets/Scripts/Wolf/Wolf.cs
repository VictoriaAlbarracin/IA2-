
using System;
using System.Collections.Generic;
using UnityEngine;

public class Wolf : Animal
{
    public enum WolfTrigger { StartPatrol, SpotPrey, SpotMeat, NeedWater, NeedRest }

    private WolfStateMachine<WolfTrigger> _fsm;

    [Header("Wolf Settings")]
    public float detectionRadius = 15f;
    public float resourceSearchRadius = 50f;
    public float attackRange = 1.5f;
    public float huntSpeedMultiplier = 1.35f;

    [Header("Respawn")]
    [SerializeField] private float _respawnDelay = 15f;

    private Vector3 _initialPosition;

    private Transform _currentTarget;
    private Transform _currentWaypoint;
    private float _baseSpeed;

    // Eventos donde la suscripcion cambia segun el estado actual
    public event Action<Sheep> OnPreySpotted;
    public event Action<Meat> OnMeatSpotted;

    protected override void Start()
    {
        _initialPosition = transform.position;
        base.Start();
    }

    protected override void InitBrain()
    {
        _baseSpeed = speed;
        _actions = new List<IUtilityAction>();

        // Creacion de los 5 estados
        var patrolState = new WolfState<WolfTrigger>("Patrol");
        var huntState = new WolfState<WolfTrigger>("Hunt");
        var eatState = new WolfState<WolfTrigger>("Eat");
        var drinkState = new WolfState<WolfTrigger>("Drink");
        var restState = new WolfState<WolfTrigger>("Rest");

        // Configuracion de las transiciones
        patrolState.AddTransition(WolfTrigger.SpotPrey, huntState);
        patrolState.AddTransition(WolfTrigger.SpotMeat, eatState);
        patrolState.AddTransition(WolfTrigger.NeedWater, drinkState);
        patrolState.AddTransition(WolfTrigger.NeedRest, restState);

        huntState.AddTransition(WolfTrigger.StartPatrol, patrolState);
        huntState.AddTransition(WolfTrigger.NeedWater, drinkState);
        huntState.AddTransition(WolfTrigger.NeedRest, restState);

        eatState.AddTransition(WolfTrigger.StartPatrol, patrolState);
        eatState.AddTransition(WolfTrigger.SpotPrey, huntState);
        eatState.AddTransition(WolfTrigger.NeedWater, drinkState);
        eatState.AddTransition(WolfTrigger.NeedRest, restState);

        drinkState.AddTransition(WolfTrigger.StartPatrol, patrolState);
        drinkState.AddTransition(WolfTrigger.NeedRest, restState);

        restState.AddTransition(WolfTrigger.StartPatrol, patrolState);

        // ESTADO 1: PATROL

        patrolState.OnEnter += trigger =>
        {
            Debug.Log("[Wolf FSM] yendo al estado PATROL");

            OnPreySpotted += ReactToSpottedPrey;
            OnMeatSpotted += ReactToSpottedMeat;
        };

        patrolState.OnUpdate += () =>
        {
            if (energy <= 25f)
            {
                _fsm.TriggerInput(WolfTrigger.NeedRest);
                return;
            }

            if (thirst >= 65f)
            {
                _fsm.TriggerInput(WolfTrigger.NeedWater);
                return;
            }

            if (hunger >= 30f)
            {
                // Prioridad 1: buscar ovejas
                Sheep prey = DetectClosestSheep();

                if (prey != null)
                {
                    OnPreySpotted?.Invoke(prey);
                    return;
                }

                // Prioridad 2: buscar carne
                Meat meat = DetectClosestMeat();

                if (meat != null)
                {
                    OnMeatSpotted?.Invoke(meat);
                    return;
                }
            }

            MoveAlongWaypoints();
        };

        patrolState.OnExit += trigger =>
        {
            Debug.Log("[Wolf FSM] saliendo de estado PATROL");

            OnPreySpotted -= ReactToSpottedPrey;
            OnMeatSpotted -= ReactToSpottedMeat;
        };

        // ESTADO 2: HUNT

        huntState.OnEnter += trigger =>
        {
            Debug.Log("[Wolf FSM] yendo al estado HUNT");

            speed = _baseSpeed * huntSpeedMultiplier;
        };

        huntState.OnUpdate += () =>
        {
            if (energy <= 15f)
            {
                _fsm.TriggerInput(WolfTrigger.NeedRest);
                return;
            }

            if (_currentTarget == null || !_currentTarget.gameObject.activeInHierarchy)
            {
                Debug.Log("[Wolf] la presa desaparecio. Volviendo a patrullar.");

                _currentTarget = null;
                _fsm.TriggerInput(WolfTrigger.StartPatrol);
                return;
            }

            float distance = Vector3.Distance(transform.position, _currentTarget.position);

            if (distance > detectionRadius * 1.4f)
            {
                Debug.Log("[Wolf] la oveja se fue de mi rango de vision.");

                _currentTarget = null;
                _fsm.TriggerInput(WolfTrigger.StartPatrol);
            }
            else if (distance <= attackRange)
            {
                Sheep sheep = _currentTarget.GetComponent<Sheep>();

                if (sheep != null)
                    sheep.Die();

                hunger = Mathf.Clamp(hunger - 65f, 0f, 100f);

                Debug.Log("[Wolf] cace una oveja ñam");

                _currentTarget = null;
                _fsm.TriggerInput(WolfTrigger.StartPatrol);
            }
            else
            {
                Movement(_currentTarget.position);
            }
        };

        huntState.OnExit += trigger =>
        {
            Debug.Log("[Wolf] saliendo de estado HUNT");

            speed = _baseSpeed;
        };

        // ESTADO 3: EAT

        eatState.OnEnter += trigger =>
        {
            Debug.Log("[Wolf FSM] yendo al estado EAT");
        };

        eatState.OnUpdate += () =>
        {
            if (energy <= 15f)
            {
                _fsm.TriggerInput(WolfTrigger.NeedRest);
                return;
            }

            // Si aparece una oveja, cambia a cazarla
            Sheep nearbyPrey = DetectClosestSheep();

            if (nearbyPrey != null)
            {
                _currentTarget = nearbyPrey.transform;
                _fsm.TriggerInput(WolfTrigger.SpotPrey);
                return;
            }

            if (_currentTarget == null || !_currentTarget.gameObject.activeInHierarchy)
            {
                _currentTarget = null;
                _fsm.TriggerInput(WolfTrigger.StartPatrol);
                return;
            }

            float distance = Vector3.Distance(transform.position, _currentTarget.position);

            if (distance <= attackRange)
            {
                Meat meat = _currentTarget.GetComponent<Meat>();

                if (meat != null)
                {
                    hunger = Mathf.Clamp(hunger - meat.nutrition, 0f, 100f);

                    Debug.Log("[Wolf] ya comi la carne");
                }

                // Oculta la carne y la reactiva despues de 5 segundos
                if (ResourceRespawner.Instance != null)
                    ResourceRespawner.Instance.RespawnAfterDelay(_currentTarget.gameObject, 5f);
                else
                    _currentTarget.gameObject.SetActive(false);

                _currentTarget = null;
                _fsm.TriggerInput(WolfTrigger.StartPatrol);
            }
            else
            {
                Movement(_currentTarget.position);
            }
        };

        eatState.OnExit += trigger =>
        {
            Debug.Log("[Wolf FSM] saliendo de estado EAT");

            _currentTarget = null;
        };

        // ESTADO 4: DRINK

        drinkState.OnEnter += trigger =>
        {
            Debug.Log("[Wolf FSM] yendo al estado DRINK");

            _currentTarget = FindClosestWater();
        };

        drinkState.OnUpdate += () =>
        {
            if (_currentTarget == null)
            {
                _fsm.TriggerInput(WolfTrigger.StartPatrol);
                return;
            }

            if (Vector3.Distance(transform.position, _currentTarget.position) <= 2.5f)
            {
                thirst = 0f;

                Debug.Log("[Wolf] ya tome agua");

                _currentTarget = null;
                _fsm.TriggerInput(WolfTrigger.StartPatrol);
            }
            else
            {
                Movement(_currentTarget.position);
            }
        };

        drinkState.OnExit += trigger =>
        {
            Debug.Log("[Wolf FSM] saliendo de estado DRINK");

            _currentTarget = null;
        };

        // ESTADO 5: REST
        restState.OnEnter += trigger =>
        {
            Debug.Log("[Wolf FSM] Yendo al estado REST");
            _currentTarget = FindClosestRestZone();
        };

        restState.OnUpdate += () =>
        {
            if (_currentTarget == null ||
                !_currentTarget.gameObject.activeInHierarchy)
            {
                _fsm.TriggerInput(WolfTrigger.StartPatrol);
                return;
            }

            Vector3 targetPosition = _currentTarget.position;
            targetPosition.y = transform.position.y;

            if (Vector3.Distance(transform.position, targetPosition) > 2.5f)
            {
                Movement(targetPosition);
            }
            else
            {
                RestZone zone = _currentTarget.GetComponent<RestZone>();

                zone.RecoverEnergy(this);

                if (energy >= 100f)
                {
                    Debug.Log("[Wolf] Energia recuperada");
                    _fsm.TriggerInput(WolfTrigger.StartPatrol);
                }
            }
        };

        restState.OnExit += trigger =>
        {
            Debug.Log("[Wolf FSM] Saliendo de estado REST");
            _currentTarget = null;
        };

        // Inicializacion de la State Machine
        _fsm = new WolfStateMachine<WolfTrigger>(patrolState);
    }

    protected override void Update()
    {
        base.Update();

        _fsm?.Tick();
    }

    protected override void EvaluateAction() { }

    // CALLBACKS DE LOS EVENTOS

    private void ReactToSpottedPrey(Sheep prey)
    {
        Debug.Log("[Wolf Event] vi a la oveja, la quiero cazar");

        _currentTarget = prey.transform;
        _fsm.TriggerInput(WolfTrigger.SpotPrey);
    }

    private void ReactToSpottedMeat(Meat meat)
    {
        Debug.Log("[Wolf Event] vi la carnesita");

        _currentTarget = meat.transform;
        _fsm.TriggerInput(WolfTrigger.SpotMeat);
    }

    // MOVIMIENTO

    private void MoveAlongWaypoints()
    {
        if (waypoints == null || waypoints.Length == 0)
            return;

        if (_currentWaypoint == null ||
            Vector3.Distance(transform.position, _currentWaypoint.position) < 1.5f)
        {
            int randomIndex = UnityEngine.Random.Range(0, waypoints.Length);

            _currentWaypoint = waypoints[randomIndex];
        }

        Movement(_currentWaypoint.position);
    }

    // BUSQUEDAS MEDIANTE SPATIAL GRID

    private Sheep DetectClosestSheep()
    {
        GameObject sheepObj = BuscarRecurso<Sheep>(false, detectionRadius);

        return sheepObj != null ? sheepObj.GetComponent<Sheep>() : null;
    }

    private Meat DetectClosestMeat()
    {
        GameObject meatObj = BuscarRecurso<Meat>(false, detectionRadius);

        return meatObj != null ? meatObj.GetComponent<Meat>() : null;
    }

    private Transform FindClosestWater()
    {
        GameObject waterObj = BuscarRecurso<Water>(false, resourceSearchRadius);

        return waterObj != null ? waterObj.transform : null;
    }

    private Transform FindClosestRestZone()
    {
        GameObject restObj = BuscarRecurso<RestZone>(false, resourceSearchRadius);

        return restObj != null ? restObj.transform : null;
    }
    public void KilledByHunter()
    {
        if (!gameObject.activeInHierarchy)
            return;

        // Reiniciar necesidades
        hunger = 0f;
        thirst = 0f;
        energy = 100f;

        // Reiniciar FSM
        _fsm.TriggerInput(WolfTrigger.StartPatrol);

        _currentTarget = null;
        _currentWaypoint = null;
        speed = _baseSpeed;

        // Volver a la posicion inicial
        transform.position = _initialPosition;

        Debug.Log("[Wolf] El Hunter me cazo");

        // Respawn
        if (ResourceRespawner.Instance != null)
        {
            ResourceRespawner.Instance.RespawnAfterDelay(
                gameObject, _respawnDelay
            );
        }
        else
        {
            Die();
        }
    }

    // GIZMOS
    private void OnDrawGizmos()
    {
        // Rango de deteccion
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);

        // Rango maximo antes de perder de vista a la presa
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, detectionRadius * 1.5f);

        // Rango de ataque
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
