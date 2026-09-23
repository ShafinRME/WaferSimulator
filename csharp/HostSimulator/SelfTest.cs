// Run with:  dotnet run --project HostSimulator -- selftest
// This is the Day 5 Step 3 test: it starts its OWN in-process server and talks to it,
// so it does not need the WinForms app running. Kept as a regression check.
using System.Net;
using System.Net.Sockets;
using WaferCore.Comms;

static class SelfTest
{
    public static async Task<int> RunAsync()
    {
        int failures = 0;

        void Check(string name, bool ok)
        {
            if (!ok) failures++;
            Console.WriteLine($"  {(ok ? "PASS" : "FAIL")}  {name}");
        }

        Console.WriteLine("=== Equipment server self-test ===");
        Console.WriteLine();

        var commandsSeen = new List<string>();

        int FakeCommandHandler(string rcmd)
        {
            lock (commandsSeen)
                commandsSeen.Add(rcmd);

            return rcmd switch
            {
                Secs.CmdStart or Secs.CmdStop => Secs.HcackOk,
                Secs.CmdPause => Secs.HcackCannotPerformNow,
                _ => Secs.HcackUnknownCommand
            };
        }

        using var server = new EquipmentServer(port: 0, model: "FSM-SIM-128", softRev: "0.5", commandHandler: FakeCommandHandler);
        server.Log += (s, text) => Console.WriteLine($"      [server] {text}");
        server.Start();

        var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, server.Port);
        var stream = client.GetStream();

        async Task<SecsMessage> Ask(SecsMessage request)
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            await SecsCodec.WriteAsync(stream, request, cts.Token);
            return await SecsCodec.ReadAsync(stream, cts.Token)
                   ?? throw new EndOfStreamException("The server closed the connection.");
        }

        try
        {
            Console.WriteLine();
            Console.WriteLine("Request / reply:");

            var reply = await Ask(Secs.AreYouThere(101));
            Check("S1F1 gets S1F2 with matching system bytes", reply.Name == "S1F2" && reply.SystemBytes == 101);
            Check("S1F2 reports the model", reply.Get("MDLN") == "FSM-SIM-128");

            reply = await Ask(Secs.HostCommand(102, Secs.CmdStart));
            Check("START is accepted (HCACK 0)", reply.Name == "S2F42" && reply.Get("HCACK") == "0" && reply.SystemBytes == 102);

            reply = await Ask(Secs.HostCommand(103, Secs.CmdPause));
            Check("PAUSE is refused in this state (HCACK 2)", reply.Get("HCACK") == "2");

            reply = await Ask(Secs.HostCommand(104, "SELF_DESTRUCT"));
            Check("unknown command is rejected (HCACK 1)", reply.Get("HCACK") == "1");

            reply = await Ask(new SecsMessage(3, 1, true, 105, new Dictionary<string, string>()));
            Check("unknown message S3F1 is aborted with S3F0", reply.Name == "S3F0" && reply.SystemBytes == 105);

            reply = await Ask(Secs.HostCommand(106, "start"));
            Check("lower-case \"start\" is accepted too", reply.Get("HCACK") == "0");

            lock (commandsSeen)
                Check("the handler saw the commands in order",
                      commandsSeen.SequenceEqual(new[] { "START", "PAUSE", "SELF_DESTRUCT", "START" }));

            Console.WriteLine();
            Console.WriteLine("Equipment-initiated messages:");

            bool queued = server.PublishEvent(Secs.CeidWaferScanComplete, ("WAFER", "W01"), ("BOW_UM", "25.3"));
            using (var eventCts = new CancellationTokenSource(TimeSpan.FromSeconds(3)))
            {
                var evt = await SecsCodec.ReadAsync(stream, eventCts.Token);
                Check("event report S6F11 arrives at the host",
                      queued && evt is { Name: "S6F11" } && evt.Get("WAFER") == "W01");
                if (evt != null)
                    await SecsCodec.WriteAsync(stream, Secs.EventAck(evt), eventCts.Token);
            }

            queued = server.PublishAlarm(Secs.AlidProcessFault, "Vacuum chuck fault", isSet: true);
            using (var alarmCts = new CancellationTokenSource(TimeSpan.FromSeconds(3)))
            {
                var alarm = await SecsCodec.ReadAsync(stream, alarmCts.Token);
                Check("alarm report S5F1 arrives at the host",
                      queued && alarm is { Name: "S5F1" } && alarm.Get("ALCD") == "128");
                if (alarm != null)
                    await SecsCodec.WriteAsync(stream, Secs.AlarmAck(alarm), alarmCts.Token);
            }

            Console.WriteLine();
            Console.WriteLine("Pipelining (3 requests sent before any reply is read):");

            using (var pipeCts = new CancellationTokenSource(TimeSpan.FromSeconds(3)))
            {
                for (uint sys = 201; sys <= 203; sys++)
                    await SecsCodec.WriteAsync(stream, Secs.AreYouThere(sys), pipeCts.Token);

                var order = new List<uint>();
                for (int i = 0; i < 3; i++)
                {
                    var r = await SecsCodec.ReadAsync(stream, pipeCts.Token);
                    if (r != null)
                        order.Add(r.SystemBytes);
                }
                Check("replies come back in order 201, 202, 203", order.SequenceEqual(new uint[] { 201, 202, 203 }));
            }

            Console.WriteLine();
            Console.WriteLine("Connection handling:");

            using (var second = new TcpClient())
            {
                await second.ConnectAsync(IPAddress.Loopback, server.Port);
                bool rejected;
                try
                {
                    using var rejectCts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                    rejected = await SecsCodec.ReadAsync(second.GetStream(), rejectCts.Token) == null;
                }
                catch (IOException)
                {
                    rejected = true;
                }
                Check("a second host is rejected while the first is connected", rejected);
            }

            client.Dispose();
            for (int i = 0; i < 40 && server.HostConnected; i++)
                await Task.Delay(50);

            Check("server notices the host leaving", !server.HostConnected);
            Check("publishing with no host connected is safely discarded", !server.PublishEvent(Secs.CeidCassetteComplete));

            client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, server.Port);
            stream = client.GetStream();
            reply = await Ask(Secs.AreYouThere(301));
            Check("a new host can connect after the first one left", reply.Name == "S1F2" && reply.SystemBytes == 301);
        }
        catch (Exception ex)
        {
            failures++;
            Console.WriteLine($"  FAIL  test aborted: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            client.Dispose();
        }

        Console.WriteLine();
        server.Stop();
        Console.WriteLine(failures == 0 ? "All checks passed." : $"{failures} CHECK(S) FAILED.");
        return failures;
    }
}