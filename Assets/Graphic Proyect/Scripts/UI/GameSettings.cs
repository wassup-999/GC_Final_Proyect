// ============================================================================
//  GameSettings.cs
//  Ajustes compartidos entre el menú principal, la pausa y el controlador FPS.
//  Guarda la sensibilidad del ratón y la resolución en PlayerPrefs.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;

namespace GC.Settings
{
    public static class GameSettings
    {
        private const string KeySensitivity = "gc.fps.mouseSensitivity";
        private const string KeyResWidth = "gc.video.width";
        private const string KeyResHeight = "gc.video.height";

        public const float MinSensitivity = 0.02f;
        public const float MaxSensitivity = 0.40f;
        public const float DefaultSensitivity = 0.09f;

        /// <summary>Sensibilidad activa (grados por píxel de ratón).</summary>
        public static float MouseSensitivity { get; private set; } = DefaultSensitivity;

        static GameSettings()
        {
            Load();
        }

        public static void Load()
        {
            MouseSensitivity = Mathf.Clamp(
                PlayerPrefs.GetFloat(KeySensitivity, DefaultSensitivity),
                MinSensitivity,
                MaxSensitivity);
        }

        public static void SetMouseSensitivity(float value)
        {
            MouseSensitivity = Mathf.Clamp(value, MinSensitivity, MaxSensitivity);
            PlayerPrefs.SetFloat(KeySensitivity, MouseSensitivity);
            PlayerPrefs.Save();
        }

        // ------------------------------------------------------------------
        /// <summary>Resoluciones disponibles sin duplicar ancho/alto.</summary>
        public static List<Resolution> GetResolutions()
        {
            var result = new List<Resolution>();
            var seen = new HashSet<long>();

            foreach (var res in Screen.resolutions)
            {
                long key = ((long)res.width << 32) | (uint)res.height;
                if (seen.Add(key)) result.Add(res);
            }

            if (result.Count == 0) result.Add(Screen.currentResolution);
            return result;
        }

        /// <summary>Índice de la resolución elegida; si no hay ajuste guardado, la actual.</summary>
        public static int GetSavedResolutionIndex(List<Resolution> resolutions)
        {
            int width, height;
            bool hasSaved = PlayerPrefs.HasKey(KeyResWidth) && PlayerPrefs.HasKey(KeyResHeight);

            if (hasSaved)
            {
                width = PlayerPrefs.GetInt(KeyResWidth);
                height = PlayerPrefs.GetInt(KeyResHeight);
            }
            else
            {
                // Sin ajuste guardado: parte de la resolución del escritorio,
                // no de la ventana del editor.
                Resolution desktop = Screen.currentResolution;
                width = desktop.width;
                height = desktop.height;
            }

            for (int i = 0; i < resolutions.Count; i++)
            {
                if (resolutions[i].width == width && resolutions[i].height == height)
                    return i;
            }

            for (int i = 0; i < resolutions.Count; i++)
            {
                if (resolutions[i].width == Screen.width && resolutions[i].height == Screen.height)
                    return i;
            }

            // Último recurso: la más parecida en superficie.
            int best = 0;
            int bestDelta = int.MaxValue;
            for (int i = 0; i < resolutions.Count; i++)
            {
                int delta = Mathf.Abs(resolutions[i].width - width) +
                            Mathf.Abs(resolutions[i].height - height);
                if (delta < bestDelta)
                {
                    bestDelta = delta;
                    best = i;
                }
            }
            return best;
        }

        public static void ApplyResolution(Resolution resolution)
        {
            Screen.SetResolution(resolution.width, resolution.height, Screen.fullScreenMode);
            PlayerPrefs.SetInt(KeyResWidth, resolution.width);
            PlayerPrefs.SetInt(KeyResHeight, resolution.height);
            PlayerPrefs.Save();
        }
    }
}
