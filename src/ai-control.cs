using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Diagnostics;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Runtime.InteropServices;
using System.IO;
using System.Web.Script.Serialization;

[assembly: System.Reflection.AssemblyVersion("0.1.2.0")]
[assembly: System.Reflection.AssemblyFileVersion("0.1.2.0")]

public sealed class ManagerSettings
{
    public string WslDistro { get; set; }
    public string StackWslPath { get; set; }
    public string ComfyUiWindowsPath { get; set; }
    public string HermesWslExecutable { get; set; }
    public string OpenCodeWslExecutable { get; set; }
    public string McpWindowsShare { get; set; }
    public string McpWslMountPoint { get; set; }

    public ManagerSettings()
    {
        StackWslPath = "/opt/local-ai";
        ComfyUiWindowsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "ComfyUI");
        HermesWslExecutable = "hermes";
        OpenCodeWslExecutable = "opencode";
        McpWslMountPoint = "/mnt/local-ai-share";
    }

    public static ManagerSettings Load(string path)
    {
        if (!File.Exists(path)) return new ManagerSettings();
        var settings = new JavaScriptSerializer().Deserialize<ManagerSettings>(File.ReadAllText(path));
        if (settings != null && settings.ComfyUiWindowsPath != null)
            settings.ComfyUiWindowsPath = Environment.ExpandEnvironmentVariables(settings.ComfyUiWindowsPath);
        if (settings == null || string.IsNullOrWhiteSpace(settings.StackWslPath) ||
            !settings.StackWslPath.StartsWith("/") || string.IsNullOrWhiteSpace(settings.ComfyUiWindowsPath) ||
            !Path.IsPathRooted(settings.ComfyUiWindowsPath) ||
            string.IsNullOrWhiteSpace(settings.HermesWslExecutable) ||
            string.IsNullOrWhiteSpace(settings.OpenCodeWslExecutable) ||
            (!string.IsNullOrWhiteSpace(settings.McpWindowsShare) &&
             (string.IsNullOrWhiteSpace(settings.McpWslMountPoint) || !settings.McpWslMountPoint.StartsWith("/"))))
            throw new FormatException("Use absolute WSL and Windows folder paths and supply OpenCode and Hermes command names or executable paths.");
        return settings;
    }
}

public class RecentOpenCodeEntry
{
    public string Path { get; set; }
    public long LastOpenedUtcTicks { get; set; }
}

class SurfaceButton : Button
{
    bool hover, down;
    public Color Surround { get; set; }
    public Color HoverFill { get; set; }
    public SurfaceButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    internal static GraphicsPath Round(Rectangle r, int d)
    {
        var p = new GraphicsPath();
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(r.Right-d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right-d, r.Bottom-d, d, d, 0, 90);
        p.AddArc(r.Left, r.Bottom-d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        // With double buffering every pixel outside the rounded path needs a base color.
        g.Clear(Surround.IsEmpty ? Parent.BackColor : Surround);
        var color = Enabled ? BackColor : Color.FromArgb(33,42,57);
        if (Enabled && hover) color = down ? ControlPaint.Dark(color, .12f) : (HoverFill.IsEmpty ? ControlPaint.Light(color, .14f) : HoverFill);
        var rect = new Rectangle(1,1,Width-2,Height-2);
        using (var path = Round(rect, Math.Max(6, (int)Math.Round(Height * .38))))
        using (var brush = new SolidBrush(color))
        {
            g.FillPath(brush, path);
            if (Focused && ShowFocusCues) g.DrawPath(Pens.White, path);
        }
        var ink = Enabled ? ForeColor : Color.FromArgb(139,155,177);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, ink,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

class LogButton : SurfaceButton
{
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.ScaleTransform(Width/32f,Height/32f);
        using (var pen = new Pen(ForeColor, 1.3f))
        using (var frame = Round(new Rectangle(10,9,12,14),3))
        {
            g.DrawPath(pen,frame);
            for (int i=0;i<3;i++) g.DrawLine(pen,13,13+3*i,19-i,13+3*i);
        }
    }
}

class ReloadButton : SurfaceButton
{
    public float Angle { get; set; }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.TranslateTransform(Width/2f, Height/2f);
        g.RotateTransform(Angle);
        g.ScaleTransform(Height/32f, Height/32f);
        using (var pen = new Pen(ForeColor, 1.6f))
        {
            g.DrawArc(pen, -6,-6,12,12, -52,300);
            g.DrawLines(pen,new[] { new PointF(1,-9), new PointF(-2,-5.6f), new PointF(1,-2.6f) });
        }
    }
}

class NightMenu : ToolStripProfessionalRenderer
{
    class Palette : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Color.FromArgb(29,37,50); } }
        public override Color MenuBorder { get { return Color.FromArgb(55,68,88); } }
        public override Color MenuItemBorder { get { return MenuItemSelected; } }
        public override Color MenuItemSelected { get { return Color.FromArgb(51,69,94); } }
        public override Color ImageMarginGradientBegin { get { return ToolStripDropDownBackground; } }
        public override Color ImageMarginGradientMiddle { get { return ToolStripDropDownBackground; } }
        public override Color ImageMarginGradientEnd { get { return ToolStripDropDownBackground; } }
        public override Color CheckBackground { get { return MenuItemSelected; } }
    }
    public NightMenu() : base(new Palette()) { RoundedEdges = false; }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    { e.TextColor = e.Item.Enabled ? Color.WhiteSmoke : Color.Gray; base.OnRenderItemText(e); }
    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    { e.ArrowColor = Color.LightSteelBlue; base.OnRenderArrow(e); }
}

public class AIControlForm : Form
{
    Label lblSwap, lblWeb, lblComfy, lblMcp, lblOpenCode;
    Label statusSwap, statusWeb, statusComfy, statusMcp;
    Button btnSwap, btnWeb, btnComfy, btnMcp;
    Button btnOpenSwap, btnOpenWeb, btnOpenComfy, btnOpenMcp;
    Button btnLogsSwap, btnLogsWeb, btnLogsComfy, btnLogsMcp, btnSettings;
    Button btnAll, btnStop, btnReloadAll, btnLaunchOpenCode;
    ReloadButton btnReloadSwap, btnReloadWeb, btnReloadComfy, btnReloadMcp;
    System.Windows.Forms.Timer timer;
    NotifyIcon tray;
    Icon trayIcon;
    Icon windowIcon;
    Color trayIconColor = Color.Empty;
    Process swapProc, webProc, comfyProc, mcpProc, mcpConfigProc;
    bool exitForReal = false;
    bool reloadingSwap, reloadingWeb, reloadingComfy, reloadingMcp;
    bool checkingPorts;
    System.Windows.Forms.Timer spinTimer;
    List<string> guiLog = new List<string>();

    static readonly Color BG = Color.FromArgb(15,20,29), FG = Color.FromArgb(238,243,252),
        PANEL = Color.FromArgb(25,33,46), BTNBG = Color.FromArgb(40,52,71), MUTED = Color.FromArgb(157,173,197),
        GREEN = Color.FromArgb(87,221,175), RED = Color.FromArgb(255,135,143), YELLOW = Color.Gold,
        ORANGE = Color.FromArgb(255,194,99), BLUE = Color.FromArgb(69,100,224);
    readonly ToolTip hints = new ToolTip();
    Label summary, agentStatus;
    Button startupShortcut;
    const int HeaderHeight = 70;
    const int DashboardHeight = 438;
    const int DashboardWidth = 414;
    const int ActionHeight = 34;

    [DllImport("user32.dll")]
    static extern bool ReleaseCapture();
    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

    void MoveDashboard(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        var point = Control.MousePosition;
        if (PointToClient(point).Y >= HeaderHeight * ClientSize.Height / DashboardHeight) return;
        ReleaseCapture();
        // Pass the drag to Windows so moving the window works across monitors.
        SendMessage(Handle, 0x00A1, (IntPtr)2,
            (IntPtr)unchecked((point.Y << 16) | (point.X & 0xffff)));
    }

    void BuildHeader()
    {
        var brand = MakeLabel("LOCAL AI",new Font("Segoe UI Semibold",8f),MUTED,16,10);
        var heading = MakeLabel("Services",new Font("Segoe UI Semibold",15f),FG,15,30);
        var artwork = new PictureBox { Location = new Point(103,15), Size = new Size(40,40),
            SizeMode = PictureBoxSizeMode.Zoom, BackColor = BG, AccessibleName = "Excavator" };
        using (var stream = OpenArtwork(null))
        using (var source = Image.FromStream(stream))
            artwork.Image = new Bitmap(source);
        artwork.Disposed += (s,e) => artwork.Image.Dispose();
        summary = MakeLabel("Checking…",Font,MUTED,164,23);
        summary.AutoSize = false;
        summary.Size = new Size(148,24);
        summary.TextAlign = ContentAlignment.MiddleRight;
        var minimize = MakeBtn("\uE921",new Font("Segoe MDL2 Assets",9f),34,34,326,18,BG);
        var close = MakeBtn("\uE8BB",new Font("Segoe MDL2 Assets",9f),34,34,366,18,BG);
        minimize.AccessibleName = "Minimize to tray";
        close.AccessibleName = "Close to tray";
        hints.SetToolTip(minimize,minimize.AccessibleName);
        hints.SetToolTip(close,close.AccessibleName);
        close.HoverFill = Color.FromArgb(178,47,67);
        minimize.Click += (s,e) => WindowState = FormWindowState.Minimized;
        close.Click += (s,e) => Close();
        MouseDown += MoveDashboard;
        foreach (Control item in new Control[]{brand,heading,artwork,summary}) item.MouseDown += MoveDashboard;
        Controls.AddRange(new Control[]{brand,heading,artwork,summary,minimize,close});
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(ClientSize.Width/(float)DashboardWidth, ClientSize.Height/(float)DashboardHeight);
        using (var edge = new Pen(Color.FromArgb(50,63,82)))
            g.DrawRectangle(edge,0,0,DashboardWidth-1,DashboardHeight-1);
        g.TranslateTransform(0,HeaderHeight);
        using (var fill = new SolidBrush(PANEL))
        using (var outline = new Pen(Color.FromArgb(39,50,68)))
        {
            foreach (var box in new[]{ new Rectangle(14,0,386,232), new Rectangle(14,242,386,60) })
            using (var path = SurfaceButton.Round(box,22))
            { g.FillPath(fill,path); g.DrawPath(outline,path); }
            for (int i=1; i<4; i++) g.DrawLine(outline,28,58*i,386,58*i);
        }
        int y = 29;
        foreach (var status in new[]{statusSwap,statusWeb,statusComfy,statusMcp})
        {
            if (status != null)
            using (var dot = new SolidBrush(status.ForeColor))
            {
                using (var halo = new SolidBrush(Color.FromArgb(25,status.ForeColor)))
                    g.FillEllipse(halo,25,y-8,16,16);
                g.FillEllipse(dot,29,y-4,8,8);
            }
            y += 58;
        }
    }

