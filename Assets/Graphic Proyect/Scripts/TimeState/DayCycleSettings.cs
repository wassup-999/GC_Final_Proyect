using System;
using UnityEngine;

[Serializable]
public class PhaseSettings
{
    [HideInInspector] public string label;

    [Header("Tiempo")]
    [Min(0.1f)] public float durationSeconds = 5f;
    [Tooltip("Porcentaje de la fase usado para pasar suavemente desde la fase anterior.")]
    [Range(0f, 1f)] public float transitionFraction = 0.4f;

    [Header("Sol")]
    [Tooltip("Ángulo del sol al terminar la fase. 0 = sale, 90 = mediodía, 180 = se pone, 360 = vuelve a salir.")]
    public float sunAngleEnd = 30f;
    public Color sunColor = Color.white;
    public float sunIntensity = 1f;

    [Header("Ambiente")]
    public Color ambientColor = Color.gray;
    public Color fogColor = Color.gray;
    [Range(0f, 2f)] public float skyboxExposure = 1f;
}
[CreateAssetMenu(fileName = "DayCycleSettings", menuName = "Game/Day Cycle Settings")]
public class DayCycleSettings : ScriptableObject
{
    [Header("Inicio")]
    public DayPhase startPhase = DayPhase.Dawn;

    [Header("Opciones")]
    public bool controlAmbientLight = true;
    public bool controlFog = false;
    public bool controlSkyboxExposure = true;
    public float sunYaw = 170f;
    public float moonIntensity = 0.25f;

    [Header("Fases (orden: Amanecer, Día, Atardecer, Noche)")]
    public PhaseSettings[] phases = new PhaseSettings[4];

    public PhaseSettings Get(DayPhase phase) => phases[(int)phase];

    public static DayPhase Previous(DayPhase phase) => (DayPhase)(((int)phase + 3) % 4);
    public static DayPhase Next(DayPhase phase) => (DayPhase)(((int)phase + 1) % 4);

    public float TotalDuration
    {
        get
        {
            float total = 0f;
            foreach (PhaseSettings p in phases) total += p.durationSeconds;
            return total;
        }
    }

    private void OnValidate()
    {
        if (phases == null || phases.Length != 4)
            Array.Resize(ref phases, 4);

        for (int i = 0; i < phases.Length; i++)
        {
            if (phases[i] == null) phases[i] = new PhaseSettings();
            phases[i].label = ((DayPhase)i).ToString();
        }
    }

    private void Reset()
    {
        phases = new[]
        {
                Make(DayPhase.Dawn,  5f,  30f, new (1.0f, 0.60f, 0.35f), 0.7f, new (0.60f, 0.45f, 0.45f), new (0.90f, 0.60f, 0.45f), 0.8f),
                Make(DayPhase.Day,      10f, 150f, new (1.0f, 0.96f, 0.84f), 1.2f, new (0.80f, 0.85f, 0.90f), new (0.70f, 0.80f, 0.90f), 1.2f),
                Make(DayPhase.Sunset, 5f, 180f, new (1.0f, 0.40f, 0.20f), 0.7f, new (0.55f, 0.38f, 0.38f), new (0.85f, 0.50f, 0.40f), 0.8f),
                Make(DayPhase.Night,     8f, 360f, new (0.10f, 0.12f, 0.30f), 0.0f, new (0.05f, 0.06f, 0.12f), new (0.04f, 0.05f, 0.10f), 0.08f)
            };
    }

    private static PhaseSettings Make(DayPhase phase, float seconds, float sunEnd, Color sun, float intensity,
                                      Color ambient, Color fog, float exposure)
    {
        return new PhaseSettings
        {
            label = phase.ToString(),
            durationSeconds = seconds,
            transitionFraction = 0.4f,
            sunAngleEnd = sunEnd,
            sunColor = sun,
            sunIntensity = intensity,
            ambientColor = ambient,
            fogColor = fog,
            skyboxExposure = exposure
        };
    }
}

