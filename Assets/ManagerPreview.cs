using System.Collections.Generic;
using UnityEngine;

public class ManagerPreview : Singleton<ManagerPreview>
{
    [Header("Referências")]
    [SerializeField] private GameObject Original;
    [SerializeField] private GameObject Preview;

    [Header("Opções")]
    private bool keepOriginalVisible = false; 
    private string previewSuffix = "_PREVIEW";

    private GameObject _originalImported;   
    private GameObject _preview;

    public GameObject GetOriginal() => _originalImported;

    public GameObject GetPreview() => _preview;

    public bool EnsurePreview()
    {
        if (!ResolveOriginal()) return false;

        if (_preview == null)
            CreatePreviewInternal();

        return _preview != null;
    }

  
    public void ResetAndRecreatePreview()
    {
        DestroyPreviewInternal();

        if (!ResolveOriginal()) return;

        _originalImported.SetActive(true);

        _preview = Instantiate(_originalImported, Preview.transform);
        _preview.name = _originalImported.name + previewSuffix;
        _preview.SetActive(true);
        _originalImported.SetActive(false);

        CenterToOrigin(_preview);
        Debug.Log("[ManagerPreview] Preview recriado.");
    }

    public bool ResolveOriginal(bool invokeResolvedEvent = false)
    {
        _originalImported = Original.transform.GetChild(0).gameObject;
        return _originalImported != null;
    }

    public void CenterToOrigin(GameObject obj)
    {
        if (!obj) return;

        var b = CalcBounds(obj);
        Vector3 delta = obj.transform.InverseTransformVector(-b.center);

        foreach (Transform child in obj.transform)
            child.localPosition += delta;
    }

    public Bounds CalcBounds(GameObject go)
    {
        var renderers = go ? go.GetComponentsInChildren<Renderer>(true) : null;
        Bounds b = new Bounds(go ? go.transform.position : Vector3.zero, Vector3.zero);
        bool hasAny = false;

        if (renderers != null)
        {
            foreach (var r in renderers)
            {
                if (!r) continue;
                if (!hasAny) { b = r.bounds; hasAny = true; }
                else b.Encapsulate(r.bounds);
            }
        }

        if (!hasAny)
            b = new Bounds(go ? go.transform.position : Vector3.zero, Vector3.one * 0.001f);

        return b;
    }

    private void CreatePreviewInternal()
    {
        if (_originalImported == null)
        {
            Debug.LogWarning("[ManagerPreview] Original não resolvido.");
            return;
        }

        _preview = Instantiate(_originalImported, Preview.transform);
        _preview.name = _originalImported.name + previewSuffix;
        _preview.SetActive(true);

        if (!keepOriginalVisible)
            _originalImported.SetActive(false);

        CenterToOrigin(_preview);
        Debug.Log("[ManagerPreview] Preview criado a partir de: " + _originalImported.name);
    }

    private void DestroyPreviewInternal()
    {
        if (_preview)
        {
            var toDestroy = _preview;
            _preview = null;
            Destroy(toDestroy);
        }
    }
}
