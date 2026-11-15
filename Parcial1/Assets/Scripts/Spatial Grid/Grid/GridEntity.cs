using System;
using UnityEngine;

public class GridEntity : MonoBehaviour
{
    public event Action<GridEntity> OnMove = delegate { };
    public bool onGrid;
    private Vector3 _lastPosition;

    private void OnEnable()
    {
        _lastPosition = transform.position;
        OnMove(this); // Se registra o actualiza en la grilla cada vez que aparece o reaparece
    }

    private void Update()
    {
        if (transform.position != _lastPosition)
        {
            _lastPosition = transform.position;
            OnMove(this);
        }
    }
}