
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ResourceRespawner : MonoBehaviour
{
    public static ResourceRespawner Instance { get; private set; }

    private HashSet<GameObject> _respawningResources =
        new HashSet<GameObject>();

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void RespawnAfterDelay(GameObject resource, float delay = 5f)
    {
        if (resource == null || _respawningResources.Contains(resource))
            return;

        StartCoroutine(RespawnRoutine(resource, delay));
    }

    private IEnumerator RespawnRoutine(GameObject resource, float delay)
    {
        _respawningResources.Add(resource);

        resource.SetActive(false);

        Debug.Log("[Respawner] Recurso desactivado: " + resource.name);

        yield return new WaitForSeconds(delay);

        if (resource != null)
        {
            resource.SetActive(true);

            Debug.Log("[Respawner] Recurso reaparecido: " + resource.name);
        }

        _respawningResources.Remove(resource);
    }
}
