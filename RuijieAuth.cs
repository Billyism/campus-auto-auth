// 锐捷 ePortal 校园网认证托盘程序（.NET Framework 4.x / WinForms）
// 编译：运行 build.cmd（使用系统自带 csc.exe，无需安装任何 SDK）
// 通用版：账号密码在程序内“账号设置”窗口配置，保存于 %APPDATA%\RuijieAuth\config.ini
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("校园网自动认证")]
[assembly: System.Reflection.AssemblyProduct("校园网自动认证")]
[assembly: System.Reflection.AssemblyCompany("anny")]
[assembly: System.Reflection.AssemblyCopyright("© 2026 anny")]
[assembly: System.Reflection.AssemblyDescription("Windows 托盘常驻的校园网（锐捷 ePortal）自动认证工具")]
[assembly: System.Reflection.AssemblyVersion("1.5.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.5.0.0")]

// 用户数据目录：优先 %APPDATA%\RuijieAuth；该目录不可写时（例如进程被降权运行）
// 依次回退到 %LOCALAPPDATA% 和程序目录，保证配置与日志一定写得出去
static class Paths
{
    public static readonly string Dir;
    public static readonly string ConfigFile;
    public static readonly string LogFile;
    public static readonly string ErrorFile;

    static Paths()
    {
        string[] cands = new string[] {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RuijieAuth"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RuijieAuth"),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RuijieAuthData")
        };

        string chosen = null;
        foreach (var c in cands)
        {
            try
            {
                Directory.CreateDirectory(c);
                // 实测写入，避免 CreateDirectory "成功"但实际不可写
                string probe = Path.Combine(c, ".write-test");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                chosen = c;
                break;
            }
            catch (Exception ex) { Diag("目录不可写 " + c, ex); }
        }
        if (chosen == null) chosen = cands[cands.Length - 1];

        Dir = chosen;
        ConfigFile = Path.Combine(Dir, "config.ini");
        LogFile = Path.Combine(Dir, "ruijie-auth.log");
        ErrorFile = Path.Combine(Dir, "startup-error.txt");

        // 便携版/旧位置迁移：exe 旁或 %APPDATA% 已有配置时导入
        foreach (var src in new string[] {
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.ini"),
            cands[0] + Path.DirectorySeparatorChar + "config.ini" })
        {
            try
            {
                if (File.Exists(ConfigFile)) break;
                if (!File.Exists(src)) continue;
                if (string.Equals(src, ConfigFile, StringComparison.OrdinalIgnoreCase)) break;
                File.Copy(src, ConfigFile);
            }
            catch (Exception ex) { Diag("MigrateLegacyConfig " + src, ex); }
        }
    }

    // 诊断：数据目录不可写时把真实原因落到 %TEMP%，避免静默失败
    public static void Diag(string stage, Exception ex)
    {
        try
        {
            File.AppendAllText(
                Path.Combine(Path.GetTempPath(), "ruijieauth-diag.txt"),
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + stage + "] " + ex + Environment.NewLine,
                Encoding.UTF8);
        }
        catch { }
    }
}

static class Program
{
    [STAThread]
    static void Main()
    {
        AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
        {
            try { File.WriteAllText(Paths.ErrorFile, DateTime.Now + Environment.NewLine + e.ExceptionObject, Encoding.UTF8); }
            catch { }
        };
        try
        {
            bool createdNew;
            using (var mutex = new Mutex(true, @"Local\RuijieAuthTray_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    // 已有实例：用普通窗口提示（系统消息框在无前台权限时会点不动）
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.Run(new NoticeForm(Paths.Dir));
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
                {
                    try { File.WriteAllText(Paths.ErrorFile, "ThreadException " + DateTime.Now + Environment.NewLine + e.Exception, Encoding.UTF8); }
                    catch { }
                };
                Application.ApplicationExit += delegate
                {
                    try
                    {
                        File.AppendAllText(Paths.LogFile,
                            "【" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "】 消息循环退出（ApplicationExit）" + Environment.NewLine, Encoding.UTF8);
                    }
                    catch { }
                };
                Application.Run(new TrayContext());
                GC.KeepAlive(mutex);
            }
        }
        catch (Exception ex)
        {
            try { File.WriteAllText(Paths.ErrorFile, DateTime.Now + Environment.NewLine + ex, Encoding.UTF8); }
            catch { }
        }
    }
}

class Config
{
    public string UserId = "";
    public string Password = "";
    public string AuthHost = "218.193.80.25";
    public string WlanAcName = "NAS";
    public string Ssid = "Ruijie";
    public string NasIp = "10.10.0.34";
    public string TType = "wireless-v2-plain";
    public string RedirectUrl = "https://chat.deepseek.com/";
    public int IntervalMinutes = 10;

