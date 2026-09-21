namespace WaferCore;

/// <summary>
/// The outcome of analyzing one scanned wafer.
/// </summary>
public record WaferResult(
    string WaferId,
    double BowMicrons,
    int PointCount,
    double MinDeflection,
        double MaxDeflection,
        IReadOnlyList<ScanPoint> Points)
{
    /// <summary>Average deflection over all scan points.</summary>
    public double MeanDeflection => Points.Count == 0 ? 0 : Points.Average(p => p.DeflectionMicrons);

    /// <summary>Peak-to-valley: highest minus lowest deflection.</summary>
    public double RangeMicrons => MaxDeflection - MinDeflection;
}