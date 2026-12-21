using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum HunterGoal
{
    ProtectTerritory,
    SatisfyHunger,
    EmergencyHunger,
    RecoverHealth,
    SatisfyThirst
}

public class HunterPlanner : MonoBehaviour
{
    [Header("Hunt")]
    [Min(1f)] public float pickUpWeaponCost = 2f;
    [Min(1f)] public float attackWolfCost = 5f;
    [Min(1f)] public float huntSheepCost = 7f;

    [Header("Food")]
    [Min(1f)] public float collectMeatCost = 1f;
    [Min(1f)] public float eatRawMeatCost = 1f;
    [Min(1f)] public float cookMeatCost = 2f;
    [Min(1f)] public float eatCookedMeatCost = 1f;

    [Header("Health and water")]
    [Min(1f)] public float takeMedicineCost = 100f;
    [Min(1f)] public float drinkWaterCost = 3f;

    public List<GoapAction> CreatePossibleActionsList()
    {
        return new List<GoapAction> //donde definimos los costos, precondiciones y efectos para cada accion
        {
            new GoapAction("PickUpWeapon")
                .SetCost(Mathf.Max(1f, pickUpWeaponCost))
                .Pre("WeaponAvailable", true)
                .Pre("HasWeapon", false)
                .Effect("HasWeapon", true)
                .Effect("WeaponAvailable", false),

            new GoapAction("AttackWolf")
                .SetCost(Mathf.Max(1f, attackWolfCost))
                .Pre("HasWeapon", true)
                .Pre("WolfDetected", true)
                .Effect("WolfDetected", false),

            new GoapAction("HuntSheep")
                .SetCost(Mathf.Max(1f, huntSheepCost))
                .Pre("Hungry", true)
                .Pre("HasWeapon", true)
                .Pre("SheepAvailable", true)
                .Pre("HasRawMeat", false)
                .Pre("HasEaten", false)
                .Effect("SheepAvailable", false)
                .Effect("HasRawMeat", true),
            new GoapAction("CollectMeat")
                .SetCost(Mathf.Max(1f, collectMeatCost))
                .Pre("Hungry", true)
                .Pre("MeatAvailable", true)
                .Pre("HasRawMeat", false)
                .Pre("HasEaten", false)
                .Effect("HasRawMeat", true)
                .Effect("MeatAvailable", false),

            new GoapAction("CookMeat")
                .SetCost(Mathf.Max(1f, cookMeatCost))
                .Pre("Hungry", true)
                .Pre("HasEaten", false)
                .Pre("HasRawMeat", true)
                .Pre("HasCookedMeat", false)
                .Pre("CampfireAvailable", true)
                .Effect("HasRawMeat", false)
                .Effect("HasCookedMeat", true),

            new GoapAction("EatRawMeat")
                .SetCost(Mathf.Max(1f, eatRawMeatCost))
                .Pre("Hungry", true)
                .Pre("HasEaten", false)
                .Pre("HasRawMeat", true)
                .Effect("HasRawMeat", false)
                .Effect("HasEaten", true)
                .Effect("IsSick", true),

            new GoapAction("EatCookedMeat")
                .SetCost(Mathf.Max(1f, eatCookedMeatCost))
                .Pre("Hungry", true)
                .Pre("HasEaten", false)
                .Pre("HasCookedMeat", true)
                .Effect("HasCookedMeat", false)
                .Effect("HasEaten", true),

            new GoapAction("TakeMedicine")
                .SetCost(Mathf.Max(1f, takeMedicineCost))
                .Pre("IsSick", true)
                .Pre("MedicineAvailable", true)
                .Effect("IsSick", false)
                .Effect("MedicineAvailable", false),

            new GoapAction("DrinkWater")
                .SetCost(Mathf.Max(1f, drinkWaterCost))
                .Pre("Thirsty", true)
                .Pre("WaterAvailable", true)
                .Pre("HasDrunk", false)
                .Effect("HasDrunk", true)
        };
    }
    public GoapState CreateGoalState(HunterGoal goal) //recibe un goal (objetivo) y crea el estado objetivo
    {
        var target = new GoapState();

        switch (goal)
        {
            case HunterGoal.ProtectTerritory:
                target.worldState.values["WolfDetected"] = false;
                break;

            case HunterGoal.SatisfyHunger:
                target.worldState.values["HasEaten"] = true;
                target.worldState.values["IsSick"] = false;
                break;

            case HunterGoal.EmergencyHunger:
                target.worldState.values["HasEaten"] = true;
                break;

            case HunterGoal.RecoverHealth:
                target.worldState.values["IsSick"] = false;
                break;

            case HunterGoal.SatisfyThirst:
                target.worldState.values["HasDrunk"] = true;
                break;
        }

        return target;
    }