    void AddService(string name, int row, out Label label, out Label status, out ReloadButton reload,
                    out Button open, out Button toggle, out Button logs)
    {
        int y = HeaderHeight + row * 58;
        label = MakeLabel(name, new Font("Segoe UI Semibold",10f), FG,47,y+7);
        status = MakeLabel("Off",new Font("Segoe UI",8.5f),MUTED,47,y+30);
        status.ForeColorChanged += (s,e) => Invalidate();
        reload = new ReloadButton { Size = new Size(ActionHeight,ActionHeight), Location = new Point(158,y+12), Surround = PANEL,
            ForeColor = MUTED, BackColor = PANEL, AccessibleName = "Reload " + name };
        hints.SetToolTip(reload,reload.AccessibleName);
        open = CardButton("Open",70,199,y+12,BTNBG);
        open.Enabled = false;
        toggle = CardButton("Start",70,276,y+12,Color.FromArgb(27,65,64));
        toggle.ForeColor = GREEN;
        logs = new LogButton { Size = new Size(ActionHeight,ActionHeight), Location = new Point(353,y+12), BackColor = PANEL, Surround = PANEL };
        logs.AccessibleName = name + " log";
        logs.ForeColor = MUTED;
        hints.SetToolTip(logs,logs.AccessibleName);
        Controls.AddRange(new Control[]{label,status,reload,open,toggle,logs});
    }

    SurfaceButton CardButton(string text,int width,int x,int y,Color fill)
    {
        var button = MakeBtn(text,Font,width,ActionHeight,x,y,fill);
        button.Surround = PANEL;
        return button;
    }

    void BuildDashboard()
    {
        SuspendLayout();
        DoubleBuffered = true;
        AutoScaleDimensions = new SizeF(96,96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI",9f);
        FormBorderStyle = FormBorderStyle.None;
        ClientSize = new Size(DashboardWidth,DashboardHeight);
        MaximizeBox = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = BG;
        ForeColor = FG;
        BuildHeader();
        AddService("llama-swap",0,out lblSwap,out statusSwap,out btnReloadSwap,out btnOpenSwap,out btnSwap,out btnLogsSwap);
        AddService("Open WebUI",1,out lblWeb,out statusWeb,out btnReloadWeb,out btnOpenWeb,out btnWeb,out btnLogsWeb);
        AddService("ComfyUI",2,out lblComfy,out statusComfy,out btnReloadComfy,out btnOpenComfy,out btnComfy,out btnLogsComfy);
        AddService("MCP",3,out lblMcp,out statusMcp,out btnReloadMcp,out btnOpenMcp,out btnMcp,out btnLogsMcp);
        lblMcp.Cursor = Cursors.Hand;
        hints.SetToolTip(lblMcp,"Wrap models with MCP");
        lblOpenCode = MakeLabel("Coding agents",new Font("Segoe UI Semibold",10f),FG,26,HeaderHeight+250);
        agentStatus = MakeLabel("WSL | PS",new Font("Segoe UI",8.5f),MUTED,26,HeaderHeight+273);
        startupShortcut = CardButton("Startup",95,189,HeaderHeight+255,BTNBG);
        startupShortcut.Click += (s,e) => { if (pendingLaunch == null) ShowStartup(); else CancelLaunch(); };
        btnLaunchOpenCode = CardButton("Launch",95,292,HeaderHeight+255,BLUE);
        btnAll = MakeBtn("Start All",Font,109,ActionHeight,14,HeaderHeight+316,BTNBG);
        btnAll.ForeColor = GREEN;
        btnStop = MakeBtn("Stop All",Font,109,ActionHeight,131,HeaderHeight+316,BTNBG);
        btnStop.ForeColor = RED;
        hints.SetToolTip(btnStop,"Right-click for exit and WSL options");
        btnReloadAll = MakeBtn("Reload All",Font,109,ActionHeight,248,HeaderHeight+316,BTNBG);
        btnSettings = MakeBtn("\uE713",new Font("Segoe MDL2 Assets",12f),ActionHeight,ActionHeight,365,HeaderHeight+316,BTNBG);
        btnSettings.AccessibleName = "Settings";
        hints.SetToolTip(btnSettings,"Settings and logs");
        Controls.AddRange(new Control[]{lblOpenCode,agentStatus,startupShortcut,btnLaunchOpenCode,
            btnAll,btnStop,btnReloadAll,btnSettings});
        ResumeLayout(true);
        var wa = Screen.PrimaryScreen.WorkingArea;
        Location = new Point(Math.Max(wa.Left,wa.Right-Width-16),Math.Max(wa.Top,wa.Bottom-Height-16));
    }

    static Label MakeLabel(string text, Font f, Color color, int x, int y)
    {
        return new Label { Text = text, Font = f, ForeColor = color, BackColor = Color.Transparent,
            AutoSize = true, Location = new Point(x,y) };
    }
    static SurfaceButton MakeBtn(string text, Font f, int w, int h, int x, int y, Color bg)
    {
        return new SurfaceButton { Text = text, Font = f, Size = new Size(w,h), Location = new Point(x,y),
            BackColor = bg, ForeColor = FG };
    }
    static ContextMenuStrip NewMenu()
    {
        return new ContextMenuStrip { Renderer = new NightMenu(), Font = new Font("Segoe UI",9.5f) };
    }

    readonly ManagerSettings settings;
    const string SWAP_LOG_WSL = "/tmp/llama-swap.log";
    const string WEB_LOG_WSL = "/tmp/owui.log";
    const string MCP_LOG_WSL = "/tmp/ai-workspace-mcp.log";
    static readonly string COMFY_LOG_WIN = Path.Combine(Path.GetTempPath(), "comfyui.log");
    static readonly string SWAP_LOG_WIN = Path.Combine(Path.GetTempPath(), "llama-swap.log");
    static readonly string WEB_LOG_WIN = Path.Combine(Path.GetTempPath(), "owui.log");
    static readonly string MCP_LOG_WIN = Path.Combine(Path.GetTempPath(), "ai-workspace-mcp.log");

    public AIControlForm() : this(new ManagerSettings()) {}

    public AIControlForm(ManagerSettings settings)
    {
        this.settings = settings;
        Text = "Local AI";
        windowIcon = CreateExcavatorIcon(GREEN);
        Icon = windowIcon;
        BuildDashboard();

        btnSwap.Click  += (s, e) => { reloadingSwap = false;  if (btnSwap.Text == "Start") DoStart("swap");   else DoStop("swap"); };
        btnWeb.Click   += (s, e) => { reloadingWeb = false;   if (btnWeb.Text == "Start") DoStart("web");     else DoStop("web"); };
        btnComfy.Click += (s, e) => { reloadingComfy = false; if (btnComfy.Text == "Start") DoStart("comfy"); else DoStop("comfy"); };
        btnMcp.Click   += (s, e) => { if (btnMcp.Text == "Start") DoStart("mcp"); else DoStop("mcp"); };
        lblMcp.Click += (s, e) => HandleMcpLabelClick();
        btnOpenSwap.Click  += (s, e) => Process.Start("http://localhost:8080/ui/#/playground");
        btnOpenWeb.Click   += (s, e) => Process.Start("http://localhost:3000");
        btnOpenComfy.Click += (s, e) => Process.Start("http://localhost:8188");
        btnOpenMcp.Click += (s, e) => Process.Start("http://127.0.0.1:8790/");
        var launcherMenu = NewMenu();
        AddAgentLaunchItem(launcherMenu, "OpenCode", "opencode");
        AddAgentLaunchItem(launcherMenu, "Hermes", "hermes");
        AddAgentLaunchItem(launcherMenu, "Codex", "codex");
        AddAgentLaunchItem(launcherMenu, "Claude Code", "claude");
        btnLaunchOpenCode.ContextMenuStrip = launcherMenu;
        btnLaunchOpenCode.Click += (s, e) => launcherMenu.Show(btnLaunchOpenCode, new Point(0, btnLaunchOpenCode.Height));
        btnReloadSwap.Click  += (s, e) => { reloadingSwap = true;  DoStop("swap");  DoStart("swap"); };
        btnReloadWeb.Click   += (s, e) => { reloadingWeb = true;   DoStop("web");   DoStart("web"); };
        btnReloadComfy.Click += (s, e) => { reloadingComfy = true; DoStop("comfy"); DoStart("comfy"); };
        btnReloadMcp.Click += (s, e) => { DoStop("mcp"); DoStart("mcp"); };
        btnAll.Click       += (s, e) => { DoStart("swap"); DoStart("web"); DoStart("comfy"); DoStart("mcp"); };
        btnStop.Click      += (s, e) => StopAllServices();
        var stopMenu = NewMenu();
        stopMenu.Items.Add("Stop All", null, (s, e) => StopAllServices());
        stopMenu.Items.Add("Stop All && Exit Manager", null, (s, e) => StopAndExit());
        stopMenu.Items.Add("Stop All, Exit Manager + WSL", null, (s, e) => CheckBeforeWslShutdown());
        stopMenu.Items.Add(new ToolStripSeparator());
        stopMenu.Items.Add("Exit Manager", null, (s, e) => ExitManager());
        btnStop.ContextMenuStrip = stopMenu;
        btnReloadAll.Click += (s, e) => {
            reloadingSwap = true;  DoStop("swap");  DoStart("swap");
            reloadingWeb = true;   DoStop("web");   DoStart("web");
            reloadingComfy = true; DoStop("comfy"); DoStart("comfy");
            DoStop("mcp"); DoStart("mcp");
        };
        btnLogsSwap.Click  += (s, e) => OpenWslLog(SWAP_LOG_WSL, SWAP_LOG_WIN);
        btnLogsWeb.Click   += (s, e) => OpenWslLog(WEB_LOG_WSL,  WEB_LOG_WIN);
        btnLogsComfy.Click += (s, e) => OpenWinLog(COMFY_LOG_WIN);
        btnLogsMcp.Click   += (s, e) => OpenWslLog(MCP_LOG_WSL, MCP_LOG_WIN);
        ConfigureSettingsMenu();

        timer = new System.Windows.Forms.Timer();
        timer.Interval = 3000;
        timer.Tick += (s, e) => CheckServicesAsync();
        timer.Start();

        spinTimer = new System.Windows.Forms.Timer();
        spinTimer.Interval = 50;
        spinTimer.Tick += (s, e) => SpinTick();
        spinTimer.Start();

        SetupTray();
        Resize += (s, e) => { if (WindowState == FormWindowState.Minimized) { Hide(); ShowInTaskbar = false; } };
        FormClosing += (s, e) => { if (!exitForReal) { e.Cancel = true; Hide(); ShowInTaskbar = false; } };
        FormClosed  += (s, e) => { CancelLaunch(); hints.Dispose(); timer.Stop(); spinTimer.Stop(); tray.Visible = false; tray.Dispose(); if (trayIcon != null) trayIcon.Dispose(); if (windowIcon != null) windowIcon.Dispose(); };

        GUILog("GUI started");
        CheckServicesAsync();
    }

    void GUILog(string msg)
    {
        guiLog.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + msg);
        if (guiLog.Count > 500) guiLog.RemoveAt(0);
    }

