using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace SnapStashDesktop
{
    public class NamePromptWindow : Window
    {
        private readonly TextBox _nameBox;
        private readonly System.Windows.Controls.Image _previewImg;
        private readonly Canvas _overlayCanvas;
        private readonly Button _undoBtn;
        private readonly Dictionary<MarkupTool, Button> _toolButtons = new Dictionary<MarkupTool, Button>();

        private readonly Stack<Bitmap> _undoStack = new Stack<Bitmap>();
        private Bitmap _workingBitmap;
        private MarkupTool _activeTool = MarkupTool.None;
        private readonly double _dispW;
        private readonly double _dispH;

        private bool _drawing;
        private System.Windows.Point _startPt;
        private System.Windows.Shapes.Rectangle _rubberRect;
        private Polyline _rubberLine;
        private readonly List<System.Drawing.Point> _penPoints = new List<System.Drawing.Point>();

        public string ChosenName { get; private set; }
        public Bitmap FinalBitmap { get; private set; }

        public NamePromptWindow(Bitmap previewBitmap, List<string> suggestions)
        {
            _workingBitmap = ImageMarkup.CloneBitmap(previewBitmap);

            Title = "Name & Annotate Snapshot";
            Width = 580;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            double scale = Math.Min(2.0, Math.Min(520.0 / _workingBitmap.Width, 270.0 / _workingBitmap.Height));
            _dispW = Math.Max(80, Math.Round(_workingBitmap.Width * scale));
            _dispH = Math.Max(48, Math.Round(_workingBitmap.Height * scale));

            Border shell = new Border();
            shell.Background = BrushFromHex("#111827");
            shell.BorderBrush = BrushFromHex("#10B981");
            shell.BorderThickness = new Thickness(1.5);
            shell.CornerRadius = new CornerRadius(12);
            shell.Padding = new Thickness(14);
            shell.Margin = new Thickness(8);

            StackPanel root = new StackPanel();

            // Header + Markup Tool Strip
            Grid topBar = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel titleCol = new StackPanel();
            titleCol.Children.Add(new TextBlock
            {
                Text = "Name snapshot (optional quick markup)",
                Foreground = BrushFromHex("#F3F6FB"),
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold
            });
            titleCol.Children.Add(new TextBlock
            {
                Text = _workingBitmap.Width + " × " + _workingBitmap.Height + " px  •  Enter = Save & Copy  •  Esc = Discard",
                Foreground = BrushFromHex("#9AA5B5"),
                FontSize = 11,
                Margin = new Thickness(0, 2, 0, 0)
            });
            Grid.SetColumn(titleCol, 0);
            topBar.Children.Add(titleCol);

            StackPanel toolsRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            toolsRow.Children.Add(MakeToolButton(MarkupTool.Blur, "Blur", "Drag a box to blur sensitive text/keys"));
            toolsRow.Children.Add(MakeToolButton(MarkupTool.Highlight, "Highlight", "Drag a yellow highlight box"));
            toolsRow.Children.Add(MakeToolButton(MarkupTool.Box, "Box", "Drag a red callout box"));
            toolsRow.Children.Add(MakeToolButton(MarkupTool.Pen, "Pen", "Draw freehand red annotation"));

            _undoBtn = new Button
            {
                Content = "Undo",
                Margin = new Thickness(6, 0, 0, 0),
                Padding = new Thickness(8, 4, 8, 4),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Background = BrushFromHex("#1F2937"),
                Foreground = BrushFromHex("#D1D5DB"),
                BorderBrush = BrushFromHex("#374151"),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                IsEnabled = false
            };
            _undoBtn.Click += delegate { UndoLastMarkup(); };
            toolsRow.Children.Add(_undoBtn);

            Grid.SetColumn(toolsRow, 1);
            topBar.Children.Add(toolsRow);
            root.Children.Add(topBar);

            // Interactive Preview & Markup Canvas
            Border canvasFrame = new Border
            {
                Background = BrushFromHex("#090D13"),
                BorderBrush = BrushFromHex("#242E3D"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(6),
                HorizontalAlignment = HorizontalAlignment.Center
            };

            Grid surface = new Grid { Width = _dispW, Height = _dispH };
            _previewImg = new System.Windows.Controls.Image
            {
                Width = _dispW,
                Height = _dispH,
                Stretch = Stretch.Fill,
                Source = ToBitmapSource(_workingBitmap)
            };

            _overlayCanvas = new Canvas
            {
                Width = _dispW,
                Height = _dispH,
                Background = System.Windows.Media.Brushes.Transparent
            };
            _overlayCanvas.MouseLeftButtonDown += OnCanvasMouseDown;
            _overlayCanvas.MouseMove += OnCanvasMouseMove;
            _overlayCanvas.MouseLeftButtonUp += OnCanvasMouseUp;

            surface.Children.Add(_previewImg);
            surface.Children.Add(_overlayCanvas);
            canvasFrame.Child = surface;
            root.Children.Add(canvasFrame);

            // Input box
            _nameBox = new TextBox
            {
                Margin = new Thickness(0, 12, 0, 8),
                Padding = new Thickness(10, 8, 10, 8),
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Background = BrushFromHex("#0D1117"),
                Foreground = BrushFromHex("#F3F6FB"),
                CaretBrush = BrushFromHex("#10B981"),
                BorderBrush = BrushFromHex("#374151"),
                BorderThickness = new Thickness(1)
            };
            _nameBox.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    ConfirmAndClose(_nameBox.Text);
                    e.Handled = true;
                }
                else if (e.Key == Key.Escape)
                {
                    DialogResult = false;
                    Close();
                    e.Handled = true;
                }
            };
            root.Children.Add(_nameBox);

            // Smart suggestion chips
            if (suggestions != null && suggestions.Count > 0)
            {
                WrapPanel chipsRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
                chipsRow.Children.Add(new TextBlock
                {
                    Text = "Quick tags:",
                    Foreground = BrushFromHex("#6E7A8C"),
                    FontSize = 11,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 6, 4)
                });

                foreach (string s in suggestions)
                {
                    string suggestion = s;
                    Button chip = new Button
                    {
                        Content = suggestion,
                        Padding = new Thickness(8, 3, 8, 3),
                        Margin = new Thickness(0, 0, 6, 4),
                        FontSize = 11.5,
                        FontWeight = FontWeights.SemiBold,
                        Background = BrushFromHex("#1F2937"),
                        Foreground = BrushFromHex("#A7F3D0"),
                        BorderBrush = BrushFromHex("#2E4057"),
                        BorderThickness = new Thickness(1),
                        Cursor = Cursors.Hand
                    };
                    chip.Click += delegate { ConfirmAndClose(suggestion); };
                    chipsRow.Children.Add(chip);
                }

                root.Children.Add(chipsRow);
            }

            // Bottom action buttons
            Grid btnGrid = new Grid();
            btnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            btnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Button discardBtn = new Button
            {
                Content = "Discard (Esc)",
                Padding = new Thickness(12, 7, 12, 7),
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = BrushFromHex("#151B24"),
                Foreground = BrushFromHex("#FCA5A5"),
                BorderBrush = BrushFromHex("#4B252B"),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
            discardBtn.Click += delegate
            {
                DialogResult = false;
                Close();
            };
            Grid.SetColumn(discardBtn, 0);
            btnGrid.Children.Add(discardBtn);

            Button saveBtn = new Button
            {
                Content = "Save & Copy (Enter)",
                Padding = new Thickness(14, 7, 14, 7),
                FontWeight = FontWeights.Bold,
                Background = BrushFromHex("#10B981"),
                Foreground = BrushFromHex("#062118"),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            saveBtn.Click += delegate { ConfirmAndClose(_nameBox.Text); };
            Grid.SetColumn(saveBtn, 1);
            btnGrid.Children.Add(saveBtn);

            root.Children.Add(btnGrid);
            shell.Child = root;
            Content = shell;

            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Z && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && !_nameBox.IsFocused)
                {
                    UndoLastMarkup();
                    e.Handled = true;
                }
            };

            Loaded += delegate
            {
                Activate();
                _nameBox.Focus();
                Keyboard.Focus(_nameBox);
            };

            Closed += delegate
            {
                while (_undoStack.Count > 0)
                {
                    _undoStack.Pop().Dispose();
                }
                if (DialogResult != true && _workingBitmap != null)
                {
                    _workingBitmap.Dispose();
                    _workingBitmap = null;
                }
            };
        }

        private Button MakeToolButton(MarkupTool tool, string label, string tooltip)
        {
            Button btn = new Button
            {
                Content = label,
                Margin = new Thickness(4, 0, 0, 0),
                Padding = new Thickness(8, 4, 8, 4),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Background = BrushFromHex("#1F2937"),
                Foreground = BrushFromHex("#D1D5DB"),
                BorderBrush = BrushFromHex("#374151"),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                ToolTip = tooltip
            };
            btn.Click += delegate
            {
                SelectTool(_activeTool == tool ? MarkupTool.None : tool);
            };
            _toolButtons[tool] = btn;
            return btn;
        }

        private void SelectTool(MarkupTool next)
        {
            _activeTool = next;
            _overlayCanvas.Cursor = next == MarkupTool.None ? Cursors.Arrow : Cursors.Cross;

            foreach (KeyValuePair<MarkupTool, Button> kv in _toolButtons)
            {
                bool active = kv.Key == next;
                kv.Value.Background = BrushFromHex(active ? "#12352B" : "#1F2937");
                kv.Value.Foreground = BrushFromHex(active ? "#A7F3D0" : "#D1D5DB");
                kv.Value.BorderBrush = BrushFromHex(active ? "#10B981" : "#374151");
            }
        }

        private void OnCanvasMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (_activeTool == MarkupTool.None) return;

            _drawing = true;
            _startPt = ClampCanvasPoint(e.GetPosition(_overlayCanvas));
            _overlayCanvas.CaptureMouse();

            if (_activeTool == MarkupTool.Pen)
            {
                _penPoints.Clear();
                _penPoints.Add(ToBitmapPoint(_startPt));
                _rubberLine = new Polyline
                {
                    Stroke = BrushFromHex("#EF4444"),
                    StrokeThickness = 2.5,
                    StrokeLineJoin = PenLineJoin.Round
                };
                _rubberLine.Points.Add(_startPt);
                _overlayCanvas.Children.Add(_rubberLine);
            }
            else
            {
                _rubberRect = new System.Windows.Shapes.Rectangle();
                if (_activeTool == MarkupTool.Blur)
                {
                    _rubberRect.Fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(110, 17, 24, 39));
                    _rubberRect.Stroke = BrushFromHex("#10B981");
                    _rubberRect.StrokeThickness = 1.5;
                }
                else if (_activeTool == MarkupTool.Highlight)
                {
                    _rubberRect.Fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(95, 250, 204, 21));
                }
                else
                {
                    _rubberRect.Stroke = BrushFromHex("#EF4444");
                    _rubberRect.StrokeThickness = 2.5;
                }
                Canvas.SetLeft(_rubberRect, _startPt.X);
                Canvas.SetTop(_rubberRect, _startPt.Y);
                _overlayCanvas.Children.Add(_rubberRect);
            }
        }

        private void OnCanvasMouseMove(object sender, MouseEventArgs e)
        {
            if (!_drawing) return;
            System.Windows.Point cur = ClampCanvasPoint(e.GetPosition(_overlayCanvas));

            if (_activeTool == MarkupTool.Pen && _rubberLine != null)
            {
                _rubberLine.Points.Add(cur);
                _penPoints.Add(ToBitmapPoint(cur));
            }
            else if (_rubberRect != null)
            {
                double x = Math.Min(_startPt.X, cur.X);
                double y = Math.Min(_startPt.Y, cur.Y);
                double w = Math.Abs(cur.X - _startPt.X);
                double h = Math.Abs(cur.Y - _startPt.Y);
                Canvas.SetLeft(_rubberRect, x);
                Canvas.SetTop(_rubberRect, y);
                _rubberRect.Width = w;
                _rubberRect.Height = h;
            }
        }

        private void OnCanvasMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_drawing) return;
            _drawing = false;
            _overlayCanvas.ReleaseMouseCapture();

            System.Windows.Point endPt = ClampCanvasPoint(e.GetPosition(_overlayCanvas));
            _overlayCanvas.Children.Clear();
            _rubberRect = null;
            _rubberLine = null;

            Bitmap updated = null;
            if (_activeTool == MarkupTool.Pen)
            {
                _penPoints.Add(ToBitmapPoint(endPt));
                if (_penPoints.Count >= 2)
                {
                    updated = ImageMarkup.ApplyPenStroke(_workingBitmap, _penPoints);
                }
                _penPoints.Clear();
            }
            else
            {
                System.Drawing.Rectangle bmpRect = ToBitmapRect(_startPt, endPt);
                if (bmpRect.Width >= 4 && bmpRect.Height >= 4)
                {
                    if (_activeTool == MarkupTool.Blur)
                    {
                        updated = ImageMarkup.ApplyPixelateBlur(_workingBitmap, bmpRect, 14);
                    }
                    else if (_activeTool == MarkupTool.Highlight)
                    {
                        updated = ImageMarkup.ApplyHighlightRect(_workingBitmap, bmpRect);
                    }
                    else if (_activeTool == MarkupTool.Box)
                    {
                        updated = ImageMarkup.ApplyRedBoxRect(_workingBitmap, bmpRect);
                    }
                }
            }

            if (updated != null)
            {
                PushUndoState(_workingBitmap);
                _workingBitmap = updated;
                _previewImg.Source = ToBitmapSource(_workingBitmap);
            }

            _nameBox.Focus();
        }

        private void PushUndoState(Bitmap previous)
        {
            if (_undoStack.Count >= 10)
            {
                // Keep stack bounded
                Bitmap[] arr = _undoStack.ToArray();
                _undoStack.Clear();
                for (int i = arr.Length - 2; i >= 0; i--)
                {
                    _undoStack.Push(arr[i]);
                }
                arr[arr.Length - 1].Dispose();
            }
            _undoStack.Push(previous);
            _undoBtn.IsEnabled = true;
        }

        private void UndoLastMarkup()
        {
            if (_undoStack.Count == 0) return;
            Bitmap prev = _undoStack.Pop();
            _workingBitmap.Dispose();
            _workingBitmap = prev;
            _previewImg.Source = ToBitmapSource(_workingBitmap);
            _undoBtn.IsEnabled = _undoStack.Count > 0;
            _nameBox.Focus();
        }

        private System.Windows.Point ClampCanvasPoint(System.Windows.Point p)
        {
            double x = Math.Max(0, Math.Min(_dispW, p.X));
            double y = Math.Max(0, Math.Min(_dispH, p.Y));
            return new System.Windows.Point(x, y);
        }

        private System.Drawing.Point ToBitmapPoint(System.Windows.Point p)
        {
            int bx = (int)Math.Round(p.X * _workingBitmap.Width / _dispW);
            int by = (int)Math.Round(p.Y * _workingBitmap.Height / _dispH);
            bx = Math.Max(0, Math.Min(_workingBitmap.Width - 1, bx));
            by = Math.Max(0, Math.Min(_workingBitmap.Height - 1, by));
            return new System.Drawing.Point(bx, by);
        }

        private System.Drawing.Rectangle ToBitmapRect(System.Windows.Point a, System.Windows.Point b)
        {
            System.Drawing.Point p1 = ToBitmapPoint(a);
            System.Drawing.Point p2 = ToBitmapPoint(b);
            int x = Math.Min(p1.X, p2.X);
            int y = Math.Min(p1.Y, p2.Y);
            int w = Math.Abs(p2.X - p1.X);
            int h = Math.Abs(p2.Y - p1.Y);
            return new System.Drawing.Rectangle(x, y, w, h);
        }

        private void ConfirmAndClose(string rawName)
        {
            ChosenName = rawName;
            FinalBitmap = _workingBitmap;
            DialogResult = true;
            Close();
        }

        private static SolidColorBrush BrushFromHex(string hex)
        {
            return (SolidColorBrush)(new BrushConverter().ConvertFromString(hex));
        }

        private static BitmapSource ToBitmapSource(Bitmap bmp)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                ms.Position = 0;
                BitmapImage bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.StreamSource = ms;
                bi.EndInit();
                bi.Freeze();
                return bi;
            }
        }
    }
}
