// ============================================================================
//  MenuCameraPan.cs
//  Movimiento suave y continuo de la cámara del menú sobre el panorama 360º.
// ============================================================================
using UnityEngine;

namespace GC.UI
{
    [AddComponentMenu("GC/UI/Menu Camera Pan")]
    public class MenuCameraPan : MonoBehaviour
    {
        [Tooltip("Grados por segundo de giro horizontal.")]
        [SerializeField] private float degreesPerSecond = 1.25f;
        [Tooltip("Altura del balanceo vertical (metros).")]
        [SerializeField] private float bobAmplitude = 0.18f;
        [Tooltip("Velocidad del balanceo (ciclos por segundo).")]
        [SerializeField] private float bobFrequency = 0.08f;

        private Vector3 basePosition;
        private float elapsed;

        private void Awake()
        {
            basePosition = transform.position;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;

            transform.Rotate(0f, degreesPerSecond * dt, 0f, Space.World);
            transform.position = basePosition +
                Vector3.up * (Mathf.Sin(elapsed * bobFrequency * Mathf.PI * 2f) * bobAmplitude);
        }
    }
}