    public static Config Load(string path)
    {
        var cfg = new Config();
        if (!File.Exists(path)) return cfg;
        foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            var key = line.Substring(0, eq).Trim();
            var val = line.Substring(eq + 1).Trim();
            switch (key)
            {
                case "userId": cfg.UserId = val; break;
                case "password": cfg.Password = val; break;
                case "authHost": cfg.AuthHost = val; break;
                case "wlanAcName": cfg.WlanAcName = val; break;
                case "ssid": cfg.Ssid = val; break;
                case "nasIp": cfg.NasIp = val; break;
                case "tType": cfg.TType = val; break;
                case "redirectUrl": cfg.RedirectUrl = val; break;
                case "intervalMinutes":
                    int m; if (int.TryParse(val, out m) && m >= 1 && m <= 1440) cfg.IntervalMinutes = m;
                    break;
            }
        }
        return cfg;
    }

    // 只更新用户可改的三项（账号、密码、检查间隔），保留其他高级参数；文件不存在则新建
    public static void SaveSettings(string path, string userId, string password, int intervalMinutes)
    {
        var lines = new List<string>();
        if (File.Exists(path)) lines.AddRange(File.ReadAllLines(path, Encoding.UTF8));
        bool hasUser = false, hasPass = false, hasInt = false;
        for (int i = 0; i < lines.Count; i++)
        {
            var t = lines[i].TrimStart();
            if (t.StartsWith("userId=")) { lines[i] = "userId=" + userId; hasUser = true; }
            else if (t.StartsWith("password=")) { lines[i] = "password=" + password; hasPass = true; }
            else if (t.StartsWith("intervalMinutes=")) { lines[i] = "intervalMinutes=" + intervalMinutes; hasInt = true; }
        }
        if (!hasUser) lines.Insert(0, "userId=" + userId);
        if (!hasPass) lines.Insert(1, "password=" + password);
        if (!hasInt) lines.Insert(2, "intervalMinutes=" + intervalMinutes);
        File.WriteAllLines(path, lines.ToArray(), Encoding.UTF8);
    }
}

// 账号设置窗口：通用版唯一需要用户填写的东西
class SettingsForm : Form
{
    TextBox userBox, passBox;
    ComboBox intervalBox;

