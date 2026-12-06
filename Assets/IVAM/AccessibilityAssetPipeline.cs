using UnityEngine.Rendering;
using System.IO;
using UnityEngine;
using UnityGLTF;   

public class AccessibilityAssetPipeline : MonoBehaviour
{
    private string exportFileName = "modelo 3D.glb";
    private GameObject _preview; 

    public void IncreaseScalePreview(float multiplier = 1.1f)
    {
        if (multiplier <= 0f) { Debug.LogWarning("Multiplier inválido."); return; }
        if (!ManagerPreview.Instance.EnsurePreview()) return;

        var preview = ManagerPreview.Instance.GetPreview();
        ApplyScale(preview, multiplier);

        if (ImportModelo.Instance != null) ImportModelo.Instance.UpdateDimensionText(preview);
    }

    public void DecreaseScalePreview(float multiplier = 0.9f)
    {
        if (multiplier <= 0f) { Debug.LogWarning("Multiplier inválido."); return; }
        if (!ManagerPreview.Instance.EnsurePreview()) return;

        var preview = ManagerPreview.Instance.GetPreview();
        ApplyScale(preview, multiplier, false);

        if (ImportModelo.Instance != null) ImportModelo.Instance.UpdateDimensionText(preview);
    }

    public void ApplyScale(GameObject obj, float scaleMultiplier, bool increase = true)
    {
        Debug.LogWarning("Apply Scale: " + scaleMultiplier);
        if (!obj) return;

        if (increase)
            obj.transform.localScale = obj.transform.localScale * scaleMultiplier;
        else
            obj.transform.localScale = obj.transform.localScale / scaleMultiplier;

        Debug.LogWarning("LocalScale: " + obj.transform.localScale);

        //EditorUtility.SetDirty(obj);

    }

    static bool TryGetColorProp(Material m, out string prop)
    {
        // Ordem cobre glTF PBRGraph e pipelines comuns
        string[] candidates = {
        "_BaseColor",        // URP/HDRP Lit + PBRGraph
        "_BaseColorFactor",  // PBRGraph (mapeia emissivo/base em alguns grafos)
        "_Color"             // Built-in/Unlit/Standard
    };
        foreach (var p in candidates)
            if (m.HasProperty(p)) { prop = p; return true; }
        prop = null; return false;
    }

    // Procura textura "base color" usando nomes típicos de glTF e fallback
    static bool TryGetAnyBaseTex(Material m, out string prop)
    {
        string[] preferred = {
        "_BaseColorMap",      // glTF PBRGraph (muito comum)
        "_BaseColorTexture",  // variação de PBRGraph
        "baseColorTexture",   // alguns grafos expõem em minúsculo
        "_BaseMap",           // URP/HDRP Lit
        "_MainTex"            // Built-in
    };

        foreach (var p in preferred)
            if (m.HasProperty(p) && m.GetTexture(p) != null) { prop = p; return true; }

        // Fallback genérico
        foreach (var p in m.GetTexturePropertyNames())
            if (m.GetTexture(p) != null) { prop = p; return true; }

        prop = null;
        return false;
    }

