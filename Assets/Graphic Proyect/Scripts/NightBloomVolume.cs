// ============================================================================
//  NightBloomVolume.cs
//  Sube y baja el peso de un Volume de Bloom segun el ciclo dia/noche.
//  De dia el peso es 0 para que el sol y las superficies claras no florezcan;
//  de noche sube junto con el brillo de las ventanas.
// ============================================================================
using UnityEngine;
using UnityEngine.Rendering;

namespace GC.Village
{
    [RequireComponent(typeof(Volume))]
    public class NightBloomVolume : MonoBehaviour
    {
        [Tooltip("Peso maximo del Volume de noche.")]
        [SerializeField] private float maxWeight = 1f;
        [Tooltip("Velocidad de encendido/apagado del Bloom.")]
        [SerializeField] private float fadeSpeed = 2f;

        private Volume volume;
        private float current;

        private void Awake()
        {
            volume = GetComponent<Volume>();
        }

        private void Update()
        {
            if (volume == null) volume = GetComponent<Volume>();

            float target = Mathf.Clamp01(DayNightCycle.NightFactor) * maxWeight;
            current = Mathf.MoveTowards(current, target, fadeSpeed * Time.deltaTime);
            volume.weight = current;
        }
    }
}
