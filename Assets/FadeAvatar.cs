using UnityEngine;
using System.Collections;

public class FadeAvatar : MonoBehaviour
{
    [SerializeField] private Material avatarMaterial; 
    [SerializeField] private float fadeDuration = 2f; 

    private void Start()
    {
        if (avatarMaterial != null)
        {
            SetMaterialAlpha(0);
        }
        else
        {
            Debug.LogError("Material não atribuído no script FadeAvatar.");
            return;
        }

        StartCoroutine(FadeIn());
    }

    private IEnumerator FadeIn()
    {
        float startAlpha = 0f;
        float endAlpha = 1f;
        float timer = 0f;

        while (timer <= fadeDuration)
        {
            float alpha = Mathf.Lerp(startAlpha, endAlpha, timer / fadeDuration);
            SetMaterialAlpha(alpha);

            timer += Time.deltaTime;
            yield return null;
        }

        SetMaterialAlpha(endAlpha);
    }

    private void SetMaterialAlpha(float alpha)
    {
        if (avatarMaterial.HasProperty("BaseColor"))
        {
            Color baseColor = avatarMaterial.GetColor("BaseColor");
            baseColor.a = alpha;
            avatarMaterial.SetColor("BaseColor", baseColor);
        }
        else
        {
            Debug.LogWarning("O material não possui a propriedade _BaseColor!");
        }
    }
}
