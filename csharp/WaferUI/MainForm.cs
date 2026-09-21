using WaferCore;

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


    public MainForm()
    {
        Text = "Wafer Metrology Tool Simulator";
        Width = 1000;
        Height = 650;
        MinimumSize = new Size(900, 550);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10);

                // Nothing is loaded yet, so the run controls stay disabled (RefreshUi manages this later).
        _btnStart.Enabled = false;
        _btnPause.Enabled = false;
        _btnResume.Enabled = false;
        _btnStop.Enabled = false;
        _btnReset.Enabled = false;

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

        FormClosing += (s, e) =>
        {
            _controller?.Dispose();   // stops the worker thread cleanly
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
            label, _numWafers, _btnLoad, _btnStart, _btnPause, _btnResume, _btnStop, _btnReset, _chkFault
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
        mapBox.Controls.Add(new Label
        {
            Text = "Heatmap arrives on Day 4",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Color.Gray
        });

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
            AppendLog($"{r.WaferId}: measured bow {r.BowMicrons:F1} um from {r.PointCount} points"));

        // Each wafer announces its own state changes (Observer pattern from Day 1)
        foreach (var wafer in cassette.Wafers)
            wafer.StateChanged += (s, e) => OnUi(RefreshUi);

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