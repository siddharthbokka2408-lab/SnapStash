using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace SnapStashDesktop
{
    public class MainWindow : Window
    {
        private readonly VaultManager _vault;
        private readonly Action _onStartSnip;
        private readonly Action _onSettingsApplied;
        private readonly Action _onExitRequested;
        private readonly DispatcherTimer _tickTimer;

        private readonly TextBlock _summaryText;
        private readonly Button _pinTopBtn;
        private readonly Button _settingsBtn;
        private readonly Button _clearBtn;
        private readonly Button _snipBtn;
        private readonly TextBox _searchBox;
        private readonly TextBlock _searchHint;
        private readonly ScrollViewer _feedScroll;
        private readonly StackPanel _cardsPanel;
        private readonly Border _emptyPanel;
        private readonly ScrollViewer _settingsScroll;
        private readonly TextBlock _statusBar;

        // Settings controls
        private Slider _ttlSlider;
        private TextBlock _ttlValueText;
        private Slider _limitSlider;
        private TextBlock _limitValueText;
        private ComboBox _snipHotkeyCombo;
        private ComboBox _toggleHotkeyCombo;
        private CheckBox _autoCopyCheck;
        private CheckBox _clearOnExitCheck;
        private CheckBox _startWithWindowsCheck;

        private bool _settingsOpen;
        private bool _clearConfirming;
        private DateTime _clearConfirmUntil;
        private IntPtr _previousForegroundHwnd = IntPtr.Zero;
        private System.Windows.Point _dragStartPoint;
        private bool _dragCandidate;

        public MainWindow(
            VaultManager vault,
            Action onStartSnip,
            Action onSettingsApplied,
            Action onExitRequested)
        {
            _vault = vault;
            _onStartSnip = onStartSnip;
            _onSettingsApplied = onSettingsApplied;
            _onExitRequested = onExitRequested;

            Title = "SnapStash v2 — Ephemeral Desktop Toolkit";
            Width = 490;
            Height = 650;
            MinWidth = 410;
            MinHeight = 480;
            Background = BrushFromHex("#0D1117");
            Foreground = BrushFromHex("#F3F6FB");
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Action + Search
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Body
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Status bar

            // 1. Header
            Border header = new Border();
            header.Background = BrushFromHex("#151B24");
            header.BorderBrush = BrushFromHex("#242E3D");
            header.BorderThickness = new Thickness(0, 0, 0, 1);
            header.Padding = new Thickness(14, 10, 14, 10);

            Grid headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel brandCol = new StackPanel();
            StackPanel titleRow = new StackPanel { Orientation = Orientation.Horizontal };
            TextBlock brandTitle = new TextBlock
            {
                Text = "SnapStash v2",
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Foreground = BrushFromHex("#F3F6FB")
            };
            Border badge = new Border
            {
                Background = BrushFromHex("#12352B"),
                BorderBrush = BrushFromHex("#10B981"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(5, 1, 5, 1),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            badge.Child = new TextBlock
            {
                Text = "DESKTOP",
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = BrushFromHex("#10B981")
            };
            titleRow.Children.Add(brandTitle);
            titleRow.Children.Add(badge);
            brandCol.Children.Add(titleRow);

            _summaryText = new TextBlock
            {
                Text = "0 snips • 0 B",
                FontSize = 11.5,
                Foreground = BrushFromHex("#9AA5B5"),
                Margin = new Thickness(0, 2, 0, 0)
            };
            brandCol.Children.Add(_summaryText);
            Grid.SetColumn(brandCol, 0);
            headerGrid.Children.Add(brandCol);

            StackPanel headerBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _pinTopBtn = MakeHeaderButton("On Top", "Keep SnapStash floating above other windows");
            _pinTopBtn.Click += delegate
            {
                AppSettings s = _vault.GetSettings();
                s.AlwaysOnTop = !s.AlwaysOnTop;
                _vault.SaveSettings(s);
                Topmost = s.AlwaysOnTop;
                UpdatePinTopButton(s.AlwaysOnTop);
            };

            _settingsBtn = MakeHeaderButton("Settings", "Configure timer (5m-24h), snip limit (15-50), and hotkeys");
            _settingsBtn.Margin = new Thickness(6, 0, 0, 0);
            _settingsBtn.Click += delegate
            {
                ToggleSettings(!_settingsOpen);
            };

            _clearBtn = MakeHeaderButton("Clear", "Delete all temporary snips");
            _clearBtn.Margin = new Thickness(6, 0, 0, 0);
            _clearBtn.Foreground = BrushFromHex("#FCA5A5");
            _clearBtn.BorderBrush = BrushFromHex("#4B252B");
            _clearBtn.Click += OnClearAllClicked;

            headerBtns.Children.Add(_pinTopBtn);
            headerBtns.Children.Add(_settingsBtn);
            headerBtns.Children.Add(_clearBtn);
            Grid.SetColumn(headerBtns, 1);
            headerGrid.Children.Add(headerBtns);

            header.Child = headerGrid;
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // 2. Capture & Search Toolbar
            Border toolbar = new Border();
            toolbar.Background = BrushFromHex("#10151D");
            toolbar.BorderBrush = BrushFromHex("#242E3D");
            toolbar.BorderThickness = new Thickness(0, 0, 0, 1);
            toolbar.Padding = new Thickness(14, 10, 14, 10);

            StackPanel toolStack = new StackPanel();
            Grid actionRow = new Grid();
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _snipBtn = new Button
            {
                Content = "Snip Screen Region (Ctrl+Alt+S)",
                Height = 34,
                FontWeight = FontWeights.Bold,
                FontSize = 12.5,
                Background = BrushFromHex("#10B981"),
                Foreground = BrushFromHex("#062118"),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Padding = new Thickness(12, 0, 12, 0)
            };
            _snipBtn.Click += delegate
            {
                if (_onStartSnip != null) _onStartSnip();
            };
            Grid.SetColumn(_snipBtn, 0);
            actionRow.Children.Add(_snipBtn);

            Button pasteClipBtn = new Button
            {
                Content = "+ Clipboard",
                Height = 34,
                Margin = new Thickness(8, 0, 0, 0),
                Padding = new Thickness(12, 0, 12, 0),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Background = BrushFromHex("#1F2937"),
                Foreground = BrushFromHex("#F3F6FB"),
                BorderBrush = BrushFromHex("#374151"),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                ToolTip = "Save image currently on Windows clipboard (or press Ctrl+V)"
            };
            pasteClipBtn.Click += delegate
            {
                ImportFromClipboard();
            };
            Grid.SetColumn(pasteClipBtn, 1);
            actionRow.Children.Add(pasteClipBtn);

            toolStack.Children.Add(actionRow);

            // Search Box
            Grid searchGrid = new Grid { Margin = new Thickness(0, 9, 0, 0) };
            _searchBox = new TextBox
            {
                Height = 33,
                Padding = new Thickness(10, 6, 65, 6),
                FontSize = 13,
                Background = BrushFromHex("#0D1117"),
                Foreground = BrushFromHex("#F3F6FB"),
                CaretBrush = BrushFromHex("#10B981"),
                BorderBrush = BrushFromHex("#303B4E"),
                BorderThickness = new Thickness(1)
            };
            _searchBox.TextChanged += delegate
            {
                _searchHint.Visibility = string.IsNullOrEmpty(_searchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
                RefreshCards();
            };
            _searchBox.KeyDown += OnSearchKeyDown;

            _searchHint = new TextBlock
            {
                Text = "Search snips by name (e.g. agy-1, c-1) — Enter copies top match",
                Foreground = BrushFromHex("#6E7A8C"),
                FontSize = 12,
                IsHitTestVisible = false,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(11, 0, 0, 0)
            };

            Button clearSearchBtn = new Button
            {
                Content = "Reset",
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0),
                Padding = new Thickness(7, 2, 7, 2),
                FontSize = 11,
                Background = BrushFromHex("#1F2937"),
                Foreground = BrushFromHex("#9AA5B5"),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            clearSearchBtn.Click += delegate
            {
                _searchBox.Text = "";
                _searchBox.Focus();
            };

            searchGrid.Children.Add(_searchBox);
            searchGrid.Children.Add(_searchHint);
            searchGrid.Children.Add(clearSearchBtn);
            toolStack.Children.Add(searchGrid);

            toolbar.Child = toolStack;
            Grid.SetRow(toolbar, 1);
            root.Children.Add(toolbar);

            // 3. Body: Feed + Empty + Settings
            Grid bodyGrid = new Grid();

            _feedScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(14, 12, 14, 12)
            };
            StackPanel feedWrap = new StackPanel();

            _emptyPanel = new Border
            {
                Background = BrushFromHex("#151B24"),
                BorderBrush = BrushFromHex("#242E3D"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(20),
                Margin = new Thickness(0, 18, 0, 0),
                Visibility = Visibility.Collapsed
            };
            StackPanel emptyStack = new StackPanel();
            emptyStack.Children.Add(new TextBlock
            {
                Text = "No temporary snapshots yet",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushFromHex("#F3F6FB"),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            emptyStack.Children.Add(new TextBlock
            {
                Text = "Press Ctrl+Alt+S anywhere on Windows (VS Code, Terminal, Antigravity, Claude, Chrome) to snip & name a snapshot. Search by name and press Enter to copy.",
                FontSize = 12,
                Foreground = BrushFromHex("#9AA5B5"),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 8, 0, 0)
            });
            _emptyPanel.Child = emptyStack;
            feedWrap.Children.Add(_emptyPanel);

            _cardsPanel = new StackPanel();
            feedWrap.Children.Add(_cardsPanel);
            _feedScroll.Content = feedWrap;

            _settingsScroll = BuildSettingsPanel();
            _settingsScroll.Visibility = Visibility.Collapsed;

            bodyGrid.Children.Add(_feedScroll);
            bodyGrid.Children.Add(_settingsScroll);
            Grid.SetRow(bodyGrid, 2);
            root.Children.Add(bodyGrid);

            // 4. Status Bar
            Border footer = new Border
            {
                Background = BrushFromHex("#151B24"),
                BorderBrush = BrushFromHex("#242E3D"),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(14, 6, 14, 6)
            };
            _statusBar = new TextBlock
            {
                Text = "Ready • Auto-expiring desktop cache active",
                FontSize = 11,
                Foreground = BrushFromHex("#9AA5B5")
            };
            footer.Child = _statusBar;
            Grid.SetRow(footer, 3);
            root.Children.Add(footer);

            Content = root;

            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.V && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && !_searchBox.IsFocused)
                {
                    ImportFromClipboard();
                    e.Handled = true;
                }
                else if (e.Key == Key.Escape)
                {
                    if (_settingsOpen)
                    {
                        ToggleSettings(false);
                    }
                    else if (!string.IsNullOrEmpty(_searchBox.Text))
                    {
                        _searchBox.Text = "";
                    }
                    else
                    {
                        Hide();
                    }
                    e.Handled = true;
                }
            };

            Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                // Minimize to tray instead of killing hotkeys/background timer
                e.Cancel = true;
                Hide();
            };

            _vault.VaultChanged += delegate
            {
                Dispatcher.BeginInvoke(new Action(RefreshAll));
            };

            _tickTimer = new DispatcherTimer();
            _tickTimer.Interval = TimeSpan.FromSeconds(5);
            _tickTimer.Tick += delegate
            {
                _vault.PruneExpired();
                RefreshAll();
            };
            _tickTimer.Start();

            RefreshAll();
        }

        public void ShowAndFocusSearch(IntPtr previousHwnd)
        {
            if (previousHwnd != IntPtr.Zero)
            {
                _previousForegroundHwnd = previousHwnd;
            }
            if (!IsVisible) Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            RefreshAll();
            _searchBox.Focus();
            _searchBox.SelectAll();
        }

        public void SetStatus(string text)
        {
            _statusBar.Text = text;
        }

        private ScrollViewer BuildSettingsPanel()
        {
            ScrollViewer sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(14)
            };
            StackPanel sp = new StackPanel();

            Grid topRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            topRow.Children.Add(new TextBlock
            {
                Text = "Toolkit Settings",
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Foreground = BrushFromHex("#F3F6FB"),
                VerticalAlignment = VerticalAlignment.Center
            });
            Button doneBtn = MakeHeaderButton("Done", "Return to snapshot feed");
            doneBtn.HorizontalAlignment = HorizontalAlignment.Right;
            doneBtn.Click += delegate { ToggleSettings(false); };
            topRow.Children.Add(doneBtn);
            sp.Children.Add(topRow);

            // TTL 5 min - 24 hrs
            Border ttlCard = MakeSettingCard();
            StackPanel ttlStack = new StackPanel();
            Grid ttlHeader = new Grid();
            ttlHeader.Children.Add(new TextBlock
            {
                Text = "Temporary Retention Timer (5 min – 24 hrs)",
                FontWeight = FontWeights.SemiBold,
                FontSize = 12.5,
                Foreground = BrushFromHex("#F3F6FB")
            });
            _ttlValueText = new TextBlock
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                FontWeight = FontWeights.Bold,
                FontSize = 12.5,
                Foreground = BrushFromHex("#10B981")
            };
            ttlHeader.Children.Add(_ttlValueText);
            ttlStack.Children.Add(ttlHeader);

            _ttlSlider = new Slider
            {
                Minimum = SnipStoreLogic.MinTtlMinutes,
                Maximum = SnipStoreLogic.MaxTtlMinutes,
                TickFrequency = 5,
                IsSnapToTickEnabled = true,
                Margin = new Thickness(0, 8, 0, 6)
            };
            _ttlSlider.ValueChanged += delegate
            {
                int val = (int)Math.Round(_ttlSlider.Value);
                _ttlValueText.Text = FormatDurationLabel(val);
            };
            ttlStack.Children.Add(_ttlSlider);

            WrapPanel ttlChips = new WrapPanel();
            int[] ttlPresets = new int[] { 5, 15, 30, 60, 180, 360, 720, 1440 };
            foreach (int p in ttlPresets)
            {
                int mins = p;
                Button chip = MakePresetChip(FormatDurationLabel(mins));
                chip.Click += delegate { _ttlSlider.Value = mins; };
                ttlChips.Children.Add(chip);
            }
            ttlStack.Children.Add(ttlChips);
            ttlCard.Child = ttlStack;
            sp.Children.Add(ttlCard);

            // Snippet Limit 15 - 50
            Border limitCard = MakeSettingCard();
            StackPanel limitStack = new StackPanel();
            Grid limitHeader = new Grid();
            limitHeader.Children.Add(new TextBlock
            {
                Text = "Max Stored Snippets (15 – 50)",
                FontWeight = FontWeights.SemiBold,
                FontSize = 12.5,
                Foreground = BrushFromHex("#F3F6FB")
            });
            _limitValueText = new TextBlock
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                FontWeight = FontWeights.Bold,
                FontSize = 12.5,
                Foreground = BrushFromHex("#10B981")
            };
            limitHeader.Children.Add(_limitValueText);
            limitStack.Children.Add(limitHeader);

            _limitSlider = new Slider
            {
                Minimum = SnipStoreLogic.MinMaxSnips,
                Maximum = SnipStoreLogic.MaxMaxSnips,
                TickFrequency = 1,
                IsSnapToTickEnabled = true,
                Margin = new Thickness(0, 8, 0, 6)
            };
            _limitSlider.ValueChanged += delegate
            {
                _limitValueText.Text = ((int)Math.Round(_limitSlider.Value)).ToString(CultureInfo.InvariantCulture) + " snips";
            };
            limitStack.Children.Add(_limitSlider);

            WrapPanel limitChips = new WrapPanel();
            int[] capPresets = new int[] { 15, 20, 25, 30, 40, 50 };
            foreach (int c in capPresets)
            {
                int cap = c;
                Button chip = MakePresetChip(cap.ToString(CultureInfo.InvariantCulture));
                chip.Click += delegate { _limitSlider.Value = cap; };
                limitChips.Children.Add(chip);
            }
            limitStack.Children.Add(limitChips);
            limitCard.Child = limitStack;
            sp.Children.Add(limitCard);

            // Hotkeys Card
            Border hkCard = MakeSettingCard();
            StackPanel hkStack = new StackPanel();
            hkStack.Children.Add(new TextBlock
            {
                Text = "Global Shortcuts (works in any desktop app)",
                FontWeight = FontWeights.SemiBold,
                FontSize = 12.5,
                Foreground = BrushFromHex("#F3F6FB"),
                Margin = new Thickness(0, 0, 0, 8)
            });

            Grid hkGrid = new Grid();
            hkGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hkGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hkGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            hkGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            TextBlock lblSnip = new TextBlock { Text = "Snip Screen Region:", Foreground = BrushFromHex("#9AA5B5"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 8) };
            _snipHotkeyCombo = new ComboBox { Width = 155, Margin = new Thickness(0, 0, 0, 8) };
            foreach (string key in Win32Interop.SnipPresets.Keys) _snipHotkeyCombo.Items.Add(key);

            TextBlock lblToggle = new TextBlock { Text = "Open SnapStash Search:", Foreground = BrushFromHex("#9AA5B5"), VerticalAlignment = VerticalAlignment.Center };
            _toggleHotkeyCombo = new ComboBox { Width = 155 };
            foreach (string key in Win32Interop.TogglePresets.Keys) _toggleHotkeyCombo.Items.Add(key);

            Grid.SetRow(lblSnip, 0); Grid.SetColumn(lblSnip, 0);
            Grid.SetRow(_snipHotkeyCombo, 0); Grid.SetColumn(_snipHotkeyCombo, 1);
            Grid.SetRow(lblToggle, 1); Grid.SetColumn(lblToggle, 0);
            Grid.SetRow(_toggleHotkeyCombo, 1); Grid.SetColumn(_toggleHotkeyCombo, 1);

            hkGrid.Children.Add(lblSnip);
            hkGrid.Children.Add(_snipHotkeyCombo);
            hkGrid.Children.Add(lblToggle);
            hkGrid.Children.Add(_toggleHotkeyCombo);
            hkStack.Children.Add(hkGrid);
            hkCard.Child = hkStack;
            sp.Children.Add(hkCard);

            // Behavior Toggles
            Border behCard = MakeSettingCard();
            StackPanel behStack = new StackPanel();
            _autoCopyCheck = new CheckBox
            {
                Content = "Auto-copy image to clipboard right after naming",
                Foreground = BrushFromHex("#F3F6FB"),
                Margin = new Thickness(0, 0, 0, 8)
            };
            _clearOnExitCheck = new CheckBox
            {
                Content = "Delete all unpinned snips when exiting SnapStash",
                Foreground = BrushFromHex("#F3F6FB"),
                Margin = new Thickness(0, 0, 0, 8)
            };
            _startWithWindowsCheck = new CheckBox
            {
                Content = "Start with Windows automatically (quietly in System Tray)",
                Foreground = BrushFromHex("#F3F6FB")
            };
            behStack.Children.Add(_autoCopyCheck);
            behStack.Children.Add(_clearOnExitCheck);
            behStack.Children.Add(_startWithWindowsCheck);
            behCard.Child = behStack;
            sp.Children.Add(behCard);

            // Save Settings + Exit buttons
            Grid saveRow = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            Button exitBtn = new Button
            {
                Content = "Exit SnapStash App",
                HorizontalAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(12, 8, 12, 8),
                Background = BrushFromHex("#1F1418"),
                Foreground = BrushFromHex("#FCA5A5"),
                BorderBrush = BrushFromHex("#5B252E"),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
            exitBtn.Click += delegate
            {
                if (_onExitRequested != null) _onExitRequested();
            };

            Button applyBtn = new Button
            {
                Content = "Save Settings",
                HorizontalAlignment = HorizontalAlignment.Right,
                Padding = new Thickness(16, 8, 16, 8),
                FontWeight = FontWeights.Bold,
                Background = BrushFromHex("#10B981"),
                Foreground = BrushFromHex("#062118"),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            applyBtn.Click += delegate
            {
                AppSettings s = _vault.GetSettings();
                s.TtlMinutes = (int)Math.Round(_ttlSlider.Value);
                s.MaxSnips = (int)Math.Round(_limitSlider.Value);
                if (_snipHotkeyCombo.SelectedItem != null) s.SnipHotkey = _snipHotkeyCombo.SelectedItem.ToString();
                if (_toggleHotkeyCombo.SelectedItem != null) s.ToggleHotkey = _toggleHotkeyCombo.SelectedItem.ToString();
                s.AutoCopy = _autoCopyCheck.IsChecked == true;
                s.ClearOnExit = _clearOnExitCheck.IsChecked == true;
                StartupManager.SetStartupEnabled(_startWithWindowsCheck.IsChecked == true);
                _vault.SaveSettings(s);
                if (_onSettingsApplied != null) _onSettingsApplied();
                ToggleSettings(false);
                SetStatus("Settings saved (" + FormatDurationLabel(s.TtlMinutes) + ", max " + s.MaxSnips + " snips)");
            };

            saveRow.Children.Add(exitBtn);
            saveRow.Children.Add(applyBtn);
            sp.Children.Add(saveRow);

            sv.Content = sp;
            return sv;
        }

        private void ToggleSettings(bool open)
        {
            _settingsOpen = open;
            if (open)
            {
                AppSettings s = _vault.GetSettings();
                _ttlSlider.Value = SnipStoreLogic.ClampTtlMinutes(s.TtlMinutes);
                _ttlValueText.Text = FormatDurationLabel(s.TtlMinutes);
                _limitSlider.Value = SnipStoreLogic.ClampMaxSnips(s.MaxSnips);
                _limitValueText.Text = s.MaxSnips.ToString(CultureInfo.InvariantCulture) + " snips";
                _snipHotkeyCombo.SelectedItem = s.SnipHotkey;
                _toggleHotkeyCombo.SelectedItem = s.ToggleHotkey;
                _autoCopyCheck.IsChecked = s.AutoCopy;
                _clearOnExitCheck.IsChecked = s.ClearOnExit;
                _startWithWindowsCheck.IsChecked = StartupManager.IsStartupEnabled();
            }
            _settingsScroll.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            _feedScroll.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        }

        private void RefreshAll()
        {
            AppSettings s = _vault.GetSettings();
            Topmost = s.AlwaysOnTop;
            UpdatePinTopButton(s.AlwaysOnTop);
            _snipBtn.Content = "Snip Screen Region (" + s.SnipHotkey + ")";

            int count;
            long bytes;
            _vault.GetTotals(out count, out bytes);
            _summaryText.Text = count + " / " + s.MaxSnips + " snips  •  " +
                SnipStoreLogic.FormatBytes(bytes) + "  •  TTL " + FormatDurationLabel(s.TtlMinutes);

            RefreshCards();
        }

        private void RefreshCards()
        {
            List<SnipItem> items = _vault.ListSnips(_searchBox.Text);
            _cardsPanel.Children.Clear();

            if (items.Count == 0)
            {
                _emptyPanel.Visibility = Visibility.Visible;
                TextBlock emptyTitle = ((StackPanel)_emptyPanel.Child).Children[0] as TextBlock;
                if (emptyTitle != null)
                {
                    emptyTitle.Text = string.IsNullOrWhiteSpace(_searchBox.Text)
                        ? "No temporary snapshots yet"
                        : "No snips matching \"" + _searchBox.Text.Trim() + "\"";
                }
                return;
            }

            _emptyPanel.Visibility = Visibility.Collapsed;
            DateTime nowUtc = DateTime.UtcNow;

            foreach (SnipItem item in items)
            {
                _cardsPanel.Children.Add(BuildSnipCard(item, nowUtc));
            }
        }

        private Border BuildSnipCard(SnipItem item, DateTime nowUtc)
        {
            SnipItem current = item;

            Border card = new Border
            {
                Background = BrushFromHex("#151B24"),
                BorderBrush = BrushFromHex(current.Pinned ? "#10B981" : "#242E3D"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Margin = new Thickness(0, 0, 0, 10),
                Padding = new Thickness(10)
            };

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Thumbnail (also supports drag-out FileDrop!)
            Border thumbBorder = new Border
            {
                Width = 104,
                Height = 72,
                CornerRadius = new CornerRadius(6),
                Background = BrushFromHex("#090D13"),
                BorderBrush = BrushFromHex("#2C384B"),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 12, 0),
                Cursor = Cursors.Hand,
                ToolTip = "Click to copy • Drag into any app or browser"
            };
            System.Windows.Controls.Image thumb = new System.Windows.Controls.Image
            {
                Stretch = Stretch.Uniform,
                Source = LoadUnlockedImage(current.FilePath)
            };
            thumbBorder.Child = thumb;
            thumbBorder.PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                _dragStartPoint = e.GetPosition(null);
                _dragCandidate = true;
            };
            thumbBorder.PreviewMouseMove += delegate(object s, MouseEventArgs e)
            {
                if (_dragCandidate && e.LeftButton == MouseButtonState.Pressed)
                {
                    Vector diff = _dragStartPoint - e.GetPosition(null);
                    if (Math.Abs(diff.X) > 6 || Math.Abs(diff.Y) > 6)
                    {
                        _dragCandidate = false;
                        if (File.Exists(current.FilePath))
                        {
                            DataObject data = new DataObject(DataFormats.FileDrop, new string[] { current.FilePath });
                            DragDrop.DoDragDrop(thumbBorder, data, DragDropEffects.Copy);
                        }
                    }
                }
            };
            thumbBorder.MouseLeftButtonUp += delegate
            {
                if (_dragCandidate)
                {
                    _dragCandidate = false;
                    CopySnipAndOptionallyReturn(current, false);
                }
            };
            Grid.SetColumn(thumbBorder, 0);
            grid.Children.Add(thumbBorder);

            // Right column
            StackPanel info = new StackPanel();

            Grid titleRow = new Grid();
            TextBlock nameBlock = new TextBlock
            {
                Text = current.Name,
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = BrushFromHex("#F3F6FB"),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Border ttlBadge = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = BrushFromHex(current.Pinned ? "#12352B" : "#1F2937"),
                BorderBrush = BrushFromHex(current.Pinned ? "#10B981" : "#374151"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(7, 1, 7, 1)
            };
            ttlBadge.Child = new TextBlock
            {
                Text = SnipStoreLogic.FormatTimeLeft(current, nowUtc),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushFromHex(current.Pinned ? "#A7F3D0" : "#E5E7EB")
            };
            titleRow.Children.Add(nameBlock);
            titleRow.Children.Add(ttlBadge);
            info.Children.Add(titleRow);

            TextBlock meta = new TextBlock
            {
                Text = current.Width + "×" + current.Height + "  •  " +
                       SnipStoreLogic.FormatBytes(current.SizeBytes) + "  •  " +
                       current.CreatedAtUtc.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture),
                FontSize = 11,
                Foreground = BrushFromHex("#9AA5B5"),
                Margin = new Thickness(0, 2, 0, 8)
            };
            info.Children.Add(meta);

            // Action row
            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal };

            Button copyBtn = new Button
            {
                Content = "Copy",
                Height = 27,
                Padding = new Thickness(12, 0, 12, 0),
                FontSize = 11.5,
                FontWeight = FontWeights.Bold,
                Background = BrushFromHex("#10B981"),
                Foreground = BrushFromHex("#062118"),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            copyBtn.Click += delegate { CopySnipAndOptionallyReturn(current, false); };

            Button renameBtn = MakeCardButton("Rename", "Rename this snapshot for faster search");
            renameBtn.Click += delegate { PromptInlineRename(current); };

            Button pinBtn = MakeCardButton(current.Pinned ? "Pinned" : "Pin", "Pause auto-expiration");
            if (current.Pinned)
            {
                pinBtn.Background = BrushFromHex("#12352B");
                pinBtn.Foreground = BrushFromHex("#A7F3D0");
                pinBtn.BorderBrush = BrushFromHex("#10B981");
            }
            pinBtn.Click += delegate { _vault.TogglePin(current.Id); };

            Button plusBtn = MakeCardButton("+15m", "Extend lifetime by 15 minutes");
            plusBtn.Click += delegate
            {
                _vault.ExtendSnip(current.Id, 15);
                SetStatus("Extended \"" + current.Name + "\" by 15 minutes");
            };

            Button delBtn = MakeCardButton("✕", "Delete immediately");
            delBtn.Foreground = BrushFromHex("#FCA5A5");
            delBtn.Click += delegate { _vault.DeleteSnip(current.Id); };

            actions.Children.Add(copyBtn);
            actions.Children.Add(renameBtn);
            actions.Children.Add(pinBtn);
            actions.Children.Add(plusBtn);
            actions.Children.Add(delBtn);

            info.Children.Add(actions);
            Grid.SetColumn(info, 1);
            grid.Children.Add(info);

            card.Child = grid;
            return card;
        }

        private void PromptInlineRename(SnipItem item)
        {
            Window dlg = new Window
            {
                Title = "Rename Snapshot",
                Width = 340,
                Height = 135,
                WindowStyle = WindowStyle.ToolWindow,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                Background = BrushFromHex("#111827"),
                Foreground = BrushFromHex("#F3F6FB"),
                ResizeMode = ResizeMode.NoResize
            };

            StackPanel sp = new StackPanel { Margin = new Thickness(12) };
            TextBox tb = new TextBox
            {
                Text = item.Name,
                Padding = new Thickness(8, 6, 8, 6),
                Background = BrushFromHex("#0D1117"),
                Foreground = BrushFromHex("#F3F6FB"),
                BorderBrush = BrushFromHex("#374151")
            };
            tb.SelectAll();

            Button ok = new Button
            {
                Content = "Save Name",
                Margin = new Thickness(0, 10, 0, 0),
                Padding = new Thickness(12, 6, 12, 6),
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = BrushFromHex("#10B981"),
                Foreground = BrushFromHex("#062118"),
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0)
            };
            ok.Click += delegate
            {
                _vault.RenameSnip(item.Id, tb.Text);
                dlg.Close();
            };
            tb.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    _vault.RenameSnip(item.Id, tb.Text);
                    dlg.Close();
                }
            };

            sp.Children.Add(tb);
            sp.Children.Add(ok);
            dlg.Content = sp;
            dlg.Loaded += delegate { tb.Focus(); };
            dlg.ShowDialog();
        }

        private void OnSearchKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                List<SnipItem> matches = _vault.ListSnips(_searchBox.Text);
                if (matches.Count > 0)
                {
                    CopySnipAndOptionallyReturn(matches[0], !Topmost);
                }
                e.Handled = true;
            }
        }

        private void CopySnipAndOptionallyReturn(SnipItem item, bool hideAndRestoreFocus)
        {
            if (Win32Interop.CopyImageFileToClipboard(item.FilePath))
            {
                SetStatus("Copied \"" + item.Name + "\" to clipboard — press Ctrl+V to paste");
                if (hideAndRestoreFocus)
                {
                    Hide();
                    if (_previousForegroundHwnd != IntPtr.Zero)
                    {
                        Win32Interop.SetForegroundWindow(_previousForegroundHwnd);
                    }
                }
            }
            else
            {
                SetStatus("Could not copy \"" + item.Name + "\"");
            }
        }

        private void ImportFromClipboard()
        {
            try
            {
                if (System.Windows.Forms.Clipboard.ContainsImage())
                {
                    using (System.Drawing.Image img = System.Windows.Forms.Clipboard.GetImage())
                    {
                        if (img != null)
                        {
                            using (Bitmap bmp = new Bitmap(img))
                            {
                                NamePromptWindow prompt = new NamePromptWindow(bmp, _vault.GetNameSuggestions(5));
                                if (prompt.ShowDialog() == true)
                                {
                                    using (Bitmap finalBmp = prompt.FinalBitmap ?? ImageMarkup.CloneBitmap(bmp))
                                    {
                                        SnipItem saved = _vault.AddSnip(finalBmp, prompt.ChosenName);
                                        if (_vault.GetSettings().AutoCopy)
                                        {
                                            Win32Interop.CopyBitmapToClipboard(finalBmp);
                                        }
                                        SetStatus("Saved clipboard image as \"" + saved.Name + "\"");
                                    }
                                }
                                return;
                            }
                        }
                    }
                }
                SetStatus("No image currently on Windows clipboard");
            }
            catch
            {
                SetStatus("Failed to read image from clipboard");
            }
        }

        private void OnClearAllClicked(object sender, RoutedEventArgs e)
        {
            if (!_clearConfirming || DateTime.UtcNow > _clearConfirmUntil)
            {
                _clearConfirming = true;
                _clearConfirmUntil = DateTime.UtcNow.AddSeconds(2.5);
                _clearBtn.Content = "Confirm?";
                SetStatus("Click Clear again to delete all temporary snips");
                return;
            }

            _clearConfirming = false;
            _clearBtn.Content = "Clear";
            int removed = _vault.ClearAll(true);
            SetStatus("Cleared " + removed + " temporary snip(s)");
        }

        private void UpdatePinTopButton(bool isTop)
        {
            _pinTopBtn.Background = BrushFromHex(isTop ? "#12352B" : "#1F2937");
            _pinTopBtn.Foreground = BrushFromHex(isTop ? "#A7F3D0" : "#D1D5DB");
            _pinTopBtn.BorderBrush = BrushFromHex(isTop ? "#10B981" : "#374151");
        }

        private static BitmapSource LoadUnlockedImage(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return null;
            byte[] bytes = File.ReadAllBytes(filePath);
            using (MemoryStream ms = new MemoryStream(bytes))
            {
                BitmapImage bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.StreamSource = ms;
                bi.DecodePixelWidth = 240;
                bi.EndInit();
                bi.Freeze();
                return bi;
            }
        }

        private static string FormatDurationLabel(int mins)
        {
            if (mins < 60) return mins.ToString(CultureInfo.InvariantCulture) + "m";
            int hrs = mins / 60;
            int rem = mins % 60;
            if (rem == 0) return hrs.ToString(CultureInfo.InvariantCulture) + "h";
            return hrs.ToString(CultureInfo.InvariantCulture) + "h " + rem.ToString(CultureInfo.InvariantCulture) + "m";
        }

        private static Button MakeHeaderButton(string text, string tooltip)
        {
            return new Button
            {
                Content = text,
                Height = 28,
                Padding = new Thickness(9, 0, 9, 0),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Background = BrushFromHex("#1F2937"),
                Foreground = BrushFromHex("#D1D5DB"),
                BorderBrush = BrushFromHex("#374151"),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                ToolTip = tooltip
            };
        }

        private static Button MakeCardButton(string text, string tooltip)
        {
            return new Button
            {
                Content = text,
                Height = 27,
                Margin = new Thickness(6, 0, 0, 0),
                Padding = new Thickness(8, 0, 8, 0),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Background = BrushFromHex("#1F2937"),
                Foreground = BrushFromHex("#E5E7EB"),
                BorderBrush = BrushFromHex("#374151"),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                ToolTip = tooltip
            };
        }

        private static Border MakeSettingCard()
        {
            return new Border
            {
                Background = BrushFromHex("#151B24"),
                BorderBrush = BrushFromHex("#242E3D"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 0, 10)
            };
        }

        private static Button MakePresetChip(string text)
        {
            return new Button
            {
                Content = text,
                Margin = new Thickness(0, 0, 6, 4),
                Padding = new Thickness(8, 3, 8, 3),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Background = BrushFromHex("#1F2937"),
                Foreground = BrushFromHex("#D1D5DB"),
                BorderBrush = BrushFromHex("#374151"),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
        }

        private static SolidColorBrush BrushFromHex(string hex)
        {
            return (SolidColorBrush)(new BrushConverter().ConvertFromString(hex));
        }
    }
}
