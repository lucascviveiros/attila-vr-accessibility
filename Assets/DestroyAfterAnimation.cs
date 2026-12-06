using UnityEngine;

public class DestroyAfterAnimation : MonoBehaviour
{
    private Animator animator;

    void Start()
    {
        animator = GetComponent<Animator>();
    }

    void Update()
    {
        AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0); // Camada 0 (Base Layer)

        if (stateInfo.normalizedTime >= 1.0f && !animator.IsInTransition(0))
        {
            Invoke("DestroyObject", 0.5f);
        }
    }

    private void DestroyObject()
    {
        Destroy(gameObject);
    }
}
