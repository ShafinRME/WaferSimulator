using System.Text;

namespace WaferCore;

/// <summary>
/// Writes wafer scan data as CSV. No UI code in here, so it is easy to test and reuse.
/// </summary>
public static class CsvExporter
{
    public const string Header = "wafer_id,x_mm,y_mm,deflection_um";

    /// <summary>Writes the CSV to a file. Overwrites it if it exists.</summary>
    public static void Write(string path, WaferResult result)
    {
        // UTF-8 without a byte-order mark keeps the file clean for scripts and tools.
        using var writer = new StreamWriter(path, false, new UTF8Encoding(false));
        Write(writer, result);
    }

    /// <summary>Writes the CSV to any TextWriter (a file, a string, a network stream...).</summary>
    public static void Write(TextWriter writer, WaferResult result)
    {
        writer.WriteLine(Header);

        foreach (var p in result.Points)
        {
            // Invariant culture: always "12.3", never "12,3" as some regional settings would produce.
            writer.WriteLine(FormattableString.Invariant(
                $"{p.WaferId},{p.X:F1},{p.Y:F1},{p.DeflectionMicrons:F3}"));
        }
    }
}