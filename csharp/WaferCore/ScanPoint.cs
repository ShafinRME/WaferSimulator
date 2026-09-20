namespace WaferCore;

/// <summary>
/// One laser reading: where on the wafer (mm from center) and how far
/// the surface is deflected there (micrometers).
/// </summary>
public record ScanPoint(string WaferId, double X, double Y, double DeflectionMicrons);