    public SettingsForm(string userId, string password, int intervalMinutes)
    {
        Text = "校园网自动认证 - 设置";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(392, 226);
        TopMost = true;

        var lblUser = new Label { Text = "校园网账号（学号）", Location = new Point(16, 20), AutoSize = true };
        userBox = new TextBox { Location = new Point(178, 17), Width = 194, Text = userId };
        var lblPass = new Label { Text = "校园网密码", Location = new Point(16, 52), AutoSize = true };
        passBox = new TextBox { Location = new Point(178, 49), Width = 194, Text = password, UseSystemPasswordChar = true };
        var showPass = new CheckBox { Text = "显示密码", Location = new Point(178, 76), AutoSize = true };
        showPass.CheckedChanged += delegate { passBox.UseSystemPasswordChar = !showPass.Checked; };

        var lblInt = new Label { Text = "检查网络间隔", Location = new Point(16, 110), AutoSize = true };
        intervalBox = new ComboBox();
        intervalBox.Location = new Point(178, 107);
        intervalBox.Width = 72;
        intervalBox.DropDownStyle = ComboBoxStyle.DropDown; // 既可下拉选，也可直接输入
        intervalBox.Items.AddRange(new object[] { "1", "5", "10", "30" });
        intervalBox.Text = intervalMinutes.ToString();
        var lblMin = new Label { Text = "分钟（1-1440，可自行填写）", Location = new Point(256, 110), AutoSize = true };

        var hint = new Label();
        hint.Text = "间隔越短越勤快，也越耗电；联网/断网等变化会自动立即检测，这里只是兜底。";
        hint.Location = new Point(16, 142);
        hint.AutoSize = false;
        hint.Size = new Size(360, 18);
        hint.ForeColor = Color.Gray;

        var ok = new Button { Text = "保存", DialogResult = DialogResult.OK, Location = new Point(178, 182), Width = 90 };
        var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Location = new Point(282, 182), Width = 90 };
        ok.Click += delegate
        {
            if (userBox.Text.Trim().Length == 0 || passBox.Text.Length == 0)
            {
                MessageBox.Show(this, "账号和密码都不能为空", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                DialogResult = DialogResult.None;
                return;
            }
            int m;
            if (!int.TryParse(intervalBox.Text.Trim(), out m) || m < 1 || m > 1440)
            {
                MessageBox.Show(this, "检查间隔请填 1 到 1440 之间的整数（分钟）", "提示",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                DialogResult = DialogResult.None;
            }
        };
        AcceptButton = ok; CancelButton = cancel;
        Controls.AddRange(new Control[] {
            lblUser, userBox, lblPass, passBox, showPass,
            lblInt, intervalBox, lblMin, hint, ok, cancel
        });
    }

    public string UserId { get { return userBox.Text.Trim(); } }
    public string Password { get { return passBox.Text; } }

    // 非法输入已经在保存时拦掉，这里再兜一层
    public int IntervalMinutes
    {
        get
        {
            int m;
            if (int.TryParse(intervalBox.Text.Trim(), out m) && m >= 1 && m <= 1440) return m;
            return 10;
        }
    }
}

// 单实例提示窗口：用普通 WinForms 窗口实现，保证一定可点击
// （早期用 MessageBox + DefaultDesktopOnly，在无前台权限时会显示出来但点不动）
class NoticeForm : Form
{
    public NoticeForm(string dataDir)
    {
        Text = "校园网自动认证";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = true;
        TopMost = true;
        ClientSize = new Size(452, 196);

        var text = new Label();
        text.AutoSize = false;
        text.Location = new Point(18, 16);
        text.Size = new Size(416, 128);
        text.Text =
            "程序已经在后台运行，本次不会再启动第二个。\n\n" +
            "它没有主窗口，图标在任务栏右下角的托盘区（Win11 常被折叠进「^」）。\n\n" +
            "右键图标可：立即检测、账号设置、打开日志、开机自启、退出。\n\n" +
            "数据目录：" + dataDir;

        var ok = new Button();
        ok.Text = "知道了";
        ok.Location = new Point(336, 154);
        ok.Size = new Size(98, 28);
        ok.DialogResult = DialogResult.OK;

        AcceptButton = ok;
        CancelButton = ok;
        Controls.Add(text);
        Controls.Add(ok);

        // 15 秒不动它自动关掉，避免窗口长期占屏
        var autoClose = new System.Windows.Forms.Timer();
        autoClose.Interval = 15000;
        autoClose.Tick += delegate { autoClose.Stop(); autoClose.Dispose(); Close(); };
        autoClose.Start();
    }
}

class TrayContext : ApplicationContext
{
    const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunValueName = "RuijieAuth";
    const string UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/149.0.0.0 Safari/537.36";

    readonly string baseDir, logFile, configFile;
    readonly object logLock = new object();
    readonly SynchronizationContext ui;
    NotifyIcon trayIcon;
    System.Windows.Forms.Timer pollTimer;
    System.Windows.Forms.Timer debounceTimer;
    ToolStripMenuItem statusItem, autoStartItem;
    Icon currentIcon;
    IntPtr currentHIcon = IntPtr.Zero;
    volatile bool checking = false;
    bool lastOnline = false, firstCheck = true;
    string lastStatus = "等待首次检测";

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr handle);

