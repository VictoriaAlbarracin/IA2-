using UnityEngine;
using UnityEngine.UI;

public class AnimalNeedsUI : MonoBehaviour
{
    [Header("Animal")]
    [SerializeField] private Animal _animal;

    [Header("Needs Bars")]
    [SerializeField] private Image _hungerBar;
    [SerializeField] private Image _thirstBar;
    [SerializeField] private Image _energyBar;

    private Camera _camera;

    private void Awake()
    {
        if (_animal == null)
            _animal = GetComponentInParent<Animal>();

        _camera = Camera.main;
    }

    private void LateUpdate()
    {
        if (_animal == null) return;

        _hungerBar.fillAmount = _animal.hunger / 100f;
        _thirstBar.fillAmount = _animal.thirst / 100f;
        _energyBar.fillAmount = _animal.energy / 100f;

        // Mantener las barras orientadas hacia la camara
        if (_camera != null)
            transform.rotation = _camera.transform.rotation;
    }
}