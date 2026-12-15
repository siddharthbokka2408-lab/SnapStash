using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace SnapStashDesktop
{
    public class VaultManager
    {
        private readonly object _sync = new object();
        private readonly string _rootDir;
        private readonly string _cacheDir;
        private readonly string _indexPath;
        private readonly string _settingsPath;
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

        private List<SnipItem> _items = new List<SnipItem>();
        private AppSettings _settings;

        public event EventHandler VaultChanged;

        public VaultManager()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            _rootDir = Path.Combine(localAppData, "SnapStash");
            _cacheDir = Path.Combine(_rootDir, "cache");
            _indexPath = Path.Combine(_rootDir, "index.json");
            _settingsPath = Path.Combine(_rootDir, "settings.json");

            Directory.CreateDirectory(_rootDir);
            Directory.CreateDirectory(_cacheDir);

            LoadFromDisk();
            PruneExpiredInternal();
        }

        public string CacheDirectory
        {
            get { return _cacheDir; }
        }

        public AppSettings GetSettings()
        {
            lock (_sync)
            {
                return CloneSettings(_settings);
            }
        }

        public void SaveSettings(AppSettings next)
        {
            lock (_sync)
            {
                _settings = SanitizeSettings(next);
                PersistSettings();
                EnforceCapInternal();
                PersistIndex();
            }
            RaiseVaultChanged();
        }

        public List<SnipItem> ListSnips(string searchQuery)
        {
            bool changed = false;
            List<SnipItem> result;
            lock (_sync)
            {
                changed = PruneExpiredInternal();
                result = SnipStoreLogic.SearchSnips(_items, searchQuery);
            }
            if (changed) RaiseVaultChanged();
            return result;
        }

        public List<string> GetNameSuggestions(int maxCount)
        {
            lock (_sync)
            {
                return SnipStoreLogic.SuggestNextNames(_items, maxCount);
            }
        }

        public SnipItem AddSnip(Bitmap bitmap, string rawName)
        {
            if (bitmap == null) throw new ArgumentNullException("bitmap");

            SnipItem item;
            lock (_sync)
            {
                PruneExpiredInternal();
                DateTime nowUtc = DateTime.UtcNow;
                DateTime nowLocal = DateTime.Now;
                int ttl = SnipStoreLogic.ClampTtlMinutes(_settings.TtlMinutes);

                string id = Guid.NewGuid().ToString("N");
                string filePath = Path.Combine(_cacheDir, id + ".png");
                bitmap.Save(filePath, ImageFormat.Png);

                FileInfo fi = new FileInfo(filePath);
                item = new SnipItem();
                item.Id = id;
                item.Name = SnipStoreLogic.SanitizeName(rawName, nowLocal);
                item.FilePath = filePath;
                item.Width = bitmap.Width;
                item.Height = bitmap.Height;
                item.SizeBytes = fi.Exists ? fi.Length : 0;
                item.CreatedAtUtcTicks = nowUtc.Ticks;
                item.ExpiresAtUtcTicks = nowUtc.AddMinutes(ttl).Ticks;
                item.Pinned = false;

                _items.Add(item);
                EnforceCapInternal();
                PersistIndex();
            }

            RaiseVaultChanged();
            return item;
        }

        public bool RenameSnip(string id, string newName)
        {
            bool updated = false;
            lock (_sync)
            {
                SnipItem target = FindById(id);
                if (target != null)
                {
                    target.Name = SnipStoreLogic.SanitizeName(newName, DateTime.Now);
                    PersistIndex();
                    updated = true;
                }
            }
            if (updated) RaiseVaultChanged();
            return updated;
        }

        public bool TogglePin(string id)
        {
            bool updated = false;
            lock (_sync)
            {
                SnipItem target = FindById(id);
                if (target != null)
                {
                    target.Pinned = !target.Pinned;
                    if (!target.Pinned && DateTime.UtcNow.Ticks >= target.ExpiresAtUtcTicks)
                    {
                        int ttl = SnipStoreLogic.ClampTtlMinutes(_settings.TtlMinutes);
                        target.ExpiresAtUtcTicks = DateTime.UtcNow.AddMinutes(ttl).Ticks;
                    }
                    PersistIndex();
                    updated = true;
                }
            }
            if (updated) RaiseVaultChanged();
            return updated;
        }

        public bool ExtendSnip(string id, int extraMinutes)
        {
            bool updated = false;
            lock (_sync)
            {
                SnipItem target = FindById(id);
                if (target != null)
                {
                    DateTime baseUtc = DateTime.UtcNow;
                    if (target.ExpiresAtUtcTicks > baseUtc.Ticks)
                    {
                        baseUtc = new DateTime(target.ExpiresAtUtcTicks, DateTimeKind.Utc);
                    }
                    DateTime maxAllowed = DateTime.UtcNow.AddMinutes(SnipStoreLogic.MaxTtlMinutes);
                    DateTime nextExp = baseUtc.AddMinutes(extraMinutes);
                    if (nextExp > maxAllowed) nextExp = maxAllowed;

                    target.Pinned = false;
                    target.ExpiresAtUtcTicks = nextExp.Ticks;
                    PersistIndex();
                    updated = true;
                }
            }
            if (updated) RaiseVaultChanged();
            return updated;
        }

        public bool DeleteSnip(string id)
        {
            bool removed = false;
            lock (_sync)
            {
                SnipItem target = FindById(id);
                if (target != null)
                {
                    TryDeleteFile(target.FilePath);
                    _items.Remove(target);
                    PersistIndex();
                    removed = true;
                }
            }
            if (removed) RaiseVaultChanged();
            return removed;
        }

        public int ClearAll(bool includePinned)
        {
            int count = 0;
            lock (_sync)
            {
                List<SnipItem> remaining = new List<SnipItem>();
                foreach (SnipItem item in _items)
                {
                    if (includePinned || !item.Pinned)
                    {
                        TryDeleteFile(item.FilePath);
                        count++;
                    }
                    else
                    {
                        remaining.Add(item);
                    }
                }
                _items = remaining;
                PersistIndex();
            }
            if (count > 0) RaiseVaultChanged();
            return count;
        }

        public int PruneExpired()
        {
            int removed = 0;
            lock (_sync)
            {
                int before = _items.Count;
                if (PruneExpiredInternal())
                {
                    removed = before - _items.Count;
                }
            }
            if (removed > 0) RaiseVaultChanged();
            return removed;
        }

        public void GetTotals(out int count, out long totalBytes)
        {
            lock (_sync)
            {
                count = _items.Count;
                totalBytes = 0;
                foreach (SnipItem item in _items)
                {
                    totalBytes += item.SizeBytes;
                }
            }
        }

        private SnipItem FindById(string id)
        {
            return _items.FirstOrDefault(delegate(SnipItem x) { return x.Id == id; });
        }

        private bool PruneExpiredInternal()
        {
            DateTime nowUtc = DateTime.UtcNow;
            List<SnipItem> expired = SnipStoreLogic.SelectExpiredItems(_items, nowUtc);
            bool changed = false;

            foreach (SnipItem item in expired)
            {
                TryDeleteFile(item.FilePath);
                _items.Remove(item);
                changed = true;
            }

            // Also drop orphaned entries whose backing cache file is gone
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                if (string.IsNullOrEmpty(_items[i].FilePath) || !File.Exists(_items[i].FilePath))
                {
                    _items.RemoveAt(i);
                    changed = true;
                }
            }

            if (changed)
            {
                PersistIndex();
            }
            return changed;
        }

        private void EnforceCapInternal()
        {
            List<SnipItem> evict = SnipStoreLogic.SelectEvictionItems(_items, _settings.MaxSnips);
            foreach (SnipItem item in evict)
            {
                TryDeleteFile(item.FilePath);
                _items.Remove(item);
            }
        }

        private void LoadFromDisk()
        {
            lock (_sync)
            {
                _settings = AppSettings.CreateDefault();
                if (File.Exists(_settingsPath))
                {
                    try
                    {
                        string raw = File.ReadAllText(_settingsPath);
                        AppSettings loaded = _json.Deserialize<AppSettings>(raw);
                        if (loaded != null)
                        {
                            _settings = SanitizeSettings(loaded);
                        }
                    }
                    catch
                    {
                        _settings = AppSettings.CreateDefault();
                    }
                }

                _items = new List<SnipItem>();
                if (File.Exists(_indexPath))
                {
                    try
                    {
                        string rawIdx = File.ReadAllText(_indexPath);
                        List<SnipItem> loadedItems = _json.Deserialize<List<SnipItem>>(rawIdx);
                        if (loadedItems != null)
                        {
                            _items = loadedItems;
                        }
                    }
                    catch
                    {
                        _items = new List<SnipItem>();
                    }
                }
            }
        }

        private void PersistIndex()
        {
            try
            {
                string json = _json.Serialize(_items);
                File.WriteAllText(_indexPath, json);
            }
            catch
            {
                // Ignore transient disk write failures
            }
        }

        private void PersistSettings()
        {
            try
            {
                string json = _json.Serialize(_settings);
                File.WriteAllText(_settingsPath, json);
            }
            catch
            {
                // Ignore transient disk write failures
            }
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Ignore locked file errors
            }
        }

        private static AppSettings SanitizeSettings(AppSettings s)
        {
            AppSettings clean = AppSettings.CreateDefault();
            if (s == null) return clean;
            clean.TtlMinutes = SnipStoreLogic.ClampTtlMinutes(s.TtlMinutes);
            clean.MaxSnips = SnipStoreLogic.ClampMaxSnips(s.MaxSnips);
            clean.SnipHotkey = string.IsNullOrEmpty(s.SnipHotkey) ? "Ctrl+Alt+S" : s.SnipHotkey;
            clean.ToggleHotkey = string.IsNullOrEmpty(s.ToggleHotkey) ? "Ctrl+Alt+X" : s.ToggleHotkey;
            clean.AutoCopy = s.AutoCopy;
            clean.AlwaysOnTop = s.AlwaysOnTop;
            clean.ClearOnExit = s.ClearOnExit;
            return clean;
        }

        private static AppSettings CloneSettings(AppSettings s)
        {
            AppSettings copy = new AppSettings();
            copy.TtlMinutes = s.TtlMinutes;
            copy.MaxSnips = s.MaxSnips;
            copy.SnipHotkey = s.SnipHotkey;
            copy.ToggleHotkey = s.ToggleHotkey;
            copy.AutoCopy = s.AutoCopy;
            copy.AlwaysOnTop = s.AlwaysOnTop;
            copy.ClearOnExit = s.ClearOnExit;
            return copy;
        }

        private void RaiseVaultChanged()
        {
            EventHandler handler = VaultChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }
    }
}