    public TrayContext()
    {
        ui = new WindowsFormsSynchronizationContext();
        baseDir = AppDomain.CurrentDomain.BaseDirectory;
        logFile = Paths.LogFile;
        configFile = Paths.ConfigFile;

        var menu = new ContextMenuStrip();
        statusItem = new ToolStripMenuItem(lastStatus);
        statusItem.Enabled = false;
        var checkItem = new ToolStripMenuItem("立即检测并认证");
        checkItem.Click += delegate { StartCheck(); };
        var settingsItem = new ToolStripMenuItem("设置（账号 / 检查间隔）...");
        settingsItem.Click += delegate { ShowSettings(); };
        var logItem = new ToolStripMenuItem("打开日志");
        logItem.Click += delegate
        {
            try
            {
                if (!File.Exists(logFile)) File.WriteAllText(logFile, "", Encoding.UTF8);
                Process.Start("notepad.exe", "\"" + logFile + "\"");
            }
            catch { }
        };
        autoStartItem = new ToolStripMenuItem("开机自启");
        autoStartItem.Click += delegate { ToggleAutoStart(); };
        var exitItem = new ToolStripMenuItem("退出");
        exitItem.Click += delegate { Shutdown(); };
        menu.Items.AddRange(new ToolStripItem[] {
            statusItem, new ToolStripSeparator(),
            checkItem, settingsItem, logItem, autoStartItem, new ToolStripSeparator(),
            exitItem
        });
        RefreshAutoStartState();

        trayIcon = new NotifyIcon();
        trayIcon.ContextMenuStrip = menu;
        trayIcon.Text = "校园网自动认证";
        trayIcon.Visible = true;
        trayIcon.DoubleClick += delegate { StartCheck(); };
        SetIcon(Color.Goldenrod);

        var cfg = Config.Load(configFile);
        pollTimer = new System.Windows.Forms.Timer();
        pollTimer.Interval = cfg.IntervalMinutes * 60 * 1000;
        pollTimer.Tick += delegate { StartCheck(); };
        pollTimer.Start();

        // 网络变化事件（连上WiFi/拿到IP/断网）→ 2秒防抖后立即检测
        debounceTimer = new System.Windows.Forms.Timer();
        debounceTimer.Interval = 2000;
        debounceTimer.Tick += delegate { debounceTimer.Stop(); StartCheck(); };
        NetworkChange.NetworkAvailabilityChanged += OnNetworkChanged;
        NetworkChange.NetworkAddressChanged += OnNetworkChanged;

        Log("托盘程序启动 v1.5.0，定时兜底间隔 " + cfg.IntervalMinutes + " 分钟，网络变化即时触发");

        // 首次运行未配置账号 → 弹出设置窗口
        if (string.IsNullOrEmpty(cfg.UserId) || string.IsNullOrEmpty(cfg.Password))
        {
            Log("尚未配置账号密码，弹出设置窗口");
            ShowSettings();
        }
        StartCheck();

        // 启动即提示自己在哪，避免"双击没反应"的误解（托盘图标常被 Win11 折叠）
        trayIcon.ShowBalloonTip(5000, "校园网自动认证",
            "已在后台运行。图标在任务栏右下角托盘区，折叠时点「^」展开。", ToolTipIcon.Info);
    }

