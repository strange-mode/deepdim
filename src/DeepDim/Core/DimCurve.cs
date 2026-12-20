using System;

namespace DeepDim.Core;

/// <param name="Backlight">0..1 of the monitor's DDC/CI brightness range.</param>
/// <param name="Overlay">0..1 opacity of the black overlay.</param>
public readonly record struct DimTarget(double Backlight, double Overlay);

/// <summary>
/// Maps the single 0–100 "level" onto two dimming mechanisms.
/// 100 → 50: backlight full → minimum (no overlay).
///  50 →  0: backlight stays at minimum, overlay fades in.
/// Overlay luminance is geometric so each step feels about the same size;
/// a linear alpha ramp barely changes at first and then falls off a cliff.
/// </summary>
public static class DimCurve
{
    public const int BacklightFloorLevel = 50;

    /// <summary>Hard ceiling regardless of settings: keeps at least 5% of the light through.</summary>
    public const double HardMaxOverlay = 0.95;

    public static DimTarget For(int level, bool hasBacklight, double maxOverlay)
    {
        level = Math.Clamp(level, 0, 100);
        maxOverlay = Math.Clamp(maxOverlay, 0, HardMaxOverlay);

        if (!hasBacklight)
            return new DimTarget(1, Overlay(maxOverlay, (100 - level) / 100.0));

        if (level >= BacklightFloorLevel)
            return new DimTarget((level - BacklightFloorLevel) / (double)(100 - BacklightFloorLevel), 0);

        return new DimTarget(0, Overlay(maxOverlay, (BacklightFloorLevel - level) / (double)BacklightFloorLevel));
    }

    /// <summary>Level matching a monitor's current backlight, for first run.</summary>
    public static int LevelFromBacklight(double fraction) =>
        BacklightFloorLevel + (int)Math.Round(Math.Clamp(fraction, 0, 1) * (100 - BacklightFloorLevel));

    // depth 0..1 → transmitted light goes 1 → (1 - max) geometrically
    static double Overlay(double max, double depth) => 1 - Math.Pow(1 - max, depth);
}
