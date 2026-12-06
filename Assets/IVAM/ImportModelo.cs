using System.IO;
using TMPro;
using UnityEngine;
using UnityGLTF;   
using static System.Windows.Forms.VisualStyles.VisualStyleElement.TextBox;

public class ImportModelo : Singleton<ImportModelo> 
{
    [Header("Pai para o modelo importado (ex.: Ground)")]
    [SerializeField]
    private TextMeshProUGUI textCarregando;
    [SerializeField] private GameObject Original;

    [SerializeField] private GameObject Preview;

    [Header("Câmera para auto-enquadrar (opcional)")]
    [SerializeField] private Camera viewCamera;

    [Header("UI 2D para mostrar dimensões (TextMeshProUGUI)")]
    [SerializeField] private TMP_Text dimensionsText;

    [Header("Último modelo importado")]
    public GameObject importedRoot;

    [Header("Ajustes automáticos")]
    private bool autoCenterToOrigin = true;
    private bool autoFitToCamera = true;
    [Header("Reescala para que a MAIOR dimensão seja <= este valor (0 = não reescala)")]
    private float targetMaxSizeMeters = 300f; //antes 300 para caber na camera

    public void ClearChildren()
    {
        if (Preview == null) return;
        // Percorre todos os filhos
        for (int i = Preview.transform.childCount - 1; i >= 0; i--)
        {
            Transform child = Preview.transform.GetChild(i);
            Destroy(child.gameObject); // se for no runtime
        }
    }
    public void Import(string absolutePath)
    {
        textCarregando.gameObject.SetActive(true);
        textCarregando.text = "Carregando...";

        if (string.IsNullOrEmpty(absolutePath) || !File.Exists(absolutePath))
        {
            Debug.LogError("Arquivo não encontrado: " + absolutePath);
            return;
        }
        if (!Original)
        {
            Debug.LogError("Defina o ParentObject (ex.: Ground) no Inspector.");
            return;
        }

        if (importedRoot != null)
        {
            ClearChildren();
            Destroy(importedRoot);
            Debug.Log("<color=red>Old importedRoot destroyed</color>");
        }
        importedRoot = new GameObject("ImportedModel");
        importedRoot.transform.SetParent(Original.transform, false);
        importedRoot.transform.localPosition = Vector3.zero;
        importedRoot.transform.localRotation = Quaternion.identity;
        importedRoot.transform.localScale = Vector3.one;

        var loader = importedRoot.AddComponent<GLTFComponent>();
        loader.loadOnStart = false;                        // evita duplo carregamento
        loader.LoadFromStreamingAssets = false;
        loader.GLTFUri = absolutePath.Replace("\\", "/");
        loader.Multithreaded = false;

        loader.onLoadComplete += () =>
        {
            try
            {
                Debug.Log("[Import] onLoadComplete disparado. Iniciando pós-processamento…");
                PostProcessImported(importedRoot);
                textCarregando.gameObject.SetActive(false);

            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Pós-processamento falhou: " + e.Message);
                textCarregando.gameObject.SetActive(true);
                textCarregando.text = "Erro:" +e;
            }
        };

        loader.Load();

        Debug.Log($"Modelo importado como filho de: {Original.name}\nPath: {absolutePath}");
    }

