using System;

namespace SnapStashDesktop
{
    public class SnipItem
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string FilePath { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public long SizeBytes { get; set; }
        public long CreatedAtUtcTicks { get; set; }
        public long ExpiresAtUtcTicks { get; set; }
        public bool Pinned { get; set; }

        public DateTime CreatedAtUtc
        {
            get { return new DateTime(CreatedAtUtcTicks, DateTimeKind.Utc); }
        }

        public DateTime ExpiresAtUtc
        {
            get { return new DateTime(ExpiresAtUtcTicks, DateTimeKind.Utc); }
        }
    }

    public class AppSettings
    {
        public int TtlMinutes { get; set; }
        public int MaxSnips { get; set; }
        public string SnipHotkey { get; set; }
        public string ToggleHotkey { get; set; }
        public bool AutoCopy { get; set; }
        public bool AlwaysOnTop { get; set; }
        public bool ClearOnExit { get; set; }

        public static AppSettings CreateDefault()
        {
            AppSettings s = new AppSettings();
            s.TtlMinutes = 60;
            s.MaxSnips = 25;
            s.SnipHotkey = "Ctrl+Alt+S";
            s.ToggleHotkey = "Ctrl+Alt+X";
            s.AutoCopy = true;
            s.AlwaysOnTop = false;
            s.ClearOnExit = false;
            return s;
        }
    }

    public class HotkeyDefinition
    {
        public string Name { get; set; }
        public uint Modifiers { get; set; }
        public uint VirtualKey { get; set; }

        public HotkeyDefinition(string name, uint modifiers, uint virtualKey)
        {
            Name = name;
            Modifiers = modifiers;
            VirtualKey = virtualKey;
        }
    }
}
