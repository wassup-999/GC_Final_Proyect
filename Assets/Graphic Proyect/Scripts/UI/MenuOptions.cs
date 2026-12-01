// ============================================================================
//  MenuOptions.cs
//  Enlaza los controles de opciones (resolución + sensibilidad) que aparecen
//  tanto en el menú principal como en el menú de pausa.
// ============================================================================
using System.Collections.Generic;
using GC.FPS;
using GC.Settings;
using UnityEngine;
using UnityEngine.UIElements;

namespace GC.UI
{
    public static class MenuOptions
    {
        public static void Bind(VisualElement root)
        {
            if (root == null) return;
            BindResolution(root);
            BindSensitivity(root);
        }

        private static void BindResolution(VisualElement root)
        {
            var previousButton = root.Q<Button>("resolution-prev");
            var nextButton = root.Q<Button>("resolution-next");
            var valueLabel = root.Q<Label>("resolution-value");
            if (previousButton == null || nextButton == null || valueLabel == null) return;

            List<Resolution> resolutions = GameSettings.GetResolutions();
            if (resolutions.Count == 0) return;

            int index = GameSettings.GetSavedResolutionIndex(resolutions);
            index = Mathf.Clamp(index, 0, resolutions.Count - 1);

            // Usamos un selector propio (◀ valor ▶) en lugar de DropdownField:
            // el texto del DropdownField no se dibuja en tiempo de ejecución en
            // esta versión de Unity, y así el control encaja mejor con el estilo.
            void Refresh()
            {
                Resolution res = resolutions[index];
                valueLabel.text = $"{res.width} x {res.height}";
                previousButton.SetEnabled(index > 0);
                nextButton.SetEnabled(index < resolutions.Count - 1);
            }

            void Step(int delta)
            {
                int target = Mathf.Clamp(index + delta, 0, resolutions.Count - 1);
                if (target == index) return;
                index = target;
                Refresh();
                GameSettings.ApplyResolution(resolutions[index]);
            }

            previousButton.clicked += () => Step(-1);
            nextButton.clicked += () => Step(1);

            Refresh();
        }

        private static void BindSensitivity(VisualElement root)
        {
            var slider = root.Q<Slider>("sensitivity-slider");
            if (slider == null) return;

            var valueLabel = root.Q<Label>("sensitivity-value");

            slider.lowValue = GameSettings.MinSensitivity;
            slider.highValue = GameSettings.MaxSensitivity;

            float initial = GameSettings.MouseSensitivity;
            slider.SetValueWithoutNotify(initial);
            if (valueLabel != null) valueLabel.text = initial.ToString("0.000");

            slider.RegisterValueChangedCallback(evt =>
            {
                // Pasos de 0.005 para que el control sea preciso.
                float value = Mathf.Round(evt.newValue * 200f) / 200f;
                if (!Mathf.Approximately(value, evt.newValue))
                    slider.SetValueWithoutNotify(value);

                GameSettings.SetMouseSensitivity(value);
                if (valueLabel != null) valueLabel.text = value.ToString("0.000");

                var fps = Object.FindFirstObjectByType<FirstPersonController>();
                if (fps != null) fps.MouseSensitivity = value;
            });
        }
    }
}