    void OpenWslLog(string wslPath, string winPath)
    {
        try
        {
            File.WriteAllText(winPath, ReadWsl(WslOptions("cat", wslPath), Encoding.UTF8, 3000));
            OpenWinLog(winPath);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not open WSL log", MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    void OpenWinLog(string path)
    {
        try { Process.Start("notepad.exe", QuoteArg(path)); }
        catch { MessageBox.Show("Log not found: " + path, "Local AI", MessageBoxButtons.OK, MessageBoxIcon.Information); }
    }

    void ShowGuiLog()
    {
        var f = new Form();
        f.Text = "Local AI — GUI Log";
        f.Size = new Size(520, 400);
        f.BackColor = BG;
        f.ForeColor = FG;
        var tb = new TextBox();
        tb.Multiline = true; tb.ReadOnly = true; tb.ScrollBars = ScrollBars.Vertical;
        tb.Dock = DockStyle.Fill; tb.BackColor = PANEL; tb.ForeColor = FG;
        tb.Font = new Font("Consolas", 9f);
        tb.Text = string.Join("\r\n", guiLog.ToArray());
        tb.SelectionStart = tb.Text.Length;
        tb.ScrollToCaret();
        f.Controls.Add(tb);
        f.Show();
    }

    void WrapAllModels()
    {
        string apiKey;
        using (var prompt = new Form())
        {
            prompt.Text = "Open WebUI authentication";
            prompt.Size = new Size(470, 180);
            prompt.StartPosition = FormStartPosition.CenterParent;
            prompt.FormBorderStyle = FormBorderStyle.FixedDialog;
            prompt.MaximizeBox = false;
            prompt.MinimizeBox = false;
            prompt.BackColor = BG;
            prompt.ForeColor = FG;
            var label = new Label { Text = "API key (optional)", Location = new Point(12, 12),
                Size = new Size(420, 20), ForeColor = FG };
            var keyBox = new TextBox { Location = new Point(12, 34), Size = new Size(430, 24),
                BackColor = BTNBG, ForeColor = FG, PasswordChar = '*' };
            var skipKey = new CheckBox { Text = "Continue without a key using local sign-in",
                Location = new Point(12, 66), Size = new Size(420, 24), ForeColor = FG,
                BackColor = BG, AutoSize = false };
            var submit = MakeBtn("Submit", new Font("Segoe UI", 9f), 86, 28, 356, 104,
                Color.FromArgb(35, 110, 35));
            var cancel = MakeBtn("Cancel", new Font("Segoe UI", 9f), 80, 28, 268, 104, BTNBG);
            submit.DialogResult = DialogResult.OK;
            cancel.DialogResult = DialogResult.Cancel;
            Action updateSubmit = () => { submit.Enabled = keyBox.Text.Trim().Length > 0 || skipKey.Checked; };
            keyBox.TextChanged += (s, e) => updateSubmit();
            skipKey.CheckedChanged += (s, e) => { keyBox.Enabled = !skipKey.Checked; updateSubmit(); };
            updateSubmit();
            prompt.Controls.AddRange(new Control[] { label, keyBox, skipKey, submit, cancel });
            prompt.AcceptButton = submit;
            prompt.CancelButton = cancel;
            if (prompt.ShowDialog(this) != DialogResult.OK) return;
            apiKey = skipKey.Checked ? "" : keyBox.Text.Trim();
            keyBox.Clear();
        }

        lblMcp.Enabled = false;
        GUILog("Wrapping Open WebUI model entries");
        ThreadPool.QueueUserWorkItem(_ =>
        {
            string output = "";
            string error = "";
            int exitCode = -1;
            try
            {
                var psi = new ProcessStartInfo {
                    FileName = "wsl.exe",
                    Arguments = WslOptions("bash", "-lc", InStack("./owui-venv/bin/python wrap_owui_models.py")),
                    CreateNoWindow = true, UseShellExecute = false,
                    RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
                };
                var stdout = new StringBuilder();
                var stderr = new StringBuilder();
                using (var p = new Process { StartInfo = psi })
                {
                    p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (stdout) stdout.AppendLine(e.Data); };
                    p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (stderr) stderr.AppendLine(e.Data); };
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    p.StandardInput.WriteLine(apiKey);
                    p.StandardInput.Close();
                    p.WaitForExit();
                    exitCode = p.ExitCode;
                    lock (stdout) output = stdout.ToString();
                    lock (stderr) error = stderr.ToString();
                }
            }
            catch (Exception ex) { error = ex.Message; }
            finally
            {
                if (!string.IsNullOrEmpty(apiKey))
                {
                    output = output.Replace(apiKey, "[redacted]");
                    error = error.Replace(apiKey, "[redacted]");
                    apiKey = null;
                }
            }

            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    lblMcp.Enabled = true;
                    GUILog(exitCode == 0 ? "Model wrapping completed" : "Model wrapping failed");
                    string result = (output + (String.IsNullOrWhiteSpace(error) ? "" : "\r\n" + error)).Trim();
                    if (result.Length > 5000) result = result.Substring(0, 5000);
                    MessageBox.Show(this, result.Length == 0 ? "The wrapping helper returned no details." : result,
                        exitCode == 0 ? "Model wrapping complete" : "Model wrapping failed",
                        MessageBoxButtons.OK, exitCode == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                });
            }
            catch { }
        });
    }

    void HandleMcpLabelClick()
    {
        if (!TestPort(8787))
        {
            MessageBox.Show(this, "MCP is off. Start MCP, then click its label here to wrap the models.",
                "MCP is off", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var answer = MessageBox.Show(this,
            "Wrap all Open WebUI models with MCP and Prefill Injection?",
            "Confirm model wrapping", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer == DialogResult.Yes) WrapAllModels();
    }

    Process RunWSL(params string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo();
            psi.FileName = "wsl.exe";
            psi.Arguments = WslOptions(args);
            psi.CreateNoWindow = true; psi.UseShellExecute = false;
            return Process.Start(psi);
        }
        catch { return null; }
    }

    Process RunWSLWithUser(string user, string command)
    {
        try
        {
            string distro = string.IsNullOrWhiteSpace(settings.WslDistro) ? "" : "-d " + QuoteArg(settings.WslDistro) + " ";
            return RunNative("wsl.exe", distro + "-u " + QuoteArg(user) + " --exec bash -lc " + QuoteArg(command));
        }
        catch { return null; }
    }

    string WslOptions(params string[] args)
    {
        string distro = string.IsNullOrWhiteSpace(settings.WslDistro) ? "" : "-d " + QuoteArg(settings.WslDistro) + " ";
        return distro + "--exec " + string.Join(" ", Array.ConvertAll(args, QuoteArg));
    }

    static string QuoteArg(string arg)
    {
        if (!string.IsNullOrEmpty(arg) && arg.IndexOfAny(new[] { ' ', '\t', '\r', '\n', '"' }) < 0)
            return arg;
        var escaped = new StringBuilder("\"");
        int slashes = 0;
        foreach (char ch in arg ?? "")
        {
            if (ch == '\\') { slashes++; continue; }
            escaped.Append('\\', ch == '"' ? slashes * 2 + 1 : slashes);
            escaped.Append(ch);
            slashes = 0;
        }
        return escaped.Append('\\', slashes * 2).Append('"').ToString();
    }

    static string ShellPath(string path) { return "'" + path.Replace("'", "'\"'\"'") + "'"; }

    string InStack(string command) { return "cd -- " + ShellPath(settings.StackWslPath) + " && " + command; }

    Process RunNative(string exe, string args)
    {
        try
        {
            var psi = new ProcessStartInfo();
            psi.FileName = exe; psi.Arguments = args;
            psi.CreateNoWindow = true; psi.UseShellExecute = false;
            return Process.Start(psi);
        }
        catch { return null; }
    }

    bool IsAlive(Process p) { try { return p != null && !p.HasExited; } catch { return false; } }

    bool EnsureGitHubShareMounted()
    {
        if (string.IsNullOrWhiteSpace(settings.McpWindowsShare)) return true;
        string mount = ShellPath(settings.McpWslMountPoint);
        var p = RunWSLWithUser("root", "mkdir -p -- " + mount +
            " && (mountpoint -q -- " + mount + " || mount -t drvfs " +
            ShellPath(settings.McpWindowsShare) + " " + mount + ")");
        if (p == null) return false;
        try { return p.WaitForExit(15000) && p.ExitCode == 0; }
        catch { return false; }
    }

    void DoStart(string svc)
    {
        if (svc == "swap")
        {
            GUILog("llama-swap starting");
            statusSwap.Text = "Starting"; statusSwap.ForeColor = ORANGE;
            btnSwap.Text = "..."; btnSwap.Enabled = false;
            swapProc = RunWSL("bash", "-c", InStack(
                "./llama-swap --config llama-swap-config.yaml --listen 127.0.0.1:8080" +
                " >> " + SWAP_LOG_WSL + " 2>&1"));
        }
        else if (svc == "web")
        {
            GUILog("Open WebUI starting");
            statusWeb.Text = "Starting"; statusWeb.ForeColor = ORANGE;
            btnWeb.Text = "..."; btnWeb.Enabled = false;
            // Match only the service executable. Using -f can match the launcher command itself.
            var c1 = RunWSL("pkill", "-x", "open-webui");
            if (c1 != null) try { c1.WaitForExit(2000); } catch {}
            var c2 = RunWSL("fuser", "-k", "3000/tcp");
            if (c2 != null) try { c2.WaitForExit(2000); } catch {}
            Thread.Sleep(500);
            webProc = RunWSL("bash", "-c", InStack(
                "OPENAI_API_BASE_URL=http://localhost:8080/v1 OPENAI_API_KEY=none" +
                " ./owui-venv/bin/open-webui serve --host 127.0.0.1 --port 3000" +
                " >> " + WEB_LOG_WSL + " 2>&1"));
        }
        else if (svc == "comfy")
        {
            GUILog("ComfyUI starting");
            statusComfy.Text = "Starting"; statusComfy.ForeColor = ORANGE;
            btnComfy.Text = "..."; btnComfy.Enabled = false;
            string python = Path.Combine(settings.ComfyUiWindowsPath, @"venv\Scripts\python.exe");
            string main = Path.Combine(settings.ComfyUiWindowsPath, "main.py");
            comfyProc = RunNative("cmd.exe", "/d /c \"\"" + python + "\" \"" + main +
                "\" --listen 127.0.0.1 --port 8188 >> \"" + COMFY_LOG_WIN + "\" 2>&1\"");
        }
        else if (svc == "mcp")
        {
            GUILog("MCP starting");
            statusMcp.Text = "Starting"; statusMcp.ForeColor = ORANGE;
            btnMcp.Text = "..."; btnMcp.Enabled = false;
            if (!EnsureGitHubShareMounted())
            {
                GUILog("MCP could not mount its configured Windows share");
                statusMcp.Text = "Mount failed"; statusMcp.ForeColor = RED;
                btnMcp.Text = "Start"; btnMcp.Enabled = true;
                return;
            }
            mcpConfigProc = RunWSL("bash", "-lc",
                InStack("./owui-venv/bin/uvicorn mcp_configurator:app --host 127.0.0.1 --port 8790 >> /tmp/mcp-configurator.log 2>&1"));
            if (!WaitForPort(8790, 12000))
            {
                GUILog("MCP configurator failed to start; see /tmp/mcp-configurator.log");
                statusMcp.Text = "Configurator failed"; statusMcp.ForeColor = RED;
                btnMcp.Text = "Start"; btnMcp.Enabled = true;
                return;
            }
            mcpProc = RunWSL("bash", "-lc",
                InStack("./owui-venv/bin/mcpo --host 127.0.0.1 --port 8787 --config mcp-readonly.json --hot-reload >> " + MCP_LOG_WSL + " 2>&1"));
        }
    }

    void DoStop(string svc)
    {
        if (svc == "swap") CancelLaunch();
        if (svc == "swap")
        {
            GUILog("llama-swap stopping");
            if (IsAlive(swapProc)) { try { swapProc.Kill(); } catch {} }
            swapProc = null;
            RunWSL("pkill", "-x", "llama-swap");
            RunWSL("pkill", "-x", "llama-server");
        }
        else if (svc == "web")
        {
            GUILog("Open WebUI stopping");
            if (IsAlive(webProc)) { try { webProc.Kill(); } catch {} }
            webProc = null;
            RunWSL("pkill", "-x", "open-webui");
            RunWSL("bash", "-c", "fuser -k 3000/tcp 2>/dev/null");
        }
        else if (svc == "comfy")
        {
            GUILog("ComfyUI stopping");
            if (IsAlive(comfyProc))
            {
                try
                {
                    var psi = new ProcessStartInfo { FileName = "taskkill",
                        Arguments = "/F /T /PID " + comfyProc.Id,
                        CreateNoWindow = true, UseShellExecute = false };
                    Process.Start(psi);
                }
                catch {}
            }
            comfyProc = null;
            try
            {
                var psi = new ProcessStartInfo { FileName = "wmic",
                    Arguments = "process where \"commandline like '%ComfyUI%main.py%'\" call terminate",
                    CreateNoWindow = true, UseShellExecute = false };
                Process.Start(psi);
            }
            catch {}
        }
        else if (svc == "mcp")
        {
            GUILog("MCP stopping");
            if (IsAlive(mcpProc)) { try { mcpProc.Kill(); } catch {} }
            mcpProc = null;
            RunWSL("pkill", "-x", "mcpo");
            if (IsAlive(mcpConfigProc)) { try { mcpConfigProc.Kill(); } catch {} }
            mcpConfigProc = null;
            RunWSL("bash", "-lc", "fuser -k 8790/tcp 2>/dev/null || true");
        }
    }

    void SpinTick()
    {
        if (reloadingSwap)  { btnReloadSwap.Angle  = (btnReloadSwap.Angle  - 9f + 360f) % 360f; btnReloadSwap.Invalidate(); }
        else if (btnReloadSwap.Angle  != 0f) { btnReloadSwap.Angle  = 0f; btnReloadSwap.Invalidate(); }
        if (reloadingWeb)   { btnReloadWeb.Angle   = (btnReloadWeb.Angle   - 9f + 360f) % 360f; btnReloadWeb.Invalidate(); }
        else if (btnReloadWeb.Angle   != 0f) { btnReloadWeb.Angle   = 0f; btnReloadWeb.Invalidate(); }
        if (reloadingComfy) { btnReloadComfy.Angle = (btnReloadComfy.Angle - 9f + 360f) % 360f; btnReloadComfy.Invalidate(); }
        else if (btnReloadComfy.Angle != 0f) { btnReloadComfy.Angle = 0f; btnReloadComfy.Invalidate(); }
    }

    static bool TestLlamaSwap(int port)
    {
        try
        {
            var request = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(
                "http://127.0.0.1:" + port + "/running");
            request.Proxy = null;
            request.AllowAutoRedirect = false;
            request.Timeout = 1200;
            request.ReadWriteTimeout = 1200;
            request.Accept = "application/json";
            using (var response = (System.Net.HttpWebResponse)request.GetResponse())
            {
                if (response.StatusCode != System.Net.HttpStatusCode.OK ||
                    string.IsNullOrEmpty(response.ContentType) ||
                    !response.ContentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase))
                    return false;
                using (var reader = new StreamReader(response.GetResponseStream()))
                {
                    var serializer = new JavaScriptSerializer();
                    var data = serializer.DeserializeObject(reader.ReadToEnd()) as Dictionary<string, object>;
                    object running;
                    return data != null && data.TryGetValue("running", out running) && running is object[];
                }
            }
        }
        catch (System.Net.WebException) { return false; }
        catch (IOException) { return false; }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
    }

    bool TestPort(int port)
    {
        try {
            using (var c = new TcpClient(AddressFamily.InterNetwork)) {
                var ar = c.BeginConnect("127.0.0.1", port, null, null);
                if (ar.AsyncWaitHandle.WaitOne(400) && c.Connected) return true;
            }
        } catch { }
        try {
            using (var c = new TcpClient(AddressFamily.InterNetworkV6)) {
                var ar = c.BeginConnect("::1", port, null, null);
                if (ar.AsyncWaitHandle.WaitOne(400) && c.Connected) return true;
            }
        } catch { }
        return false;
    }

    bool WaitForPort(int port, int timeoutMs)
    {
        var until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < until)
        {
            if (TestPort(port)) return true;
            Thread.Sleep(250);
        }
        return TestPort(port);
    }

    void CheckServicesAsync()
    {
        if (checkingPorts || IsDisposed) return;
        checkingPorts = true;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            bool s = TestLlamaSwap(8080), w = TestPort(3000), c = TestPort(8188), m = TestPort(8787);
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (!IsDisposed) UpdateUI(s, w, c, m);
                    checkingPorts = false;
                });
            }
            catch { checkingPorts = false; }
        });
    }

    void UpdateUI(bool s, bool w, bool c, bool m)
    {
        int count = (s?1:0)+(w?1:0)+(c?1:0)+(m?1:0);
        summary.Text = count + " of 4 running";
        summary.ForeColor = count > 0 ? GREEN : MUTED;
        UpdateSvc(s, swapProc, statusSwap, btnSwap, btnOpenSwap, ref reloadingSwap, "llama-swap");
        UpdateSvc(w, webProc, statusWeb, btnWeb, btnOpenWeb, ref reloadingWeb, "Open WebUI");
        UpdateSvc(c, comfyProc, statusComfy, btnComfy, btnOpenComfy, ref reloadingComfy, "ComfyUI");
        UpdateSvc(m, mcpProc, statusMcp, btnMcp, btnOpenMcp, ref reloadingMcp, "MCP");
        if (tray != null)
        {
            tray.Text = "Local AI | swap " + (s ? "on" : "off") + " web " + (w ? "on" : "off") +
                " comfy " + (c ? "on" : "off") + " MCP " + (m ? "on" : "off");
            bool crashed = IsErrorStatus(statusSwap) || IsErrorStatus(statusWeb) ||
                IsErrorStatus(statusComfy) || IsErrorStatus(statusMcp);
            bool starting = IsStartingStatus(statusSwap) || IsStartingStatus(statusWeb) ||
                IsStartingStatus(statusComfy) || IsStartingStatus(statusMcp);
            RefreshTrayIcon(crashed ? RED : starting ? YELLOW : GREEN);
        }
    }

    bool IsErrorStatus(Label label)
    {
        return label.Text == "Crashed" || label.Text.IndexOf("failed", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    bool IsStartingStatus(Label label)
    {
        return label.Text == "Starting" || label.Text == "Restarting";
    }

    void UpdateSvc(bool portUp, Process proc, Label statusLbl, Button btn, Button btnOpen, ref bool reloading, string name)
    {
        string prev = statusLbl.Text;
        if (portUp)
        {
            reloading = false;
            statusLbl.Text = "Running"; statusLbl.ForeColor = GREEN;
            btn.Text = "Stop"; btn.Enabled = true; btnOpen.Enabled = true;
        }
        else if (reloading)
        {
            statusLbl.Text = "Restarting"; statusLbl.ForeColor = ORANGE;
            btn.Text = "Stop"; btn.Enabled = true; btnOpen.Enabled = false;
        }
        else if (IsAlive(proc))
        {
            statusLbl.Text = "Starting"; statusLbl.ForeColor = ORANGE;
            btn.Text = "..."; btn.Enabled = false; btnOpen.Enabled = false;
        }
        else
        {
            statusLbl.Text = (proc != null) ? "Crashed" : "Off"; statusLbl.ForeColor = proc != null ? RED : MUTED;
            btn.Text = "Start"; btn.Enabled = true; btnOpen.Enabled = false;
        }
        btn.BackColor = btn.Text == "Start" ? Color.FromArgb(27,65,64) : BTNBG;
        btn.ForeColor = btn.Text == "Start" ? GREEN : FG;
        if (statusLbl.Text != prev) GUILog(name + ": " + prev + " -> " + statusLbl.Text);
    }

    void ShowFront()
    {
        Show(); ShowInTaskbar = true; WindowState = FormWindowState.Normal;
        TopMost = true; Activate(); BringToFront(); TopMost = false;
    }

    static string FindInstalledCli(string name)
    {
        var locations = new List<string>();
        locations.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "bin"));
        locations.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm"));
        locations.AddRange((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'));
        foreach (string entry in locations)
        {
            string folder = Environment.ExpandEnvironmentVariables(entry.Trim().Trim('"'));
            if (string.IsNullOrWhiteSpace(folder) || !Path.IsPathRooted(folder)) continue;
            foreach (string extension in new[] { ".exe", ".cmd", ".bat" })
            {
                string path = Path.Combine(folder, name + extension);
                if (File.Exists(path)) return path;
            }
        }
        return null;
    }

    readonly Dictionary<string, string> agentHosts = new Dictionary<string, string>();

    static string AgentSettingsPath
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LocalAI", "coding-agents.json"); }
    }

    string AgentHost(string command)
    {
        string host;
        if (agentHosts.TryGetValue(command, out host) && (host == "PowerShell" || host == "WSL"))
            return host;
        return (command == "opencode" || command == "hermes") ? "WSL" : "PowerShell";
    }

    void AddAgentLaunchItem(ContextMenuStrip menu, string label, string command)
    {
        var item = menu.Items.Add(label, null, (s, e) => LaunchCodingAgent(label, command));
        menu.Opening += (s, e) => item.Text = label + " (" + (AgentHost(command) == "WSL" ? "WSL" : "PS") + ")";
    }

    static string BrowserModePath
    {
        get { return Path.Combine(Path.GetDirectoryName(AgentSettingsPath),"browser-mode.txt"); }
    }

    ToolStripMenuItem BrowserSettings()
    {
        var menu = new ToolStripMenuItem("Headless browser");
        foreach (var name in new[]{"Isolated","Persistent"})
        {
            string mode = name;
            var item = new ToolStripMenuItem(mode);
            item.Click += (s,e) => {
                if (mode == "Persistent" && MessageBox.Show(this,
                    "Each app keeps its own cookies and site data across sessions. Anyone with access to that app's browser tools can use its saved logins. Switching back to Isolated keeps the saved profiles on disk.\n\nEnable persistent browsing?",
                    "Headless browser",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(BrowserModePath));
                    var temp = BrowserModePath + "." + Guid.NewGuid().ToString("N");
                    File.WriteAllText(temp,mode);
                    if (File.Exists(BrowserModePath)) File.Replace(temp,BrowserModePath,null);
                    else File.Move(temp,BrowserModePath);
                    GUILog("Headless browser mode: " + mode);
                }
                catch (Exception ex) { MessageBox.Show(this,ex.Message,"Browser settings"); }
            };
            menu.DropDownItems.Add(item);
        }
        menu.DropDownOpening += (s,e) => {
            string selected = "Isolated";
            try { if (File.Exists(BrowserModePath) && File.ReadAllText(BrowserModePath).Trim()=="Persistent") selected="Persistent"; }
            catch (IOException) { selected=""; }
            catch (UnauthorizedAccessException) { selected=""; }
            foreach (ToolStripMenuItem item in menu.DropDownItems) item.Checked = item.Text == selected;
        };
        return menu;
    }



    void ConfigureSettingsMenu()
    {
        try
        {
            if (File.Exists(AgentSettingsPath))
            {
                var saved = new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(
                    File.ReadAllText(AgentSettingsPath));
                if (saved != null)
                    foreach (var choice in saved) agentHosts[choice.Key] = choice.Value;
            }
        }
        catch (Exception ex) { GUILog("Could not load coding agent settings: " + ex.Message); }

        var menu = NewMenu();
        var agents = new ToolStripMenuItem("Coding agents");
        AddAgentHostMenu(agents, "OpenCode", "opencode");
        AddAgentHostMenu(agents, "Hermes", "hermes");
        AddAgentHostMenu(agents, "Codex", "codex");
        AddAgentHostMenu(agents, "Claude Code", "claude");
        var logs = new ToolStripMenuItem("Open logs");
        logs.DropDownItems.Add("Manager", null, (s, e) => ShowGuiLog());
        logs.DropDownItems.Add("llama-swap", null, (s, e) => OpenWslLog(SWAP_LOG_WSL, SWAP_LOG_WIN));
        logs.DropDownItems.Add("Open WebUI", null, (s, e) => OpenWslLog(WEB_LOG_WSL, WEB_LOG_WIN));
        logs.DropDownItems.Add("ComfyUI", null, (s, e) => OpenWinLog(COMFY_LOG_WIN));
        logs.DropDownItems.Add("MCP", null, (s, e) => OpenWslLog(MCP_LOG_WSL, MCP_LOG_WIN));
        logs.DropDownItems.Add("MCP configurator", null, (s, e) => OpenWslLog(
            "/tmp/mcp-configurator.log", Path.Combine(Path.GetTempPath(), "mcp-configurator.log")));
        menu.Items.Add(agents);
        menu.Items.Add(logs);
        menu.Items.Add(BrowserSettings());
        menu.Items.Add("Agent startup…", null, (s,e) => ShowStartup());
        try { startup = StartupConfig.Load(StartupPath); }
        catch (Exception) { GUILog("Could not load agent-startup.json. Automatic startup disabled."); }
        btnSettings.ContextMenuStrip = menu;
        btnSettings.Click += (s, e) => menu.Show(btnSettings, new Point(0, btnSettings.Height));
    }

    void AddAgentHostMenu(ToolStripMenuItem parent, string label, string command)
    {
        var agent = new ToolStripMenuItem(label);
        foreach (string host in new[] { "PowerShell", "WSL" })
        {
            string selectedHost = host;
            var choice = new ToolStripMenuItem(selectedHost);
            choice.Click += (s, e) =>
            {
                var next = new Dictionary<string, string>(agentHosts);
                next[command] = selectedHost;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(AgentSettingsPath));
                    File.WriteAllText(AgentSettingsPath, new JavaScriptSerializer().Serialize(next));
                    agentHosts[command] = selectedHost;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Could not save agent settings",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            agent.DropDownItems.Add(choice);
        }
        agent.DropDownOpening += (s, e) =>
        {
            foreach (ToolStripMenuItem choice in agent.DropDownItems)
                choice.Checked = choice.Text == AgentHost(command);
        };
        parent.DropDownItems.Add(agent);
    }

    static ProcessStartInfo PowerShellCliStartInfo(string executable, string project, bool codex)
    {
        string script = "& '" + executable.Replace("'", "''") + "'" + (codex ? " --no-daemon" : "");
        string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        var info = new ProcessStartInfo {
            FileName = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
            Arguments = "-NoLogo -NoExit -EncodedCommand " + encoded,
            WorkingDirectory = project,
            UseShellExecute = false
        };
        if (codex && string.Equals(info.EnvironmentVariables["TERM"], "dumb", StringComparison.OrdinalIgnoreCase))
            info.EnvironmentVariables.Remove("TERM");
        return info;
    }

    ProcessStartInfo WslCliStartInfo(string command, string project)
    {
        string executable = command == "opencode" ? settings.OpenCodeWslExecutable
            : command == "hermes" ? settings.HermesWslExecutable : command;
        string distro = string.IsNullOrWhiteSpace(settings.WslDistro) ? "" : "-d " + QuoteArg(settings.WslDistro) + " ";
        const string shell = "export PATH=\"$HOME/.local/bin:$HOME/.opencode/bin:$PATH\"; exec \"$1\"";
        return new ProcessStartInfo {
            FileName = "wsl.exe",
            Arguments = distro + "--cd " + QuoteArg(project) + " --exec bash -lc " +
                QuoteArg(shell) + " ai-control " + QuoteArg(executable),
            UseShellExecute = true
        };
    }

    static readonly string[] Commands = { "opencode", "hermes", "codex", "claude" };
    static readonly string[] AgentNames = { "OpenCode", "Hermes", "Codex", "Claude Code" };
    static readonly string[] Backends = { "llama-swap", "Ollama", "Custom" };
    public class StartupChoice
    {
        public bool Enabled { get; set; }
        public string Backend { get; set; }
        public StartupChoice() { Backend = "llama-swap"; }
    }
    public class StartupConfig
    {
        public Dictionary<string,StartupChoice> Agents { get; set; }
        public string Executable { get; set; }
        public string Arguments { get; set; }
        public string HealthUrl { get; set; }
        public StartupConfig()
        {
            Agents = new Dictionary<string,StartupChoice>();
            foreach (var command in Commands) Agents[command] = new StartupChoice();
            HealthUrl = "http://127.0.0.1:8000/health";
        }
        public static StartupConfig Load(string path)
        {
            if (!File.Exists(path)) return new StartupConfig();
            var data = new JavaScriptSerializer().Deserialize<StartupConfig>(File.ReadAllText(path));
            if (data == null || data.Agents == null) throw new InvalidDataException();
            foreach (string command in Commands)
            {
                StartupChoice choice;
                if (!data.Agents.TryGetValue(command,out choice) || choice == null ||
                    Array.IndexOf(Backends,choice.Backend) < 0) data.Agents[command] = new StartupChoice();
            }
            return data;
        }
        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temp,new JavaScriptSerializer().Serialize(this));
            if (File.Exists(path)) File.Replace(temp,path,null);
            else File.Move(temp,path);
        }
        public Uri CustomUri()
        {
            Uri url;
            if (!Uri.TryCreate(HealthUrl,UriKind.Absolute,out url) || url.Scheme != "http" ||
                !(url.Host == "127.0.0.1" || url.Host == "localhost") || url.Port < 1 ||
                url.UserInfo != "" || url.Query != "" || url.Fragment != "")
                throw new InvalidDataException("Use a local HTTP address such as http://127.0.0.1:8000/health.");
            return url;
        }
        public void CheckCustom()
        {
            CustomUri();
            if (String.IsNullOrWhiteSpace(Executable) || !System.Text.RegularExpressions.Regex.IsMatch(
                Executable,@"^[a-zA-Z]:\\.+\.exe$",System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                || !File.Exists(Executable))
                throw new InvalidDataException("Choose a local .exe for the custom backend.");
        }
    }

    static string StartupPath { get { return Path.Combine(Path.GetDirectoryName(AgentSettingsPath),"agent-startup.json"); } }
    StartupConfig startup = new StartupConfig();
    void ShowStartup()
    {
        using (var dialog = new StartupDialog(startup))
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try { dialog.Value.Save(StartupPath); startup = dialog.Value; GUILog("Agent startup preferences saved"); }
            catch (Exception) { MessageBox.Show(this,"Could not save startup settings to " + StartupPath); }
        }
    }

    class StartupDialog : Form
    {
        public StartupConfig Value { get; private set; }
        readonly CheckBox all;
        readonly ComboBox common;
        readonly CheckBox[] enabled = new CheckBox[Commands.Length];
        readonly ComboBox[] backend = new ComboBox[Commands.Length];
        readonly Panel rows, footer;
        readonly Button expand;
        bool syncing;
        class BackendBox : ComboBox
        {
            public BackendBox()
            {
                DrawMode = DrawMode.OwnerDrawFixed;
                ItemHeight = 23;
            }
            protected override void OnDrawItem(DrawItemEventArgs e)
            {
                bool highlight = (e.State & DrawItemState.Selected) != 0;
                using (var fill = new SolidBrush(highlight ? BLUE : BTNBG)) e.Graphics.FillRectangle(fill,e.Bounds);
                var r = e.Bounds;
                r.X += 6;
                if (e.Index >= 0) TextRenderer.DrawText(e.Graphics,Items[e.Index].ToString(),Font,r,FG,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
        ComboBox BackendList(int x,int y)
        {
            var box = new BackendBox { Location = new Point(x,y), Width = 162, FlatStyle = FlatStyle.Flat,
                BackColor = BTNBG, ForeColor = FG, DropDownStyle = ComboBoxStyle.DropDownList };
            box.Items.AddRange(Backends);
            return box;
        }
        class AgentCheck : CheckBox
        {
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                // The buffer can contain pixels from a previously painted control.
                g.Clear(Parent == null ? BackColor : Parent.BackColor);
                int size = Math.Max(14,Font.Height-2);
                int top = (Height-size)/2;
                using (var path = SurfaceButton.Round(new Rectangle(1,top,size,size),6))
                using (var fill = new SolidBrush(Checked ? BLUE : BTNBG))
                using (var border = new Pen(Checked ? BLUE : MUTED))
                using (var mark = new Pen(Color.White,2f))
                {
                    g.FillPath(fill,path);
                    g.DrawPath(border,path);
                    int mid = Height/2;
                    if (CheckState == CheckState.Indeterminate) g.DrawLine(mark,4,mid,size-2,mid);
                    else if (Checked) g.DrawLines(mark,new[]{new Point(4,mid),new Point(size/2,mid+3),new Point(size-2,mid-3)});
                }
                TextRenderer.DrawText(g,Text,Font,new Rectangle(size+10,0,Width-size-10,Height),
                    FG,TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,ClientRectangle,FG,BackColor);
            }
        }
        CheckBox Toggle(string text,int x,int y)
        {
            return new AgentCheck { Text = text, Location = new Point(x,y), Size = new Size(180,23),
                ForeColor = FG, Cursor = Cursors.Hand, FlatStyle = FlatStyle.Standard };
        }
        public StartupDialog(StartupConfig source)
        {
            Value = new StartupConfig { Executable = source.Executable, Arguments = source.Arguments, HealthUrl = source.HealthUrl };
            Text = "Coding agent startup";
            BackColor = BG; ForeColor = FG; Font = new Font("Segoe UI",9.5f);
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96,96);
            SuspendLayout();
            ClientSize = new Size(456,414);
            Controls.Add(MakeLabel("Start a backend on launch",new Font("Segoe UI Semibold",13),FG,16,13));
            Controls.Add(MakeLabel("Agents keep their own provider and model settings.",Font,MUTED,17,45));
            all = Toggle("All coding agents",20,83);
            all.AutoCheck = false;
            all.Click += (s,e) => {
                bool next = all.CheckState != CheckState.Checked;
                foreach (var item in enabled) item.Checked = next;
            };
            common = BackendList(222,80);
            common.AccessibleName = "Set backend for all agents";
            common.Items.Add("Mixed");
            common.DropDown += (s,e) => { if (common.SelectedIndex < Backends.Length && common.Items.Count > Backends.Length)
                common.Items.RemoveAt(Backends.Length); };
            common.SelectedIndexChanged += (s,e) => {
                if (syncing) return;
                int index = common.SelectedIndex;
                if (index >= 0 && index < Backends.Length)
                    foreach (var box in backend) box.SelectedIndex = index;
                RefreshMaster();
            };
            expand = MakeBtn("\uE70E",new Font("Segoe MDL2 Assets",10),38,30,399,77,BTNBG);
            expand.AccessibleName = "Show or hide individual agents";
            rows = new Panel { Location = new Point(18,119), Size = new Size(420,172), BackColor = PANEL };
            for (int i=0; i<Commands.Length; i++)
            {
                var choice = source.Agents[Commands[i]];
                enabled[i] = Toggle(AgentNames[i],16,12+i*42);
                enabled[i].Checked = choice.Enabled;
                backend[i] = BackendList(204,9+i*42);
                backend[i].AccessibleName = AgentNames[i] + " backend";
                backend[i].SelectedItem = choice.Backend;
                enabled[i].CheckedChanged += (s,e) => RefreshMaster();
                backend[i].SelectedIndexChanged += (s,e) => RefreshMaster();
                rows.Controls.AddRange(new Control[]{enabled[i],backend[i]});
            }
            footer = new Panel { Location = new Point(18,302), Size = new Size(420,106) };
            var custom = MakeBtn("Configure custom…",Font,156,34,0,50,BTNBG);
            custom.Click += (s,e) => EditCustom();
            var save = MakeBtn("Save",Font,86,34,334,50,BLUE);
            var cancel = MakeBtn("Cancel",Font,86,34,240,50,BTNBG);
            cancel.DialogResult = DialogResult.Cancel;
            save.Click += (s,e) => {
                for (int i=0; i<Commands.Length; i++)
                {
                    string name = (string)backend[i].SelectedItem;
                    if (enabled[i].Checked && name == "Custom")
                    {
                        try { Value.CheckCustom(); }
                        catch (Exception ex) { MessageBox.Show(this,ex.Message,"Custom backend"); EditCustom(); return; }
                    }
                    Value.Agents[Commands[i]] = new StartupChoice { Enabled = enabled[i].Checked, Backend = name };
                }
                DialogResult = DialogResult.OK;
            };
            footer.Controls.AddRange(new Control[]{custom,save,cancel,
                MakeLabel("Unchecked agents leave servers alone. Stop All only controls",new Font("Segoe UI",9),MUTED,0,0),
                MakeLabel("the four services listed on the dashboard.",new Font("Segoe UI",9),MUTED,0,18)});
            Controls.AddRange(new Control[]{all,common,expand,rows,footer});
            expand.Click += (s,e) => {
                bool show = !rows.Visible;
                int change = show ? rows.Height : -rows.Height;
                rows.Visible = show;
                footer.Top += change; Height += change;
                expand.Text = show ? "\uE70E" : "\uE70D";
            };
            AcceptButton = save; CancelButton = cancel;
            RefreshMaster();
            ResumeLayout(true);
        }
        void RefreshMaster()
        {
            syncing = true;
            int count = 0, same = backend[0].SelectedIndex;
            for (int i=0; i<enabled.Length; i++)
            {
                if (enabled[i].Checked) count++;
                if (backend[i].SelectedIndex != same) same = Backends.Length;
            }
            all.CheckState = count==0 ? CheckState.Unchecked : count==enabled.Length ? CheckState.Checked : CheckState.Indeterminate;
            if (same == Backends.Length && common.Items.Count == Backends.Length) common.Items.Add("Mixed");
            common.SelectedIndex = same;
            syncing = false;
        }
        void EditCustom()
        {
            using (var dlg = new Form { Text = "Custom backend", StartPosition = FormStartPosition.CenterParent,
                Font = Font, BackColor = BG, ForeColor = FG, MaximizeBox = false, MinimizeBox = false,
                FormBorderStyle = FormBorderStyle.FixedDialog, ClientSize = new Size(510,336) })
            {
                var fields = new TextBox[3];
                var names = new[]{"Windows executable","Arguments (saved as plain text, leave out credentials)","Local health URL (HTTP 2xx when ready)"};
                for (int i=0;i<3;i++)
                {
                    dlg.Controls.Add(MakeLabel(names[i],Font,FG,16,14+i*66));
                    fields[i] = new TextBox { Location = new Point(18,39+i*66), Width = i==0 ? 378 : 474,
                        BackColor = BTNBG, ForeColor = FG, BorderStyle = BorderStyle.FixedSingle };
                    dlg.Controls.Add(fields[i]);
                }
                fields[0].Text = Value.Executable;
                fields[1].Text = Value.Arguments;
                fields[2].Text = Value.HealthUrl;
                var browse = MakeBtn("Browse…",Font,88,32,405,34,BTNBG);
                browse.Click += (s,e) => {
                    using (var file = new OpenFileDialog { Filter = "Programs (*.exe)|*.exe" })
                        if (file.ShowDialog(dlg)==DialogResult.OK) fields[0].Text=file.FileName;
                };
                var apply = MakeBtn("Apply",Font,90,34,402,284,BLUE);
                var cancel = MakeBtn("Cancel",Font,90,34,304,284,BTNBG);
                apply.Click += (s,e) => {
                    var next = new StartupConfig { Executable=fields[0].Text.Trim(), Arguments=fields[1].Text, HealthUrl=fields[2].Text.Trim() };
                    try { next.CheckCustom(); }
                    catch (Exception ex) { MessageBox.Show(dlg,ex.Message,"Custom backend"); return; }
                    Value = next;
                    dlg.DialogResult = DialogResult.OK;
                };
                cancel.DialogResult = DialogResult.Cancel;
                dlg.AcceptButton = apply; dlg.CancelButton = cancel;
                dlg.Controls.AddRange(new Control[]{browse,apply,cancel,
                    MakeLabel("For WSL, choose wsl.exe and pass the executable in Arguments.",Font,MUTED,16,214),
                    MakeLabel("Example   -d Ubuntu --exec /usr/local/bin/server",Font,MUTED,16,238)});
                dlg.ShowDialog(this);
            }
        }
    }

    CancellationTokenSource pendingLaunch;
    readonly Dictionary<string,Process> externalStarts = new Dictionary<string,Process>();
    void CancelLaunch()
    {
        if (pendingLaunch != null) pendingLaunch.Cancel();
    }

    static bool Ready(string backend, Uri url)
    {
        if (backend == "llama-swap") return TestLlamaSwap(url.Port);
        try
        {
            var request = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
            request.Proxy = null;
            request.AllowAutoRedirect = false;
            request.Timeout = request.ReadWriteTimeout = 1000;
            using (var response = (System.Net.HttpWebResponse)request.GetResponse())
            {
                if ((int)response.StatusCode < 200 || (int)response.StatusCode >= 300) return false;
                if (backend == "Custom") return true;
                using (var reader = new StreamReader(response.GetResponseStream()))
                {
                    var buffer = new char[4096];
                    int n = reader.ReadBlock(buffer,0,buffer.Length);
                    var data = new JavaScriptSerializer().DeserializeObject(new string(buffer,0,n)) as Dictionary<string,object>;
                    object version;
                    return data != null && data.TryGetValue("version",out version) && !String.IsNullOrWhiteSpace(version as string);
                }
            }
        }
        catch (Exception) { return false; }
    }

    static string OllamaExe()
    {
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs","Ollama","ollama.exe");
        if (File.Exists(path)) return path;
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
        {
            if (String.IsNullOrWhiteSpace(dir) || !Path.IsPathRooted(dir)) continue;
            string file = Path.Combine(dir,"ollama.exe");
            if (File.Exists(file)) return file;
        }
        throw new FileNotFoundException("Install Ollama for Windows or set up a custom backend.");
    }

    Process StartBackend(string backend, Uri url, StartupConfig config)
    {
        if (backend == "llama-swap")
        {
            if (!IsAlive(swapProc)) DoStart("swap");
            if (swapProc == null) throw new InvalidOperationException("Could not start llama-swap in WSL.");
            return swapProc;
        }
        Process proc;
        if (externalStarts.TryGetValue(url.AbsoluteUri,out proc) && IsAlive(proc)) return proc;
        bool custom = backend == "Custom";
        if (custom) config.CheckCustom();
        string exe = custom ? config.Executable : OllamaExe();
        var info = new ProcessStartInfo(exe, custom ? config.Arguments ?? "" : "serve") {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(exe)
        };
        if (!custom) info.EnvironmentVariables["OLLAMA_HOST"] = "127.0.0.1:" + url.Port;
        proc = Process.Start(info);
        if (proc == null) throw new InvalidOperationException("Could not start the backend.");
        externalStarts[url.AbsoluteUri] = proc;
        return proc;
    }

    async Task<bool> PrepareAgent(string command)
    {
        if (pendingLaunch != null) return false;
        var config = startup;
        var choice = config.Agents[command];
        if (!choice.Enabled) return true;
        string backend = choice.Backend;
        pendingLaunch = new CancellationTokenSource();
        var token = pendingLaunch.Token;
        btnLaunchOpenCode.Enabled = false;
        startupShortcut.Text = "Cancel";
        agentStatus.Text = "Waiting for " + backend;
        try
        {
            var url = backend == "Custom" ? config.CustomUri() : new Uri(backend == "Ollama"
                ? "http://127.0.0.1:11434/api/version" : "http://127.0.0.1:8080/running");
            bool ready = await Task.Run(() => Ready(backend,url));
            if (token.IsCancellationRequested || IsDisposed) return false;
            if (ready) return true;
            bool occupied = await Task.Run(() => TestPort(url.Port));
            if (token.IsCancellationRequested || IsDisposed) return false;
            Process proc = null;
            if (!occupied)
            {
                GUILog("Starting " + backend + " for " + command);
                proc = StartBackend(backend,url,config);
            }
            var clock = Stopwatch.StartNew();
            while (clock.Elapsed.TotalSeconds < 60)
            {
                await Task.Delay(450,token);
                if (await Task.Run(() => Ready(backend,url))) return !token.IsCancellationRequested && !IsDisposed;
                token.ThrowIfCancellationRequested();
                if (clock.Elapsed.TotalSeconds >= 4 && ((proc != null && !IsAlive(proc) && proc.ExitCode != 0)
                    || (occupied && backend == "llama-swap" && !IsAlive(swapProc))))
                    break;
            }
            throw new InvalidOperationException("No healthy response on port " + url.Port +
                (occupied ? ". The port was already in use." : ". Check the backend settings and logs."));
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex)
        {
            if (token.IsCancellationRequested || IsDisposed) return false;
            GUILog(backend + " was not ready for " + command);
            var answer = MessageBox.Show(this,backend + " is unavailable.\n" + ex.Message + "\n\nLaunch the agent anyway?",
                "Backend startup",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2);
            return answer == DialogResult.Yes && !token.IsCancellationRequested && !IsDisposed;
        }
        finally
        {
            pendingLaunch.Dispose(); pendingLaunch = null;
            if (!IsDisposed)
            {
                btnLaunchOpenCode.Enabled = true;
                startupShortcut.Text = "Startup";
                agentStatus.Text = "WSL | PS";
            }
        }
    }

    async void LaunchCodingAgent(string agent, string command)
    {
        if (pendingLaunch != null) return;
        bool useWsl = AgentHost(command) == "WSL";
        string nativeExe = useWsl ? null : FindInstalledCli(command);
        if (!useWsl && nativeExe == null)
        {
            MessageBox.Show(this, "Install " + agent + " for Windows or pick WSL in Settings → Coding agents.",
                "CLI not found", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        string selectedPath = null;
        using (var picker = new Form())
        {
            picker.Text = agent + " Project - (" + (useWsl ? "WSL" : "PS") + ")";
            picker.ClientSize = new Size(640, 390);
            picker.FormBorderStyle = FormBorderStyle.FixedDialog;
            picker.MaximizeBox = false;
            picker.MinimizeBox = false;
            picker.StartPosition = FormStartPosition.CenterParent;
            picker.BackColor = BG;
            picker.ForeColor = FG;
            var label = new Label { Text = "Search recent locations", Location = new Point(12, 12),
                Size = new Size(300, 20), ForeColor = FG };
            var search = new TextBox { Location = new Point(12, 36), Size = new Size(616, 24),
                Font = new Font("Segoe UI", 9f) };
            var searchTip = new ToolTip();
            searchTip.SetToolTip(search, "Search any part of a recent path");
            var recent = new DataGridView { Location = new Point(12, 68), Size = new Size(616, 268),
                BackgroundColor = BTNBG, ForeColor = FG, GridColor = Color.FromArgb(70, 70, 70),
                BorderStyle = BorderStyle.FixedSingle, AllowUserToAddRows = false,
                AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                AllowUserToResizeColumns = false,
                ReadOnly = true, RowHeadersVisible = false, ColumnHeadersVisible = true,
                MultiSelect = true, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                ScrollBars = ScrollBars.Both,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None, RowTemplate = { Height = 28 } };
            search.BackColor = BTNBG;
            search.ForeColor = FG;
            search.BorderStyle = BorderStyle.FixedSingle;
            recent.BorderStyle = BorderStyle.None;
            recent.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            recent.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            recent.GridColor = BTNBG;
            recent.BackgroundColor = PANEL;
            recent.DefaultCellStyle.BackColor = PANEL;
            recent.DefaultCellStyle.ForeColor = FG;
            recent.DefaultCellStyle.SelectionBackColor = BLUE;
            recent.DefaultCellStyle.SelectionForeColor = FG;
            recent.ColumnHeadersDefaultCellStyle.BackColor = BG;
            recent.ColumnHeadersDefaultCellStyle.ForeColor = FG;
            recent.EnableHeadersVisualStyles = false;
            recent.Columns.Add(new DataGridViewTextBoxColumn { Name = "Path", MinimumWidth = 280,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, SortMode = DataGridViewColumnSortMode.NotSortable });
            recent.Columns.Add(new DataGridViewTextBoxColumn { Name = "Last opened", Width = 150,
                MinimumWidth = 150, SortMode = DataGridViewColumnSortMode.NotSortable });
            recent.Columns.Add(new DataGridViewButtonColumn { Name = "Remove", HeaderText = "", Width = 36,
                ToolTipText = "Remove from Recent", SortMode = DataGridViewColumnSortMode.NotSortable,
                Text = "−", FlatStyle = FlatStyle.Flat, UseColumnTextForButtonValue = true });
            var open = MakeBtn("Open", new Font("Segoe UI", 9f), 128, 28, 306, 350, BLUE);
            var browse = MakeBtn("Browse...", new Font("Segoe UI", 9f), 90, 28, 442, 350, BTNBG);
            var cancel = MakeBtn("Cancel", new Font("Segoe UI", 9f), 88, 28, 540, 350, BTNBG);
            var paths = LoadRecentOpenCodeFolders();
            Action updateAction = () => {
                open.Text = recent.SelectedRows.Count > 1 ? "Remove Multiple" : "Open";
                open.Enabled = recent.SelectedRows.Count > 0;
            };
            Action refresh = () => {
                recent.Rows.Clear();
                foreach (var entry in paths)
                    if (entry.Path.IndexOf(search.Text, StringComparison.OrdinalIgnoreCase) >= 0)
                        recent.Rows.Add(entry.Path, entry.LastOpenedUtcTicks > 0
                            ? new DateTime(entry.LastOpenedUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("g")
                            : "Unknown");
                recent.ClearSelection();
                if (recent.Rows.Count > 0) recent.Rows[0].Selected = true;
                updateAction();
            };
            Action<List<string>> removePaths = remove => {
                if (remove.Count == 0) return;
                string message = remove.Count == 1
                    ? "Remove this location from Recent?\n\n" + remove[0]
                    : "Remove " + remove.Count + " locations from Recent?";
                if (MessageBox.Show(picker, message + "\n\nFolders on disk will not be deleted.",
                    "Confirm removal", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                var remaining = paths.FindAll(p => !remove.Exists(item =>
                    string.Equals(item, p.Path, StringComparison.OrdinalIgnoreCase)));
                if (WriteRecentOpenCodeFolders(remaining)) { paths = remaining; refresh(); }
            };
            search.TextChanged += (s, e) => refresh();
            recent.SelectionChanged += (s, e) => updateAction();
            recent.CellContentClick += (s, e) => {
                if (e.RowIndex >= 0 && e.ColumnIndex == 2)
                    removePaths(new List<string> { (string)recent.Rows[e.RowIndex].Cells[0].Value });
            };
            recent.CellDoubleClick += (s, e) => {
                if (e.RowIndex >= 0 && e.ColumnIndex == 0 && recent.SelectedRows.Count == 1)
                    open.PerformClick();
            };
            open.Click += (s, e) => {
                if (recent.SelectedRows.Count > 1)
                {
                    var remove = new List<string>();
                    foreach (DataGridViewRow row in recent.SelectedRows)
                        remove.Add((string)row.Cells[0].Value);
                    removePaths(remove);
                }
                else if (recent.SelectedRows.Count == 1)
                {
                    selectedPath = (string)recent.SelectedRows[0].Cells[0].Value;
                    picker.DialogResult = DialogResult.OK;
                }
            };
            browse.Click += (s, e) => {
                using (var folder = new FolderBrowserDialog())
                {
                    folder.Description = "Select a project for " + agent;
                    folder.ShowNewFolderButton = true;
                    if (recent.SelectedRows.Count == 1 &&
                        Directory.Exists((string)recent.SelectedRows[0].Cells[0].Value))
                        folder.SelectedPath = (string)recent.SelectedRows[0].Cells[0].Value;
                    if (folder.ShowDialog(picker) == DialogResult.OK)
                    {
                        selectedPath = folder.SelectedPath;
                        picker.DialogResult = DialogResult.OK;
                    }
                }
            };
            cancel.DialogResult = DialogResult.Cancel;
            picker.AcceptButton = open;
            picker.CancelButton = cancel;
            picker.Controls.AddRange(new Control[] { label, search, recent, open, browse, cancel });
            refresh();
            if (picker.ShowDialog(this) != DialogResult.OK) return;
        }
        if (!Directory.Exists(selectedPath))
        {
            MessageBox.Show(this, "That folder is no longer available: " + selectedPath,
                "Local AI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (!await PrepareAgent(command) || IsDisposed) return;
        try
        {
            Process.Start(useWsl ? WslCliStartInfo(command, selectedPath)
                : PowerShellCliStartInfo(nativeExe, selectedPath, command == "codex"));
            SaveRecentOpenCodeFolder(selectedPath);
            GUILog(agent + " launched for " + selectedPath);
        }
        catch (Exception ex)
        {
            GUILog(agent + " launch failed: " + ex.Message);
            MessageBox.Show(this, "Could not open " + agent + ": " + ex.Message,
                "Local AI", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    string RecentOpenCodePath
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LocalAI", "opencode-recent.json"); }
    }

    List<RecentOpenCodeEntry> LoadRecentOpenCodeFolders()
    {
        try
        {
            List<RecentOpenCodeEntry> source;
            if (File.Exists(RecentOpenCodePath))
                source = new JavaScriptSerializer().Deserialize<List<RecentOpenCodeEntry>>(File.ReadAllText(RecentOpenCodePath));
            else
            {
                var legacyPath = Path.ChangeExtension(RecentOpenCodePath, ".txt");
                source = new List<RecentOpenCodeEntry>();
                if (File.Exists(legacyPath))
                    foreach (var path in File.ReadAllLines(legacyPath))
                        source.Add(new RecentOpenCodeEntry { Path = path });
            }
            var paths = new List<RecentOpenCodeEntry>();
            if (source == null) return paths;
            foreach (var entry in source)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.Path) || paths.Exists(p =>
                    string.Equals(p.Path, entry.Path, StringComparison.OrdinalIgnoreCase))) continue;
                paths.Add(entry);
            }
            return paths;
        }
        catch (Exception ex) { GUILog("Could not read recent OpenCode folders: " + ex.Message); return new List<RecentOpenCodeEntry>(); }
    }

    void SaveRecentOpenCodeFolder(string path)
    {
        try
        {
            var paths = LoadRecentOpenCodeFolders();
            paths.RemoveAll(p => string.Equals(p.Path, path, StringComparison.OrdinalIgnoreCase));
            paths.Insert(0, new RecentOpenCodeEntry { Path = path, LastOpenedUtcTicks = DateTime.UtcNow.Ticks });
            WriteRecentOpenCodeFolders(paths);
        }
        catch (Exception ex) { GUILog("Could not save recent OpenCode folders: " + ex.Message); }
    }

    bool WriteRecentOpenCodeFolders(List<RecentOpenCodeEntry> paths)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(RecentOpenCodePath));
            File.WriteAllText(RecentOpenCodePath, new JavaScriptSerializer().Serialize(paths));
            return true;
        }
        catch (Exception ex)
        {
            GUILog("Could not save recent OpenCode folders: " + ex.Message);
            MessageBox.Show(this, "Could not update recent locations: " + ex.Message,
                "Local AI", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    void StopAllServices()
    {
        DoStop("swap"); DoStop("web"); DoStop("comfy"); DoStop("mcp");
        CheckServicesAsync();
    }

    static string ReadWsl(string arguments, Encoding encoding, int timeout)
    {
        using (var process = Process.Start(new ProcessStartInfo {
            FileName = "wsl.exe", Arguments = arguments, UseShellExecute = false,
            CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = encoding
        }))
        {
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(timeout))
            {
                process.Kill();
                throw new TimeoutException("wsl.exe " + arguments + " timed out.");
            }
            if (!Task.WaitAll(new Task[] { output, error }, 2000))
                throw new TimeoutException("Could not read the WSL response.");
            if (process.ExitCode != 0)
                throw new InvalidOperationException("wsl.exe " + arguments + " exited with code " +
                    process.ExitCode + ". " + (error.Result + output.Result).Replace("\0", "").Trim());
            return output.Result;
        }
    }

    static string[] RunningWslDistros()
    {
        return ReadWsl("--list --running --quiet", Encoding.Unicode, 8000)
            .Split(new[] { '\r', '\n', '\0' }, StringSplitOptions.RemoveEmptyEntries);
    }

    static List<string> FindWslSessions()
    {
        var sessions = new List<string>();
        foreach (string rawName in RunningWslDistros())
        {
            string distro = rawName.Trim().TrimStart('\uFEFF');
            if (distro.Length == 0) continue;
            if (distro.IndexOf('"') >= 0)
                throw new InvalidOperationException("Could not read a WSL distribution name.");
            string name = distro.IndexOfAny(new[] { ' ', '\t' }) < 0 ? distro : "\"" + distro + "\"";
            string output = ReadWsl("-d " + name + " --exec ps -e -o tty=,comm=,pid=",
                Encoding.UTF8, 8000);
            var terminals = new HashSet<string>();
            foreach (string line in output.Split('\n'))
            {
                string[] fields = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (fields.Length < 3) continue;
                string tty = fields[0], command = fields[1];
                if (command == "ps") continue;
                bool openCode = command.Equals("opencode", StringComparison.OrdinalIgnoreCase);
                if (openCode)
                    sessions.Add(distro + " · OpenCode (PID " + fields[2] + ")");
                if (tty.StartsWith("pts/", StringComparison.Ordinal) ||
                    (tty.StartsWith("tty", StringComparison.Ordinal) && command != "agetty" && command != "getty"))
                    terminals.Add(tty);
            }
            foreach (string terminal in terminals)
                sessions.Add(distro + " · terminal " + terminal);
        }
        return sessions;
    }

    void CheckBeforeWslShutdown()
    {
        btnStop.Enabled = false;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            List<string> sessions;
            string error = null;
            try { sessions = FindWslSessions(); }
            catch (Exception ex) { sessions = new List<string>(); error = ex.Message; }
            BeginInvoke((MethodInvoker)delegate
            {
                btnStop.Enabled = true;
                if (error != null)
                {
                    GUILog("WSL session check failed: " + error);
                    MessageBox.Show(this, "Could not check for open WSL sessions. Close your WSL windows and retry.\n\n" +
                        error, "Check WSL sessions", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (sessions.Count != 0)
                {
                    string summary = string.Join("\n", sessions.GetRange(0, Math.Min(12, sessions.Count)));
                    if (sessions.Count > 12) summary += "\n… and " + (sessions.Count - 12) + " more";
                    MessageBox.Show(this, "Save your work and close these OpenCode or WSL sessions, then select " +
                        "Stop All, Exit Manager + WSL again.\n\n" + summary,
                        "WSL sessions are still open", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (MessageBox.Show(this, "Stop the managed services and shut down every WSL distribution?",
                    "Shut down WSL", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                    StopAndExit(true);
            });
        });
    }


    void StopAndExit(bool shutdownWsl = false)
    {
        btnStop.Enabled = false;
        StopAllServices();
        ThreadPool.QueueUserWorkItem(_ =>
        {
            var until = DateTime.UtcNow.AddSeconds(12);
            while (DateTime.UtcNow < until &&
                (TestLlamaSwap(8080) || TestPort(3000) || TestPort(8188) || TestPort(8787) || TestPort(8790)))
                Thread.Sleep(300);

            bool stillRunning = TestLlamaSwap(8080) || TestPort(3000) || TestPort(8188) ||
                TestPort(8787) || TestPort(8790);
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (!shutdownWsl) btnStop.Enabled = true;
                    if (!shutdownWsl && stillRunning && MessageBox.Show(this,
                        "Some services are still responding. Exit the manager anyway?",
                        "Local AI", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                        return;
                    if (!shutdownWsl)
                    {
                        exitForReal = true;
                        Close();
                        return;
                    }
                    ThreadPool.QueueUserWorkItem(__ =>
                    {
                        string error = null;
                        try
                        {
                            ReadWsl("--shutdown", Encoding.Unicode, 60000);
                            if (RunningWslDistros().Length != 0)
                                error = "A WSL distribution is still running or restarted. Close its terminal or application, then retry.";
                        }
                        catch (Exception ex) { error = ex.Message; }
                        try
                        {
                            BeginInvoke((MethodInvoker)delegate
                            {
                                btnStop.Enabled = true;
                                if (error != null)
                                {
                                    GUILog("WSL shutdown failed: " + error);
                                    MessageBox.Show(this, error, "Could not shut down WSL",
                                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                                    return;
                                }
                                GUILog("WSL shut down");
                                exitForReal = true;
                                Close();
                            });
                        }
                        catch { }
                    });
                });
            }
            catch { }
        });
    }

    void ExitManager()
    {
        CancelLaunch();
        exitForReal = true;
        tray.Visible = false;
        Close();
    }

    void SetupTray()
    {
        tray = new NotifyIcon();
        trayIcon = CreateExcavatorIcon(GREEN);
        trayIconColor = GREEN;
        tray.Icon = trayIcon;
        tray.Visible = true;
        tray.Text = "Local AI";

        var cm = NewMenu();
        cm.Items.Add("Show",        null, (s, e) => ShowFront());
        cm.Items.Add("Start All",   null, (s, e) => { DoStart("swap"); DoStart("web"); DoStart("comfy"); DoStart("mcp"); });
        cm.Items.Add("Stop All",    null, (s, e) => StopAllServices());
        cm.Items.Add("Exit", null, (s, e) => ExitManager());
        tray.ContextMenuStrip = cm;

        tray.DoubleClick += (s, e) => ShowFront();
    }

    void RefreshTrayIcon(Color color)
    {
        if (tray == null || trayIconColor == color) return;
        var next = CreateExcavatorIcon(color);
        var nextWindow = CreateExcavatorIcon(color);
        var previous = trayIcon;
        var previousWindow = windowIcon;
        tray.Icon = next;
        trayIcon = next;
        Icon = nextWindow;
        windowIcon = nextWindow;
        trayIconColor = color;
        if (previous != null) previous.Dispose();
        if (previousWindow != null) previousWindow.Dispose();
    }

    static Stream OpenArtwork(string imagePath)
    {
        return imagePath == null
            ? typeof(AIControlForm).Assembly.GetManifestResourceStream("AIControl.Excavator.png")
            : File.OpenRead(imagePath);
    }

    static Icon CreateExcavatorIcon(Color color, string imagePath = null)
    {
        var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        using (var stream = OpenArtwork(imagePath))
        using (var source = Image.FromStream(stream))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(color);
            g.DrawImage(source, new Rectangle(0, 0, 32, 32));
        }

        IntPtr handle = bmp.GetHicon();
        Icon icon;
        try { icon = (Icon)Icon.FromHandle(handle).Clone(); }
        finally { DestroyIcon(handle); bmp.Dispose(); }
        return icon;
    }

    public static void ExportExcavatorIcon(string path, string imagePath)
    {
        using (var icon = CreateExcavatorIcon(GREEN, imagePath))
        using (var stream = File.Create(path))
            icon.Save(stream);
    }

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool DestroyIcon(IntPtr handle);

    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Length == 3 && args[0] == "--export-icon")
        {
            AIControlForm.ExportExcavatorIcon(args[1], args[2]);
            return;
        }
        bool created;
        using (var mtx = new Mutex(true, "LocalAI_Control_SingleInstance", out created))
        {
            if (!created)
            {
                MessageBox.Show("Local AI Control is already running.\nCheck the system tray.",
                    "Local AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            ManagerSettings settings;
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ai-control.settings.json");
            try { settings = ManagerSettings.Load(path); }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load " + path + "\n\n" + ex.Message,
                    "AI Control settings", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            Application.Run(new AIControlForm(settings));
        }
    }
}
