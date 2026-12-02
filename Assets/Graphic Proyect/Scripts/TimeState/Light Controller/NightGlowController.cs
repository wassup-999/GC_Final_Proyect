using UnityEngine;

public class NightGlowController : MonoBehaviour
{
    [Header("Objetivos")]
    [Tooltip("Si queda vacío, usa los Renderers de este objeto y sus hijos.")]
    [SerializeField] private Renderer[] targets;
    [Tooltip("Índice del material dentro del Renderer.")]
    [SerializeField] private int materialIndex = 0;

    [Header("Nombres de propiedades del Shader Graph")]
    [SerializeField] private string colorProperty = "_Glow_Color";
    [SerializeField] private string intensityProperty = "_Glow_Intensity";

    [Header("Brillo")]
    [Tooltip("Color del brillo a lo largo de la noche (0 = anochecer, 1 = madrugada).")]
    [SerializeField] private Gradient glowColor;
    [SerializeField] private float maxIntensity = 4f;
    // Multiplicador HDR para que el Bloom recoja el brillo de la ventana de noche.
    private const float HdrBoost = 2.5f;
    [Tooltip("Cómo crece el brillo con NightFactor.")]
    [SerializeField] private AnimationCurve intensityByNight = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [Tooltip("Velocidad de encendido/apagado.")]
    [SerializeField] private float fadeSpeed = 2f;

    [Header("Parpadeo (opcional)")]
    [SerializeField] private bool flicker = true;
    [SerializeField, Range(0f, 1f)] private float flickerAmount = 0.15f;
    [SerializeField] private float flickerSpeed = 3f;

    private MaterialPropertyBlock block;
    private int colorId, intensityId;
    private float currentGlow;       // 0..1 suavizado
    private float seed;

    private void Reset()
    {
        glowColor = new Gradient();
        glowColor.SetKeys(
            new[] {
                new GradientColorKey(new Color(1.0f, 0.85f, 0.2f), 0f), // amarillo al anochecer
                new GradientColorKey(new Color(1.0f, 0.85f, 0.2f), 1f)    // amarillo de madrugada
            },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
    }

    private void Awake()
    {
        if (targets == null || targets.Length == 0)
            targets = GetComponentsInChildren<Renderer>();

        block = new MaterialPropertyBlock();
        colorId = Shader.PropertyToID(colorProperty);
        intensityId = Shader.PropertyToID(intensityProperty);
        seed = Random.value * 100f;
    }

    private void Update()
    {
        // Si el dominio se recarga en Play Mode, Awake no se vuelve a llamar.
        if (block == null)
        {
            block = new MaterialPropertyBlock();
            colorId = Shader.PropertyToID(colorProperty);
            intensityId = Shader.PropertyToID(intensityProperty);
        }

        float night = DayNightCycle.NightFactor;

        // Suaviza el encendido/apagado
        float target = intensityByNight.Evaluate(night);
        currentGlow = Mathf.MoveTowards(currentGlow, target, fadeSpeed * Time.deltaTime);

        float intensity = currentGlow * maxIntensity;
        if (flicker && currentGlow > 0.01f)
        {
            float n = Mathf.PerlinNoise(seed, Time.time * flickerSpeed);
            intensity *= 1f - flickerAmount * n;
        }

        Color color = glowColor.Evaluate(night);

        foreach (var r in targets)
        {
            if (r == null) continue;
            r.GetPropertyBlock(block, materialIndex);
            block.SetColor(colorId, color);
            block.SetFloat(intensityId, intensity * HdrBoost);
            r.SetPropertyBlock(block, materialIndex);
        }
    }
}
