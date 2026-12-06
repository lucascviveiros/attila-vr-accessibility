using UnityEngine;

/// <summary>
/// Avoid duplicated menu canvas enable
/// </summary>
public class ToggleActiveObjects : MonoBehaviour
{
    public GameObject otherMenuCanvas; 

    private void OnEnable()
    {
        if (otherMenuCanvas != null && otherMenuCanvas.activeSelf)
        {
            otherMenuCanvas.SetActive(false);
        }
    }
}
