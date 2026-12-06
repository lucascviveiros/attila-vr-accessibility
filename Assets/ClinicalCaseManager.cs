using System.Collections.Generic;
using UnityEngine;

public class ClinicalCaseManager : Singleton<ClinicalCaseManager>
{
    [System.Serializable]
    public struct ClinicalCase
    {
        public string CaseId;
        public string Condition;
        public string Location;
        public List<string> Treatments;

        public ClinicalCase(string caseId, string condition, string location, params string[] treatments)
        {
            CaseId = caseId;
            Condition = condition;
            Location = location;
            Treatments = new List<string>(treatments);
        }
    }

    private List<ClinicalCase> _clinicalCases;
    private Dictionary<string, (List<string> completedTasks, int score)> _caseProgress;

    protected override void Awake()
    {
        base.Awake();
        InitializeClinicalCases();
        _caseProgress = new Dictionary<string, (List<string>, int)>();
    }

    private void InitializeClinicalCases()
    {
        _clinicalCases = new List<ClinicalCase>
        {
            new ClinicalCase("CASE_001", "Hemorragia externa", "RightArm", "Saline", "StopHemorrhage"),
            new ClinicalCase("CASE_002", "Hemorragia interna", "Liver", "PackedRBC", "Norepinephrine"),
            new ClinicalCase("CASE_003", "Pneumotórax de tensão", "LeftLung", "NeedleDecompressions"),
            new ClinicalCase("CASE_004", "Pneumotórax", "RightLung", "Oxygen", "NeedleDecompressions"),
            new ClinicalCase("CASE_005", "Obstrução de vias aéreas", "", "VentilateMask"),
            new ClinicalCase("CASE_006", "Obstrução de vias aéreas", "", "StartIntubation", "VentilateIntubation"),
            new ClinicalCase("CASE_007", "Overdose de Morphine", "", "Naloxone"),
            new ClinicalCase("CASE_008", "Overdose de Fentanyl", "", "Naloxone", "Oxygen"),
            new ClinicalCase("CASE_009", "Asma aguda", "", "Albuterol", "Oxygen"),
            new ClinicalCase("CASE_010", "Choque hipovolêmico por hemorragia", "Aorta", "Saline", "Epinephrine"),
            new ClinicalCase("CASE_011", "Acidose metabólica", "", "Bicarbonate"),
            new ClinicalCase("CASE_012", "Hiperglicemia", "", "Insulin", "Saline"),
            new ClinicalCase("CASE_013", "Hipoglicemia", "", "Glucose"),
            new ClinicalCase("CASE_014", "Intoxicação por monóxido de carbono", "", "Oxygen"),
            new ClinicalCase("CASE_015", "Parada cardiorrespiratória", "", "Epinephrine", "VentilateIntubation"),
            new ClinicalCase("CASE_016", "Sedação excessiva com Midazolam", "", "Suporte ventilatório"),
            new ClinicalCase("CASE_017", "Anestesia com Propofol", "", "StartIntubation"),
            new ClinicalCase("CASE_018", "Paralisia muscular com Succinylcholine", "", "StartIntubation"),
            new ClinicalCase("CASE_019", "Edema pulmonar", "", "Furosemide", "Oxygen"),
            new ClinicalCase("CASE_020", "Crise hipertensiva", "", "Phenylephrine")
        };

        Debug.Log($"<color=green>ClinicalCaseManager initialized with {_clinicalCases.Count} clinical cases.</color>");
    }

    public List<ClinicalCase> GetAllClinicalCases()
    {
        return new List<ClinicalCase>(_clinicalCases);
    }

    public ClinicalCase? GetClinicalCaseById(string caseId)
    {
        ClinicalCase? clinicalCase = _clinicalCases.Find(c => c.CaseId == caseId);
        if (clinicalCase.HasValue)
        {
            return clinicalCase;
        }
        Debug.LogWarning($"Clinical case with ID {caseId} not found.");
        return null;
    }

    public void SaveClinicalCaseProgress(string caseId, List<string> completedTasks, int score)
    {
        if (_caseProgress.ContainsKey(caseId))
        {
            _caseProgress[caseId] = (completedTasks, score);
        }
        else
        {
            _caseProgress.Add(caseId, (completedTasks, score));
        }
        Debug.Log($"<color=green>Progress saved for case {caseId} with score {score}.</color>");
    }

    public (List<string> completedTasks, int score)? GetClinicalCaseProgress(string caseId)
    {
        if (_caseProgress.ContainsKey(caseId))
        {
            return _caseProgress[caseId];
        }
        Debug.LogWarning($"No progress found for case {caseId}.");
        return null;
    }
}