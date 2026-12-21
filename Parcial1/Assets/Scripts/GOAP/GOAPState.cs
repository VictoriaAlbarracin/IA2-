using System.Collections.Generic;
using System.Linq;

public class GoapState //almacena las condiciones dle hunter y su entorno, se encarga de hacer las simulaciones
{
    public WorldState worldState;

    public GoapAction generatingAction = null;
    public int step = 0;

    public GoapState(GoapAction gen = null)
    {
        generatingAction = gen;

        worldState = new WorldState()
        {
            values = new Dictionary<string, bool>()
        };
    }

    public GoapState(GoapState source, GoapAction gen = null)
    {
        worldState = source.worldState.Clone();
        generatingAction = gen;
    }

    public override bool Equals(object obj)
    {
        return obj is GoapState other
            && other.generatingAction == generatingAction
            && other.worldState.values.Count == worldState.values.Count
            && other.worldState.values.All(
                kv => kv.In(worldState.values)
            );
    }

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = 0;

            foreach (var kv in worldState.values)
            {
                hash ^= kv.GetHashCode();
            }

            if (generatingAction != null)
                hash = hash * 31 + generatingAction.GetHashCode();

            return hash;
        }
    }

    public override string ToString()
    {
        var str = "";

        foreach (var kv in worldState.values.OrderBy(x => x.Key))
        {
            str += string.Format("{0:12} : {1}\n", kv.Key, kv.Value); //kv.key = nombre de la condicion, kv.value valor del bool si es true o false
        }

        return "--->" +
            (generatingAction != null ? generatingAction.Name : "NULL")
            + "\n" + str;
    }
}

public struct WorldState
{
    public Dictionary<string, bool> values;

    public WorldState Clone()
    {
        return new WorldState()
        {
            values = this.values.ToDictionary(
                kv => kv.Key,
                kv => kv.Value
            )
        };
    }
}