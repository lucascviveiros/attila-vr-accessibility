using UnityEngine;

public class PolygonCounter : MonoBehaviour
{
    void Start()
    {
        // Chama a contagem de triângulos após 3 segundos
        Invoke("CountAndLogTriangles", 3f);
    }

    void CountAndLogTriangles()
    {
        int totalTriangles = CountTrianglesRecursive(gameObject);
        Debug.Log("<color=green>Total de polígonos (triângulos) no Prefab: </color>" + totalTriangles);
    }

    int CountTrianglesRecursive(GameObject obj)
    {
        int triangleCount = 0;

        // Contar triângulos de MeshFilters (malhas estáticas)
        MeshFilter meshFilter = obj.GetComponent<MeshFilter>();
        if (meshFilter != null && meshFilter.sharedMesh != null)
        {
            triangleCount += meshFilter.sharedMesh.triangles.Length / 3;
        }

        // Contar triângulos de SkinnedMeshRenderers (malhas animadas)
        SkinnedMeshRenderer skinnedMeshRenderer = obj.GetComponent<SkinnedMeshRenderer>();
        if (skinnedMeshRenderer != null && skinnedMeshRenderer.sharedMesh != null)
        {
            triangleCount += skinnedMeshRenderer.sharedMesh.triangles.Length / 3;
        }

        // Contar triângulos de MeshRenderer sem MeshFilter (caso a mesh seja compartilhada via GPU Instancing)
        MeshRenderer meshRenderer = obj.GetComponent<MeshRenderer>();
        if (meshRenderer != null)
        {
            Mesh mesh = meshFilter?.sharedMesh ?? meshRenderer.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh != null)
            {
                triangleCount += mesh.triangles.Length / 3;
            }
        }

        // Percorrer recursivamente todos os filhos
        foreach (Transform child in obj.transform)
        {
            triangleCount += CountTrianglesRecursive(child.gameObject);
        }

        return triangleCount;
    }
}
