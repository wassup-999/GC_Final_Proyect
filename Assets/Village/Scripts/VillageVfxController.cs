using UnityEngine;

/// <summary>
/// Controla los efectos ambientales de la aldea creados con Visual Effect Graph.
/// De momento solo gestiona las luciérnagas: se encienden al anochecer y se
/// apagan de día usando el mismo NightFactor que el resto de la iluminación.
/// El humo y las hojas están siempre activos.
/// </summary>
public class VillageVfxController : MonoBehaviour
{
    [Header("Luciérnagas")]
    [Tooltip("Raíz que contiene los emisores de luciérnagas.")]
    [SerializeField] private GameObject firefliesRoot;

    [Tooltip("Si está activo, las luciérnagas solo aparecen de noche.")]
    [SerializeField] private bool firefliesOnlyAtNight = true;

    [Tooltip("Valor de DayNightCycle.NightFactor a partir del cual aparecen.")]
    [Range(0f, 1f)]
    [SerializeField] private float nightThreshold = 0.18f;

    private bool firefliesVisible;

    private void Awake()
    {
        if (firefliesRoot == null)
        {
            Transform found = transform.Find("Fireflies");
            if (found != null)
                firefliesRoot = found.gameObject;
        }

        // En la escena se guarda apagado para no verlo en el editor.
        firefliesVisible = false;
        if (firefliesRoot != null)
            firefliesRoot.SetActive(false);
    }

    private void Update()
    {
        if (firefliesRoot == null || !firefliesOnlyAtNight)
            return;

        bool shouldShow = DayNightCycle.NightFactor >= nightThreshold;
        if (shouldShow == firefliesVisible)
            return;

        firefliesVisible = shouldShow;
        firefliesRoot.SetActive(shouldShow);
    }
}