    public void ApplyOutlineGeometry(GameObject obj, float outlineWidth, Color outlineColor, bool includeChildren = true)
    {
        if (!obj) return;

        var unlitShader = Shader.Find("Unlit/Color");
        var meshRenderers = includeChildren ? obj.GetComponentsInChildren<MeshRenderer>(true) : obj.GetComponents<MeshRenderer>();
        var skinnedRenderers = includeChildren ? obj.GetComponentsInChildren<SkinnedMeshRenderer>(true) : obj.GetComponents<SkinnedMeshRenderer>();

        foreach (var mr in meshRenderers)
        {
            var mf = mr.GetComponent<MeshFilter>();
            if (!mf || !mf.sharedMesh) continue;

            var baked = Instantiate(mf.sharedMesh);
            BakeInvertedHull(baked, outlineWidth);

            var go = new GameObject(mr.name + "_Outline");
            go.transform.SetParent(mr.transform, false);
            var outMf = go.AddComponent<MeshFilter>();
            outMf.sharedMesh = baked;

            var outMr = go.AddComponent<MeshRenderer>();
            var mat = new Material(unlitShader) { color = outlineColor };
            outMr.sharedMaterial = mat;
        }

        foreach (var smr in skinnedRenderers)
        {
            if (!smr.sharedMesh) continue;

            var bakedMesh = new Mesh();
            smr.BakeMesh(bakedMesh);
            BakeInvertedHull(bakedMesh, outlineWidth);

            var go = new GameObject(smr.name + "_Outline");
            go.transform.SetParent(smr.transform, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = bakedMesh;

            var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(unlitShader) { color = outlineColor };
            mr.sharedMaterial = mat;
        }
    }
    
    void BakeInvertedHull(Mesh mesh, float width)
    {
        var vertices = mesh.vertices;
        var normals = mesh.normals;
        var triangles = mesh.triangles;

        if (normals == null || normals.Length != vertices.Length)
        {
            mesh.RecalculateNormals();
            normals = mesh.normals;
        }

        for (int i = 0; i < vertices.Length; i++)
            vertices[i] += normals[i] * width;

        for (int i = 0; i < triangles.Length; i += 3)
        {
            int t = triangles[i];
            triangles[i] = triangles[i + 1];
            triangles[i + 1] = t;
        }

        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
    }

    public void ApplyPseudoInvert(GameObject obj, bool includeChildren = true, float intensity = 1f)
    {
        if (!obj) { Debug.LogWarning("[A11y/Invert] Objeto nulo."); return; }
        intensity = Mathf.Clamp01(intensity);

        var rpa = GraphicsSettings.currentRenderPipeline;
        bool useURP = rpa != null && Shader.Find("Universal Render Pipeline/Unlit") != null;

        Shader shUnlitTex = useURP ? Shader.Find("Universal Render Pipeline/Unlit")
                                   : Shader.Find("Unlit/Texture");
        Shader shUnlitCol = useURP ? Shader.Find("Universal Render Pipeline/Unlit")
                                   : Shader.Find("Unlit/Color");
        string outTexProp = useURP ? "_BaseMap" : "_MainTex";
        string outColProp = useURP ? "_BaseColor" : "_Color";

        if (!shUnlitTex || !shUnlitCol)
            Debug.LogWarning("[A11y/Invert] Shaders Unlit não encontrados para o pipeline atual.");

        var renderers = includeChildren ? obj.GetComponentsInChildren<Renderer>(true)
                                        : obj.GetComponents<Renderer>();

        int rendCount = 0, matCount = 0, skipped = 0, toTex = 0, toCol = 0;

        foreach (var r in renderers)
        {
            if (!r) continue;
            rendCount++;

            var mats = r.materials; // instancia
            for (int i = 0; i < mats.Length; i++)
            {
                var srcMat = mats[i];
                if (!srcMat) continue;
                matCount++;

                if (srcMat.IsKeywordEnabled("A11Y_INVERTED"))
                {
                    skipped++;
                    Debug.Log($"[A11y/Invert] SKIP GO='{r.gameObject.name}' Mat[{i}]='{srcMat.name}' (já invertido).");
                    continue;
                }

                // 1) Base color por propriedade, se existir
                Color baseCol = Color.white;
                string baseColProp = "(none)";
                if (TryGetColorProp(srcMat, out var cp))
                {
                    baseColProp = cp;
                    try { baseCol = srcMat.GetColor(cp); } catch { /* ignora */ }
                }

                // 2) Se não houver prop de cor, tenta média de vertex colors do mesh
                if (baseColProp == "(none)")
                {
                    // MeshFilter
                    if (r is MeshRenderer mr)
                    {
                        var mf = mr.GetComponent<MeshFilter>();
                        if (mf && mf.sharedMesh && mf.sharedMesh.colors32 != null && mf.sharedMesh.colors32.Length > 0)
                        {
                            baseCol = AverageVertexColor(mf.sharedMesh.colors32);
                            baseColProp = "<vertexColor>";
                        }
                    }
                    // Skinned
                    if (baseColProp == "(none)" && r is SkinnedMeshRenderer smr && smr.sharedMesh)
                    {
                        var cols = smr.sharedMesh.colors32;
                        if (cols != null && cols.Length > 0)
                        {
                            baseCol = AverageVertexColor(cols);
                            baseColProp = "<vertexColor>";
                        }
                    }
                }

                var inv = new Color(1f - baseCol.r, 1f - baseCol.g, 1f - baseCol.b, 1f);
                inv = Color.Lerp(Color.white, inv, intensity);
                float minLuma = 0.18f; // ~18% cinza para não sumir
                float luma = 0.2126f * inv.r + 0.7152f * inv.g + 0.0722f * inv.b;
                if (luma < minLuma)
                {
                    float k = (minLuma - luma);
                    inv = new Color(Mathf.Clamp01(inv.r + k),
                                    Mathf.Clamp01(inv.g + k),
                                    Mathf.Clamp01(inv.b + k),
                                    inv.a);
                }

                // 3) Se houver textura base, mantém textura em Unlit e aplica tint
                if (TryGetAnyBaseTex(srcMat, out var srcTexProp))
                {
                    var tex = srcMat.GetTexture(srcTexProp);
                    var newMt = new Material(shUnlitTex);
                    if (tex) newMt.SetTexture(outTexProp, tex);
                    if (newMt.HasProperty(outColProp)) newMt.SetColor(outColProp, inv); else newMt.color = inv;

                    newMt.EnableKeyword("A11Y_INVERTED");
                    mats[i] = newMt; toTex++;

                    Debug.Log($"[A11y/Invert] → UnlitTex | GO='{r.gameObject.name}' Mat[{i}]='{srcMat.name}' " +
                              $"SrcShader='{srcMat.shader.name}' SrcTexProp='{srcTexProp}'→'{outTexProp}' " +
                              $"Base='{baseColProp}' {baseCol} Inv={inv} Pipeline={(useURP ? "URP" : "Built-in")}");
                }
                else
                {
                    var newMt = new Material(shUnlitCol);
                    if (newMt.HasProperty(outColProp)) newMt.SetColor(outColProp, inv); else newMt.color = inv;

                    newMt.EnableKeyword("A11Y_INVERTED");
                    mats[i] = newMt; toCol++;

                    Debug.Log($"[A11y/Invert] → UnlitColor | GO='{r.gameObject.name}' Mat[{i}]='{srcMat.name}' " +
                              $"SrcShader='{srcMat.shader.name}' (no-tex) Base='{baseColProp}' {baseCol} Inv={inv}");
                }
            }

            r.materials = mats;
        }

        Debug.Log($"[A11y/Invert] DONE Renderers={rendCount} Mats={matCount} →Tex={toTex} →Color={toCol} Skipped={skipped}");
    }

    private static Color AverageVertexColor(Color32[] cols)
    {
        if (cols == null || cols.Length == 0) return Color.white;
        long r = 0, g = 0, b = 0, a = 0;
        int n = cols.Length;
        for (int i = 0; i < n; i++) { r += cols[i].r; g += cols[i].g; b += cols[i].b; a += cols[i].a; }
        return new Color(r / 255f / n, g / 255f / n, b / 255f / n, a / 255f / n);
    }

    public enum ColorBlindMode { Protanopia, Deuteranopia, Tritanopia }


    public void ApplyDaltonize(GameObject obj, ColorBlindMode mode, bool includeChildren = true)
    {
        if (!obj) return;

        RemapSharedMaterials(obj, (src) =>
        {
            if (!src) return null;
            if (src.IsKeywordEnabled("A11Y_DALTONIZE")) return null;

            // precisa ter textura base para daltonização por textura
            if (!TryGetAnyBaseTex(src, out var srcTexProp)) return null;
            var tex = src.GetTexture(srcTexProp) as Texture2D;
            if (!tex) return null;

            // gera cópia daltonizada (em linear) usando cache
            var dal = DaltonizeCopyLinearWithCache(tex, mode);
            dal.name = tex.name + "_A11Y_" + mode;
            dal.filterMode = tex.filterMode;
            dal.wrapMode = tex.wrapMode;

            // mantém o SHADER original e todas as propriedades (normal, metallic, emission, etc.)
            var m = new Material(src.shader);
            m.CopyPropertiesFromMaterial(src);
            if (m.HasProperty(srcTexProp)) m.SetTexture(srcTexProp, dal);
            m.EnableKeyword("A11Y_DALTONIZE");
            m.hideFlags = HideFlags.DontSave;
            return m;

        }, includeChildren);

        // ---------- helper local (usa o mesmo dicionário _bcCache) ----------
        Texture2D DaltonizeCopyLinearWithCache(Texture2D src, ColorBlindMode mde)
        {
            // chave: textura + modo
            long key = ((long)src.GetInstanceID() << 8) ^ (long)((int)mde & 0xFF);
            if (_bcCache.TryGetValue(key, out var cached) && cached) return cached;

            // lê em linear
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0,
                                                RenderTextureFormat.ARGB32,
                                                RenderTextureReadWrite.Linear);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;

            // cria Texture2D linear
            var cpy = new Texture2D(src.width, src.height, TextureFormat.RGBA32,
                                    src.mipmapCount > 1, /*linear*/ true);
            cpy.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
            cpy.Apply(false);
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);

            // processa pixels em linear
            var px = cpy.GetPixels();
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                Vector3 v = new Vector3(c.r, c.g, c.b);
                Vector3 o;
                switch (mde)
                {
                    case ColorBlindMode.Protanopia:
                        o = new Vector3(
                            0.56667f * v.x + 0.43333f * v.y,
                            0.55833f * v.x + 0.44167f * v.y,
                            0.00000f * v.x + 0.24167f * v.y + 0.75833f * v.z);
                        break;
                    case ColorBlindMode.Deuteranopia:
                        o = new Vector3(
                            0.62500f * v.x + 0.37500f * v.y,
                            0.70000f * v.x + 0.30000f * v.y,
                            0.00000f * v.x + 0.30000f * v.y + 0.70000f * v.z);
                        break;
                    default: // Tritanopia
                        o = new Vector3(
                            0.95000f * v.x + 0.05000f * v.y,
                            0.00000f * v.x + 0.43333f * v.y + 0.56667f * v.z,
                            0.00000f * v.x + 0.47500f * v.y + 0.52500f * v.z);
                        break;
                }
                px[i] = new Color(Mathf.Clamp01(o.x), Mathf.Clamp01(o.y), Mathf.Clamp01(o.z), c.a);
            }
            cpy.SetPixels(px);
            cpy.Apply(true, false);

