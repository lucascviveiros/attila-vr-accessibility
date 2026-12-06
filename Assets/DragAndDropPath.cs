#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.IO;

public class DragAndDropPath : MonoBehaviour
{
    [Header("Arraste aqui um asset ou arquivo")]
    public Object droppedObject; // Pode ser prefab, modelo, textura etc.

    [ContextMenu("Mostrar Caminho")]
    public void ShowPath()
    {
        if (droppedObject == null)
        {
            Debug.LogWarning("Nenhum objeto arrastado!");
            return;
        }

        string path = AssetDatabase.GetAssetPath(droppedObject);

        if (string.IsNullOrEmpty(path))
        {
            Debug.LogWarning("Não foi possível obter o caminho. Talvez não seja um asset.");
            return;
        }

        // Caminho relativo dentro do projeto
        Debug.Log("Caminho do objeto (Assets): " + path);

        // Caminho absoluto no sistema de arquivos
        string absPath = Path.GetFullPath(path);
        Debug.Log("Caminho absoluto: " + absPath);
    }
}
#endif