    void ShowSettings()
    {
        var cfg = Config.Load(configFile);
        using (var form = new SettingsForm(cfg.UserId, cfg.Password, cfg.IntervalMinutes))
        {
            if (form.ShowDialog() == DialogResult.OK)
            {
                try
                {
                    Config.SaveSettings(configFile, form.UserId, form.Password, form.IntervalMinutes);
                    Log("设置已保存（账号 " + form.UserId + "，检查间隔 " + form.IntervalMinutes + " 分钟）");
                    StartCheck();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("保存配置失败：" + ex.Message, "校园网自动认证",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }

    void OnNetworkChanged(object sender, EventArgs e)
    {
        ui.Post(delegate { debounceTimer.Stop(); debounceTimer.Start(); }, null);
    }

    void StartCheck()
    {
        if (checking) return;
        checking = true;
        var cfg = Config.Load(configFile); // 每次检测重读配置，改 config.ini 无需重启
        int interval = cfg.IntervalMinutes * 60 * 1000;
        if (pollTimer.Interval != interval) pollTimer.Interval = interval;
        SetIcon(Color.Goldenrod);
        ThreadPool.QueueUserWorkItem(DoCheck, cfg);
    }

    void DoCheck(object state)
    {
        var cfg = (Config)state;
        bool online = false;
        string status;
        try
        {
            if (ProbeOnline())
            {
                online = true;
                status = "在线，无需认证";
                Log("当前已联网，无需重复认证");
            }
            else
            {
                Log("未检测到网络，开始认证...");
                string ip, mac;
                if (!FindCampusIp(out ip, out mac))
                {
                    status = "离线：未找到 10.8.x.x 校园网 IP";
                    Log(status + "，请确认已连上校园 WiFi");
                }
                else if (string.IsNullOrEmpty(cfg.UserId) || string.IsNullOrEmpty(cfg.Password))
                {
                    status = "离线：未配置账号（右键托盘→设置）";
                    Log(status);
                }
                else
                {
                    Log("当前认证IP: " + ip + "  设备MAC: " + mac);
                    string err;
                    online = TryAuth(cfg, ip, mac, out err);
                    status = online ? "在线（本次自动认证成功）" : "离线：认证失败 " + err;
                }
            }
        }
        catch (Exception ex)
        {
            status = "异常：" + ex.Message;
            Log("检测异常：" + ex);
        }
        bool ok = online;
        string st = status;
        ui.Post(delegate { OnCheckDone(ok, st); }, null);
    }

    void OnCheckDone(bool online, string status)
    {
        checking = false;
        lastStatus = DateTime.Now.ToString("HH:mm") + " " + status;
        statusItem.Text = lastStatus;
        SetIcon(online ? Color.SeaGreen : Color.IndianRed);
        string tip = "校园网：" + status;
        trayIcon.Text = tip.Length > 60 ? tip.Substring(0, 60) : tip;

        if (!firstCheck)
        {
            if (online && !lastOnline)
                trayIcon.ShowBalloonTip(3000, "校园网自动认证", "网络已恢复，自动认证成功", ToolTipIcon.Info);
            else if (!online && lastOnline)
                trayIcon.ShowBalloonTip(3000, "校园网自动认证", "网络已断开，将持续自动重试", ToolTipIcon.Warning);
        }
        lastOnline = online;
        firstCheck = false;
    }

    // ---------- 认证核心（移植自 ruijie-auth.ps1） ----------

    // 仅用国内 204 探针判断真实在线；被认证页劫持时返回 200/302，不算在线
    bool ProbeOnline()
    {
        string[] probes = {
            "http://connect.rom.miui.com/generate_204",
            "http://connectivitycheck.platform.hicloud.com/generate_204"
        };
        foreach (var url in probes)
        {
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.AllowAutoRedirect = false;
                req.Timeout = 3000;
                req.ReadWriteTimeout = 3000;
                req.Proxy = null;
                req.UserAgent = UA;
                using (var resp = (HttpWebResponse)req.GetResponse())
                {
                    if ((int)resp.StatusCode == 204) return true;
                }
            }
            catch { }
        }
        return false;
    }

    bool FindCampusIp(out string ip, out string mac)
    {
        ip = null; mac = null;
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up) continue;
            if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            foreach (var ua in nic.GetIPProperties().UnicastAddresses)
            {
                if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                var s = ua.Address.ToString();
                if (s.StartsWith("10.8."))
                {
                    ip = s;
                    mac = BitConverter.ToString(nic.GetPhysicalAddress().GetAddressBytes()).Replace("-", "").ToLower();
                    return true;
                }
            }
        }
        return false;
    }

    bool TryAuth(Config cfg, string ip, string mac, out string err)
    {
        err = "";
        try
        {
            string host = cfg.AuthHost;
            string rawQuery = string.Format(
                "wlanuserip={0}&wlanacname={1}&ssid={2}&nasip={3}&mac={4}&t={5}&url={6}",
                ip, cfg.WlanAcName, cfg.Ssid, cfg.NasIp, mac, cfg.TType, cfg.RedirectUrl);
            string encQuery = Uri.EscapeDataString(Uri.EscapeDataString(rawQuery)); // 双层编码，ePortal 要求
            string referer = "http://" + host + "/eportal/index.jsp?" + rawQuery;

            var cookies = new CookieContainer();
            cookies.Add(new Uri("http://" + host), new Cookie("EPORTAL_USER_GROUP", "%E7%A0%94%E7%A9%B6%E7%94%9F")); // 研究生分组

            Log("【1】获取会话Cookie");
            Http("http://" + host + "/eportal/index.jsp?" + rawQuery, "GET", null, null, cookies);

            Log("【2】提交登录");
            string body = string.Format(
                "userId={0}&password={1}&service=internet&queryString={2}&operatorPwd=&operatorUserId=&validcode=&passwordEncrypt=false",
                Uri.EscapeDataString(cfg.UserId), Uri.EscapeDataString(cfg.Password), encQuery);
            string res = Http("http://" + host + "/eportal/InterFace.do?method=login", "POST", body, referer, cookies);
            Log("返回结果：" + res);

            if (Regex.IsMatch(res, "\"result\"\\s*:\\s*\"success\""))
            {
                var m = Regex.Match(res, "\"userIndex\"\\s*:\\s*\"([^\"]+)\"");
                string userIndex = m.Success ? m.Groups[1].Value : "";
                Http("http://" + host + "/eportal/success.jsp?userIndex=" + userIndex + "&keepaliveInterval=0", "GET", null, null, cookies);
                Log("登录成功，认证完成，可上网");
                return true;
            }
            err = res.Length > 120 ? res.Substring(0, 120) : res;
            Log("认证失败");
            return false;
        }
        catch (Exception ex)
        {
            err = ex.Message;
            Log("认证请求异常：" + ex.Message);
            return false;
        }
    }

    string Http(string url, string method, string body, string referer, CookieContainer cookies)
    {
        var req = (HttpWebRequest)WebRequest.Create(url);
        req.Method = method;
        req.Timeout = 10000;
        req.ReadWriteTimeout = 10000;
        req.Proxy = null;
        req.UserAgent = UA;
        req.CookieContainer = cookies;
        if (referer != null)
        {
            req.Referer = referer;
            req.Headers["Origin"] = "http://" + new Uri(url).Host;
        }
        if (body != null)
        {
            req.ContentType = "application/x-www-form-urlencoded; charset=UTF-8";
            var bytes = Encoding.UTF8.GetBytes(body);
            req.ContentLength = bytes.Length;
            using (var s = req.GetRequestStream()) s.Write(bytes, 0, bytes.Length);
        }
        using (var resp = (HttpWebResponse)req.GetResponse())
        using (var reader = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            return reader.ReadToEnd();
    }

    // ---------- 托盘 UI ----------

    void SetIcon(Color color)
    {
        using (var bmp = new Bitmap(16, 16))
        {
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var brush = new SolidBrush(color)) g.FillEllipse(brush, 1, 1, 14, 14);
                using (var pen = new Pen(Color.White, 1f)) g.DrawEllipse(pen, 1, 1, 14, 14);
            }
            IntPtr h = bmp.GetHicon();
            var newIcon = Icon.FromHandle(h);
            var oldIcon = currentIcon;
            IntPtr oldH = currentHIcon;
            trayIcon.Icon = newIcon;
            currentIcon = newIcon;
            currentHIcon = h;
            if (oldIcon != null) oldIcon.Dispose();
            if (oldH != IntPtr.Zero) DestroyIcon(oldH);
        }
    }

