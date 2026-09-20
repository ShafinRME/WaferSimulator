using WaferCore;

Console.WriteLine("=== Equipment Controller Demo ===");
Console.WriteLine($"Main thread id: {Environment.CurrentManagedThreadId}");

var start = DateTime.Now;
string Stamp() => $"[{(DateTime.Now - start).TotalSeconds,5:F1}s]";

void Header(string title)
{
    Console.WriteLine();
    Console.WriteLine($"===== {title} =====");
}

EquipmentController Build(int wafers, int? faultSlot = null)
{
    var cassette = new Cassette("C01");
    cassette.Load(wafers);

    var c = new EquipmentController(cassette)
    {
        SimulatedFaultSlot = faultSlot,
        ScanPointDelayMs = 3
    };

    // These events are raised on the worker thread, so the thread id shows which thread logs.
    c.Message += (s, text) =>
        Console.WriteLine($"{Stamp()} (thread {Environment.CurrentManagedThreadId}) {text}");
    c.ToolStateChanged += (s, e) =>
        Console.WriteLine($"{Stamp()} *** TOOL: {e.OldState} -> {e.NewState}");

    return c;
}

// ------------------------------------------------------------
Header("SCENARIO 1: normal run with Pause / Resume");
using (var tool = Build(4))
{
    var w2Scanning = new ManualResetEventSlim(false);
    tool.Message += (s, t) => { if (t.Contains("W02: scanning")) w2Scanning.Set(); };

    Console.WriteLine($"Start accepted? {tool.Start()}");
    Console.WriteLine($"Start again while running accepted? {tool.Start()}");   // expect False

    w2Scanning.Wait();
    Thread.Sleep(500);
    Console.WriteLine($"{Stamp()} >>> operator presses PAUSE: {tool.Pause()}");
    Thread.Sleep(2000);
    Console.WriteLine($"{Stamp()} >>> 2 s later the state is still {tool.State}");
    Console.WriteLine($"{Stamp()} >>> operator presses RESUME: {tool.Resume()}");

    tool.WaitForWorker(120000);
    Console.WriteLine(tool.Cassette.Summary());
}

// ------------------------------------------------------------
Header("SCENARIO 2: Stop in the middle of a run");
using (var tool = Build(5))
{
    var w2Scanning = new ManualResetEventSlim(false);
    tool.Message += (s, t) => { if (t.Contains("W02: scanning")) w2Scanning.Set(); };

    tool.Start();
    w2Scanning.Wait();
    Thread.Sleep(300);

    Console.WriteLine($"{Stamp()} >>> operator presses STOP");
    tool.Stop();
    Console.WriteLine($"Final tool state: {tool.State}");
    Console.WriteLine(tool.Cassette.Summary());
}

// ------------------------------------------------------------
Header("SCENARIO 3: hardware fault -> Alarm -> Reset -> recover");
using (var tool = Build(4, faultSlot: 2))
{
    tool.Start();
    tool.WaitForWorker(120000);

    Console.WriteLine($"Tool state after the fault: {tool.State}");
    Console.WriteLine($"Start while in Alarm accepted? {tool.Start()}");        // expect False
    Console.WriteLine($"Reset accepted? {tool.Reset()}");                       // expect True

    tool.SimulatedFaultSlot = null;
    Console.WriteLine("Fault cleared. Restarting...");
    tool.Start();
    tool.WaitForWorker(120000);

    Console.WriteLine(tool.Cassette.Summary());
}

Console.WriteLine();
Console.WriteLine("=== Demo finished ===");