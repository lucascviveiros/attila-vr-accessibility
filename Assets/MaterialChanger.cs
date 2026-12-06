using UnityEngine;

public class MonitorChanger : MonoBehaviour
{
    [SerializeField] private GameObject defaultStateObject; // GameObject para o estado padrão
    [SerializeField] private GameObject completedStateObject; // GameObject para o estado de completado

    private void Awake()
    {
        // Verifica o estado salvo no PlayerPrefs
        bool isCompleted = PlayerPrefs.GetInt("PolitraumaCompleted", 0) == 1;

        defaultStateObject.SetActive(!isCompleted);
        completedStateObject.SetActive(isCompleted);
    }
}