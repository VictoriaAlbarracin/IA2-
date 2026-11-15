using System.Collections;
using UnityEngine;

public class ResourceRespawner : MonoBehaviour
{
    public static ResourceRespawner Instance { get; private set; }

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    public void RespawnAfterDelay(GameObject resource, float delay = 5f)
    {
        if (resource != null)
        {
            StartCoroutine(RespawnRoutine(resource, delay));
        }
    }

    private IEnumerator RespawnRoutine(GameObject resource, float delay)
    {
        resource.SetActive(false);
        yield return new WaitForSeconds(delay);

        if (resource != null)
        {
            resource.SetActive(true);
        }
    }
}