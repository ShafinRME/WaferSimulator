using WaferCore.Comms;

Console.OutputEncoding = System.Text.Encoding.UTF8;

if (args.Length > 0 && args[0].Equals("selftest", StringComparison.OrdinalIgnoreCase))
    return await SelfTest.RunAsync() == 0 ? 0 : 1;

int port = args.Length > 0 && int.TryParse(args[0], out var p) ? p : 5555;

Console.WriteLine("=== Host Simulator ===");
Console.WriteLine($"Connecting to the tool at 127.0.0.1:{port} ...");
Console.WriteLine("(Start the tool's server first — Day 5 Step 5 wires it into the WinForms app.");
Console.WriteLine(" Until then, use HostSimulatorSelfTest instead.)");
Console.WriteLine();

await using var host = new HostClient();
host.Log += (s, text) => Console.WriteLine($"[log] {text}");
host.Unsolicited += (s, message) => Console.WriteLine($"\n*** EQP -> HOST  {message}\n> ");

try
{
    using var connectCts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
    await host.ConnectAsync("127.0.0.1", port, connectCts.Token);
}
catch (Exception ex)
{
    Console.WriteLine($"Could not connect: {ex.Message}");
        Console.WriteLine("Is the tool running with its server started?");
    return 1;
}

PrintHelp();

while (true)
{
    Console.Write("> ");
    string? line = Console.ReadLine()?.Trim();
    if (string.IsNullOrEmpty(line))
        continue;

    string command = line.ToUpperInvariant();
    if (command is "QUIT" or "EXIT")
        break;

    try
    {
        switch (command)
        {
            case "PING":
            {
                var reply = await host.SendAsync(Secs.AreYouThere(host.NextSystemBytes()), TimeSpan.FromSeconds(5));
                Console.WriteLine($"  Model {reply.Get("MDLN")}, software rev {reply.Get("SOFTREV")}");
                break;
            }
            case "START" or "STOP" or "PAUSE" or "RESUME" or "RESET":
            {
                var reply = await host.SendAsync(Secs.HostCommand(host.NextSystemBytes(), command), TimeSpan.FromSeconds(5));
                string meaning = reply.Get("HCACK") switch
                {
                    "0" => "accepted",
                    "1" => "unknown command",
                    "2" => "cannot perform in the current state",
                    var other => $"HCACK {other}"
                };
                Console.WriteLine($"  {meaning}");
                break;
            }
            case "HELP":
                PrintHelp();
                break;
            default:
                Console.WriteLine("  Unknown command. Type HELP for the list.");
                break;
        }
    }
    catch (TimeoutException ex)
    {
        Console.WriteLine($"  Timed out: {ex.Message}");
    }
    catch (IOException ex)
    {
        Console.WriteLine($"  Connection problem: {ex.Message}");
        break;
    }
}

Console.WriteLine("Bye.");
return 0;

void PrintHelp()
{
    Console.WriteLine("Commands: PING, START, STOP, PAUSE, RESUME, RESET, HELP, QUIT");
    Console.WriteLine("Event reports and alarms from the tool print automatically.");
    Console.WriteLine();
}