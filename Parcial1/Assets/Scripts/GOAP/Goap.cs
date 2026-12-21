using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using System;

public class Goap : MonoBehaviour
{
	public static IEnumerable<GoapAction> Execute(GoapState from, //estado inicial
        GoapState to, //estado objetivo
        Func<GoapState, bool> satisfies, //si cumple el objetivo
        Func<GoapState, float> h, //heuristica
        IEnumerable<GoapAction> actions) //acciones disponibles
    {
        int watchdog = 200;

        IEnumerable<GoapState> seq = AStarNormal<GoapState>.Run(
            from,
            to,
            (curr,goal)  => h (curr),
            satisfies,
            curr =>
            {
                if (watchdog == 0)
                    return Enumerable.Empty<AStarNormal<GoapState>.Arc>();
                else
                    watchdog--;

                return actions.Where(action => action.preconditions.All(kv => kv.In(curr.worldState.values))) //where filtra las acciones validas para el estado actual y all verifica que se cumplan todas sus precondiciones
                              .Where(a => a.Preconditions(curr))
                              .Aggregate(new FList<AStarNormal<GoapState>.Arc>(), (possibleList, action) => //junta los estados posibles mediante las acciones validas y sus costos
                              {
                                  var newState = new GoapState(curr);
                                  newState = action.Effects(newState);
                                  newState.generatingAction = action;
                                  newState.step = curr.step+1;
                                  return possibleList + new AStarNormal<GoapState>.Arc(newState, action.Cost);
                              });
            });

        if (seq == null)
        {
            Debug.Log("Imposible planear");
            return null;
        }

        foreach (var act in seq.Skip(1))
        {
			Debug.Log(act);
        }

		Debug.Log("WATCHDOG " + watchdog);
		
		return seq.Skip(1).Select(x => x.generatingAction);
	}
}
