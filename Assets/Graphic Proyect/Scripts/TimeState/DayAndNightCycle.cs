using System;
using UnityEngine;

public class DayAndNightCycle : MonoBehaviour
{
    [SerializeField] private DayCycleSettings settings;

    [Header("Estado (solo lectura)")]
    [SerializeField] private DayPhase currentPhase;
    [SerializeField, Range(0f, 1f)] private float phaseProgress;
    [SerializeField] private int dayCount = 1;

    private float phaseTimer;

    
    public event Action<DayPhase> OnPhaseChanged;   
    public event Action<DayPhase, float> OnPhaseProgress;
    public event Action<int> OnDayCompleted;

    public DayCycleSettings Settings => settings;
    public DayPhase CurrentPhase => currentPhase;
    public float PhaseProgress => phaseProgress;
    public int DayCount => dayCount;

    private void Awake()
    {
        if (settings == null)
        {
            Debug.LogError($"{nameof(DayAndNightCycle)}: falta asignar {nameof(DayCycleSettings)}.", this);
            enabled = false;
        }
    }

    private void Start()
    {
        currentPhase = settings.startPhase;
        phaseTimer = 0f;
        phaseProgress = 0f;

        OnPhaseChanged?.Invoke(currentPhase);
        OnPhaseProgress?.Invoke(currentPhase, phaseProgress);
    }

    private void Update()
    {
        phaseTimer += Time.deltaTime;
        float duration = settings.Get(currentPhase).durationSeconds;

        if (phaseTimer >= duration)
        {
            phaseTimer -= duration;
            AdvancePhase();
            duration = settings.Get(currentPhase).durationSeconds;
        }

        phaseProgress = Mathf.Clamp01(phaseTimer / duration);
        OnPhaseProgress?.Invoke(currentPhase, phaseProgress);
    }

    private void AdvancePhase()
    {
        currentPhase = DayCycleSettings.Next(currentPhase);

        // Un día se completa al volver a la fase inicial.
        if (currentPhase == settings.startPhase)
        {
            dayCount++;
            OnDayCompleted?.Invoke(dayCount);
        }

        OnPhaseChanged?.Invoke(currentPhase);
    }
}
