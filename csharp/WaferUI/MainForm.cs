using WaferCore;
using WaferCore.Comms;

namespace WaferUI;

public class MainForm : Form
{
        // Controls are fields so that event handlers can reach them.
    private readonly NumericUpDown _numWafers = new()
    {
        Minimum = 1,
        Maximum = Cassette.SlotCount,
        Value = 5,
        Width = 60,
        Font = new Font("Segoe UI", 11)
    };

    private readonly Button _btnLoad   = MakeButton("Load Cassette");
    private readonly Button _btnStart  = MakeButton("Start");
    private readonly Button _btnPause  = MakeButton("Pause");
    private readonly Button _btnResume = MakeButton("Resume");
    private readonly Button _btnStop   = MakeButton("Stop");
        private readonly Button _btnReset  = MakeButton("Reset");
    private readonly Button _btnExport = MakeButton("Export CSV");

    
    private readonly CheckBox _chkFault = new()
    {
        Text = "Fault on slot 3",
        AutoSize = true,
        Margin = new Padding(16, 14, 0, 0)
    };

    private readonly ListView _slotList = new()
    {
        View = View.Details,
        FullRowSelect = true,
        GridLines = true,
        HideSelection = false,
        Dock = DockStyle.Fill,
        Font = new Font("Segoe UI", 10)
    };

    private readonly TextBox _log = new()
    {
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Vertical,
        Dock = DockStyle.Fill,
        Font = new Font("Consolas", 9.5f),
        BackColor = Color.FromArgb(30, 30, 30),
        ForeColor = Color.LightGray
    };

    private readonly Label _lblState = new()
    {
        Text = "Tool state: Idle",
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleLeft,
        Font = new Font("Segoe UI", 11, FontStyle.Bold),
        BackColor = Color.FromArgb(225, 230, 240),
        Padding = new Padding(10, 0, 0, 0)
    };

    
           private EquipmentController? _controller;
    private EquipmentServer? _server;

    private readonly CheckBox _chkServer = new()
    {
        Text = "Server (port 5555)",
        AutoSize = true,
        Margin = new Padding(16, 14, 0, 0)
    };

    private readonly WaferMapControl _map = new() { Dock = DockStyle.Fill };

    private readonly Label _lblStats = new()
    {
        Text = "Select a scanned wafer in the cassette list to inspect it.",
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleLeft,
        Font = new Font("Consolas", 9.5f)
    };


    public MainForm()
    {
        Text = "Wafer Metrology Tool Simulator";
        Width = 1150;
        Height = 650;
        MinimumSize = new Size(1100, 550);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10);

                // Nothing is loaded yet, so the run controls stay disabled (RefreshUi manages this later).
        _btnStart.Enabled = false;
        _btnPause.Enabled = false;
        _btnResume.Enabled = false;
        _btnStop.Enabled = false;
                _btnReset.Enabled = false;
        _btnExport.Enabled = false;

        // Slot list: columns and 25 empty rows
        _slotList.Columns.Add("Slot", 60);
        _slotList.Columns.Add("Wafer", 80);
        _slotList.Columns.Add("State", 110);
        _slotList.Columns.Add("Bow (um)", 110);
        for (int slot = 1; slot <= Cassette.SlotCount; slot++)
        {
            _slotList.Items.Add(new ListViewItem(new[] { slot.ToString(), "-", "Empty", "" }));
        }

        // Whole window: toolbar / content / status bar
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        root.Controls.Add(BuildToolbar(), 0, 0);
        root.Controls.Add(BuildContent(), 0, 1);
        root.Controls.Add(_lblState, 0, 2);
        Controls.Add(root);

                AppendLog("Ready. Load a cassette to begin.");

        _btnLoad.Click   += (s, e) => LoadCassette();
                _btnStart.Click += (s, e) =>
        {
            // The fault is simulated on slot 3, so load at least 3 wafers to see it.
            _controller!.SimulatedFaultSlot = _chkFault.Checked ? 3 : null;
            _controller.Start();
            AppendLog("Operator: Start");
            RefreshUi();
        };
        _btnPause.Click  += (s, e) => { _controller!.Pause();  AppendLog("Operator: Pause");  RefreshUi(); };
        _btnResume.Click += (s, e) => { _controller!.Resume(); AppendLog("Operator: Resume"); RefreshUi(); };
        _btnStop.Click   += (s, e) => { _controller!.Stop();   AppendLog("Operator: Stop");   RefreshUi(); };
                _btnReset.Click  += (s, e) => { _controller!.Reset();  AppendLog("Operator: Reset");  RefreshUi(); };

