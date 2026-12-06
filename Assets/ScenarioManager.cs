using UnityEngine;

public class ScenarioManager : Singleton<ScenarioManager>
{
    [SerializeField]
    private GameObject MedicoScenario;
    [SerializeField]
    private GameObject EnfermeiroScenario;

    public void EnableMedicoScenario() => MedicoScenario?.SetActive(true);

    public void EnableEnfermeiroScenario() => EnfermeiroScenario?.SetActive(true);

}
