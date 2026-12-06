using TMPro;
using UnityEngine;

public class SetRole : Singleton<SetRole>
{
    [SerializeField] private TextMeshProUGUI Role;

    public void SetRoleUI(string role)
    {
        if (Role != null)
            Role.text = role;
    }
}
