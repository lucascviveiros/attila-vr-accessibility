using SFB;
using System.IO;
using TMPro;
using UnityEngine;

public class FilePickerExample : Singleton<FilePickerExample>
{
    [SerializeField]
    private TextMeshProUGUI textMeshPro;

    [SerializeField]
    private GameObject ImportButton;

    public ImportModelo importer;

    string pathtoImport;

    public void PickFile()
    {
        // Filtro opcional (ex.: só GLB/GLTF)
        var extensions = new[] {
            new ExtensionFilter("3D Models", "glb", "gltf"),
            new ExtensionFilter("All Files", "*" ),
        };

        var paths = StandaloneFileBrowser.OpenFilePanel("Selecione um modelo", "", extensions, false);
        if (paths.Length > 0)
        {
            Debug.Log("Arquivo escolhido: " + paths[0]);
            textMeshPro.text = "Abrir Asset: " + paths[0];
            pathtoImport = paths[0];
            ImportButton.SetActive(true);
        }
    }

    //chamado no editor pelo button
    public void Import()
    {
        if (string.IsNullOrEmpty(pathtoImport))
        {
            Debug.LogError("Nenhum arquivo selecionado para importação!");
            return;
        }

        importer.Import(pathtoImport);
    }

    // Retorna caminho absoluto .glb escolhido pelo usuário, ou null se cancelar
    public string PickExportPath(string suggestedName = "A11yPreview.glb")
    {
        var extensions = new[] {
        new ExtensionFilter("glTF Binary", "glb"),
        new ExtensionFilter("Todos os arquivos", "*"),
    };

        string path = StandaloneFileBrowser.SaveFilePanel(
            "Salvar modelo como...",
            "",                       // diretório inicial (vazio = último usado pelo SO)
            Path.GetFileNameWithoutExtension(suggestedName),
            extensions
        );

        if (string.IsNullOrEmpty(path))
        {
            Debug.Log("[Export] Usuário cancelou a escolha do arquivo.");
            return null;
        }

        // Garante extensão .glb
        if (!path.ToLowerInvariant().EndsWith(".glb"))
            path += ".glb";

        return path;
    }

}
