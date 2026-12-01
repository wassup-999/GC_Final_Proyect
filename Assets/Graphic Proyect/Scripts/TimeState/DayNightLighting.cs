using UnityEngine;

public class DayNightLighting : MonoBehaviour
{
    private static readonly int ExposureId = Shader.PropertyToID("_Exposure");

    [SerializeField] private DayAndNightCycle clock;
    [SerializeField] private Light sun;
    [SerializeField] private Light moon; // Opcional

    private Material skyboxInstance;

    private void Awake()
    {
        clock = GetComponent<DayAndNightCycle>();
    }
    private void OnEnable()
    {
        if (clock != null) clock.OnPhaseProgress += Apply;
    }

    private void OnDisable()
    {
        if (clock != null) clock.OnPhaseProgress -= Apply;
    }

    private void Start()
    {
        // Instancia del skybox para no modificar el material original del proyecto.
        if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty(ExposureId))
        {
            skyboxInstance = new Material(RenderSettings.skybox);
            RenderSettings.skybox = skyboxInstance;
        }

        if (clock.Settings.controlFog) RenderSettings.fog = true;
    }

    private void OnDestroy()
    {
        if (skyboxInstance != null) Destroy(skyboxInstance);
    }

    private void Apply(DayPhase phase, float progress)
    {
        DayCycleSettings s = clock.Settings;
        PhaseSettings current = s.Get(phase);
        PhaseSettings previous = s.Get(DayCycleSettings.Previous(phase));

        // 0 = look de la fase anterior, 1 = look de la fase actual.
        float blend = current.transitionFraction <= 0f
            ? 1f
            : Mathf.SmoothStep(0f, 1f, progress / current.transitionFraction);

        // Ángulo del sol: continúa desde donde terminó la fase anterior.
        float startAngle = previous.sunAngleEnd;
        if (startAngle >= 360f) startAngle -= 360f;
        float sunAngle = Mathf.Lerp(startAngle, current.sunAngleEnd, progress);
        float height = Mathf.Sin(sunAngle * Mathf.Deg2Rad);

        if (sun != null)
        {
            // El sol se apaga al bajar del horizonte para no iluminar "desde abajo".
            float horizonFade = Mathf.Clamp01(height * 5f + 0.3f);
            sun.transform.rotation = Quaternion.Euler(sunAngle, s.sunYaw, 0f);
            sun.color = Color.Lerp(previous.sunColor, current.sunColor, blend);
            sun.intensity = Mathf.Lerp(previous.sunIntensity, current.sunIntensity, blend) * horizonFade;
            sun.enabled = sun.intensity > 0.001f;
        }

        if (moon != null)
        {
            moon.transform.rotation = Quaternion.Euler(sunAngle + 180f, s.sunYaw, 0f);
            moon.intensity = s.moonIntensity * Mathf.Clamp01(-height * 3f);
            moon.enabled = moon.intensity > 0.001f;
        }

        if (s.controlAmbientLight)
            RenderSettings.ambientLight = Color.Lerp(previous.ambientColor, current.ambientColor, blend);

        if (s.controlFog)
            RenderSettings.fogColor = Color.Lerp(previous.fogColor, current.fogColor, blend);

        if (s.controlSkyboxExposure && skyboxInstance != null)
            skyboxInstance.SetFloat(ExposureId, Mathf.Lerp(previous.skyboxExposure, current.skyboxExposure, blend));
    }
}
