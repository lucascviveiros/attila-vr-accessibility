using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class UserSession
{
    public string SessionId { get; set; }
    public RoleType Role { get; set; }
    public string Token { get; set; }
    public string Email { get; set; }
    public int Score { get; set; }
    public DateTime SessionStartTime { get; set; }
    public TimeSpan SessionDuration { get; set; }
    public List<string> CompletedTasks { get; set; }
    public string CurrentTask { get; set; }
    public string Feedback { get; set; }
    public string ClinicalCaseId { get; set; }
    public string ClinicalCaseDescription { get; set; }

    public UserSession(string sessionId, RoleType role, string token, string email, string clinicalCaseId, string clinicalCaseDescription)
    {
        SessionId = sessionId;
        Role = role;
        Token = token;
        Email = email;
        ClinicalCaseId = clinicalCaseId;
        ClinicalCaseDescription = clinicalCaseDescription;
        Score = 0;
        SessionStartTime = DateTime.Now;
        CompletedTasks = new List<string>();
    }

    public void UpdateSessionDuration()
    {
        SessionDuration = DateTime.Now - SessionStartTime;
    }
}

public enum RoleType
{
    Medico,
    Enfermeiro,
    Fisio,
    Tecnico,
    Psico,
    None
}

public class UserSessionManager : Singleton<UserSessionManager>
{
    public UserSession CurrentSession { get; private set; }
    private bool isSessionReady = false;

    public void StartSession(string sessionId, RoleType role, string email, string token, string clinicalCaseId, string clinicalCaseDescription)
    {
        if (isSessionReady)
            return;
        CurrentSession = new UserSession(sessionId, role, token, email, clinicalCaseId, clinicalCaseDescription);
        isSessionReady = true;
        Debug.LogWarning($"<color=cyan>Session started for {role} with email {email}, Case: {clinicalCaseId} - {clinicalCaseDescription}</color>");

        StartCoroutine(DelayedEnableScenario(role));
    }

    private IEnumerator DelayedEnableScenario(RoleType role)
    {
        yield return new WaitForSecondsRealtime(2);
        if (role == RoleType.Enfermeiro)
            ScenarioManager.Instance?.EnableEnfermeiroScenario();
        else if (role == RoleType.Medico)
            ScenarioManager.Instance?.EnableMedicoScenario();
    }

    public void EndSession()
    {
        if (CurrentSession != null)
        {
            CurrentSession.UpdateSessionDuration();
            // FirebaseListener.Instance.UpdateSessionInFirebase(CurrentSession.SessionId, CurrentSession.Role);
            CurrentSession = null;
            isSessionReady = false;
            Debug.LogWarning("Session ended and Firebase updated.");
        }
    }


    public RoleType GetRoleFromString(string tipo)
    {
        switch (tipo.ToLower())
        {
            case "médico":
            case "medico":
                return RoleType.Medico;
            case "enfermeiro":
                return RoleType.Enfermeiro;
            case "fisio":
                return RoleType.Fisio;
            case "tecnico":
            case "técnico":
            case "tecnicoenf":
                return RoleType.Tecnico;
            case "psico":
                return RoleType.Psico;
            default:
                throw new ArgumentException($"Unknown role type: {tipo}");
        }
    }
}