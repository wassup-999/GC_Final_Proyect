using UnityEngine;

public class DayNightCycle : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Light sun;                 // Directional Light

    [Header("Tiempo")]
    [Tooltip("Duración en segundos de un día completo.")]
    [SerializeField] private float dayDurationSeconds = 120f;
    [SerializeField, Range(0f, 1f)] private float timeOfDay = 0.3f;
    [SerializeField] private bool autoAdvance = true;

    [Header("Sol")]
    [SerializeField] private Gradient sunColor;
    [SerializeField] private AnimationCurve sunIntensity = AnimationCurve.Linear(0, 0, 1, 1);
    [SerializeField] private float sunYaw = 170f;       // Dirección horizontal del recorrido

    [Header("Ambiente")]
    [SerializeField] private Gradient ambientColor;
    [SerializeField] private bool controlAmbient = true;

    [Header("Transición día/noche")]
    [Tooltip("Altura del sol (-1..1) donde la noche está completa.")]
    [SerializeField] private float nightStartHeight = -0.05f;
    [Tooltip("Altura del sol (-1..1) donde el día está completo.")]
    [SerializeField] private float dayStartHeight = 0.2f;

    
    public static float NightFactor { get; private set; }
    public static bool IsNight => NightFactor > 0.5f;
    public float TimeOfDay => timeOfDay;

    private void Reset()
    {
        sun = FindFirstObjectByType<Light>();

        sunColor = new Gradient();
        sunColor.SetKeys(
            new[] {
                new GradientColorKey(new Color(0.10f, 0.12f, 0.25f), 0.00f), // medianoche
                new GradientColorKey(new Color(1.00f, 0.55f, 0.30f), 0.25f), // amanecer
                new GradientColorKey(new Color(1.00f, 0.96f, 0.88f), 0.50f), // mediodía
                new GradientColorKey(new Color(1.00f, 0.45f, 0.25f), 0.75f), // atardecer
                new GradientColorKey(new Color(0.10f, 0.12f, 0.25f), 1.00f)  // medianoche
            },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });

        ambientColor = new Gradient();
        ambientColor.SetKeys(
            new[] {
                new GradientColorKey(new Color(0.03f, 0.04f, 0.10f), 0.00f),
                new GradientColorKey(new Color(0.45f, 0.35f, 0.35f), 0.25f),
                new GradientColorKey(new Color(0.60f, 0.65f, 0.75f), 0.50f),
                new GradientColorKey(new Color(0.45f, 0.30f, 0.30f), 0.75f),
                new GradientColorKey(new Color(0.03f, 0.04f, 0.10f), 1.00f)
            },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });

        sunIntensity = new AnimationCurve(
            new Keyframe(0.00f, 0f), new Keyframe(0.22f, 0f),
            new Keyframe(0.30f, 0.8f), new Keyframe(0.50f, 1.2f),
            new Keyframe(0.70f, 0.8f), new Keyframe(0.78f, 0f),
            new Keyframe(1.00f, 0f));
    }
    void Update()
    {
        if (autoAdvance && dayDurationSeconds > 0f)
        {
            timeOfDay += Time.deltaTime / dayDurationSeconds;
            if (timeOfDay >= 1f) timeOfDay -= 1f;
        }
        Apply();
    }

    private void OnValidate() => Apply();

    private void Apply()
    {
        if (sun == null) return;

        // Rotación del sol: t=0.5 -> apunta hacia abajo (mediodía)
        float angle = timeOfDay * 360f - 90f;
        sun.transform.rotation = Quaternion.Euler(angle, sunYaw, 0f);

        // Altura del sol en [-1, 1]
        float height = -sun.transform.forward.y;

        sun.color = sunColor.Evaluate(timeOfDay);
        sun.intensity = sunIntensity.Evaluate(timeOfDay);
        sun.enabled = height > -0.05f; // evita luz "desde abajo"

        if (controlAmbient)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = ambientColor.Evaluate(timeOfDay);
        }

        // 1 de noche, 0 de día, con transición suave en el amanecer/atardecer
        NightFactor = 1f - Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(nightStartHeight, dayStartHeight, height));
    }

    public void SetTime(float t) { timeOfDay = Mathf.Repeat(t, 1f); Apply(); }

}