        _slotList.SelectedIndexChanged += (s, e) =>
        {
            ShowSelectedWafer();
            UpdateExportButton();
        };

                _btnExport.Click += (s, e) => ExportSelected();

        _chkServer.CheckedChanged += (s, e) =>
        {
            if (_chkServer.Checked) StartServer();
            else StopServer();
        };

               FormClosing += (s, e) =>
        {
            _controller?.Dispose();   // stops the worker thread cleanly
            _server?.Dispose();       // stops the listener and any connected host
        };

    }

    private Control BuildToolbar()
    {
        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            Padding = new Padding(8, 0, 8, 0)
        };

        var label = new Label { Text = "Wafers:", AutoSize = true, Margin = new Padding(4, 14, 4, 0) };
        _numWafers.Margin = new Padding(4, 12, 12, 0);

        bar.Controls.AddRange(new Control[]
        {
                        label, _numWafers, _btnLoad, _btnStart, _btnPause, _btnResume, _btnStop, _btnReset, _btnExport, _chkFault, _chkServer
        });
        return bar;
    }

    private Control BuildContent()
    {
        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(8)
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 420));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // Left: cassette slots
        var cassetteBox = new GroupBox { Text = $"Cassette ({Cassette.SlotCount} slots)", Dock = DockStyle.Fill };
        cassetteBox.Controls.Add(_slotList);

        // Right: wafer map on top, event log below
        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 40));

        var mapBox = new GroupBox { Text = "Wafer map", Dock = DockStyle.Fill };
                      var mapLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        mapLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        mapLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        mapLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        mapLayout.Controls.Add(_map, 0, 0);
        mapLayout.Controls.Add(_lblStats, 0, 1);
        mapBox.Controls.Add(mapLayout);

        var logBox = new GroupBox { Text = "Event log", Dock = DockStyle.Fill };
        logBox.Controls.Add(_log);

        right.Controls.Add(mapBox, 0, 0);
        right.Controls.Add(logBox, 0, 1);

        content.Controls.Add(cassetteBox, 0, 0);
        content.Controls.Add(right, 1, 0);
        return content;
    }


           private void LoadCassette()
    {
        _controller?.Dispose();

        var cassette = new Cassette("C01");
        cassette.Load((int)_numWafers.Value);
        _controller = new EquipmentController(cassette);

        // These events fire on the WORKER thread, so each one hops to the UI thread first.
        _controller.Message += (s, text) => OnUi(() => AppendLog(text));

        _controller.ToolStateChanged += (s, e) => OnUi(() =>
        {
            AppendLog($"Tool: {e.OldState} -> {e.NewState}");
            RefreshUi();
        });

        _controller.WaferCompleted += (s, r) => OnUi(() =>
            AppendLog($"{r.WaferId}: measured bow {r.BowMicrons:F1} um from {r.Points.Count} points"));

               // Each wafer announces its own state changes (Observer pattern from Day 1)
        foreach (var wafer in cassette.Wafers)
            wafer.StateChanged += (s, e) => OnUi(RefreshUi);

        // Report to the host, if one is connected. Publish() is safe to call from any
        // thread and simply does nothing when there is no host.
        _controller.WaferCompleted += (s, r) =>
            _server?.PublishEvent(Secs.CeidWaferScanComplete, ("WAFER", r.WaferId), ("BOW_UM", r.BowMicrons.ToString("F1")));

        _controller.ToolStateChanged += (s, e) =>
        {
            _server?.PublishEvent(Secs.CeidToolStateChanged, ("STATE", e.NewState.ToString()));

            if (e.NewState == ToolState.Alarm)
                _server?.PublishAlarm(Secs.AlidProcessFault, "Process fault", isSet: true);
            else if (e.OldState == ToolState.Alarm)
                _server?.PublishAlarm(Secs.AlidProcessFault, "Process fault cleared", isSet: false);
        };

                        // Follow the live scan, unless the operator picked a slot to inspect.
        _controller.WaferCompleted += (s, r) => OnUi(() =>
        {
            var selected = SelectedWafer();
            if (selected == null || selected.Id == r.WaferId)
                ShowResult(r);
        });

        _slotList.SelectedItems.Clear();
        ShowMessage("Select a scanned wafer in the cassette list to inspect it.");

        AppendLog($"Cassette loaded with {cassette.Wafers.Count()} wafers");
        RefreshUi();
    }


        /// <summary>
    /// Runs 'action' on the UI thread. Safe to call from any thread.
    /// </summary>
    private void OnUi(Action action)
    {
        if (IsDisposed)
            return;

        if (!InvokeRequired)
        {
            action();               // already on the UI thread
            return;
        }

        try
        {
            BeginInvoke(action);    // post to the UI thread's queue and keep going
        }
        catch (ObjectDisposedException) { }     // form closed while an event was in flight
        catch (InvalidOperationException) { }   // window handle no longer exists
    }

        // Runs on the UI thread only. Worker-thread events reach it through OnUi().
    private void RefreshUi()
    {
        if (_controller == null)
        {
            _lblState.Text = "Tool state: Idle (no cassette loaded)";
            return;
        }

        var state = _controller.State;
        var cassette = _controller.Cassette;

        _lblState.Text = $"Tool state: {state}";
        _lblState.BackColor = state switch
        {
            ToolState.Running => Color.FromArgb(200, 235, 200),
            ToolState.Paused  => Color.FromArgb(250, 240, 190),
            ToolState.Alarm   => Color.FromArgb(245, 200, 200),
            _                 => Color.FromArgb(225, 230, 240)
        };

        // The UI mirrors the state machine: only legal commands are enabled.
        bool hasWaiting = cassette.CountByState(WaferState.Waiting) > 0;
        _btnLoad.Enabled   = state == ToolState.Idle;
        _btnStart.Enabled  = state == ToolState.Idle && hasWaiting;
        _btnPause.Enabled  = state == ToolState.Running;
        _btnResume.Enabled = state == ToolState.Paused;
        _btnStop.Enabled   = state is ToolState.Running or ToolState.Paused;
                _btnReset.Enabled  = state == ToolState.Alarm;
        UpdateExportButton();

                // Slot list
        _slotList.BeginUpdate();
        for (int slot = 1; slot <= Cassette.SlotCount; slot++)
        {
            var wafer = cassette[slot];
            var item = _slotList.Items[slot - 1];
            var subItems = item.SubItems;

            SetIfChanged(subItems[1], wafer?.Id ?? "-");
            SetIfChanged(subItems[2], wafer?.State.ToString() ?? "Empty");
            SetIfChanged(subItems[3], wafer?.BowMicrons is double bow ? bow.ToString("F1") : "");

            var color = StateColor(wafer?.State);
            if (item.BackColor != color)
                item.BackColor = color;
        }
        _slotList.EndUpdate();
    }

        private static Color StateColor(WaferState? state) => state switch
    {
        WaferState.Waiting  => Color.White,
        WaferState.Aligning => Color.FromArgb(255, 245, 190),   // yellow
        WaferState.Scanning => Color.FromArgb(190, 220, 255),   // blue
        WaferState.Done     => Color.FromArgb(200, 235, 200),   // green
        WaferState.Failed   => Color.FromArgb(245, 195, 195),   // red
        _                   => Color.FromArgb(245, 245, 245)    // empty slot: light grey
    };

           private void StartServer()
    {
        _server = new EquipmentServer(port: 5555, model: "FSM-SIM-128", softRev: "0.5", commandHandler: HandleRemoteCommand);
        _server.Log += (s, text) => OnUi(() => AppendLog($"[server] {text}"));
        _server.HostConnectionChanged += (s, connected) =>
            OnUi(() => AppendLog(connected ? "Host connected." : "Host disconnected."));

        try
        {
            _server.Start();
            AppendLog($"Server started on port {_server.Port}.");
        }
        catch (Exception ex) when (ex is System.Net.Sockets.SocketException or InvalidOperationException)
        {
            AppendLog($"Could not start the server: {ex.Message}");
            _server = null;
            _chkServer.Checked = false;
        }
    }

    private void StopServer()
    {
        _server?.Dispose();
        _server = null;
        AppendLog("Server stopped.");
    }

    /// <summary>
    /// Runs on the server's own thread, NOT the UI thread. Only touches the controller
    /// (thread-safe by design) and never touches a Control directly.
    /// </summary>
    private int HandleRemoteCommand(string rcmd)
    {
        if (_controller == null)
            return Secs.HcackCannotPerformNow;

        bool ok = rcmd switch
        {
            Secs.CmdStart  => _controller.Start(),
            Secs.CmdStop   => Exec(_controller.Stop),
            Secs.CmdPause  => _controller.Pause(),
            Secs.CmdResume => _controller.Resume(),
            Secs.CmdReset  => _controller.Reset(),
            _              => false
        };

        if (rcmd is Secs.CmdStart or Secs.CmdStop or Secs.CmdPause or Secs.CmdResume or Secs.CmdReset)
            return ok ? Secs.HcackOk : Secs.HcackCannotPerformNow;

        return Secs.HcackUnknownCommand;
    }

    // Stop() returns void, so this adapts it to the bool-returning pattern above.
    private static bool Exec(Action action)
    {
        action();
        return true;
    }

    // The wafer in the selected row, or null if nothing is selected or the slot is empty.
    private Wafer? SelectedWafer()
    {
        if (_controller == null || _slotList.SelectedIndices.Count == 0)
            return null;

        return _controller.Cassette[_slotList.SelectedIndices[0] + 1];
    }

    private void ShowSelectedWafer()
    {
        // Changing selection raises the event twice (deselect, then select).
        // The deselect has nothing selected, so we ignore it.
        if (_controller == null || _slotList.SelectedIndices.Count == 0)
            return;

        int slot = _slotList.SelectedIndices[0] + 1;
        var wafer = _controller.Cassette[slot];

        if (wafer == null)
            ShowMessage($"Slot {slot} is empty.");
        else if (wafer.Result != null)
            ShowResult(wafer.Result);
        else
            ShowMessage($"{wafer.Id}: {wafer.State} - no scan data.");
    }

    private void ShowResult(WaferResult r)
    {
        _map.Result = r;
        _lblStats.Text =
            $"Min {r.MinDeflection:+0.0;-0.0;0.0}   " +
            $"Max {r.MaxDeflection:+0.0;-0.0;0.0}   " +
            $"Mean {r.MeanDeflection:+0.0;-0.0;0.0}   " +
            $"Range {r.RangeMicrons:F1}   (um)";
    }

    private void ShowMessage(string text)
    {
        _map.Result = null;
        _lblStats.Text = text;
    }

        // Export is possible only for a selected wafer that has scan data.
    private void UpdateExportButton()
    {
        _btnExport.Enabled = SelectedWafer()?.Result != null;
    }

    private void ExportSelected()
    {
        var wafer = SelectedWafer();
        if (wafer?.Result == null)
            return;

        using var dialog = new SaveFileDialog
        {
            Title = "Export scan data",
            Filter = "CSV files (*.csv)|*.csv",
            FileName = $"{wafer.Id}_scan.csv",
            DefaultExt = "csv"
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            CsvExporter.Write(dialog.FileName, wafer.Result);
            AppendLog($"Exported {wafer.Id} ({wafer.Result.Points.Count} points) to {dialog.FileName}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Typical causes: the file is open in Excel, or the folder is read-only.
            MessageBox.Show(this, $"Could not write the file:\n{ex.Message}", "Export failed",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // Only touch a cell when its text really changed, to avoid flicker.
    private static void SetIfChanged(ListViewItem.ListViewSubItem cell, string text)
    {
        if (cell.Text != text)
            cell.Text = text;
    }

    private static Button MakeButton(string text) => new()
    {
        Text = text,
        Width = 110,
        Height = 36,
        Margin = new Padding(4, 8, 4, 8),
        Font = new Font("Segoe UI", 10)
    };

        // UI thread only. Callers on other threads must go through OnUi().
    private void AppendLog(string text)
    {
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {text}{Environment.NewLine}");
    }
}