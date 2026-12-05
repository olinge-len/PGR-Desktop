using System;
using UnityEngine;

namespace PGRDesktop.Settings
{
    [Serializable]
    public struct DesktopFilterSettings
    {
        public float Exposure;
        public float BlackPoint;
        // These three are offsets from 1, so an empty or missing filter is neutral.
        public float Gamma;
        public float Contrast;
        public float Saturation;
        public float Vibrance;
        public float Temperature;
        public float Tint;
        public float Sharpen;
        public float Vignette;

        internal bool IsNeutral => Exposure == 0f && BlackPoint == 0f && Gamma == 0f && Contrast == 0f &&
            Saturation == 0f && Vibrance == 0f && Temperature == 0f && Tint == 0f && Sharpen == 0f && Vignette == 0f;

        internal void Normalize()
        {
            Exposure = Clamp(Exposure, -2f, 2f);
            BlackPoint = Clamp(BlackPoint, 0f, 0.15f);
            Gamma = Clamp(Gamma, -0.5f, 0.6f);
            Contrast = Clamp(Contrast, -0.35f, 0.55f);
            Saturation = Clamp(Saturation, -1f, 1f);
            Vibrance = Clamp(Vibrance, -1f, 1f);
            Temperature = Clamp(Temperature, -1f, 1f);
            Tint = Clamp(Tint, -1f, 1f);
            Sharpen = Clamp(Sharpen, 0f, 1f);
            Vignette = Clamp(Vignette, 0f, 1f);
        }

        private static float Clamp(float value, float min, float max) =>
            float.IsNaN(value) || float.IsInfinity(value) ? 0f : Mathf.Clamp(value, min, max);
    }
}
