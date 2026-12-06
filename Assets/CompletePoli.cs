using UnityEngine;

/// <summary>
/// used to change the sprites of the MRI monitor based on user choice
/// </summary>
public class CompletePoli : MonoBehaviour
{
   public void CompletePolitrauma()
    {
        PlayerPrefs.SetInt("PolitraumaCompleted", 1); // Salva como 1 (true)
        PlayerPrefs.Save(); 
    }

    public void CompleteOther()
    {
        PlayerPrefs.SetInt("PolitraumaCompleted", 0); // Salva como 0 (false)
        PlayerPrefs.Save(); 
    }
}
