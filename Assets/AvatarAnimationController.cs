using System.Collections;
using UnityEngine;

public class AvatarAnimationController : Singleton<AvatarAnimationController>
{
    [SerializeField]
    private Animator animator;

    void Start()
    {
        animator = GetComponent<Animator>();
    }

    public void StartAnimation()
    {
        if (animator != null)
        {
            if(!animator.enabled)
                animator.enabled = true; // Ativa o Animator
            animator.Play("Animation01");
        }
        else
        {
            Debug.LogWarning("Animator não encontrado!");
        }
    }

    public void StopAnimation()
    {
        if (animator != null)
        {
            StartCoroutine(WaitForAnimationToEnd());
        }
        else
        {
            Debug.LogWarning("Animator não encontrado!");
        }
    }

    private IEnumerator WaitForAnimationToEnd()
    {
        if (animator != null && animator.isActiveAndEnabled)
        {
            yield return new WaitForEndOfFrame(); // Aguarda um frame para garantir que o estado foi atualizado

            AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);
            float remainingTime = stateInfo.length * (1 - stateInfo.normalizedTime); // Calcula o tempo restante

            if (remainingTime > 0)
            {
                Debug.LogWarning("Aguardando tempo restante da animação: " + remainingTime);
                yield return new WaitForSeconds(remainingTime);
            }

            animator.enabled = false; // Desativa o Animator apenas quando a animação terminou
            Debug.LogWarning("Animação finalizada e Animator desativado.");
        }
    }


}
