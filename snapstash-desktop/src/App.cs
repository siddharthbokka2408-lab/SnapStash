using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Threading;

namespace SnapStashDesktop
{
    public class SnapStashApp : System.Windows.Application
    {
        private static readonly int WM_SNAPSTASH_SHOW = RegisterWindowMessage("WM_SNAPSTASH_SHOW_V2");

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int RegisterWindowMessage(string lpString);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xffff);

        private VaultManager _vault;
        private MainWindow _mainWindow;
        private NotifyIcon _trayIcon;
        private HwndSource _hwndSource;
        private DispatcherTimer _bgCleanupTimer;
        private bool _snipInProgress;

        private bool _startInTray;

        [STAThread]
        public static void Main(string[] args)
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "Local\\SnapStashDesktopV2Singleton", out createdNew))
            {
                if (!createdNew)
                {
                    PostMessage(HWND_BROADCAST, WM_SNAPSTASH_SHOW, IntPtr.Zero, IntPtr.Zero);
                    return;
                }

                System.Windows.Forms.Application.EnableVisualStyles();
                System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);

                SnapStashApp app = new SnapStashApp();
                app._startInTray = args != null && Array.Exists(args, delegate(string a)
                {
                    return string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase);
                });
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                app.Run();
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            _vault = new VaultManager();
            _mainWindow = new MainWindow(
                _vault,
                new Action(StartSnipFlow),
                new Action(RegisterConfiguredHotkeys),
                new Action(ExitGracefully));

            WindowInteropHelper helper = new WindowInteropHelper(_mainWindow);
            IntPtr hwnd = helper.EnsureHandle();
            _hwndSource = HwndSource.FromHwnd(hwnd);
            if (_hwndSource != null)
            {
                _hwndSource.AddHook(WndProc);
            }

            SetupTrayIcon();
            RegisterConfiguredHotkeys();

            _bgCleanupTimer = new DispatcherTimer();
            _bgCleanupTimer.Interval = TimeSpan.FromSeconds(30);
            _bgCleanupTimer.Tick += delegate
            {
                _vault.PruneExpired();
            };
            _bgCleanupTimer.Start();

            // Show toolkit on manual launch; stay quiet in tray when launched with --tray
            if (!_startInTray)
            {
                _mainWindow.ShowAndFocusSearch(IntPtr.Zero);
            }
        }

        private void SetupTrayIcon()
        {
            Icon appIcon = null;
            try
            {
                string exePath = Assembly.GetExecutingAssembly().Location;
                appIcon = Icon.ExtractAssociatedIcon(exePath);
            }
            catch
            {
                appIcon = null;
            }
            if (appIcon == null)
            {
                appIcon = SystemIcons.Application;
            }

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = appIcon;
            _trayIcon.Text = "SnapStash v2 — Ephemeral Desktop Snips";
            _trayIcon.Visible = true;

            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripMenuItem snipItem = new ToolStripMenuItem("Snip Screen Region");
            snipItem.Click += delegate { StartSnipFlow(); };

            ToolStripMenuItem openItem = new ToolStripMenuItem("Open Search Toolkit");
            openItem.Click += delegate { _mainWindow.ShowAndFocusSearch(IntPtr.Zero); };

            ToolStripMenuItem clearItem = new ToolStripMenuItem("Clear Temp Snips");
            clearItem.Click += delegate { _vault.ClearAll(false); };

            ToolStripMenuItem exitItem = new ToolStripMenuItem("Exit SnapStash");
            exitItem.Click += delegate { ExitGracefully(); };

            menu.Items.Add(snipItem);
            menu.Items.Add(openItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(clearItem);
            menu.Items.Add(exitItem);

            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.DoubleClick += delegate { _mainWindow.ShowAndFocusSearch(IntPtr.Zero); };
            _trayIcon.MouseClick += delegate(object sender, System.Windows.Forms.MouseEventArgs args)
            {
                if (args.Button == MouseButtons.Left)
                {
                    _mainWindow.ShowAndFocusSearch(IntPtr.Zero);
                }
            };
        }

        private void RegisterConfiguredHotkeys()
        {
            if (_hwndSource == null) return;
            IntPtr hwnd = _hwndSource.Handle;

            Win32Interop.UnregisterHotKey(hwnd, Win32Interop.HOTKEY_ID_SNIP);
            Win32Interop.UnregisterHotKey(hwnd, Win32Interop.HOTKEY_ID_TOGGLE);

            AppSettings s = _vault.GetSettings();

            HotkeyDefinition snipDef;
            if (!Win32Interop.SnipPresets.TryGetValue(s.SnipHotkey, out snipDef))
            {
                snipDef = Win32Interop.SnipPresets["Ctrl+Alt+S"];
            }
            bool snipOk = Win32Interop.RegisterHotKey(hwnd, Win32Interop.HOTKEY_ID_SNIP, snipDef.Modifiers, snipDef.VirtualKey);

            HotkeyDefinition toggleDef;
            if (!Win32Interop.TogglePresets.TryGetValue(s.ToggleHotkey, out toggleDef))
            {
                toggleDef = Win32Interop.TogglePresets["Ctrl+Alt+X"];
            }
            bool toggleOk = Win32Interop.RegisterHotKey(hwnd, Win32Interop.HOTKEY_ID_TOGGLE, toggleDef.Modifiers, toggleDef.VirtualKey);

            if (!snipOk || !toggleOk)
            {
                _mainWindow.SetStatus("Warning: one hotkey is already in use by another app — change it in Settings.");
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Win32Interop.WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (id == Win32Interop.HOTKEY_ID_SNIP)
                {
                    StartSnipFlow();
                    handled = true;
                }
                else if (id == Win32Interop.HOTKEY_ID_TOGGLE)
                {
                    if (_mainWindow.IsVisible && _mainWindow.IsActive)
                    {
                        _mainWindow.Hide();
                    }
                    else
                    {
                        IntPtr prev = Win32Interop.GetForegroundWindow();
                        _mainWindow.ShowAndFocusSearch(prev);
                    }
                    handled = true;
                }
            }
            else if (msg == WM_SNAPSTASH_SHOW)
            {
                _mainWindow.ShowAndFocusSearch(IntPtr.Zero);
                handled = true;
            }
            return IntPtr.Zero;
        }

        private void StartSnipFlow()
        {
            if (_snipInProgress) return;
            _snipInProgress = true;

            IntPtr prevHwnd = Win32Interop.GetForegroundWindow();
            bool wasMainVisible = _mainWindow.IsVisible;

            try
            {
                if (wasMainVisible)
                {
                    _mainWindow.Hide();
                    Thread.Sleep(150);
                }

                Rectangle virtualBounds;
                using (Bitmap frozen = Win32Interop.CaptureVirtualScreen(out virtualBounds))
                using (CaptureOverlayForm overlay = new CaptureOverlayForm(frozen, virtualBounds))
                {
                    DialogResult res = overlay.ShowDialog();
                    if (res == DialogResult.OK && overlay.CroppedResult != null)
                    {
                        using (Bitmap cropped = overlay.CroppedResult)
                        {
                            NamePromptWindow prompt = new NamePromptWindow(cropped, _vault.GetNameSuggestions(5));
                            if (prompt.ShowDialog() == true)
                            {
                                using (Bitmap finalBmp = prompt.FinalBitmap ?? ImageMarkup.CloneBitmap(cropped))
                                {
                                    SnipItem saved = _vault.AddSnip(finalBmp, prompt.ChosenName);
                                    AppSettings settings = _vault.GetSettings();
                                    bool copied = false;
                                    if (settings.AutoCopy)
                                    {
                                        copied = Win32Interop.CopyBitmapToClipboard(finalBmp);
                                    }

                                    string msg = copied
                                        ? "Saved \"" + saved.Name + "\" • Copied to clipboard (Ctrl+V ready)"
                                        : "Saved \"" + saved.Name + "\" to temporary vault";

                                    _mainWindow.SetStatus(msg);
                                    if (_trayIcon != null)
                                    {
                                        _trayIcon.ShowBalloonTip(1800, "SnapStash", msg, ToolTipIcon.Info);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            finally
            {
                _snipInProgress = false;
                if (wasMainVisible)
                {
                    _mainWindow.Show();
                    _mainWindow.Activate();
                }
                else if (prevHwnd != IntPtr.Zero)
                {
                    Win32Interop.SetForegroundWindow(prevHwnd);
                }
            }
        }

        private void ExitGracefully()
        {
            AppSettings s = _vault.GetSettings();
            if (s.ClearOnExit)
            {
                _vault.ClearAll(false);
            }

            if (_bgCleanupTimer != null) _bgCleanupTimer.Stop();

            if (_hwndSource != null)
            {
                Win32Interop.UnregisterHotKey(_hwndSource.Handle, Win32Interop.HOTKEY_ID_SNIP);
                Win32Interop.UnregisterHotKey(_hwndSource.Handle, Win32Interop.HOTKEY_ID_TOGGLE);
                _hwndSource.RemoveHook(WndProc);
            }

            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }

            Shutdown();
        }
    }
}
