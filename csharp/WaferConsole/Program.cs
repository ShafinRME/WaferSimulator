using WaferCore;

var cassette = new Cassette("C01");
cassette.Load(5);

Console.WriteLine("=== Wafer Simulator - Day 1 ===");
Console.WriteLine(cassette.Summary());
Console.WriteLine();

// Observer pattern: subscribe to every wafer's StateChanged event
foreach (var wafer in cassette.Wafers)
{
    wafer.StateChanged += (sender, e) =>
    {
        var w = (Wafer)sender!;
        Console.WriteLine($"  [event] {w.Id}: {e.OldState} -> {e.NewState}");
    };
}

var random = new Random(42); // fixed seed, so results repeat every run

Wafer? next;
while ((next = cassette.GetNextWaiting()) != null)
{
    Console.WriteLine($"Processing {next.Id}...");
    next.SetState(WaferState.Aligning);
    Thread.Sleep(300);

    // Simulate one failure so we can see the Failed state
    if (next.Slot == 3)
    {
        next.SetState(WaferState.Failed);
        Console.WriteLine($"  Result: {next}");
        Console.WriteLine();
        continue;
    }

    next.SetState(WaferState.Scanning);
    Thread.Sleep(500);

    next.BowMicrons = Math.Round(random.NextDouble() * 60 - 30, 1);
    next.SetState(WaferState.Done);
    Console.WriteLine($"  Result: {next}");
    Console.WriteLine();
}

Console.WriteLine("=== Final report ===");
Console.WriteLine(cassette.Summary());

double avgBow = cassette.Wafers
    .Where(w => w.State == WaferState.Done)
    .Select(w => w.BowMicrons!.Value)
    .DefaultIfEmpty(0)
    .Average();

Console.WriteLine($"Average bow of completed wafers: {avgBow:F1} um");


Console.WriteLine();
Console.WriteLine("=== LINQ experiments ===");

var doneWafers = cassette.Wafers.Where(w => w.State == WaferState.Done).ToList();

// 1. Wafer with the largest absolute bow
var worst = doneWafers.OrderByDescending(w => Math.Abs(w.BowMicrons!.Value)).First();
Console.WriteLine($"Worst bow: {worst.Id} ({worst.BowMicrons!.Value:F1} um)");

// 2. Wafers out of spec
const double limit = 20.0;
var outOfSpec = doneWafers
    .Where(w => Math.Abs(w.BowMicrons!.Value) > limit)
    .Select(w => w.Id);
Console.WriteLine($"Out of spec (|bow| > {limit} um): {string.Join(", ", outOfSpec)}");

// 3. Any / All
Console.WriteLine($"Any failed? {cassette.Wafers.Any(w => w.State == WaferState.Failed)}");
Console.WriteLine($"All processed? {cassette.Wafers.All(w => w.State is WaferState.Done or WaferState.Failed)}");

// 4. Min / Max
double minBow = doneWafers.Min(w => w.BowMicrons!.Value);
double maxBow = doneWafers.Max(w => w.BowMicrons!.Value);
Console.WriteLine($"Min bow: {minBow:F1} um, Max bow: {maxBow:F1} um");