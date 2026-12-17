
using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;

public static class Utility
{
    // Transformaciones
    public static int Clampi(int v, int min, int max)
    {
        return v < min ? min : (v > max ? max : v);
    }

    public static T Log<T>(T param, string message = "")
    {
        Debug.Log(message + param.ToString());
        return param;
    }

    public static IEnumerable<Src> Generate<Src>(Src seed, Func<Src, Src> generator)
    {
        while (true)
        {
            yield return seed;
            seed = generator(seed);
        }
    }

    // Metodos necesarios para GOAP

    public static bool In<T>(this T x, HashSet<T> set)
    {
        return set.Contains(x);
    }

    public static bool In<K, V>(this KeyValuePair<K, V> x, Dictionary<K, V> dict)
    {
        return dict.Contains(x);
    }

    public static V DefaultGet<K, V>(
        this Dictionary<K, V> dict,
        K key,
        Func<V> defaultFactory)
    {
        V v;

        if (!dict.TryGetValue(key, out v))
            dict[key] = v = defaultFactory();

        return v;
    }
}