    void PostProcessImported(GameObject root)
    {
        if (!root) return;

        var b0 = CalculateBounds(root);
        Debug.Log($"[Post] Bounds INICIAIS  Center={b0.center}  Size={b0.size}  Extents={b0.extents}");

        if (autoCenterToOrigin)
        {
            var b = CalculateBounds(root);
            Vector3 delta = root.transform.InverseTransformVector(-b.center);
            Debug.Log($"[Post] Centralizando: deltaLocal={delta}");
            ShiftChildrenLocal(root.transform, delta);

            var bAfterCenter = CalculateBounds(root);
            Debug.Log($"[Post] Bounds APÓS CENTRAR  Center={bAfterCenter.center}  Size={bAfterCenter.size}");
        }

        if (targetMaxSizeMeters > 0f)
        {
            var b = CalculateBounds(root);
            float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (maxDim > 0.0001f)
            {
                float k = targetMaxSizeMeters / maxDim;
                Debug.Log($"[Post] Reescalando: maxDim={maxDim:F4}  targetMax={targetMaxSizeMeters}  fator={k:F4}  escalaAntiga={root.transform.localScale}");
                root.transform.localScale *= k;

                var bAfterScale = CalculateBounds(root);
                Debug.Log($"<color=green>Bounds APÓS ESCALA  Center</color>={bAfterScale.center}  Size={bAfterScale.size}  EscalaFinal={root.transform.localScale}");
            }
            else
            {
                Debug.Log($"[Post] maxDim muito pequeno ({maxDim}), ignorando reescala.");
            }
        }


        if (autoFitToCamera && viewCamera)
        {
            var b = CalculateBounds(root);
            Debug.Log($"[Post] FitCamera: CamPos={viewCamera.transform.position}  CamRot={viewCamera.transform.rotation.eulerAngles}  FOV={viewCamera.fieldOfView}  Aspect={viewCamera.aspect}");
            FitCameraToBounds(viewCamera, b, 1.1f);
            Debug.Log($"[Post] FitCamera: NOVA CamPos={viewCamera.transform.position}  CamRot={viewCamera.transform.rotation.eulerAngles}");
        }

        UpdateDimensionText(root);
        
        if (WalkAndLookAt.Instance != null)
        {
            var b = CalculateBounds(root);
            float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            WalkAndLookAt.Instance.CalibrateSpeeds(maxDim);
        }

        //LogMaterials(root);
    }

    public void UpdateDimensionText(GameObject root)
    {
        if (dimensionsText != null)
        {
            var b = CalculateBounds(root);
            dimensionsText.text = $"Dimensões (L×A×P): {b.size.x:0.##} m × {b.size.y:0.##} m × {b.size.z:0.##} m";
            Debug.Log($"[Post]<color=green> UI Dimensões atualizada</color>: {dimensionsText.text}");

        }
    }

    Bounds CalculateBounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>(true);
        Bounds b = new Bounds(go.transform.position, Vector3.zero);
        bool hasAny = false;
        foreach (var r in renderers)
        {
            if (!r) continue;
            if (!hasAny) { b = r.bounds; hasAny = true; }
            else b.Encapsulate(r.bounds);
        }
        if (!hasAny) b = new Bounds(go.transform.position, Vector3.one * 0.001f);

