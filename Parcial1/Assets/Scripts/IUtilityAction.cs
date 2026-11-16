using UnityEngine;
public interface IUtilityAction
{
    string Name { get; } //nombre de la accion
    float GetScore(Animal animal);//que tan urgente o viable es hacer x accion
    void Execute(Animal animal);//que accion ejecutar
}