    void RefreshAutoStartState()
    {
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
            {
                var v = key == null ? null : key.GetValue(RunValueName) as string;
                autoStartItem.Checked = v != null && v.IndexOf("RuijieAuth.exe", StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }
        catch { autoStartItem.Checked = false; }
    }

    void ToggleAutoStart()
    {
        try
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
            {
                if (autoStartItem.Checked) key.DeleteValue(RunValueName, false);
                else key.SetValue(RunValueName, "\"" + Application.ExecutablePath + "\"");
            }
            RefreshAutoStartState();
            Log(autoStartItem.Checked ? "已开启开机自启" : "已关闭开机自启");
        }
        catch (Exception ex) { Log("设置自启失败：" + ex.Message); }
    }

    void Log(string msg)
    {
        string line = "【" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "】 " + msg + Environment.NewLine;
        lock (logLock)
        {
            try
            {
                // 日志超过 200KB 只保留最近 200 行，防止无限增长
                if (File.Exists(logFile) && new FileInfo(logFile).Length > 200 * 1024)
                {
                    var all = File.ReadAllLines(logFile, Encoding.UTF8);
                    int skip = Math.Max(0, all.Length - 200);
                    var keep = new string[all.Length - skip];
                    Array.Copy(all, skip, keep, 0, keep.Length);
                    File.WriteAllLines(logFile, keep, Encoding.UTF8);
                }
                File.AppendAllText(logFile, line, Encoding.UTF8);
            }
            catch (Exception ex) { Paths.Diag("LogWrite " + logFile, ex); }
        }
    }

    void Shutdown()
    {
        NetworkChange.NetworkAvailabilityChanged -= OnNetworkChanged;
        NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
        pollTimer.Stop(); pollTimer.Dispose();
        debounceTimer.Stop(); debounceTimer.Dispose();
        trayIcon.Visible = false;
        trayIcon.Dispose();
        if (currentIcon != null) currentIcon.Dispose();
        if (currentHIcon != IntPtr.Zero) DestroyIcon(currentHIcon);
        Log("托盘程序退出");
        Application.ExitThread();
    }
}