            // se o projeto estiver em Gamma, converte de linear->gamma
            if (QualitySettings.activeColorSpace == ColorSpace.Gamma)
            {
                var p = cpy.GetPixels();
                for (int i = 0; i < p.Length; i++)
                {
                    p[i].r = Mathf.LinearToGammaSpace(p[i].r);
                    p[i].g = Mathf.LinearToGammaSpace(p[i].g);
                    p[i].b = Mathf.LinearToGammaSpace(p[i].b);
                }
                cpy.SetPixels(p); cpy.Apply(true, false);
            }

            _bcCache[key] = cpy;
            return cpy;
        }
    }

    static void RemapSharedMaterials(GameObject go, System.Func<Material, Material> map, bool includeChildren = true)
    {
        var renderers = includeChildren ? go.GetComponentsInChildren<Renderer>(true) : go.GetComponents<Renderer>();
        foreach (var r in renderers)
        {
            var mats = r.sharedMaterials; // compartilhados
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var src = mats[i];
                var dst = map?.Invoke(src);
                if (dst != null && dst != src) { mats[i] = dst; changed = true; }
            }
            if (changed) r.sharedMaterials = mats;
        }
    }


    static Texture2D DaltonizeCopy(Texture2D src, ColorBlindMode mode)
    {
        var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        Graphics.Blit(src, rt);
        var prev = RenderTexture.active; RenderTexture.active = rt;

        var cpy = new Texture2D(src.width, src.height, TextureFormat.RGBA32, src.mipmapCount > 1);
        cpy.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0); cpy.Apply();
        RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);

        var px = cpy.GetPixels();
        // matrizes “didáticas” (não clínicas) — refine depois
        // (Procure por matrizes de correção Brettel/Viénot pra algo mais fiel.)
        for (int i = 0; i < px.Length; i++)
        {
            var c = px[i];
            Vector3 v = new Vector3(c.r, c.g, c.b);
            Vector3 o;
            switch (mode)
            {
                case ColorBlindMode.Protanopia: o = new Vector3(0.56667f * v.x + 0.43333f * v.y, 0.55833f * v.x + 0.44167f * v.y, 0.0f * v.x + 0.24167f * v.y + 0.75833f * v.z); break;
                case ColorBlindMode.Deuteranopia: o = new Vector3(0.625f * v.x + 0.375f * v.y, 0.70f * v.x + 0.30f * v.y, 0.0f * v.x + 0.30f * v.y + 0.70f * v.z); break;
                default: // Tritanopia
                    o = new Vector3(0.95f * v.x + 0.05f * v.y, 0.0f * v.x + 0.43333f * v.y + 0.56667f * v.z, 0.0f * v.x + 0.475f * v.y + 0.525f * v.z); break;
            }
            px[i] = new Color(Mathf.Clamp01(o.x), Mathf.Clamp01(o.y), Mathf.Clamp01(o.z), c.a);
        }
        cpy.SetPixels(px); cpy.Apply(true);
        return cpy;
    }
    public void ExportPreviewGLB()
    {
        if (!ManagerPreview.Instance.EnsurePreview()) return;

        var original = ManagerPreview.Instance.GetOriginal();
        var preview = ManagerPreview.Instance.GetPreview();
        bool origWasActive = original && original.activeSelf;
        if (original) original.SetActive(false);

        GameObject exportRoot = null;
        try
        {
            // constrói uma cena “achatada” pronta pra export (1 nó por renderer)
            exportRoot = BuildFlattenedExport(preview);

            string defaultName = string.IsNullOrEmpty(exportFileName) ? "A11yPreview.glb" : exportFileName;
            string savePath = FilePickerExample.Instance.PickExportPath(defaultName);
            if (string.IsNullOrEmpty(savePath)) return;

            var path = ExportToGLBAbsolute(exportRoot, savePath);
            Debug.Log("[Export] Preview exportado: " + path);
        }
        finally
        {
            if (exportRoot) Destroy(exportRoot);
            if (original) original.SetActive(origWasActive);
        }
    }
    GameObject BuildFlattenedExport(GameObject src)
    {
        // 0) clone temporário pra não sujar o preview
        var temp = Instantiate(src);
        temp.name = src.name + "_TMP_EXPORT";
        temp.transform.SetParent(null, true); // preserva TRS de mundo

        BakeRootScaleIntoRenderableNodes(temp.transform); //bake de escala


        // 1) Skins -> estático (mantém aparência/tamanho atuais)
        BakeSkinsToStatic(temp);

        // 2) Contêiner final: só nós com geometria, cada um com TRS de MUNDO
        var container = new GameObject("EXPORT_CONTAINER");
        int count = 0;

        foreach (var mr in temp.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mf = mr.GetComponent<MeshFilter>();
            if (!mf || !mf.sharedMesh) continue;

            var n = new GameObject(mr.gameObject.name);
            n.transform.SetParent(container.transform, false);
            n.transform.position = mr.transform.position;
            n.transform.rotation = mr.transform.rotation;
            //n.transform.localScale = mr.transform.localScale;

            var newMf = n.AddComponent<MeshFilter>();
            // opcional: instanciar pra isolar o asset no disco (bounds/recalcs só no export)
            newMf.sharedMesh = Instantiate(mf.sharedMesh);

            var newMr = n.AddComponent<MeshRenderer>();
            newMr.sharedMaterials = mr.sharedMaterials;

            count++;
        }

        // 3) limpa o temporário
        //DestroyImmediate(temp);

        // 4) remove componentes de runtime (por garantia)
        //StripRuntimeImporterStuff(container);

        Debug.Log($"[Export] Flattened renderers: {count}");
        return container;
    }


    void BakeSkinsToStatic(GameObject root)
    {
        var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        foreach (var smr in smrs)
        {
            if (!smr.sharedMesh) continue;

            // bake pose atual
            var baked = new Mesh();
            smr.BakeMesh(baked);

            // cria substituto estático como filho (herda TRS local)
            var go = new GameObject(smr.name + "_Baked");
            go.transform.SetParent(smr.transform, false);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = baked;

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = smr.sharedMaterials;

            // remove o skinned original do clone de export (evita export duplicado)
            DestroyImmediate(smr);
        }
    }


    string ExportToGLBAbsolute(GameObject root, string absolutePath)
    {
        if (!root) { Debug.LogError("[Export] Root nulo."); return null; }
        if (string.IsNullOrEmpty(absolutePath)) { Debug.LogError("[Export] Caminho vazio."); return null; }

        Directory.CreateDirectory(Path.GetDirectoryName(absolutePath));

        string sceneName = Path.GetFileNameWithoutExtension(absolutePath);
        var exporter = new GLTFSceneExporter(
            new Transform[] { root.transform },
            (Texture tex) => tex != null ? tex.name : "texture"
        );

        using (var fs = new FileStream(absolutePath, FileMode.Create, FileAccess.Write))
        {
            exporter.SaveGLBToStream(fs, sceneName);
        }

        Debug.Log($"[Export] GLB salvo em: {absolutePath}");
        return absolutePath;
    }

    void StripRuntimeImporterStuff(GameObject go)
    {
        foreach (var c in go.GetComponentsInChildren<UnityGLTF.GLTFComponent>(true))
            DestroyImmediate(c);
        foreach (var c in go.GetComponentsInChildren<UnityGLTF.InstantiatedGLTFObject>(true))
            DestroyImmediate(c);
    }

    void BakeRootScaleIntoRenderableNodes(Transform root)
    {
        Vector3 s = root.localScale;
        if (Mathf.Approximately(s.x, 1f) && Mathf.Approximately(s.y, 1f) && Mathf.Approximately(s.z, 1f)) return;

        var allTransforms = root.GetComponentsInChildren<Transform>(true);
        foreach (var t in allTransforms)
        {
            if (t == root) continue;
            t.localPosition = Vector3.Scale(t.localPosition, s);
            t.localScale = Vector3.Scale(t.localScale, s);
        }
    }

    /// <summary>
    /// Called from Editor
    /// </summary>
    public void ApplyDaltonizeDeuteranopiaToPreview()
    {
        ColorBlindMode mode = ColorBlindMode.Deuteranopia;
        //ManagerPreview.Instance.SetParent(Preview);
        if (!ManagerPreview.Instance.EnsurePreview()) return;

        _preview = ManagerPreview.Instance.GetPreview();
        ApplyDaltonize(_preview, mode, true);
    }

    public void ApplyDaltonizeTritanopiaToPreview()
    {
        ColorBlindMode mode = ColorBlindMode.Tritanopia;
        if (!ManagerPreview.Instance.EnsurePreview()) return;

        _preview = ManagerPreview.Instance.GetPreview();
        ApplyDaltonize(_preview, mode, true);
    }

    public void ApplyDaltonizeProtanopiaToPreview()
    {
        ColorBlindMode mode = ColorBlindMode.Protanopia;
        if (!ManagerPreview.Instance.EnsurePreview()) return;
        _preview = ManagerPreview.Instance.GetPreview();
        ApplyDaltonize(_preview, mode, true);
    }

    public void ApplyOutlineToPreview(float width = 0.01f)
    {
        if (!ManagerPreview.Instance.EnsurePreview()) return;
        _preview = ManagerPreview.Instance.GetPreview();
        ApplyOutlineGeometry(_preview, width, Color.yellow, true);
    }


    // Chame este método no OnClick do Button (você pode passar os 3 floats no inspetor)
    public void ApplyBrightnessContrastToPreview()
    {
        float brightness = 0.1f; 
        float contrast = 1.25f; 
        float intensity = 1f;
        if (!ManagerPreview.Instance.EnsurePreview()) return;
        var preview = ManagerPreview.Instance.GetPreview();
        ApplyBrightnessContrast(preview, brightness, contrast, intensity, true);
    }


    // cache por textura + parâmetros (evita recomputar)
    private static readonly System.Collections.Generic.Dictionary<long, Texture2D> _bcCache = new();

    public void ApplyBrightnessContrast(
    GameObject obj,
    float brightness = 0f,     // -1..+1
    float contrast = 1f,       // 0..∞
    float intensity = 1f,      // 0..1 (blend)
    bool includeChildren = true,
    float pivot = 0.5f,        // 0..1 (meio-tom; em linear, 0.5 costuma funcionar bem)
    bool keepOriginalShader = true // true = mantém shader e propriedades
)
    {
        if (!obj) { Debug.LogWarning("[A11y/BC] Objeto nulo."); return; }
        brightness = Mathf.Clamp(brightness, -1f, 1f);
        contrast = Mathf.Max(0f, contrast);
        intensity = Mathf.Clamp01(intensity);
        pivot = Mathf.Clamp01(pivot);

        var renderers = includeChildren ? obj.GetComponentsInChildren<Renderer>(true)
                                        : obj.GetComponents<Renderer>();

        int rendCount = 0, matCount = 0, toTex = 0, toCol = 0, skipped = 0;

        foreach (var r in renderers)
        {
            if (!r) continue; rendCount++;
            var mats = r.materials; // instâncias
            for (int i = 0; i < mats.Length; i++)
            {
                var srcMat = mats[i]; if (!srcMat) continue; matCount++;
                if (srcMat.IsKeywordEnabled("A11Y_BC")) { skipped++; continue; }

                // 1) Se tem textura base: processa cópia e mantém shader original
                if (TryGetAnyBaseTex(srcMat, out var srcTexProp))
                {
                    var tex = srcMat.GetTexture(srcTexProp) as Texture2D;
                    if (tex)
                    {
                        var adj = BCCopyLinearWithCache(tex, brightness, contrast, intensity, pivot);
                        var m = keepOriginalShader ? new Material(srcMat.shader) : new Material(srcMat);
                        m.CopyPropertiesFromMaterial(srcMat);                 // preserva normal/emission/metallic/etc.
                        if (m.HasProperty(srcTexProp)) m.SetTexture(srcTexProp, adj);
                        m.EnableKeyword("A11Y_BC");
                        mats[i] = m; toTex++; continue;
                    }
                }

                // 2) Sem textura: ajusta BaseColor/Color no mesmo shader (fallback: Unlit/Color)
                if (TryGetColorProp(srcMat, out var cpCol))
                {
                    var baseCol = srcMat.GetColor(cpCol);
                    var finalCol = AdjustColorLinear(baseCol, brightness, contrast, intensity, pivot);
                    var mCol = new Material(srcMat.shader);
                    mCol.CopyPropertiesFromMaterial(srcMat);
                    mCol.SetColor(cpCol, finalCol);
                    mCol.EnableKeyword("A11Y_BC");
                    mats[i] = mCol; toCol++;
                }
                else
                {
                    // fallback duro
                    var mCol = new Material(Shader.Find("Unlit/Color")) { color = AdjustColorLinear(Color.white, brightness, contrast, intensity, pivot) };
                    mCol.EnableKeyword("A11Y_BC");
                    mats[i] = mCol; toCol++;
                }
            }
            r.materials = mats;
        }

        Debug.Log($"[A11y/BC] DONE Renderers={rendCount} Mats={matCount} →Tex={toTex} →Color={toCol} Skipped={skipped}");

        // ---------- helpers ----------
        Texture2D BCCopyLinearWithCache(Texture2D src, float b, float c, float k, float piv)
        {
            // chave compacta p/ cache
            int ib = Mathf.RoundToInt((b + 1f) * 1000f);
            int ic = Mathf.RoundToInt(c * 1000f);
            int ik = Mathf.RoundToInt(k * 1000f);
            int ip = Mathf.RoundToInt(piv * 1000f);
            long key = ((long)src.GetInstanceID() << 32) ^ ((long)ib << 24) ^ ((long)ic << 16) ^ ((long)ik << 8) ^ ip;
            if (_bcCache.TryGetValue(key, out var cached) && cached) return cached;

            // lê em linear, processa em linear, e grava de volta respeitando o color space do projeto
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;

            // 'linear: true' cria textura com dados lineares
            var cpy = new Texture2D(src.width, src.height, TextureFormat.RGBA32, src.mipmapCount > 1, true);
            cpy.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
            cpy.Apply(false);
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);

            var px = cpy.GetPixels(); // já em linear
            for (int i = 0; i < px.Length; i++)
            {
                var o = px[i];
                float rr = Mathf.Clamp01((o.r - piv) * c + piv + b);
                float gg = Mathf.Clamp01((o.g - piv) * c + piv + b);
                float bb = Mathf.Clamp01((o.b - piv) * c + piv + b);
                var a = new Color(rr, gg, bb, o.a);
                px[i] = Color.Lerp(o, a, k);
            }
            cpy.SetPixels(px);
            cpy.Apply(true, false);

            // Se o projeto estiver em Gamma, converte os pixels processados de linear->gamma
            if (QualitySettings.activeColorSpace == ColorSpace.Gamma)
            {
                var p = cpy.GetPixels();
                for (int i = 0; i < p.Length; i++)
                {
                    p[i].r = Mathf.LinearToGammaSpace(p[i].r);
                    p[i].g = Mathf.LinearToGammaSpace(p[i].g);
                    p[i].b = Mathf.LinearToGammaSpace(p[i].b);
                }
                cpy.SetPixels(p); cpy.Apply(true, false);
            }

            cpy.name = src.name + "_A11Y_BC";
            cpy.filterMode = src.filterMode; cpy.wrapMode = src.wrapMode;
            _bcCache[key] = cpy;
            return cpy;
        }

        Color AdjustColorLinear(Color c, float b, float con, float k, float piv)
        {
            // garante trabalhar em linear
            var lin = new Color(
                (QualitySettings.activeColorSpace == ColorSpace.Linear) ? c.r : Mathf.GammaToLinearSpace(c.r),
                (QualitySettings.activeColorSpace == ColorSpace.Linear) ? c.g : Mathf.GammaToLinearSpace(c.g),
                (QualitySettings.activeColorSpace == ColorSpace.Linear) ? c.b : Mathf.GammaToLinearSpace(c.b),
                c.a
            );
            float rr = Mathf.Clamp01((lin.r - piv) * con + piv + b);
            float gg = Mathf.Clamp01((lin.g - piv) * con + piv + b);
            float bb = Mathf.Clamp01((lin.b - piv) * con + piv + b);
            var outLin = Color.Lerp(lin, new Color(rr, gg, bb, lin.a), k);

            // volta para o espaço do projeto
            return (QualitySettings.activeColorSpace == ColorSpace.Linear)
                ? new Color(outLin.r, outLin.g, outLin.b, outLin.a)
                : new Color(Mathf.LinearToGammaSpace(outLin.r), Mathf.LinearToGammaSpace(outLin.g), Mathf.LinearToGammaSpace(outLin.b), outLin.a);
        }
    }

    // Chame este método direto no OnClick do Button (Unity Editor)
 /*   public void ApplyHighContrastTwoToneToPreview()
    {
        if (!ManagerPreview.Instance.EnsurePreview()) return;

        // valores fixos (pode trocar depois conforme necessidade)
        Color fgColor = Color.white;    // cor de destaque
        Color bgColor = Color.black;     // cor de fundo
        float intensity = .1f;              // intensidade do efeito (0..1)
        float threshold = 0.5f;            // ponto de corte da luminância
        float softness = 0.1f;            // suavização na transição

        var preview = ManagerPreview.Instance.GetPreview();
        //ApplyHighContrastTwoTone(preview, fgColor, bgColor, intensity, true, threshold, softness, true);

        //ApplyHighContrastTint(preview, fgColor, .1f, 1f);
        ApplyHighContrastUnlit(preview, fgColor, true, true);


    }
    */

    public void ApplyHighContrastTwoToneToPreview()
    {
        if (!ManagerPreview.Instance.EnsurePreview()) return;

        var preview = ManagerPreview.Instance.GetPreview();
        Color fgColor = Color.white;   // altas luminâncias
        Color bgColor = Color.black;   // baixas luminâncias

        float intensity = 1.0f;  // 0..1 (se 0.1 fica muito sutil, experimente 0.6–1.0)
        float threshold = 0.5f;  // ponto de corte
        float softness = 0.1f;  // transição suave

        ApplyHighContrastTwoTone(preview, fgColor, bgColor, intensity, true, threshold, softness, true);

        // opcional: combinar com contorno para reforçar arestas
        // ApplyOutlineGeometry(preview, 0.012f, Color.black, true);
    }





    // MODO ALTO CONTRASTE (cores chapadas) — troca materiais para Unlit/Color
    // Mantém apenas uma cor sólida por material e (opcionalmente) limpa texturas.
    // Use com Outline para máxima legibilidade.
    public void ApplyHighContrastUnlit(
        GameObject obj,
        Color fgColor,
        bool includeChildren = true,
        bool clearTextures = true   // true = remove mapas p/ export mais leve
    )
    {
        if (!obj) { Debug.LogWarning("[A11y/HC] Objeto nulo."); return; }

        var rpa = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
        bool useURP = rpa != null && Shader.Find("Universal Render Pipeline/Unlit") != null;

        // Shader Unlit de cor sólida
        Shader shUnlitCol = useURP ? Shader.Find("Universal Render Pipeline/Unlit")
                                   : Shader.Find("Unlit/Color");
        string colProp = useURP ? "_BaseColor" : "_Color";
        string texProp = useURP ? "_BaseMap" : "_MainTex";

        if (!shUnlitCol) { Debug.LogWarning("[A11y/HC] Shader Unlit não encontrado."); return; }

        var renderers = includeChildren ? obj.GetComponentsInChildren<Renderer>(true)
                                        : obj.GetComponents<Renderer>();

        int rendCount = 0, matCount = 0, changed = 0, skipped = 0;

        foreach (var r in renderers)
        {
            if (!r) continue; rendCount++;
            var mats = r.materials; // instâncias
            for (int i = 0; i < mats.Length; i++)
            {
                var src = mats[i];
                if (!src) continue; matCount++;

                if (src.IsKeywordEnabled("A11Y_HC")) { skipped++; continue; }

                var m = new Material(shUnlitCol);
                // Em URP, garantir que use cor sólida
                if (m.HasProperty(colProp)) m.SetColor(colProp, fgColor); else m.color = fgColor;
                if (clearTextures && m.HasProperty(texProp)) m.SetTexture(texProp, null);

                // Transparência coerente com alpha da cor (URP)
                if (useURP && m.HasProperty("_Surface"))
                {
                    // 0 = Opaque, 1 = Transparent
                    m.SetFloat("_Surface", fgColor.a < 0.999f ? 1f : 0f);
                }

                m.EnableKeyword("A11Y_HC");
                mats[i] = m; changed++;
            }
            r.materials = mats;
        }

        Debug.Log($"[A11y/HC] DONE Renderers={rendCount} Mats={matCount} Changed={changed} Skipped={skipped}");
    }

    // Wrapper p/ usar via Button no Preview (com opção de aplicar Outline junto)
    public void ApplyHighContrastUnlitToPreview(
        float r = 1f, float g = 1f, float b = 1f, float a = 1f,
        bool includeChildren = true,
        bool alsoAddOutline = true,
        float outlineWidth = 0.012f,
        float outlineR = 0f, float outlineG = 0f, float outlineB = 0f
    )
    {
        if (!ManagerPreview.Instance.EnsurePreview()) return;
        var preview = ManagerPreview.Instance.GetPreview();

        var fg = new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), Mathf.Clamp01(a));
        ApplyHighContrastUnlit(preview, fg, includeChildren, clearTextures: true);

        if (alsoAddOutline)
        {
            var oc = new Color(Mathf.Clamp01(outlineR), Mathf.Clamp01(outlineG), Mathf.Clamp01(outlineB), 1f);
            ApplyOutlineGeometry(preview, outlineWidth, oc, includeChildren);
        }
    }







    // Alto contraste mantendo o shader/textura (tinta forte sobre a textura original)
    // fgColor = cor de alto contraste (ex.: Color.yellow ou Color.white)
    // intensity = 0..1 (0 = original, 1 = 100% alto contraste)
    // contrast  = ganho de contraste sobre a luminância (1.5–2.0 recomendado)
    // saturation = 0..1 (0 = monocromático, 1 = mantém as cores originais antes do tint)
    // pivot = 0..1 ponto médio do contraste (0.5 padrão)
    // includeChildren = aplica em filhos
    public void ApplyHighContrastTint(
        GameObject obj,
        Color fgColor,
        float intensity = 1f,
        float contrast = 1.75f,
        float saturation = 0f,
        bool includeChildren = true,
        float pivot = 0.5f
    )
    {
        if (!obj) { Debug.LogWarning("[A11y/HC_TINT] Objeto nulo."); return; }
        intensity = Mathf.Clamp01(intensity);
        contrast = Mathf.Max(0f, contrast);
        saturation = Mathf.Clamp01(saturation);
        pivot = Mathf.Clamp01(pivot);

        var renderers = includeChildren ? obj.GetComponentsInChildren<Renderer>(true)
                                        : obj.GetComponents<Renderer>();

        foreach (var r in renderers)
        {
            if (!r) continue;
            var mats = r.materials; // instâncias
            for (int i = 0; i < mats.Length; i++)
            {
                var src = mats[i];
                if (!src) continue;
                if (src.IsKeywordEnabled("A11Y_HC_TINT")) continue;

                // 1) Caso com textura base: processa cópia e mantém shader original
                if (TryGetAnyBaseTex(src, out var baseProp))
                {
                    var tex = src.GetTexture(baseProp) as Texture2D;
                    if (tex)
                    {
                        var adj = HCTintCopyLinearWithCache(tex, fgColor, intensity, contrast, saturation, pivot);
                        adj.name = tex.name + "_A11Y_HC_TINT";
                        adj.filterMode = tex.filterMode; adj.wrapMode = tex.wrapMode;

                        var m = new Material(src.shader);
                        m.CopyPropertiesFromMaterial(src);     // preserva normal/emission/metallic etc.
                        if (m.HasProperty(baseProp)) m.SetTexture(baseProp, adj);
                        m.EnableKeyword("A11Y_HC_TINT");
                        mats[i] = m;
                        continue;
                    }
                }

                // 2) Sem textura: ajusta a cor base no mesmo shader (fallback para Unlit/Color)
                if (TryGetColorProp(src, out var colProp))
                {
                    var baseCol = src.GetColor(colProp);
                    var finalCol = HCTintColor(baseCol, fgColor, intensity, contrast, saturation, pivot);
                    var mCol = new Material(src.shader);
                    mCol.CopyPropertiesFromMaterial(src);
                    mCol.SetColor(colProp, finalCol);
                    mCol.EnableKeyword("A11Y_HC_TINT");
                    mats[i] = mCol;
                }
                else
                {
                    var finalCol = HCTintColor(Color.white, fgColor, intensity, contrast, saturation, pivot);
                    var mCol = new Material(Shader.Find("Unlit/Color")) { color = finalCol };
                    mCol.EnableKeyword("A11Y_HC_TINT");
                    mats[i] = mCol;
                }
            }
            r.materials = mats;
        }

        // -------- helpers locais (reutiliza o mesmo _bcCache) --------
        Texture2D HCTintCopyLinearWithCache(Texture2D src, Color fg, float k, float con, float sat, float piv)
        {
            if (k <= 0f) return src; // sem intensidade: mantém original

            // chave única p/ cache (método 0xH1)
            int ik = Mathf.RoundToInt(k * 1000f);
            int ic = Mathf.RoundToInt(con * 1000f);
            int isat = Mathf.RoundToInt(sat * 1000f);
            int ip = Mathf.RoundToInt(piv * 1000f);
            int ir = Mathf.RoundToInt(fg.r * 255f);
            int ig = Mathf.RoundToInt(fg.g * 255f);
            int ib = Mathf.RoundToInt(fg.b * 255f);
            // SUBSTITUA a linha de criação da chave por:
            long key = MakeCacheKey_HCTint(src, fg, ik, ic, isat, ip);

            if (_bcCache.TryGetValue(key, out var cached) && cached) return cached;

            // leitura em linear
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;

            var cpy = new Texture2D(src.width, src.height, TextureFormat.RGBA32, src.mipmapCount > 1, true);
            cpy.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
            cpy.Apply(false);
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);

            var px = cpy.GetPixels(); // linear
            var fgLin = ToLinear(fg);

            for (int i = 0; i < px.Length; i++)
            {
                var o = px[i]; // linear
                               // luminância (linear)
                float L = 0.2126f * o.r + 0.7152f * o.g + 0.0722f * o.b;
                // mistura de saturação (0 = mono)
                var colSat = new Color(Mathf.Lerp(L, o.r, sat),
                                       Mathf.Lerp(L, o.g, sat),
                                       Mathf.Lerp(L, o.b, sat),
                                       o.a);
                // contraste ao redor do pivot
                var cc = new Color(
                    Mathf.Clamp01((colSat.r - piv) * con + piv),
                    Mathf.Clamp01((colSat.g - piv) * con + piv),
                    Mathf.Clamp01((colSat.b - piv) * con + piv),
                    colSat.a
                );
                // usa o valor (pós-contraste) como máscara para a cor de FG (alto contraste)
                // equivalente a "lerp(black, fg, cc)"
                var tinted = new Color(cc.r * fgLin.r, cc.g * fgLin.g, cc.b * fgLin.b, cc.a);
                // mistura com o original conforme intensidade
                px[i] = Color.Lerp(o, tinted, k);
            }

            cpy.SetPixels(px);
            cpy.Apply(true, false);

            // se projeto em Gamma, converte de linear->gamma
            if (QualitySettings.activeColorSpace == ColorSpace.Gamma)
            {
                var p = cpy.GetPixels();
                for (int i = 0; i < p.Length; i++)
                {
                    p[i].r = Mathf.LinearToGammaSpace(p[i].r);
                    p[i].g = Mathf.LinearToGammaSpace(p[i].g);
                    p[i].b = Mathf.LinearToGammaSpace(p[i].b);
                }
                cpy.SetPixels(p); cpy.Apply(true, false);
            }

            _bcCache[key] = cpy;
            return cpy;
        }

        static long MakeCacheKey_HCTint(Texture2D src, Color fg, int ik, int ic, int isat, int ip)
        {
            unchecked
            {
                // FNV-1a 64-bit
                ulong key = 1469598103934665603UL;          // offset basis
                const ulong prime = 1099511628211UL;        // FNV prime

                // helpers locais
                void Mix(ulong v) { key ^= v; key *= prime; }
                byte R(Color c) => (byte)Mathf.Clamp(Mathf.RoundToInt(c.r * 255f), 0, 255);
                byte G(Color c) => (byte)Mathf.Clamp(Mathf.RoundToInt(c.g * 255f), 0, 255);
                byte B(Color c) => (byte)Mathf.Clamp(Mathf.RoundToInt(c.b * 255f), 0, 255);

                Mix((ulong)(uint)src.GetInstanceID());
                Mix(R(fg)); Mix(G(fg)); Mix(B(fg));
                Mix((ulong)(ushort)ik);
                Mix((ulong)(ushort)ic);
                Mix((ulong)(ushort)isat);
                Mix((ulong)(ushort)ip);

                return (long)key;
            }
        }

        Color HCTintColor(Color baseCol, Color fg, float k, float con, float sat, float piv)
        {
            // converte p/ linear
            Color o = ToLinear(baseCol);
            Color fgLin = ToLinear(fg);

            float L = 0.2126f * o.r + 0.7152f * o.g + 0.0722f * o.b;
            var colSat = new Color(Mathf.Lerp(L, o.r, sat),
                                   Mathf.Lerp(L, o.g, sat),
                                   Mathf.Lerp(L, o.b, sat),
                                   o.a);
            var cc = new Color(
                Mathf.Clamp01((colSat.r - piv) * con + piv),
                Mathf.Clamp01((colSat.g - piv) * con + piv),
                Mathf.Clamp01((colSat.b - piv) * con + piv),
                colSat.a
            );
            var tinted = new Color(cc.r * fgLin.r, cc.g * fgLin.g, cc.b * fgLin.b, cc.a);
            var outLin = Color.Lerp(o, tinted, k);

            // volta ao espaço do projeto
            return (QualitySettings.activeColorSpace == ColorSpace.Linear)
                ? outLin
                : new Color(Mathf.LinearToGammaSpace(outLin.r), Mathf.LinearToGammaSpace(outLin.g), Mathf.LinearToGammaSpace(outLin.b), outLin.a);
        }

        Color ToLinear(Color c)
        {
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) return c;
            return new Color(Mathf.GammaToLinearSpace(c.r), Mathf.GammaToLinearSpace(c.g), Mathf.GammaToLinearSpace(c.b), c.a);
        }
    }




    // OLD Alto Contraste "Two-Tone" — preserva o shader/material (normals/specular), mas
    // simplifica a textura para duas cores de alto contraste com threshold suave.
    // Melhoria vs versão anterior:
    // - Processa em espaço LINEAR, com desaturação parcial para reduzir “ruído” de cor
    // - Garante contraste mínimo entre fg/bg (aprox. WCAG) e clampa luminância
    // - Mantém o shader original e opcionalmente reduz brilho especular do material
    public void ApplyHighContrastTwoTone(
        GameObject obj,
        Color fgColor,                 // cor de destaque (ex.: amarelo/branco)
        Color bgColor,                 // cor de fundo (ex.: preto/azul-marinho)
        float intensity = 1f,          // 0..1 mistura com a textura original
        bool includeChildren = true,
        float threshold = 0.5f,        // ponto de corte da luminância (0..1)
        float softness = 0.10f,        // faixa de suavização ao redor do corte (0..1)
        bool keepOriginalShader = true // mantém shader/material original
    )
    {
        if (!obj) { Debug.LogWarning("[A11y/HC] Objeto nulo."); return; }

        // --- parâmetros internos p/ acessibilidade ---
        const float DESAT = 0.6f;      // quão forte desaturar a textura antes do mapeamento (0..1)
        const float MIN_LUMA = 0.06f;  // clamp inferior de luminância (evita preto absoluto)
        const float MAX_LUMA = 0.94f;  // clamp superior (evita branco absoluto)
        const float MIN_CONTRAST = 3.0f; // contraste mínimo aproximado entre fg/bg (razão WCAG)
        const bool REDUCE_SPECULAR = true; // reduz metallic/smooth p/ evitar brilhos

        intensity = Mathf.Clamp01(intensity);
        threshold = Mathf.Clamp01(threshold);
        softness = Mathf.Clamp(softness, 0f, 0.5f);

        // prepara fg/bg em linear e garante contraste mínimo entre eles
        Color fgLin = ToLinear(fgColor);
        Color bgLin = ToLinear(bgColor);
        EnsureMinContrast(ref fgLin, ref bgLin, MIN_CONTRAST);

        var renderers = includeChildren ? obj.GetComponentsInChildren<Renderer>(true)
                                        : obj.GetComponents<Renderer>();

        int rendCount = 0, matCount = 0, toTex = 0, toCol = 0, skipped = 0;

        foreach (var r in renderers)
        {
            if (!r) continue; rendCount++;
            var mats = r.materials; // instância
            for (int i = 0; i < mats.Length; i++)
            {
                var srcMat = mats[i]; if (!srcMat) continue; matCount++;
                if (srcMat.IsKeywordEnabled("A11Y_HC")) { skipped++; continue; }

                // 1) Com textura base: gera cópia two-tone mantendo shader e propriedades
                if (TryGetAnyBaseTex(srcMat, out var srcTexProp))
                {
                    var tex = srcMat.GetTexture(srcTexProp) as Texture2D;
                    if (tex)
                    {
                        var tt = TwoToneCopyLinearWithCache(tex, fgLin, bgLin, intensity, threshold, softness, DESAT, MIN_LUMA, MAX_LUMA);
                        tt.name = tex.name + "_A11Y_HC2";
                        tt.filterMode = tex.filterMode; tt.wrapMode = tex.wrapMode;

                        var m = keepOriginalShader ? new Material(srcMat.shader) : new Material(srcMat);
                        m.CopyPropertiesFromMaterial(srcMat);
                        if (m.HasProperty(srcTexProp)) m.SetTexture(srcTexProp, tt);
                        m.EnableKeyword("A11Y_HC");

                        if (REDUCE_SPECULAR)
                        {
                            // reduz brilho especular/reflexos (ajuda na leitura)
                            TrySetIfExists(m, "_Metallic", 0f);
                            TrySetIfExists(m, "_Smoothness", 0f);
                            TrySetIfExists(m, "_Glossiness", 0f);
                           TrySetIfExistsColor(m, "_SpecColor", Color.black);
                        }

                        mats[i] = m; toTex++; continue;
                    }
                }

                // 2) Sem textura: mapeia a cor base para esquema two-tone no MESMO shader
                Color baseCol = Color.white;
                if (TryGetColorProp(srcMat, out var cp))
                {
                    try { baseCol = srcMat.GetColor(cp); } catch { }
                    var mapped = TwoToneColor(ToLinear(baseCol), fgLin, bgLin, intensity, threshold, softness, DESAT, MIN_LUMA, MAX_LUMA);
                    var mCol = new Material(srcMat.shader);
                    mCol.CopyPropertiesFromMaterial(srcMat);
                    mCol.SetColor(cp, ToProjectSpace(mapped));
                    mCol.EnableKeyword("A11Y_HC");
                    if (REDUCE_SPECULAR)
                    {
                        TrySetIfExists(mCol, "_Metallic", 0f);
                        TrySetIfExists(mCol, "_Smoothness", 0f);
                        TrySetIfExists(mCol, "_Glossiness", 0f);
                        TrySetIfExistsColor(mCol, "_SpecColor", Color.black);
                    }
                    mats[i] = mCol; toCol++;
                }
                else
                {
                    // fallback: Unlit/Color com a cor mapeada (ainda alto contraste)
                    var mapped = TwoToneColor(ToLinear(Color.white), fgLin, bgLin, intensity, threshold, softness, DESAT, MIN_LUMA, MAX_LUMA);
                    var mCol = new Material(Shader.Find("Unlit/Color")) { color = ToProjectSpace(mapped) };
                    mCol.EnableKeyword("A11Y_HC");
                    mats[i] = mCol; toCol++;
                }
            }
            r.materials = mats;
        }

        Debug.Log($"[A11y/HC] DONE Renderers={rendCount} Mats={matCount} →Tex={toTex} →Color={toCol} Skipped={skipped}");

        // ----------------- HELPERS LOCAIS -----------------
        static Color ToLinear(Color c)
        {
            return (QualitySettings.activeColorSpace == ColorSpace.Linear)
                ? c
                : new Color(Mathf.GammaToLinearSpace(c.r), Mathf.GammaToLinearSpace(c.g), Mathf.GammaToLinearSpace(c.b), c.a);
        }
        static Color ToProjectSpace(Color linear)
        {
            return (QualitySettings.activeColorSpace == ColorSpace.Linear)
                ? linear
                : new Color(Mathf.LinearToGammaSpace(linear.r), Mathf.LinearToGammaSpace(linear.g), Mathf.LinearToGammaSpace(linear.b), linear.a);
        }
        static float LumaLinear(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        // Ajusta fg/bg para ter contraste mínimo aproximado (usa luminância sRGB para a razão WCAG)
        static void EnsureMinContrast(ref Color fgLin, ref Color bgLin, float minContrast)
        {
            // converte p/ sRGB para usar fórmula WCAG
            Color fg = new Color(Mathf.LinearToGammaSpace(fgLin.r), Mathf.LinearToGammaSpace(fgLin.g), Mathf.LinearToGammaSpace(fgLin.b), 1f);
            Color bg = new Color(Mathf.LinearToGammaSpace(bgLin.r), Mathf.LinearToGammaSpace(bgLin.g), Mathf.LinearToGammaSpace(bgLin.b), 1f);
            float L(Color s)
            {
                float f(float v) => (v <= 0.03928f) ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
                return 0.2126f * f(s.r) + 0.7152f * f(s.g) + 0.0722f * f(s.b);
            }
            float cRatio(Color a, Color b)
            {
                float La = L(a), Lb = L(b);
                float lighter = Mathf.Max(La, Lb), darker = Mathf.Min(La, Lb);
                return (lighter + 0.05f) / (darker + 0.05f);
            }

            if (cRatio(fg, bg) < minContrast)
            {
                // empurra fg para próximo extremo oposto do bg
                bool bgIsLight = L(bg) > 0.5f;
                Color target = bgIsLight ? Color.black : Color.white;
                // mistura até atingir contraste (em sRGB)
                for (int i = 0; i < 12 && cRatio(fg, bg) < minContrast; i++)
                    fg = Color.Lerp(fg, target, 0.3f);
                // volta para linear
                fgLin = ToLinear(fg);
            }
        }

        static void TrySetIfExists(Material m, string prop, float v) { if (m.HasProperty(prop)) m.SetFloat(prop, v); }
        static void TrySetIfExistsColor(Material m, string prop, Color v) { if (m.HasProperty(prop)) m.SetColor(prop, v); }

        // gera textura mapeada para fg/bg com desaturação, clamp de luma e suavização no threshold
        Texture2D TwoToneCopyLinearWithCache(
            Texture2D src, Color fgLinC, Color bgLinC,
            float k, float thr, float soft, float desat, float minL, float maxL)
        {
            // chave de cache
            int fR = Mathf.RoundToInt(fgLinC.r * 255f), fG = Mathf.RoundToInt(fgLinC.g * 255f), fB = Mathf.RoundToInt(fgLinC.b * 255f);
            int bR = Mathf.RoundToInt(bgLinC.r * 255f), bG = Mathf.RoundToInt(bgLinC.g * 255f), bB = Mathf.RoundToInt(bgLinC.b * 255f);
            int ik = Mathf.RoundToInt(k * 1000f), ith = Mathf.RoundToInt(thr * 1000f), iso = Mathf.RoundToInt(soft * 1000f);
            int ids = Mathf.RoundToInt(desat * 1000f), imin = Mathf.RoundToInt(minL * 1000f), imax = Mathf.RoundToInt(maxL * 1000f);
            long key = ((long)src.GetInstanceID() << 48) ^ ((long)fR << 40) ^ ((long)fG << 32) ^ ((long)fB << 24)
                     ^ ((long)bR << 16) ^ ((long)bG << 8) ^ bB ^ ((long)ik << 28) ^ ((long)ith << 18)
                     ^ ((long)iso << 8) ^ ids ^ ((long)imin << 4) ^ imax;

            if (_bcCache.TryGetValue(key, out var cached) && cached) return cached;

            // ler em linear
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;

            var cpy = new Texture2D(src.width, src.height, TextureFormat.RGBA32, src.mipmapCount > 1, true);
            cpy.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0); cpy.Apply(false);
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);

            var px = cpy.GetPixels(); // linear
            float lo = thr - soft, hi = thr + soft;
            for (int i = 0; i < px.Length; i++)
            {
                var o = px[i];
                // desaturação: puxa a cor em direção à sua luminância
                float Y = LumaLinear(o);
                var desatCol = Color.Lerp(o, new Color(Y, Y, Y, o.a), desat);

                // clamp de luminância para evitar extremos cegantes
                float Yc = Mathf.Clamp(LumaLinear(desatCol), minL, maxL);

                // threshold suave
                float t = Mathf.SmoothStep(lo, hi, Yc);
                var mapped = Color.Lerp(bgLinC, fgLinC, t);

                // blend com original de acordo com intensidade
                px[i] = Color.Lerp(o, new Color(mapped.r, mapped.g, mapped.b, o.a), k);
            }
            cpy.SetPixels(px); cpy.Apply(true, false);

            // se projeto for Gamma, volta p/ gamma
            if (QualitySettings.activeColorSpace == ColorSpace.Gamma)
            {
                var p = cpy.GetPixels();
                for (int i = 0; i < p.Length; i++)
                {
                    p[i].r = Mathf.LinearToGammaSpace(p[i].r);
                    p[i].g = Mathf.LinearToGammaSpace(p[i].g);
                    p[i].b = Mathf.LinearToGammaSpace(p[i].b);
                }
                cpy.SetPixels(p); cpy.Apply(true, false);
            }

            _bcCache[key] = cpy;
            return cpy;
        }

        Color TwoToneColor(Color baseLin, Color fgLinC, Color bgLinC,
                           float k, float thr, float soft, float desat, float minL, float maxL)
        {
            float Y = LumaLinear(baseLin);
            var desatCol = Color.Lerp(baseLin, new Color(Y, Y, Y, baseLin.a), desat);
            float Yc = Mathf.Clamp(LumaLinear(desatCol), minL, maxL);
            float t = Mathf.SmoothStep(thr - soft, thr + soft, Yc);
            var mapped = Color.Lerp(bgLinC, fgLinC, t);
            var outLin = Color.Lerp(baseLin, new Color(mapped.r, mapped.g, mapped.b, baseLin.a), k);
            return outLin;
        }
    }


}