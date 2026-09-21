using System.Collections.Concurrent;

namespace WaferCore;

/// <summary>
/// CONSUMER: reads scan points from a queue until the producer says it is finished,
/// then returns the estimated bow of the wafer.
/// </summary>
public class WaferAnalyzer
{
    public WaferResult Analyze(
        string waferId,
        BlockingCollection<ScanPoint> input,
        CancellationToken token)
    {
        double sumZf = 0;      // sum of z * f
        double sumFf = 0;      // sum of f * f
                double min = double.MaxValue;
        double max = double.MinValue;
        int count = 0;
        var points = new List<ScanPoint>(400);   // private to this thread until we return it

        double r2Max = WaferScanner.WaferRadiusMm * WaferScanner.WaferRadiusMm;

        // Blocks while the queue is empty; ends when CompleteAdding() was called and the queue is drained.
        foreach (var p in input.GetConsumingEnumerable(token))
        {
            double f = 1 - (p.X * p.X + p.Y * p.Y) / r2Max;

            sumZf += p.DeflectionMicrons * f;
            sumFf += f * f;
            min = Math.Min(min, p.DeflectionMicrons);
            max = Math.Max(max, p.DeflectionMicrons);
                        count++;
            points.Add(p);
        }

        if (count == 0)
            throw new InvalidOperationException($"No scan points received for {waferId}.");

        double bow = sumZf / sumFf;
                return new WaferResult(waferId, bow, count, min, max, points);
    }
}