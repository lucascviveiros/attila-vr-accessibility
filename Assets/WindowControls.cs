using UnityEngine;
using System.Runtime.InteropServices;

public class WindowControls : MonoBehaviour
{
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    [DllImport("user32.dll")]
    private static extern System.IntPtr GetActiveWindow();

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(System.IntPtr hWnd, int nCmdShow);

    private const int SW_MINIMIZE = 6;
#endif

    /// <summary>
    /// Minimiza a aplicação (somente no Windows).
    /// </summary>
    public void MinimizeApp()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        System.IntPtr hWnd = GetActiveWindow();
        ShowWindow(hWnd, SW_MINIMIZE);
#else
        Debug.Log("MinimizeApp só funciona no Windows.");
#endif
    }

    /// <summary>
    /// Fecha a aplicação.
    /// </summary>
    public void CloseApp()
    {
#if UNITY_EDITOR
        // Se estiver no Editor, só para o modo Play
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