    //comprueba las condiciones durante la planificacion y en la ejecucion.
    public static bool Matches(GoapState current, Dictionary<string, bool> conditions)
    {
        return conditions.All(condition =>
            current.worldState.values.TryGetValue(condition.Key, out bool value)
            && value == condition.Value);
    }

    private static int Heuristic(GoapState current, GoapState target)
    {
        return target.worldState.values.Count(condition =>
            !current.worldState.values.TryGetValue(condition.Key, out bool value)
            || value != condition.Value);
    }
    public Queue<GoapAction> BuildPlan(GoapState initial, HunterGoal goal)
    {
        GoapState target = CreateGoalState(goal);

        // Se sigue utilizando A* y el GOAP del package del profesor.
        var result = Goap.Execute(
            initial,
            target,
            current => Matches(current, target.worldState.values),
            current => Heuristic(current, target),
            CreatePossibleActionsList()
        );

        if (result == null)
        {
            Debug.LogWarning("[Hunter GOAP] No existe plan para " + goal, this);
            return null;
        }

        var plan = new Queue<GoapAction>(result);

        Debug.Log("[Hunter GOAP] Goal: " + goal, this);
        Debug.Log("[Hunter GOAP] Plan: " +
            string.Join(" -> ", plan.Select(action => action.Name)), this);
        Debug.Log("[Hunter GOAP] Costo total: " +
            plan.Sum(action => action.Cost), this);

        return plan;
    }

    // Pruebas aisladas del planificador. El Hunter real consulta la Spatial Grid.
    [ContextMenu("Test GOAP")]
    private void TestGOAP()
    {
        var initial = new GoapState();
        initial.worldState.values = new Dictionary<string, bool>
        {
            { "HasWeapon", false }, { "WeaponAvailable", true },
            { "WolfDetected", true }, { "SheepAvailable", true },
            { "MeatAvailable", true }, { "CampfireAvailable", true },
            { "MedicineAvailable", true }, { "WaterAvailable", true },
            { "Hungry", true }, { "Thirsty", false },
            { "HasRawMeat", false }, { "HasCookedMeat", false },
            { "HasEaten", false }, { "HasDrunk", false }, { "IsSick", false }
        };
        // Se desactivan las amenazas para aislar las pruebas de alimentacion.
        initial.worldState.values["WolfDetected"] = false;
        Debug.Log("TEST 1: Carne cocinada");
        BuildPlan(initial, HunterGoal.SatisfyHunger);

        initial.worldState.values["CampfireAvailable"] = false;
        Debug.Log("TEST 2: Carne cruda + medicina");
        BuildPlan(initial, HunterGoal.SatisfyHunger);

        initial.worldState.values["CampfireAvailable"] = true;
        Debug.Log("TEST 3: Hambre de emergencia");
        BuildPlan(initial, HunterGoal.EmergencyHunger);

        initial.worldState.values["WolfDetected"] = true;
        Debug.Log("TEST 4: Cazar al lobo sin arma");
        BuildPlan(initial, HunterGoal.ProtectTerritory);

        initial.worldState.values["HasWeapon"] = true;
        initial.worldState.values["WeaponAvailable"] = false;
        Debug.Log("TEST 5: Cazar al lobo con arma");
        BuildPlan(initial, HunterGoal.ProtectTerritory);
    }
}