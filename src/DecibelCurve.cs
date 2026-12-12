using System;

namespace JblVolumeControls
{
    /// <summary>
    /// Turns the Windows slider position into a volume, evenly spaced in decibels:
    /// 1% = Settings.MinDb, 100% = Settings.MaxDb, 0% or muted = silent.
    /// Ears hear decibels as even steps, so every volume-key press sounds like the same change.
    /// </summary>
    static class DecibelCurve
    {
        /// <summary>The slider counts as 0% (silent) below this.</summary>
        const float SilentBelow = 0.001f;

        /// <param name="slider">Slider position, 0 to 1.</param>
        public static double ToDecibels(float slider, Settings settings)
        {
            slider = Math.Min(slider, 1f);
            return settings.MinDb + (settings.MaxDb - settings.MinDb) * slider;
        }

        /// <summary>The app volume (0 to 1) to use for this slider position.</summary>
        public static float ToVolume(float slider, bool muted, Settings settings)
        {
            if (muted || slider < SilentBelow) return 0f;
            double decibels = ToDecibels(slider, settings);
            return (float)Math.Min(1.0, Math.Pow(10.0, decibels / 20.0));
        }
    }
}