        // debug de bounds por objeto
        Debug.Log($"[CalcBounds] GO={go.name}  Center={b.center}  Size={b.size}  Extents={b.extents}  Renderers={renderers.Length}");
        return b;
    }

    void ShiftChildrenLocal(Transform root, Vector3 localDelta)
    {
        foreach (Transform child in root)
            child.localPosition += localDelta;
    }

    void FitCameraToBounds(Camera cam, Bounds b, float padding = 1.15f)
    {
        if (!cam) return;

        // 1) Centro e cantos do bounds (em WORLD)
        Vector3 c = b.center;
        Vector3 e = b.extents;
        Vector3[] corners =
        {
        c + new Vector3(+e.x, +e.y, +e.z),
        c + new Vector3(+e.x, +e.y, -e.z),
        c + new Vector3(+e.x, -e.y, +e.z),
        c + new Vector3(+e.x, -e.y, -e.z),
        c + new Vector3(-e.x, +e.y, +e.z),
        c + new Vector3(-e.x, +e.y, -e.z),
        c + new Vector3(-e.x, -e.y, +e.z),
        c + new Vector3(-e.x, -e.y, -e.z),
    };

        // 2) Eixos da câmera
        Transform t = cam.transform;
        Vector3 fwd = t.forward;     // +Z da câmera (apontando para frente)
        Vector3 right = t.right;     // +X
        Vector3 up = t.up;           // +Y

        // 3) Projeta cantos no espaço da câmera (coordenadas relativas ao centro do bounds)
        //    Queremos o tamanho "aparente" no plano de imagem -> usa dot em right/up
        float maxHalfW = 0f; // half-width no plano de imagem (em metros no mundo)
        float maxHalfH = 0f; // half-height
        float maxDepthFromCenter = 0f; // quanto o bounds se estende para frente/atrás do centro, ao longo do forward
        for (int i = 0; i < corners.Length; i++)
        {
            Vector3 d = corners[i] - c;
            float hw = Mathf.Abs(Vector3.Dot(d, right));
            float hh = Mathf.Abs(Vector3.Dot(d, up));
            float dz = Mathf.Abs(Vector3.Dot(d, fwd));
            if (hw > maxHalfW) maxHalfW = hw;
            if (hh > maxHalfH) maxHalfH = hh;
            if (dz > maxDepthFromCenter) maxDepthFromCenter = dz;
        }

        // 4) Distâncias necessárias para caber na vertical e horizontal
        //    (metade do FOV vertical/horizontal)
        float fovV = cam.fieldOfView * Mathf.Deg2Rad;
        float fovH = 2f * Mathf.Atan(Mathf.Tan(fovV * 0.5f) * cam.aspect);

        float distV = maxHalfH / Mathf.Tan(fovV * 0.5f);
        float distH = maxHalfW / Mathf.Tan(fovH * 0.5f);

        // 5) Distância mínima até o centro: a maior entre largura/altura
        float distToCenter = Mathf.Max(distV, distH);

        // 6) Garante que TODA a profundidade do bounds fique à frente do near clip
        //    (centro + “semi-profundidade”)
        float nearPad = Mathf.Max(0.05f, cam.nearClipPlane * 2f); // um bufferzinho
        float distFromCam = distToCenter + maxDepthFromCenter + nearPad;

        // 7) Padding final
        distFromCam *= Mathf.Max(1f, padding);

        // 8) Posiciona mantendo orientação atual
        Vector3 dir = -fwd.normalized; // mover ao longo do -forward (voltar a câmera)
        Vector3 newPos = c + dir * distFromCam;

        // DEBUG detalhado
        Debug.Log(
            $"[FitCamera+] Ctr={c} Size={b.size} Ext={e} | " +
            $"HalfW={maxHalfW:F2} HalfH={maxHalfH:F2} DepthHalf={maxDepthFromCenter:F2} | " +
            $"FOVv={cam.fieldOfView:F2} FOVh={(fovH * Mathf.Rad2Deg):F2} | " +
            $"distV={distV:F2} distH={distH:F2} -> distToCenter={distToCenter:F2} | " +
            $"near={cam.nearClipPlane:F3} pad={nearPad:F2} | " +
            $"FINAL={distFromCam:F2}  OldPos={cam.transform.position} -> NewPos={newPos}"
        );

        cam.transform.position = newPos;
        cam.transform.LookAt(c);
    }

    /*public void EnableObj()
    {
        importedRoot.SetActive(true);
    }


    void LogMaterials(GameObject root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine("=== MATERIAL DEBUG ===");

        int rIndex = 0;
        foreach (var r in renderers)
        {
            if (!r) continue;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (!m) continue;

                string texProp = GetFirstTexPropWithValue(m); // pode ser "_BaseColorMap", "_MainTex", etc.
                string colProp = GetColorProp(m);

                string colVal = "-";
                if (!string.IsNullOrEmpty(colProp))
                {
                    try { colVal = ColorToString(m.GetColor(colProp)); }
                    catch { colVal = "(erro ao ler cor)"; }
                }

                sb.AppendLine(
                    $"Renderer[{rIndex}] '{r.gameObject.name}' | Mat[{i}] '{m.name}' | Shader='{m.shader.name}' | " +
                    $"TexProp='{(texProp ?? "none")}' | ColorProp='{(colProp ?? "none")}' Color={colVal}"
                );
            }
            rIndex++;
        }

        Debug.LogWarning("M: " + sb.ToString());
    }

    static string ColorToString(Color c) => $"({c.r:0.###},{c.g:0.###},{c.b:0.###},{c.a:0.###})";

    string GetFirstTexPropWithValue(Material m)
    {
        string[] preferred =
        {
        "_BaseColorMap",      // nome comum no PBRGraph
        "_BaseColorTexture",  // outro nome comum glTF
        "_BaseMap",           // URP/HDRP Lit
        "_MainTex"            // Built-in
    };
        foreach (var p in preferred)
            if (m.HasProperty(p) && m.GetTexture(p) != null) return p;

        // fallback genérico
        foreach (var p in m.GetTexturePropertyNames())
            if (m.GetTexture(p) != null) return p;

        return null;
    }

    string GetColorProp(Material m)
    {
        // ordem de prioridade
        string[] candidates =
        {
        "_BaseColor",          // URP/HDRP Lit & muitos PBRGraph
        "_Color",              // Standard/Unlit
        "_BaseTint", "_Tint",  // Shader Graph comuns
        "_AlbedoColor",        // variantes
        "_BaseColorFactor",    // glTF PBR Graph costuma expor este
        "_EmissiveColor", "_EmissionColor" // útil para debug
    };

        foreach (var p in candidates)
            if (m.HasProperty(p)) return p;

        return null;
    } */
}
