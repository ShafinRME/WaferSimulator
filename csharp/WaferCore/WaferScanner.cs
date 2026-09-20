using System.Collections.Concurrent;

namespace WaferCore;

/// <summary>
/// Simulates a laser scanner. Runs on its own thread and PRODUCES scan points.
/// </summary>
public class WaferScanner
{
    public const double WaferRadiusMm = 150.0;   // 300 mm wafer
    public const double StepMm = 15.0;           // spacing between readings

    private readonly Random _random;             // Random is not thread-safe, so each scanner owns one
    private readonly int _pointDelayMs;

    public WaferScanner(int seed, int pointDelayMs = 3)
    {
        _random = new Random(seed);
        _pointDelayMs = pointDelayMs;
    }

    /// <summary>
    /// Scans one wafer. The surface is modeled as a paraboloid: deflection equals
    /// trueBowMicrons at the center and falls to 0 at the edge, plus a little noise.
    /// </summary>
    public void Scan(
        Wafer wafer,
        double trueBowMicrons,
        BlockingCollection<ScanPoint> output,
        ManualResetEventSlim runGate,
        CancellationToken token)
    {
        int steps = (int)(WaferRadiusMm / StepMm);   // 10

        for (int i = -steps; i <= steps; i++)
        {
            for (int j = -steps; j <= steps; j++)
            {
                double x = i * StepMm;
                double y = j * StepMm;
                double r2 = x * x + y * y;

                if (r2 > WaferRadiusMm * WaferRadiusMm)
                    continue;                          // outside the wafer circle

                runGate.Wait(token);                   // blocks while paused, throws if cancelled
                token.ThrowIfCancellationRequested();

                double noise = (_random.NextDouble() - 0.5) * 0.6;   // +/- 0.3 um
                double z = trueBowMicrons * (1 - r2 / (WaferRadiusMm * WaferRadiusMm)) + noise;

                // Add() BLOCKS if the queue is full (backpressure)
                output.Add(new ScanPoint(wafer.Id, x, y, z), token);

                Thread.Sleep(_pointDelayMs);           // laser travel time
            }
        }
    }
}