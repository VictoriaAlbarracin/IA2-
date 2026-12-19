
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum HunterGoal
{
    ProtectTerritory,
    SatisfyHunger,
    SatisfyThirst
}

public class HunterPlanner : MonoBehaviour
{
    [Header("Combat Costs")]
    [Min(1f)] public float approachWolfCost = 2f;
    [Min(1f)] public float attackWolfCost = 5f;

    [Header("Food Costs")]
    [Min(1f)] public float approachMeatCost = 2f;
    [Min(1f)] public float eatMeatCost = 2f;
    [Min(1f)] public float approachSheepCost = 3f;
    [Min(1f)] public float huntSheepCost = 7f;

    [Header("Water Costs")]
    [Min(1f)] public float approachWaterCost = 2f;
    [Min(1f)] public float drinkWaterCost = 1f;

    // ACCIONES POSIBLES

    private List<GoapAction> CreatePossibleActionsList()
    {
        return new List<GoapAction>()
        {
            // Acercarse al lobo
            CreateApproachAction(
                "ApproachWolf",
                approachWolfCost,
                "NearWolf"
            )
            .Pre("WolfDetected", true),

            // Atacar al lobo
            new GoapAction("AttackWolf")
                .SetCost(attackWolfCost)
                .Pre("WolfDetected", true)
                .Pre("NearWolf", true)
                .Effect("WolfDetected", false)
                .Effect("NearWolf", false),

            // Acercarse a la carne
            CreateApproachAction(
                "ApproachMeat",
                approachMeatCost,
                "NearMeat"
            )
            .Pre("Hungry", true)
            .Pre("MeatAvailable", true)
            .Pre("HasEaten", false),

            // Comer carne
            new GoapAction("EatMeat")
                .SetCost(eatMeatCost)
                .Pre("Hungry", true)
                .Pre("MeatAvailable", true)
                .Pre("NearMeat", true)
                .Pre("HasEaten", false)
                .Effect("HasEaten", true)
                .Effect("MeatAvailable", false)
                .Effect("NearMeat", false),

            // Acercarse a la oveja
            CreateApproachAction(
                "ApproachSheep",
                approachSheepCost,
                "NearSheep"
            )
            .Pre("Hungry", true)
            .Pre("SheepAvailable", true)
            .Pre("HasEaten", false),

            // Cazar oveja
            new GoapAction("HuntSheep")
                .SetCost(huntSheepCost)
                .Pre("Hungry", true)
                .Pre("SheepAvailable", true)
                .Pre("NearSheep", true)
                .Pre("HasEaten", false)
                .Effect("HasEaten", true)
                .Effect("SheepAvailable", false)
                .Effect("NearSheep", false),

            // Acercarse al agua
            CreateApproachAction(
                "ApproachWater",
                approachWaterCost,
                "NearWater"
            )
            .Pre("Thirsty", true)
            .Pre("WaterAvailable", true)
            .Pre("HasDrunk", false),

            // Beber agua
            new GoapAction("DrinkWater")
                .SetCost(drinkWaterCost)
                .Pre("Thirsty", true)
                .Pre("WaterAvailable", true)
                .Pre("NearWater", true)
                .Pre("HasDrunk", false)
                .Effect("HasDrunk", true)
        };
    }

    // ACCIONES DE MOVIMIENTO

    private GoapAction CreateApproachAction(
        string actionName,
        float cost,
        string nearTarget)
    {
        return new GoapAction(actionName)
            .SetCost(cost)
            .Pre(nearTarget, false)

            // Al cambiar de objetivo dejamos de estar
            // cerca de los objetivos anteriores
            .Effect("NearWolf", false)
            .Effect("NearMeat", false)
            .Effect("NearSheep", false)
            .Effect("NearWater", false)

            .Effect(nearTarget, true);
    }

    // ESTADO INICIAL DEL MUNDO

    public GoapState CreateInitialState(
        bool wolfDetected,
        bool meatAvailable,
        bool sheepAvailable,
        bool waterAvailable,
        bool hungry,
        bool thirsty)
    {
        GoapState initial = new GoapState();

        initial.worldState.values = new Dictionary<string, bool>()
        {
            { "WolfDetected", wolfDetected },
            { "MeatAvailable", meatAvailable },
            { "SheepAvailable", sheepAvailable },
            { "WaterAvailable", waterAvailable },

            { "Hungry", hungry },
            { "Thirsty", thirsty },

            { "NearWolf", false },
            { "NearMeat", false },
            { "NearSheep", false },
            { "NearWater", false },

            { "HasEaten", false },
            { "HasDrunk", false }
        };

        return initial;
    }

    // TARGET STATE

    private GoapState CreateGoalState(HunterGoal goal)
    {
        GoapState target = new GoapState();

        switch (goal)
        {
            case HunterGoal.ProtectTerritory:
                target.worldState.values["WolfDetected"] = false;
                break;

            case HunterGoal.SatisfyHunger:
                target.worldState.values["HasEaten"] = true;
                break;

            case HunterGoal.SatisfyThirst:
                target.worldState.values["HasDrunk"] = true;
                break;
        }

        return target;
    }

    // GENERAR PLAN

    public Queue<GoapAction> BuildPlan(
        GoapState initial,
        HunterGoal goal)
    {
        GoapState target = CreateGoalState(goal);

        List<GoapAction> actions = CreatePossibleActionsList();

        var plan = Goap.Execute(
            initial,
            target,

            // Satisfies: comprueba si se alcanzo el objetivo
            current => target.worldState.values.All(
                condition => condition.In(current.worldState.values)
            ),

            // Heuristica: cantidad de condiciones pendientes
            current => target.worldState.values.Count(
                condition => !condition.In(current.worldState.values)
            ),

            actions
        );

        if (plan == null)
        {
            Debug.LogWarning("[Hunter GOAP] No existe un plan valido");
            return null;
        }

        Queue<GoapAction> actionQueue =
            new Queue<GoapAction>(plan);

        // DEBUG DEL PLAN

        Debug.Log("[Hunter GOAP] Goal: " + goal);

        Debug.Log("[Hunter GOAP] Plan: " +
            string.Join(" -> ",
                actionQueue.Select(action => action.Name)));

        Debug.Log("[Hunter GOAP] Costo total: " +
            actionQueue.Sum(action => action.Cost));

        return actionQueue;
    }

    // PRUEBA TEMPORAL DEL PLANNER

    [ContextMenu("Test GOAP")]
    private void TestGoap()
    {
        GoapState initial = CreateInitialState(
            wolfDetected: false,
            meatAvailable: true,
            sheepAvailable: true,
            waterAvailable: true,
            hungry: true,
            thirsty: false
        );

        BuildPlan(initial, HunterGoal.SatisfyHunger);
    }
}
