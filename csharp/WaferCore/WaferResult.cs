namespace WaferCore;

/// <summary>
/// The outcome of analyzing one scanned wafer.
/// </summary>
public record WaferResult(
    string WaferId,
    double BowMicrons,
    int PointCount,
    double MinDeflection,
    double MaxDeflection);