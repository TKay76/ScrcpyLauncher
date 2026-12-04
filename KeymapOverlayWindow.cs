using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace ScrcpyLauncher
{
    public class KeymapOverlayWindow : Window
    {
        private readonly Canvas _canvas;
        private readonly Border _editToolbar;
        private readonly TextBlock _txtEditBar;
        private readonly Button _btnEditDone;
        private readonly Border _toastBanner;
        private readonly TextBlock _txtToast;
        private readonly DispatcherTimer _toastTimer;
        private KeymapProfile _profile;
        private bool _isEditMode;
        private bool _showHints = true;
        private double _hintOpacity = 1.0;
        private double _hintScale = 1.0;
        private int _lastPhysX = int.MinValue, _lastPhysY = int.MinValue, _lastPhysW = 0, _lastPhysH = 0;

        public event Action ProfileEdited;
        public bool HasActiveToast { get { return _toastBanner.Visibility == Visibility.Visible; } }

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOACTIVATE = 0x0010;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        public bool IsEditMode { get { return _isEditMode; } }

        public KeymapOverlayWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;

            var grid = new Grid();
            _canvas = new Canvas { Background = Brushes.Transparent };
            grid.Children.Add(_canvas);

            // Top floating toolbar (only visible in edit mode)
            _editToolbar = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(230, 15, 23, 42)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(160, 59, 130, 246)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 6, 12, 6),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 12, 0, 0),
                Visibility = Visibility.Collapsed
            };

            var barPanel = new StackPanel { Orientation = Orientation.Horizontal };
            _txtEditBar = new TextBlock
            {
                Text = Loc.T("ov_edit_bar"),
                Foreground = Brushes.White,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            barPanel.Children.Add(_txtEditBar);

            _btnEditDone = new Button
            {
                Content = Loc.T("ov_done"),
                Padding = new Thickness(12, 4, 12, 4),
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2563EB")),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                FontSize = 12,
                FontWeight = FontWeights.Bold
            };
            _btnEditDone.Click += (s, e) =>
            {
                SetEditMode(false);
                if (ProfileEdited != null) ProfileEdited();
            };
            barPanel.Children.Add(_btnEditDone);
            _editToolbar.Child = barPanel;
            grid.Children.Add(_editToolbar);

            // Top-center floating toast banner (for instant profile switch notifications)
            _txtToast = new TextBlock
            {
                Text = "",
                Foreground = Brushes.White,
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _toastBanner = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(220, 15, 23, 42)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(200, 96, 165, 250)),
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16, 7, 16, 7),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 16, 0, 0),
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
                Child = _txtToast
            };
            grid.Children.Add(_toastBanner);

            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1600) };
            _toastTimer.Tick += (s, e) =>
            {
                _toastTimer.Stop();
                _toastBanner.Visibility = Visibility.Collapsed;
                if (!_isEditMode && !_showHints && IsVisible) Hide();
            };

            Content = grid;
            SourceInitialized += (s, e) => ApplyWindowClickThrough(!_isEditMode);
        }

        public void SetHintAppearance(double opacity, double scale)
        {
            _hintOpacity = Math.Max(0.2, Math.Min(1.0, opacity));
            _hintScale = Math.Max(0.65, Math.Min(1.6, scale));
            Redraw();
        }

        public void SetShowHints(bool show)
        {
            _showHints = show;
            _canvas.Visibility = (_isEditMode || _showHints) ? Visibility.Visible : Visibility.Collapsed;
            if (!_isEditMode && !_showHints && !HasActiveToast && IsVisible)
                Hide();
        }

        public void ShowToast(string message)
        {
            _txtToast.Text = message;
            _toastBanner.Visibility = Visibility.Visible;
            _canvas.Visibility = (_isEditMode || _showHints) ? Visibility.Visible : Visibility.Collapsed;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        public void RefreshLanguage()
        {
            _txtEditBar.Text = Loc.T("ov_edit_bar");
            _btnEditDone.Content = Loc.T("ov_done");
            Redraw();
        }

        public void SetProfile(KeymapProfile profile)
        {
            _profile = profile;
            Redraw();
        }

        public void SetEditMode(bool edit)
        {
            _isEditMode = edit;
            _canvas.Visibility = (_isEditMode || _showHints) ? Visibility.Visible : Visibility.Collapsed;
            _canvas.Background = edit
                ? new SolidColorBrush(Color.FromArgb(95, 15, 23, 42))
                : Brushes.Transparent;
            _editToolbar.Visibility = edit ? Visibility.Visible : Visibility.Collapsed;
            ApplyWindowClickThrough(!edit);
            Redraw();
        }

        private void ApplyWindowClickThrough(bool clickThrough)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
            if (clickThrough)
                SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
            else
                SetWindowLong(hwnd, GWL_EXSTYLE, (ex | WS_EX_TOOLWINDOW) & ~(WS_EX_TRANSPARENT | WS_EX_NOACTIVATE));
        }

        public void SyncToTargetWindow(IntPtr targetHwnd, IntPtr launcherHwnd, int videoW = 0, int videoH = 0)
        {
            if (targetHwnd == IntPtr.Zero || !IsWindowVisible(targetHwnd) || IsIconic(targetHwnd))
            {
                if (IsVisible) Hide();
                return;
            }

            if (!_isEditMode)
            {
                IntPtr fg = GetForegroundWindow();
                IntPtr myHwnd = new WindowInteropHelper(this).Handle;
                if (fg != targetHwnd && fg != launcherHwnd && fg != myHwnd)
                {
                    if (IsVisible) Hide();
                    return;
                }
            }

            RECT rc;
            POINT pt = new POINT { X = 0, Y = 0 };
            if (!GetClientRect(targetHwnd, out rc) || !ClientToScreen(targetHwnd, ref pt))
            {
                if (IsVisible) Hide();
                return;
            }

            double scale = 1.0;
            try
            {
                uint dpi = GetDpiForWindow(targetHwnd);
                if (dpi >= 96) scale = dpi / 96.0;
            }
            catch { }

            double cw = rc.Right - rc.Left;
            double ch = rc.Bottom - rc.Top;
            if (cw <= 20 || ch <= 20) return;

            // Snap overlay tightly to the actual centered video rect (excludes letterbox/pillarbox black bars)
            double vx = 0, vy = 0, vw = cw, vh = ch;
            if (videoW > 0 && videoH > 0)
            {
                double winAspect = cw / ch;
                double vidAspect = (double)videoW / videoH;
                if (winAspect > vidAspect + 0.002)
                {
                    vh = ch;
                    vw = ch * vidAspect;
                    vx = (cw - vw) / 2.0;
                    vy = 0;
                }
                else if (winAspect < vidAspect - 0.002)
                {
                    vw = cw;
                    vh = cw / vidAspect;
                    vx = 0;
                    vy = (ch - vh) / 2.0;
                }
            }

            int physX = (int)Math.Round(pt.X + vx);
            int physY = (int)Math.Round(pt.Y + vy);
            int physW = (int)Math.Round(vw);
            int physH = (int)Math.Round(vh);
            if (physW <= 20 || physH <= 20) return;

            bool wasVisible = IsVisible;
            if (!wasVisible)
            {
                Left = physX / scale;
                Top = physY / scale;
                Width = physW / scale;
                Height = physH / scale;
                Show();
            }

            // Use this overlay window's own monitor DPI scale + physical SetWindowPos so mixed-DPI multi-monitor setups align 1:1
            double myScaleX = scale, myScaleY = scale;
            IntPtr overlayHwnd = IntPtr.Zero;
            try
            {
                overlayHwnd = new WindowInteropHelper(this).Handle;
                var src = PresentationSource.FromVisual(this);
                if (src != null && src.CompositionTarget != null)
                {
                    myScaleX = src.CompositionTarget.TransformToDevice.M11;
                    myScaleY = src.CompositionTarget.TransformToDevice.M22;
                }
                else if (overlayHwnd != IntPtr.Zero)
                {
                    uint myDpi = GetDpiForWindow(overlayHwnd);
                    if (myDpi >= 96) { myScaleX = myDpi / 96.0; myScaleY = myDpi / 96.0; }
                }
            }
            catch { }
            if (myScaleX <= 0.1) myScaleX = 1.0;
            if (myScaleY <= 0.1) myScaleY = 1.0;

            double w = physW / myScaleX;
            double h = physH / myScaleY;
            if (w <= 20 || h <= 20) return;

            bool sizeChanged = Math.Abs(Width - w) > 1 || Math.Abs(Height - h) > 1;
            bool physChanged = (_lastPhysX != physX || _lastPhysY != physY || _lastPhysW != physW || _lastPhysH != physH);
            if (!wasVisible || sizeChanged)
            {
                Width = w;
                Height = h;
            }

            if (overlayHwnd != IntPtr.Zero && (!wasVisible || physChanged))
            {
                SetWindowPos(overlayHwnd, HWND_TOPMOST, physX, physY, physW, physH, SWP_NOACTIVATE);
                _lastPhysX = physX;
                _lastPhysY = physY;
                _lastPhysW = physW;
                _lastPhysH = physH;
            }

            if (!wasVisible || sizeChanged)
            {
                Redraw();
            }
        }

        public void Redraw()
        {
            _canvas.Children.Clear();
            _canvas.Opacity = _isEditMode ? 1.0 : _hintOpacity;
            _canvas.Visibility = (_isEditMode || _showHints) ? Visibility.Visible : Visibility.Collapsed;
            if (_profile == null || double.IsNaN(Width) || double.IsNaN(Height) || Width <= 20 || Height <= 20)
                return;

            double sc = _isEditMode ? 1.0 : _hintScale;

            // 1. WASD Joystick circle
            if (_profile.EnableJoystick)
            {
                double rPx = (_profile.JoyRadius / 10000.0) * Width;
                if (double.IsNaN(rPx) || double.IsInfinity(rPx) || rPx < 36) rPx = 36;
                var joy = CreateBadge(
                    "WASD",
                    _profile.SprintVk > 0 ? KeyNameHelper.GetName(_profile.SprintVk) + Loc.T("ov_sprint") : "",
                    rPx * 2, rPx * 2,
                    Color.FromArgb((byte)(_isEditMode ? 155 : 26), 37, 99, 235),
                    Color.FromArgb((byte)(_isEditMode ? 220 : 85), 147, 197, 253),
                    true, sc);
                PlaceAndMakeDraggable(joy, _profile.JoyX, _profile.JoyY, (nx, ny) => { _profile.JoyX = nx; _profile.JoyY = ny; });
            }

            // 2. Camera look anchor
            if (_profile.EnableMouseCamera)
            {
                var cam = CreateBadge(
                    Loc.T("ov_cam"),
                    KeyNameHelper.GetName(_profile.CameraToggleVk),
                    56 * sc, 36 * sc,
                    Color.FromArgb((byte)(_isEditMode ? 190 : 48), 124, 58, 237),
                    Color.FromArgb((byte)(_isEditMode ? 220 : 95), 196, 181, 253),
                    false, sc);
                PlaceAndMakeDraggable(cam, _profile.CameraX, _profile.CameraY, (nx, ny) => { _profile.CameraX = nx; _profile.CameraY = ny; });
            }

            // 3. Mouse Left / Right Click
            if (_profile.EnableLeftClick)
            {
                var lc = CreateBadge(
                    Loc.T("ov_lclick"),
                    _profile.LeftClickLabel ?? "",
                    54 * sc, 38 * sc,
                    Color.FromArgb((byte)(_isEditMode ? 200 : 52), 220, 38, 38),
                    Color.FromArgb((byte)(_isEditMode ? 220 : 100), 252, 165, 165),
                    false, sc);
                PlaceAndMakeDraggable(lc, _profile.LeftClickX, _profile.LeftClickY, (nx, ny) => { _profile.LeftClickX = nx; _profile.LeftClickY = ny; });
            }

            if (_profile.EnableRightClick)
            {
                bool rw = _profile.RightClickIsWheelDrag;
                var rc = CreateBadge(
                    Loc.T("ov_rclick"),
                    rw ? (string.IsNullOrWhiteSpace(_profile.RightClickLabel) ? Loc.T("ov_wheel") : _profile.RightClickLabel + "·" + Loc.T("ov_wheel")) : (_profile.RightClickLabel ?? ""),
                    54 * sc,
                    (rw ? 54 : 38) * sc,
                    rw ? Color.FromArgb((byte)(_isEditMode ? 195 : 54), 13, 148, 136) : Color.FromArgb((byte)(_isEditMode ? 200 : 52), 217, 119, 6),
                    rw ? Color.FromArgb((byte)(_isEditMode ? 225 : 105), 94, 234, 212) : Color.FromArgb((byte)(_isEditMode ? 220 : 100), 253, 224, 71),
                    rw, sc);
                PlaceAndMakeDraggable(rc, _profile.RightClickX, _profile.RightClickY, (nx, ny) => { _profile.RightClickX = nx; _profile.RightClickY = ny; });
            }

            // 4. Action keys (normal + wheel drag)
            foreach (var item in _profile.Keys)
            {
                var k = item;
                string keyTitle = k.KeyName;
                if (k.IsWheelDrag)
                {
                    double baseSz = (_isEditMode ? 52 : 36) * sc;
                    if (keyTitle.Length > 3) baseSz = Math.Max(baseSz, (keyTitle.Length * 6.5 + 14) * sc);
                    var wheelBadge = CreateBadge(
                        keyTitle,
                        _isEditMode ? (string.IsNullOrWhiteSpace(k.Label) ? Loc.T("ov_wheel") : k.Label) : Loc.T("ov_wheel"),
                        baseSz,
                        baseSz,
                        Color.FromArgb((byte)(_isEditMode ? 190 : 54), 13, 148, 136),
                        Color.FromArgb((byte)(_isEditMode ? 225 : 105), 94, 234, 212),
                        true, sc);
                    PlaceAndMakeDraggable(wheelBadge, k.X, k.Y, (nx, ny) => { k.X = nx; k.Y = ny; });
                }
                else
                {
                    double bw = (_isEditMode ? 48 : 32) * sc;
                    double bh = (_isEditMode ? 36 : 24) * sc;
                    if (keyTitle.Length > 3) bw = Math.Max(bw, (keyTitle.Length * 6.8 + 14) * sc);
                    var badge = CreateBadge(
                        keyTitle,
                        _isEditMode ? (k.Label ?? "") : "",
                        bw,
                        bh,
                        Color.FromArgb((byte)(_isEditMode ? 190 : 58), 15, 23, 42),
                        Color.FromArgb((byte)(_isEditMode ? 210 : 90), 148, 163, 184),
                        false, sc);
                    PlaceAndMakeDraggable(badge, k.X, k.Y, (nx, ny) => { k.X = nx; k.Y = ny; });
                }
            }
        }

        private Border CreateBadge(string title, string sub, double w, double h, Color bg, Color borderCol, bool circle, double fontScale)
        {
            byte textAlpha = (byte)(_isEditMode ? 255 : 185);
            byte subAlpha = (byte)(_isEditMode ? 220 : 145);
            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            stack.Children.Add(new TextBlock
            {
                Text = title,
                Foreground = new SolidColorBrush(Color.FromArgb(textAlpha, 255, 255, 255)),
                FontSize = Math.Max(8.5, (circle ? 12.5 : 11.0) * fontScale),
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center
            });
            if (!string.IsNullOrWhiteSpace(sub))
            {
                stack.Children.Add(new TextBlock
                {
                    Text = sub,
                    Foreground = new SolidColorBrush(Color.FromArgb(subAlpha, 226, 232, 240)),
                    FontSize = Math.Max(7.5, 9.5 * fontScale),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = Math.Max(46, w - 4)
                });
            }

            return new Border
            {
                Width = w,
                Height = h,
                Background = new SolidColorBrush(bg),
                BorderBrush = new SolidColorBrush(borderCol),
                BorderThickness = new Thickness(_isEditMode ? 1.5 : 1.0),
                CornerRadius = new CornerRadius(circle ? w / 2.0 : 8),
                Child = stack,
                Cursor = _isEditMode ? Cursors.SizeAll : Cursors.Arrow
            };
        }

        private void PlaceAndMakeDraggable(Border el, int normX, int normY, Action<int, int> onMoved)
        {
            double cx = (normX / 10000.0) * Width;
            double cy = (normY / 10000.0) * Height;
            Canvas.SetLeft(el, cx - el.Width / 2.0);
            Canvas.SetTop(el, cy - el.Height / 2.0);
            _canvas.Children.Add(el);

            if (!_isEditMode) return;

            bool dragging = false;
            Point offset = new Point();

            el.MouseLeftButtonDown += (s, e) =>
            {
                dragging = true;
                offset = e.GetPosition(el);
                el.CaptureMouse();
                e.Handled = true;
            };
            el.MouseMove += (s, e) =>
            {
                if (!dragging) return;
                Point p = e.GetPosition(_canvas);
                double left = p.X - offset.X;
                double top = p.Y - offset.Y;
                Canvas.SetLeft(el, left);
                Canvas.SetTop(el, top);

                int nx = (int)Math.Round(((left + el.Width / 2.0) / Width) * 10000.0);
                int ny = (int)Math.Round(((top + el.Height / 2.0) / Height) * 10000.0);
                nx = Math.Max(0, Math.Min(10000, nx));
                ny = Math.Max(0, Math.Min(10000, ny));
                onMoved(nx, ny);
            };
            el.MouseLeftButtonUp += (s, e) =>
            {
                if (!dragging) return;
                dragging = false;
                el.ReleaseMouseCapture();
                e.Handled = true;
            };
        }
    }

    public class CursorHiderWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        public CursorHiderWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            // Alpha=1 is visually invisible while still hit-testing the pinned cursor so Cursors.None hides it safely
            Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
            Cursor = Cursors.None;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            Width = 32;
            Height = 32;

            SourceInitialized += (s, e) =>
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
                    SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
                }
            };
        }

        public void ShowAtScreenPoint(int screenX, int screenY, IntPtr targetHwnd)
        {
            if (!IsVisible) Show();
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                double myScale = 1.0;
                try
                {
                    var src = PresentationSource.FromVisual(this);
                    if (src != null && src.CompositionTarget != null)
                        myScale = src.CompositionTarget.TransformToDevice.M11;
                    else
                    {
                        uint dpi = GetDpiForWindow(hwnd);
                        if (dpi >= 96) myScale = dpi / 96.0;
                    }
                }
                catch { }
                if (myScale <= 0.1) myScale = 1.0;

                int pxW = Math.Max(16, (int)Math.Round(Width * myScale));
                int pxH = Math.Max(16, (int)Math.Round(Height * myScale));
                SetWindowPos(hwnd, HWND_TOPMOST, screenX - pxW / 2, screenY - pxH / 2, pxW, pxH, SWP_NOACTIVATE | SWP_SHOWWINDOW);
            }
        }

        public void HideSafe()
        {
            if (IsVisible) Hide();
        }
    }
}
