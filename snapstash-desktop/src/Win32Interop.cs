using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace SnapStashDesktop
{
    public static class Win32Interop
    {
        public const int WM_HOTKEY = 0x0312;
        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_NOREPEAT = 0x4000;

        public const int HOTKEY_ID_SNIP = 9001;
        public const int HOTKEY_ID_TOGGLE = 9002;

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        public static readonly Dictionary<string, HotkeyDefinition> SnipPresets =
            new Dictionary<string, HotkeyDefinition>(StringComparer.OrdinalIgnoreCase)
            {
                { "Ctrl+Alt+S", new HotkeyDefinition("Ctrl+Alt+S", MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, (uint)Keys.S) },
                { "Alt+Shift+S", new HotkeyDefinition("Alt+Shift+S", MOD_ALT | MOD_SHIFT | MOD_NOREPEAT, (uint)Keys.S) },
                { "Ctrl+Shift+Q", new HotkeyDefinition("Ctrl+Shift+Q", MOD_CONTROL | MOD_SHIFT | MOD_NOREPEAT, (uint)Keys.Q) },
                { "F9", new HotkeyDefinition("F9", MOD_NOREPEAT, (uint)Keys.F9) }
            };

        public static readonly Dictionary<string, HotkeyDefinition> TogglePresets =
            new Dictionary<string, HotkeyDefinition>(StringComparer.OrdinalIgnoreCase)
            {
                { "Ctrl+Alt+X", new HotkeyDefinition("Ctrl+Alt+X", MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, (uint)Keys.X) },
                { "Alt+Shift+X", new HotkeyDefinition("Alt+Shift+X", MOD_ALT | MOD_SHIFT | MOD_NOREPEAT, (uint)Keys.X) },
                { "Ctrl+Shift+Space", new HotkeyDefinition("Ctrl+Shift+Space", MOD_CONTROL | MOD_SHIFT | MOD_NOREPEAT, (uint)Keys.Space) }
            };

        public static Bitmap CaptureVirtualScreen(out Rectangle virtualBounds)
        {
            virtualBounds = SystemInformation.VirtualScreen;
            Bitmap bmp = new Bitmap(virtualBounds.Width, virtualBounds.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.CopyFromScreen(
                    virtualBounds.Left,
                    virtualBounds.Top,
                    0,
                    0,
                    virtualBounds.Size,
                    CopyPixelOperation.SourceCopy);
            }
            return bmp;
        }

        public static bool CopyImageFileToClipboard(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !System.IO.File.Exists(filePath))
            {
                return false;
            }

            try
            {
                using (Image loaded = Image.FromFile(filePath))
                using (Bitmap copy = new Bitmap(loaded))
                {
                    return CopyBitmapToClipboard(copy);
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool CopyBitmapToClipboard(Bitmap bitmap)
        {
            if (bitmap == null) return false;

            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    Clipboard.SetImage(bitmap);
                    return true;
                }
                catch (ExternalException)
                {
                    Thread.Sleep(35);
                }
                catch
                {
                    return false;
                }
            }
            return false;
        }
    }
}
