using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace ScrcpyLauncher
{
    public partial class MainWindow : Window
    {
        private readonly AdbService _adb = new AdbService();
        private LauncherSettings _settings;
        private readonly DispatcherTimer _deviceTimer;
        private readonly DispatcherTimer _recordTimer;
        private readonly DispatcherTimer _overlayTimer;
        private readonly List<QuestEntry> _scannedQuests = new List<QuestEntry>();
        private bool _isQuestScanningNow = false;
        private KeymapOverlayWindow _keymapOverlay;
        private CursorHiderWindow _cursorHider;
        private ScrcpyControlClient _controlClient;
        private InputHookEngine _hookEngine;
        private List<KeymapProfile> _keymapProfiles = new List<KeymapProfile>();
        private KeymapProfile _activeProfile;
        private string _detectedScrcpyVersion = "3.2";
        private int _activeDisplayWidth = 1920;
        private int _activeDisplayHeight = 1080;
        private int _pendingNewKeyVk = 0;
        private int _pendingNewKeyMods = 0;
        private bool _autoKeymapTriggered = false;
        private bool _pendingWinBoundsRestore = false;
        private bool _isStoppingRecording = false;
        private Process _scrcpyProcess;
        private Process _recordProcess;
        private string _currentRecordPath = "";
        private DateTime _recordStartTime;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AttachConsole(uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FreeConsole();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GenerateConsoleCtrlEvent(uint dwCtrlEvent, uint dwProcessGroupId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetConsoleCtrlHandler(ConsoleCtrlDelegate handlerRoutine, bool add);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsZoomed(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ClientToScreen(IntPtr hWnd, ref WIN32POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [StructLayout(LayoutKind.Sequential)]
        private struct WIN32POINT
        {
            public int X;
            public int Y;
        }

        private const int GWL_STYLE = -16;
        private const int WS_CAPTION = 0x00C00000;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTDEVICE
        {
            public ushort usUsagePage;
            public ushort usUsage;
            public uint dwFlags;
            public IntPtr hwndTarget;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTHEADER
        {
            public uint dwType;
            public uint dwSize;
            public IntPtr hDevice;
            public IntPtr wParam;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] pRawInputDevices, uint uiNumDevices, uint cbSize);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetRawInputData(IntPtr hRawInput, uint uiCommand, byte[] pData, ref uint pcbSize, uint cbSizeHeader);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool SetWindowText(IntPtr hWnd, string lpString);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("winmm.dll")]
        private static extern uint timeBeginPeriod(uint uPeriod);

        [DllImport("winmm.dll")]
        private static extern uint timeEndPeriod(uint uPeriod);

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_POWER_THROTTLING_STATE
        {
            public uint Version;
            public uint ControlMask;
            public uint StateMask;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessInformation(
            IntPtr hProcess,
            int ProcessInformationClass,
            ref PROCESS_POWER_THROTTLING_STATE ProcessInformation,
            int ProcessInformationSize);

        private const int ProcessPowerThrottling = 4;
        private const uint PROCESS_POWER_THROTTLING_EXECUTION_SPEED = 0x1;

        private const uint KEYEVENTF_KEYUP = 0x0002;

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;

        private const int WM_INPUT = 0x00FF;
        private const int WM_HOTKEY = 0x0312;
        private const int HOTKEY_QUEST_SCAN = 9001;
        private const int HOTKEY_SCREENSHOT = 9002;
        private const int HOTKEY_CHAT = 9003;
        private const int HOTKEY_QUEST_BATCH = 9004;
        private const int HOTKEY_SCREENSHOT_ALT = 9005;
        private const uint VK_F2 = 0x71;
        private const uint VK_F7 = 0x76;
        private const uint VK_F8 = 0x77;
        private const uint VK_F9 = 0x78;
        private const uint VK_F12 = 0x7B;
        private const uint RIM_TYPEHID = 2;
        private bool _questHotKeyRegistered = false;
        private bool _questBatchHotKeyRegistered = false;
        private bool _screenshotHotKeyRegistered = false;
        private bool _screenshotAltHotKeyRegistered = false;
        private bool _chatHotKeyRegistered = false;
        private ChatInputWindow _chatWindow;
        private bool _isCapturingScreenshot = false;
        private bool _isConnectingKeymap = false;
        private int _imeProbeSeq = 0;
        private int _chatClipRestoreSeq = 0;
        private DateTime _lastChatBarClosedUtc = DateTime.MinValue;
        private DateTime _lastShareShotUtc = DateTime.MinValue;
        private DateTime _lastQuestScanUtc = DateTime.MinValue;
        private QuestEntry _lastQuestScannedEntry = null;
        private const uint RID_INPUT = 0x10000003;
        private const uint RIDEV_INPUTSINK = 0x00000100;
        private const uint RIM_TYPEMOUSE = 0;

        private delegate bool ConsoleCtrlDelegate(uint ctrlType);

        private List<DeviceInfo> _devices = new List<DeviceInfo>();
        private List<AppItem> _allApps = new List<AppItem>();
        private string _appsLoadedForSerial = "";
        private string _activeDisplayId = "";
        private int _mirrorSessionId = 0;
        private bool _activeSessionUsesVd = false;
        private Dictionary<string, string> _preVdDisplaySnapshot = null;
        private int _preVdSpecW = 0;
        private int _preVdSpecH = 0;
        private bool _isRefreshingDevices = false;
        private bool _isLoadingApps = false;
        private bool _isInitializing = true;

        // UI Controls
        private TextBlock _txtScrcpyStatus;
        private Border _bdScrcpyStatus;
        private Button _btnUpdate;
        private UpdateInfo _updateInfo;
        private string _updateReleaseUrl = "";
        private Button _btnDownloadScrcpy;
        private Button _btnSetupGuide;
        private Button _btnShortcuts;
        private Button _btnSelectFolder;
        private ComboBox _cmbLanguage;

        private ComboBox _cmbDevices;
        private Button _btnRefreshDevices;
        private Button _btnUsbToWifi;
        private Button _btnDisconnectWifi;
        private Button _btnRestartAdb;
        private TextBox _txtPairAddr;
        private TextBox _txtPairCode;
        private Button _btnPair;
        private TextBox _txtWifiAddr;
        private Button _btnWifiConnect;

        private Button _btnThemeToggle;
        private TextBlock _txtBrandVer;
        private ComboBox _cmbHwDec;
        private ComboBox _cmbVsync;
        private bool _isDarkTheme = false;
        private Border _bdTeleStatus;
        private TextBlock _txtTeleTitle, _txtTeleStatus, _lblTeleSpec, _txtTeleSpec, _lblTeleFps, _txtTeleFps, _lblTeleSkip, _txtTeleSkip, _lblTeleTemp, _txtTeleTemp, _txtTeleTip;
        private string _lastTeleTip = "";

        private static readonly Regex RxNewDisplay = new Regex(@"New display:\s*(\d+)x(\d+).*\(id=(\d+)\)", RegexOptions.Compiled);
        private static readonly Regex RxTexture = new Regex(@"Texture.*:\s*(\d+)x(\d+)", RegexOptions.Compiled);
        private static readonly Regex RxFps = new Regex(@"INFO:\s+(\d+)\s+fps(?:\s+\(\+(\d+)\s+frames\s+skipped\))?", RegexOptions.Compiled);

        private ComboBox _cmbCodec;
        private TextBox _txtBitrate;
        private ComboBox _cmbMaxSize;
        private ComboBox _cmbMaxFps;
        private ComboBox _cmbRenderer;
        private ComboBox _cmbVideoEncoder;
        private Button _btnListEncoders;
        private ComboBox _cmbVideoBuffer;

        // Control Mode Cards
        private RadioButton _rbModeKeymap;
        private RadioButton _rbModeGamepad;
        private RadioButton _rbModeNormal;
        private TextBlock _txtModeSummary;

        private CheckBox _chkTurnScreenOff;
        private CheckBox _chkStayAwake;
        private CheckBox _chkLowLatency;
        private CheckBox _chkRawAudio;
        private CheckBox _chkNoAudio;
        private CheckBox _chkAudioSafe;
        private CheckBox _chkFullscreen;
        private CheckBox _chkAlwaysOnTop;
        private CheckBox _chkRememberWin;
        private CheckBox _chkPrintFps;
        private CheckBox _chkClipboardSync;
        private int _trackedWinX = -32000;
        private int _trackedWinY = -32000;
        private int _trackedWinW = 0;
        private int _trackedWinH = 0;

        private TextBox _txtRecordFolder;
        private Button _btnBrowseRecord;
        private Button _btnOpenRecord;

        private CheckBox _chkVirtualDisplay;
        private ComboBox _cmbVdSpec;
        private CheckBox _chkNoVdDecorations;
        private TextBox _txtAppSearch;
        private ComboBox _cmbApps;
        private Button _btnRefreshApps;

        private TextBlock _txtGuideTitle;
        private TextBlock _txtGuideBody;
        private readonly List<Tuple<FrameworkElement, string, string>> _guideBindings = new List<Tuple<FrameworkElement, string, string>>();
        private Button _btnCopyCmd;

        private Button _btnStart;
        private Button _btnStop;
        private Button _btnScreenOff;
        private Button _btnScreenshot;
        private Button _btnRecordToggle;
        private Button _btnClearLog;
        private TextBlock _txtFpsBadge;
        private Border _bdFpsBadge;
        private TextBox _txtLog;

        // Keymap Tab Controls
        private Border _bdKmModeWarning;
        private TextBlock _txtKmModeWarning;
        private CheckBox _chkGamepadKbAssist;
        private ComboBox _cmbKeyProfiles;
        private Button _btnImportKmp;
        private Button _btnSaveProfile;
        private Button _btnSaveAsProfile;
        private Button _btnRenameProfile;
        private Button _btnDeleteProfile;
        private Button _btnReloadProfiles;
        private Button _btnExportCode;
        private Button _btnImportCode;
        private CheckBox _chkKmJoy;
        private CheckBox _chkKmCam;
        private CheckBox _chkKmLeft;
        private CheckBox _chkKmRight;
        private CheckBox _chkKmRightWheel;
        private CheckBox _chkKmHints;
        private CheckBox _chkKmAutoChat;
        private ComboBox _cmbKmToggleKey;
        private Slider _sldKmSensX;
        private TextBlock _txtKmSensXVal;
        private Slider _sldKmSensY;
        private TextBlock _txtKmSensYVal;
        private Slider _sldHintOpacity;
        private TextBlock _txtHintOpacityVal;
        private Slider _sldHintScale;
        private TextBlock _txtHintScaleVal;
        private Button _btnKmStart;
        private Button _btnKmStop;
        private Button _btnKmEditOverlay;
        private ListBox _lstKmKeys;
        private TextBox _txtKmNewKey;
        private TextBox _txtKmNewLabel;
        private CheckBox _chkKmNewWheel;
        private Button _btnKmAddKey;
        private Button _btnKmDelKey;

        // Quest Planner Tab Controls
        private Button _btnQuestBatchScan;
        private Button _btnQuestScanOne;
        private Button _btnQuestUndo;
        private Button _btnQuestResetDaily;
        private Button _btnQuestClear;
        private TextBlock _txtQuestDaily;
        private TextBlock _txtQuestCount;
        private TextBlock _txtQuestBanner;
        private StackPanel _pnlQuestPlans;

        // HuntLink v2.0 Sidebar, Presets, Home Summary, Codex, Extra Args, Collapsible Log
        private RadioButton _navHome, _navKeymap, _navQuest, _navCodex, _navAdvanced;
        private FrameworkElement _pageHome, _pageKeymap, _pageQuest, _pageCodex, _pageAdvanced;
        private Button _btnPreset1080, _btnPresetCool, _btnPreset1440, _btnPresetMonitor, _btnPresetNative, _btnPresetWifi;
        private CheckBox _chkAutoMuteBg, _chkQuestNestFirst;
        private bool _lastAutoMuteState = false;
        private Border _bdHomeQuestCard, _bdLogDrawer;
        private Button _btnGoQuestTab, _btnBottomOpenFolder, _btnToggleLog;
        private TextBlock _txtHomeQuestMeta, _txtHomeQuestRec;
        private TextBox _txtCodexSearch, _txtExtraArgs;
        private TextBlock _txtCodexSearchHint, _txtExtraArgsHint;
        private ComboBox _cmbCodexRegion, _cmbCodexElement, _cmbCodexSpecies;
        private StackPanel _pnlCodexList;
        private DockPanel _pnlConnStatus;
        private Border _bdConnBadge, _bdBattBadge;
        private TextBlock _txtConnBadge, _txtBattBadge, _txtConnDetail;
        private int _connProbeSeq = 0;
        private bool _isProbingBattery = false;
        private DispatcherTimer _batteryTimer;
        private string _liveFpsText = "";
        private string _liveBattText = "";
        private string _liveQuestRecShort = "";
        private string _lastAppliedMirrorTitle = "";
        private IntPtr _launcherHwnd = IntPtr.Zero;
        private IntPtr _lastTitleHwnd = IntPtr.Zero;
        private bool _lastTitleShowProfile = false;
        private string _lastTitleProfileName = "";
        private string _lastTitleFps = "";
        private string _lastTitleBatt = "";
        private int _lastTitleQuestCount = -1;
        private string _lastTitleQuestRec = "";

        private static SolidColorBrush MakeFrozenBrush(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            if (b.CanFreeze) b.Freeze();
            return b;
        }

        private static readonly SolidColorBrush BrRecActiveBg = MakeFrozenBrush("#DC2626");
        private static readonly SolidColorBrush BrRecActiveBd = MakeFrozenBrush("#B91C1C");
        private static readonly SolidColorBrush BrRecIdleBg = MakeFrozenBrush("#F1F5F9");
        private static readonly SolidColorBrush BrRecIdleFg = MakeFrozenBrush("#1E293B");
        private static readonly SolidColorBrush BrRecIdleBd = MakeFrozenBrush("#CBD5E1");
        private static readonly SolidColorBrush BrDarkRecIdleBg = MakeFrozenBrush("#212A25");
        private static readonly SolidColorBrush BrDarkRecIdleFg = MakeFrozenBrush("#DDD8CE");
        private static readonly SolidColorBrush BrDarkRecIdleBd = MakeFrozenBrush("#38453D");
        private static readonly SolidColorBrush BrPresetActiveBg = MakeFrozenBrush("#2C5E3F");
        private static readonly SolidColorBrush BrPresetActiveFg = MakeFrozenBrush("#FFFDF8");
        private static readonly SolidColorBrush BrPresetActiveBd = MakeFrozenBrush("#B8832A");
        private static readonly SolidColorBrush BrPresetIdleBg = MakeFrozenBrush("#FFFDF8");
        private static readonly SolidColorBrush BrPresetIdleFg = MakeFrozenBrush("#2D2A24");
        private static readonly SolidColorBrush BrPresetIdleBd = MakeFrozenBrush("#D4C9B4");
        private static readonly SolidColorBrush BrDarkPresetIdleBg = MakeFrozenBrush("#1B221E");
        private static readonly SolidColorBrush BrDarkPresetIdleFg = MakeFrozenBrush("#DDD8CE");
        private static readonly SolidColorBrush BrDarkPresetIdleBd = MakeFrozenBrush("#38453D");

        // Mirroring performance, cached HWND, & session benchmark metrics
        private bool _isClosing = false;
        private bool _mirrorHiResTimer = false;
        private IntPtr _cachedMirrorHwnd = IntPtr.Zero;
        private int _sessionFpsSamples = 0;
        private long _sessionFpsSum = 0;
        private int _sessionSteadySamples = 0;
        private int _sessionMinSteadyFps = int.MaxValue;
        private long _sessionFramesSkipped = 0;
        private double _sessionPeakSkinTempC = 0.0;
        private double _sessionPeakApTempC = 0.0;
        private int _sessionPeakThermalStatus = 0;
        private int _lastWarnedThermalStatus = 0;
        private bool _sessionBenchmarkEmitted = false;

        private const string ScrcpyReleasesUrl = "https://github.com/Genymobile/scrcpy/releases";
        private const string DefaultGuideTitle = "옵션 가이드";
        private const string DefaultGuideBody = "각 옵션 위에 마우스를 올리면 언제 켜고 끄면 좋은지 설명이 표시됩니다.";

        public MainWindow()
        {
            Title = "HuntLink v2.0 — 몬헌 아웃랜더스 PC 런처";
            Width = 940;
            Height = 690;
            MinWidth = 860;
            MinHeight = 620;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F5F1E8"));
            FontFamily = new FontFamily("Malgun Gothic, Segoe UI");

            try
            {
                var exeIcon = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location);
                if (exeIcon != null)
                {
                    Icon = Imaging.CreateBitmapSourceFromHIcon(
                        exeIcon.Handle,
                        Int32Rect.Empty,
                        System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                }
            }
            catch { }

            Content = BuildUi();
            BindControls();

            _settings = LauncherSettings.Load();
            Loc.SetLanguage(_settings.Language);
            ApplySettingsToUi();
            ApplyLanguage();

            _controlClient = new ScrcpyControlClient(_adb);
            _controlClient.ConnectionFaulted += (faultSessionId, reason) =>
                Dispatcher.BeginInvoke(new Action(() => HandleControlConnectionFaulted(faultSessionId, reason)));
            StorageHelper.OnStorageError += (err) =>
                Dispatcher.BeginInvoke(new Action(() => AppendLog(err)));
            _hookEngine = new InputHookEngine(_controlClient);
            _hookEngine.StatusMessage += (msg) => Dispatcher.BeginInvoke(new Action(() => AppendLog(msg)));
            _hookEngine.CameraLockChanged += (locked) => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (locked && _hookEngine != null && _hookEngine.IsCameraLocked && _scrcpyProcess != null && !_scrcpyProcess.HasExited)
                {
                    if (_cursorHider == null) _cursorHider = new CursorHiderWindow();
                    _cursorHider.ShowAtScreenPoint(_hookEngine.CenterScreenX, _hookEngine.CenterScreenY, GetMirrorWindowHandle());
                }
                else if (_cursorHider != null)
                {
                    _cursorHider.HideSafe();
                }
            }));
            _hookEngine.HintToggleRequested += () => Dispatcher.BeginInvoke(new Action(() =>
            {
                bool next = !(_chkKmHints.IsChecked == true);
                _chkKmHints.IsChecked = next;
                if (_keymapOverlay != null) _keymapOverlay.SetShowHints(next);
                AppendLog(next ? "[키 매핑] 화면 키 힌트 ON (F1)" : "[키 매핑] 화면 키 힌트 OFF (F1)");
            }));
            _hookEngine.ProfileSwitchRequested += (idx) => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (idx >= 0 && idx < _keymapProfiles.Count)
                {
                    _cmbKeyProfiles.SelectedIndex = idx;
                    var p = _keymapProfiles[idx];
                    string toast = Loc.F("toast_profile", idx + 1, p.Name);
                    AppendLog("[키 매핑] " + toast);
                    if (_keymapOverlay != null)
                    {
                        _keymapOverlay.ShowToast(toast);
                        SyncFpsOverlay();
                    }
                }
            }));
            _hookEngine.PasteRequested += () => Dispatcher.BeginInvoke(new Action(() => PastePcClipboardToGame()));
            _hookEngine.UiTapCompleted += () => Dispatcher.BeginInvoke(new Action(() => ProbeAndroidImeAndAutoOpenChatAsync()));
            LoadKeymapProfiles();

            string detected = AdbService.DetectDefaultDirectory(_settings.CustomScrcpyDir);
            _adb.SetDirectory(detected);

            _deviceTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _deviceTimer.Tick += async (s, e) => await RefreshDevicesAsync(true);

            _recordTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _recordTimer.Tick += (s, e) => UpdateRecordButtonAppearance();

            _overlayTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            _overlayTimer.Tick += (s, e) => SyncFpsOverlay();

            Loaded += OnLoaded;
            SourceInitialized += OnSourceInitialized;
            Closing += OnClosing;

            _scannedQuests.Clear();
            _scannedQuests.AddRange(QuestOcrService.LoadActiveQuests());
            RefreshQuestPlannerUi();
            RefreshMonsterCodexUi();
            HighlightActiveVisualPreset();

            _isInitializing = false;
            UpdateUiStates();
            UpdateCommandPreview();
            UpdateHomeTelemetryUi();
        }

        private UIElement BuildUi()
        {
            return HuntLinkUiBuilder.Build();
        }

        private void BindControls()
        {
            var root = (FrameworkElement)Content;

            _txtScrcpyStatus = (TextBlock)root.FindName("txtScrcpyStatus");
            _bdScrcpyStatus = (Border)root.FindName("bdScrcpyStatus");
            _txtBrandVer = (TextBlock)root.FindName("txtBrandVer");
            if (_txtBrandVer != null) _txtBrandVer.Text = "v" + UpdateChecker.CurrentVersion;
            _btnUpdate = (Button)root.FindName("btnUpdate");
            _btnDownloadScrcpy = (Button)root.FindName("btnDownloadScrcpy");
            _btnSetupGuide = (Button)root.FindName("btnSetupGuide");
            _btnShortcuts = (Button)root.FindName("btnShortcuts");
            _btnSelectFolder = (Button)root.FindName("btnSelectFolder");
            _btnThemeToggle = (Button)root.FindName("btnThemeToggle");
            _cmbLanguage = (ComboBox)root.FindName("cmbLanguage");

            _cmbDevices = (ComboBox)root.FindName("cmbDevices");
            _btnRefreshDevices = (Button)root.FindName("btnRefreshDevices");
            _btnUsbToWifi = (Button)root.FindName("btnUsbToWifi");
            _btnDisconnectWifi = (Button)root.FindName("btnDisconnectWifi");
            _btnRestartAdb = (Button)root.FindName("btnRestartAdb");
            _txtPairAddr = (TextBox)root.FindName("txtPairAddr");
            _txtPairCode = (TextBox)root.FindName("txtPairCode");
            _btnPair = (Button)root.FindName("btnPair");
            _txtWifiAddr = (TextBox)root.FindName("txtWifiAddr");
            _btnWifiConnect = (Button)root.FindName("btnWifiConnect");

            _cmbCodec = (ComboBox)root.FindName("cmbCodec");
            _txtBitrate = (TextBox)root.FindName("txtBitrate");
            _cmbMaxSize = (ComboBox)root.FindName("cmbMaxSize");
            _cmbMaxFps = (ComboBox)root.FindName("cmbMaxFps");
            _cmbRenderer = (ComboBox)root.FindName("cmbRenderer");
            _cmbVideoEncoder = (ComboBox)root.FindName("cmbVideoEncoder");
            _btnListEncoders = (Button)root.FindName("btnListEncoders");
            _cmbVideoBuffer = (ComboBox)root.FindName("cmbVideoBuffer");
            _cmbHwDec = (ComboBox)root.FindName("cmbHwDec");
            _cmbVsync = (ComboBox)root.FindName("cmbVsync");

            _bdTeleStatus = (Border)root.FindName("bdTeleStatus");
            _txtTeleTitle = (TextBlock)root.FindName("txtTeleTitle");
            _txtTeleStatus = (TextBlock)root.FindName("txtTeleStatus");
            _lblTeleSpec = (TextBlock)root.FindName("lblTeleSpec");
            _txtTeleSpec = (TextBlock)root.FindName("txtTeleSpec");
            _lblTeleFps = (TextBlock)root.FindName("lblTeleFps");
            _txtTeleFps = (TextBlock)root.FindName("txtTeleFps");
            _lblTeleSkip = (TextBlock)root.FindName("lblTeleSkip");
            _txtTeleSkip = (TextBlock)root.FindName("txtTeleSkip");
            _lblTeleTemp = (TextBlock)root.FindName("lblTeleTemp");
            _txtTeleTemp = (TextBlock)root.FindName("txtTeleTemp");
            _txtTeleTip = (TextBlock)root.FindName("txtTeleTip");

            _rbModeKeymap = (RadioButton)root.FindName("rbModeKeymap");
            _rbModeGamepad = (RadioButton)root.FindName("rbModeGamepad");
            _rbModeNormal = (RadioButton)root.FindName("rbModeNormal");
            _txtModeSummary = (TextBlock)root.FindName("txtModeSummary");

            _chkTurnScreenOff = (CheckBox)root.FindName("chkTurnScreenOff");
            _chkStayAwake = (CheckBox)root.FindName("chkStayAwake");
            _chkLowLatency = (CheckBox)root.FindName("chkLowLatency");
            _chkRawAudio = (CheckBox)root.FindName("chkRawAudio");
            _chkNoAudio = (CheckBox)root.FindName("chkNoAudio");
            _chkAudioSafe = (CheckBox)root.FindName("chkAudioSafe");
            _chkFullscreen = (CheckBox)root.FindName("chkFullscreen");
            _chkAlwaysOnTop = (CheckBox)root.FindName("chkAlwaysOnTop");
            _chkRememberWin = (CheckBox)root.FindName("chkRememberWin");
            _chkPrintFps = (CheckBox)root.FindName("chkPrintFps");

            _txtRecordFolder = (TextBox)root.FindName("txtRecordFolder");
            _btnBrowseRecord = (Button)root.FindName("btnBrowseRecord");
            _btnOpenRecord = (Button)root.FindName("btnOpenRecord");

            _chkVirtualDisplay = (CheckBox)root.FindName("chkVirtualDisplay");
            _cmbVdSpec = (ComboBox)root.FindName("cmbVdSpec");
            _chkNoVdDecorations = (CheckBox)root.FindName("chkNoVdDecorations");
            _txtAppSearch = (TextBox)root.FindName("txtAppSearch");
            _cmbApps = (ComboBox)root.FindName("cmbApps");
            _btnRefreshApps = (Button)root.FindName("btnRefreshApps");

            _txtGuideTitle = (TextBlock)root.FindName("txtGuideTitle");
            _txtGuideBody = (TextBlock)root.FindName("txtGuideBody");
            _btnCopyCmd = (Button)root.FindName("btnCopyCmd");

            _btnStart = (Button)root.FindName("btnStart");
            _btnStop = (Button)root.FindName("btnStop");
            _btnScreenOff = (Button)root.FindName("btnScreenOff");
            _btnScreenshot = (Button)root.FindName("btnScreenshot");
            _btnRecordToggle = (Button)root.FindName("btnRecordToggle");
            _btnClearLog = (Button)root.FindName("btnClearLog");
            _txtFpsBadge = (TextBlock)root.FindName("txtFpsBadge");
            _bdFpsBadge = (Border)root.FindName("bdFpsBadge");
            _txtLog = (TextBox)root.FindName("txtLog");

            // Keymap controls
            _bdKmModeWarning = (Border)root.FindName("bdKmModeWarning");
            _txtKmModeWarning = (TextBlock)root.FindName("txtKmModeWarning");
            _chkGamepadKbAssist = (CheckBox)root.FindName("chkGamepadKbAssist");
            _cmbKeyProfiles = (ComboBox)root.FindName("cmbKeyProfiles");
            _btnImportKmp = (Button)root.FindName("btnImportKmp");
            _btnSaveProfile = (Button)root.FindName("btnSaveProfile");
            _btnSaveAsProfile = (Button)root.FindName("btnSaveAsProfile");
            _btnRenameProfile = (Button)root.FindName("btnRenameProfile");
            _btnDeleteProfile = (Button)root.FindName("btnDeleteProfile");
            _btnReloadProfiles = (Button)root.FindName("btnReloadProfiles");
            _btnExportCode = (Button)root.FindName("btnExportCode");
            _btnImportCode = (Button)root.FindName("btnImportCode");
            _chkKmJoy = (CheckBox)root.FindName("chkKmJoy");
            _chkKmCam = (CheckBox)root.FindName("chkKmCam");
            _chkKmLeft = (CheckBox)root.FindName("chkKmLeft");
            _chkKmRight = (CheckBox)root.FindName("chkKmRight");
            _chkKmRightWheel = (CheckBox)root.FindName("chkKmRightWheel");
            _chkKmHints = (CheckBox)root.FindName("chkKmHints");
            _chkKmAutoChat = (CheckBox)root.FindName("chkKmAutoChat");
            _cmbKmToggleKey = (ComboBox)root.FindName("cmbKmToggleKey");
            _sldKmSensX = (Slider)root.FindName("sldKmSensX");
            _txtKmSensXVal = (TextBlock)root.FindName("txtKmSensXVal");
            _sldKmSensY = (Slider)root.FindName("sldKmSensY");
            _txtKmSensYVal = (TextBlock)root.FindName("txtKmSensYVal");
            _sldHintOpacity = (Slider)root.FindName("sldHintOpacity");
            _txtHintOpacityVal = (TextBlock)root.FindName("txtHintOpacityVal");
            _sldHintScale = (Slider)root.FindName("sldHintScale");
            _txtHintScaleVal = (TextBlock)root.FindName("txtHintScaleVal");
            _btnKmStart = (Button)root.FindName("btnKmStart");
            _btnKmStop = (Button)root.FindName("btnKmStop");
            _btnKmEditOverlay = (Button)root.FindName("btnKmEditOverlay");
            _lstKmKeys = (ListBox)root.FindName("lstKmKeys");
            _txtKmNewKey = (TextBox)root.FindName("txtKmNewKey");
            _txtKmNewLabel = (TextBox)root.FindName("txtKmNewLabel");
            _chkKmNewWheel = (CheckBox)root.FindName("chkKmNewWheel");
            _btnKmAddKey = (Button)root.FindName("btnKmAddKey");
            _btnKmDelKey = (Button)root.FindName("btnKmDelKey");

            // Quest Planner controls
            _btnQuestBatchScan = (Button)root.FindName("btnQuestBatchScan");
            _btnQuestScanOne = (Button)root.FindName("btnQuestScanOne");
            _btnQuestUndo = (Button)root.FindName("btnQuestUndo");
            _btnQuestResetDaily = (Button)root.FindName("btnQuestResetDaily");
            _btnQuestClear = (Button)root.FindName("btnQuestClear");
            _txtQuestDaily = (TextBlock)root.FindName("txtQuestDaily");
            _txtQuestCount = (TextBlock)root.FindName("txtQuestCount");
            _txtQuestBanner = (TextBlock)root.FindName("txtQuestBanner");
            _pnlQuestPlans = (StackPanel)root.FindName("pnlQuestPlans");

            // HuntLink v2.0 Sidebar, Presets, Home Summary, Codex, Extra Args, Collapsible Log
            _navHome = (RadioButton)root.FindName("navHome");
            _navKeymap = (RadioButton)root.FindName("navKeymap");
            _navQuest = (RadioButton)root.FindName("navQuest");
            _navCodex = (RadioButton)root.FindName("navCodex");
            _navAdvanced = (RadioButton)root.FindName("navAdvanced");
            _pageHome = (FrameworkElement)root.FindName("pageHome");
            _pageKeymap = (FrameworkElement)root.FindName("pageKeymap");
            _pageQuest = (FrameworkElement)root.FindName("pageQuest");
            _pageCodex = (FrameworkElement)root.FindName("pageCodex");
            _pageAdvanced = (FrameworkElement)root.FindName("pageAdvanced");

            _btnPreset1080 = (Button)root.FindName("btnPreset1080");
            _btnPresetCool = (Button)root.FindName("btnPresetCool");
            _btnPreset1440 = (Button)root.FindName("btnPreset1440");
            _btnPresetMonitor = (Button)root.FindName("btnPresetMonitor");
            _btnPresetNative = (Button)root.FindName("btnPresetNative");
            _btnPresetWifi = (Button)root.FindName("btnPresetWifi");
            _chkAutoMuteBg = (CheckBox)root.FindName("chkAutoMuteBg");
            _chkClipboardSync = (CheckBox)root.FindName("chkClipboardSync");
            _chkQuestNestFirst = (CheckBox)root.FindName("chkQuestNestFirst");

            _bdHomeQuestCard = (Border)root.FindName("bdHomeQuestCard");
            _btnGoQuestTab = (Button)root.FindName("btnGoQuestTab");
            _txtHomeQuestMeta = (TextBlock)root.FindName("txtHomeQuestMeta");
            _txtHomeQuestRec = (TextBlock)root.FindName("txtHomeQuestRec");
            _btnBottomOpenFolder = (Button)root.FindName("btnBottomOpenFolder");
            _btnToggleLog = (Button)root.FindName("btnToggleLog");
            _bdLogDrawer = (Border)root.FindName("bdLogDrawer");

            _txtCodexSearch = (TextBox)root.FindName("txtCodexSearch");
            _txtCodexSearchHint = (TextBlock)root.FindName("txtCodexSearchHint");
            _cmbCodexRegion = (ComboBox)root.FindName("cmbCodexRegion");
            _cmbCodexElement = (ComboBox)root.FindName("cmbCodexElement");
            _cmbCodexSpecies = (ComboBox)root.FindName("cmbCodexSpecies");
            _pnlCodexList = (StackPanel)root.FindName("pnlCodexList");

            _txtExtraArgs = (TextBox)root.FindName("txtExtraArgs");
            _txtExtraArgsHint = (TextBlock)root.FindName("txtExtraArgsHint");

            _pnlConnStatus = (DockPanel)root.FindName("pnlConnStatus");
            _bdConnBadge = (Border)root.FindName("bdConnBadge");
            _txtConnBadge = (TextBlock)root.FindName("txtConnBadge");
            _bdBattBadge = (Border)root.FindName("bdBattBadge");
            _txtBattBadge = (TextBlock)root.FindName("txtBattBadge");
            _txtConnDetail = (TextBlock)root.FindName("txtConnDetail");

            _batteryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
            _batteryTimer.Tick += async (s, e) =>
            {
                var d = _cmbDevices != null ? _cmbDevices.SelectedItem as DeviceInfo : null;
                if (d != null && d.State == "device")
                    await RefreshBatteryBadgeAsync(d);
            };
            _batteryTimer.Start();

            // Interactive guides + tooltips (localized via Loc keys)
            AttachGuide(_btnDownloadScrcpy, "g_dl_t", "g_dl_b");
            AttachGuide(_btnSetupGuide, "g_setup_t", "g_setup_b");
            AttachGuide(_btnShortcuts, "g_short_t", "g_short_b");
            AttachGuide(_btnUsbToWifi, "g_u2w_t", "g_u2w_b");
            AttachGuide(_btnDisconnectWifi, "g_discw_t", "g_discw_b");
            AttachGuide(_btnRestartAdb, "g_adb_t", "g_adb_b");
            AttachGuide(_cmbCodec, "g_codec_t", "g_codec_b");
            AttachGuide(_txtBitrate, "g_br_t", "g_br_b");
            AttachGuide(_cmbMaxSize, "g_ms_t", "g_ms_b");
            AttachGuide(_cmbMaxFps, "g_fps_t", "g_fps_b");
            AttachGuide(_cmbRenderer, "g_ren_t", "g_ren_b");
            AttachGuide(_cmbVideoEncoder, "g_venc_t", "g_venc_b");
            AttachGuide(_btnListEncoders, "g_venc_t", "g_venc_b");
            AttachGuide(_cmbVideoBuffer, "g_vbuf_t", "g_vbuf_b");
            if (_cmbHwDec != null) AttachGuide(_cmbHwDec, "g_hwdec_t", "g_hwdec_b");
            if (_cmbVsync != null) AttachGuide(_cmbVsync, "g_vsync_t", "g_vsync_b");
            AttachGuide(_rbModeKeymap, "g_mkm_t", "g_mkm_b");
            AttachGuide(_rbModeGamepad, "g_mgp_t", "g_mgp_b");
            AttachGuide(_rbModeNormal, "g_mnm_t", "g_mnm_b");
            AttachGuide(_chkTurnScreenOff, "g_soff_t", "g_soff_b");
            AttachGuide(_chkStayAwake, "g_awake_t", "g_awake_b");
            AttachGuide(_chkLowLatency, "g_ll_t", "g_ll_b");
            if (_chkRawAudio != null) AttachGuide(_chkRawAudio, "g_rawaud_t", "g_rawaud_b");
            if (_chkClipboardSync != null) AttachGuide(_chkClipboardSync, "g_clipsync_t", "g_clipsync_b");
            AttachGuide(_chkNoAudio, "g_noaud_t", "g_noaud_b");
            AttachGuide(_chkAudioSafe, "g_audsafe_t", "g_audsafe_b");
            AttachGuide(_chkFullscreen, "g_fs_t", "g_fs_b");
            AttachGuide(_chkAlwaysOnTop, "g_aot_t", "g_aot_b");
            AttachGuide(_chkRememberWin, "g_remwin_t", "g_remwin_b");
            AttachGuide(_chkPrintFps, "g_pfps_t", "g_pfps_b");
            AttachGuide(_chkGamepadKbAssist, "g_gpkb_t", "g_gpkb_b");
            if (_btnScreenOff != null) AttachGuide(_btnScreenOff, "g_scroff_t", "g_scroff_b");
            AttachGuide(_btnScreenshot, "g_shot_t", "g_shot_b");
            AttachGuide(_btnRecordToggle, "g_rec_t", "g_rec_b");
            AttachGuide(_chkVirtualDisplay, "g_vd_t", "g_vd_b");
            AttachGuide(_cmbVdSpec, "g_vds_t", "g_vds_b");
            AttachGuide(_chkNoVdDecorations, "g_nodecor_t", "g_nodecor_b");
            AttachGuide(_cmbApps, "g_apps_t", "g_apps_b");
            AttachGuide(_txtAppSearch, "g_appsearch_t", "g_appsearch_b");

            // Events
            _btnUpdate.Click += BtnUpdate_Click;
            _btnDownloadScrcpy.Click += (s, e) => OpenUrl(ScrcpyReleasesUrl);
            _btnSetupGuide.Click += (s, e) => ShowSetupGuideDialog();
            _btnShortcuts.Click += (s, e) => ShowShortcutsDialog();
            _btnSelectFolder.Click += BtnSelectFolder_Click;
            if (_btnThemeToggle != null)
            {
                _btnThemeToggle.Click += (s, e) =>
                {
                    ApplyTheme(!_isDarkTheme);
                    if (_settings != null)
                    {
                        _settings.Theme = _isDarkTheme ? "dark" : "light";
                        _settings.Save();
                    }
                };
            }
            _cmbLanguage.SelectionChanged += (s, e) =>
            {
                if (_isInitializing) return;
                string lang = GetSelectedTag(_cmbLanguage, "ko");
                Loc.SetLanguage(lang);
                _settings.Language = lang;
                _settings.Save();
                ApplyLanguage();
            };
            _btnRefreshDevices.Click += async (s, e) => await RefreshDevicesAsync(false);
            _btnUsbToWifi.Click += BtnUsbToWifi_Click;
            _btnDisconnectWifi.Click += BtnDisconnectWifi_Click;
            _btnRestartAdb.Click += BtnRestartAdb_Click;
            _btnPair.Click += BtnPair_Click;
            _btnWifiConnect.Click += BtnWifiConnect_Click;
            _btnBrowseRecord.Click += BtnBrowseRecord_Click;
            _btnOpenRecord.Click += BtnOpenRecord_Click;
            _btnRefreshApps.Click += async (s, e) => await LoadAppsAsync(true);
            _btnListEncoders.Click += async (s, e) => await LoadVideoEncodersAsync();
            _btnCopyCmd.Click += (s, e) => { Clipboard.SetText("scrcpy.exe " + BuildScrcpyArguments(null)); AppendLog("[안내] 현재 설정의 실행 명령어가 클립보드에 복사되었습니다."); };
            _btnStart.Click += BtnStart_Click;
            _btnStop.Click += (s, e) => StopScrcpy();
            if (_btnScreenOff != null) _btnScreenOff.Click += BtnScreenOff_Click;
            _btnScreenshot.Click += BtnScreenshot_Click;
            _btnRecordToggle.Click += BtnRecordToggle_Click;
            _btnClearLog.Click += (s, e) => _txtLog.Clear();

            // Keymap events
            AttachGuide(_btnImportKmp, "g_kmp_t", "g_kmp_b");
            AttachGuide(_btnKmStart, "g_kmstart_t", "g_kmstart_b");
            AttachGuide(_btnKmEditOverlay, "g_kmedit_t", "g_kmedit_b");

            _cmbKeyProfiles.SelectionChanged += (s, e) =>
            {
                var p = _cmbKeyProfiles.SelectedItem as KeymapProfile;
                if (p != null)
                {
                    _activeProfile = p;
                    ApplyProfileToUi();
                    _hookEngine.SetProfile(_activeProfile);
                    if (_keymapOverlay != null) _keymapOverlay.SetProfile(_activeProfile);
                    UpdateModeSummary();
                    UpdateUiStates();
                    UpdateMirrorWindowTitle();
                }
            };
            _btnImportKmp.Click += BtnImportKmp_Click;
            _btnSaveProfile.Click += BtnSaveProfile_Click;
            _btnSaveAsProfile.Click += BtnSaveAsProfile_Click;
            _btnRenameProfile.Click += BtnRenameProfile_Click;
            _btnDeleteProfile.Click += BtnDeleteProfile_Click;
            _btnReloadProfiles.Click += (s, e) => { LoadKeymapProfiles(_activeProfile != null ? _activeProfile.Name : null); AppendLog("[키 매핑] 프로파일 목록을 새로고침했습니다."); };
            _btnExportCode.Click += BtnExportCode_Click;
            _btnImportCode.Click += BtnImportCode_Click;
            AttachGuide(_btnExportCode, "g_expcode_t", "g_expcode_b");
            AttachGuide(_btnImportCode, "g_impcode_t", "g_impcode_b");
            _btnKmStart.Click += BtnKmStart_Click;
            _btnKmStop.Click += (s, e) => PauseKeymap();
            _btnKmEditOverlay.Click += BtnKmEditOverlay_Click;
            _btnKmAddKey.Click += BtnKmAddKey_Click;
            _btnKmDelKey.Click += BtnKmDelKey_Click;

            _btnQuestBatchScan.Click += async (s, e) => await ScanQuestListBatchAsync();
            _btnQuestScanOne.Click += async (s, e) => await ScanCurrentQuestAsync(true);
            _btnQuestUndo.Click += (s, e) =>
            {
                if (_scannedQuests.Count == 0) return;
                var last = _scannedQuests[_scannedQuests.Count - 1];
                _scannedQuests.RemoveAt(_scannedQuests.Count - 1);
                RefreshQuestPlannerUi();
                AppendLog("[퀘스트] 마지막 수집 취소: " + last.ObjectiveText);
            };
            _btnQuestClear.Click += (s, e) =>
            {
                _scannedQuests.Clear();
                RefreshQuestPlannerUi();
                AppendLog("[퀘스트] 보유 퀘스트 목록을 모두 비웠습니다.");
            };

            // HuntLink v2.0 Navigation, Presets, Codex, Bottom Bar & Extra Args events
            _navHome.Checked += (s, e) => SwitchPage("home");
            _navKeymap.Checked += (s, e) => SwitchPage("keymap");
            _navQuest.Checked += (s, e) => SwitchPage("quest");
            _navCodex.Checked += (s, e) => SwitchPage("codex");
            _navAdvanced.Checked += (s, e) => SwitchPage("advanced");

            _btnPreset1080.Click += (s, e) => ApplyVisualPreset("1080p");
            if (_btnPresetCool != null) _btnPresetCool.Click += (s, e) => ApplyVisualPreset("cool720");
            _btnPreset1440.Click += (s, e) => ApplyVisualPreset("1440p");
            _btnPresetMonitor.Click += (s, e) => ApplyVisualPreset("monitor");
            _btnPresetNative.Click += (s, e) => ApplyVisualPreset("native");
            _btnPresetWifi.Click += (s, e) => ApplyVisualPreset("wifi");

            AttachGuide(_btnPreset1080, "g_p1080_t", "g_p1080_b");
            if (_btnPresetCool != null) AttachGuide(_btnPresetCool, "g_pcool_t", "g_pcool_b");
            AttachGuide(_btnPreset1440, "g_p1440_t", "g_p1440_b");
            AttachGuide(_btnPresetMonitor, "g_pmon_t", "g_pmon_b");
            AttachGuide(_btnPresetNative, "g_pnat_t", "g_pnat_b");
            AttachGuide(_btnPresetWifi, "g_pwifi_t", "g_pwifi_b");
            AttachGuide(_chkAutoMuteBg, "g_amute_t", "g_amute_b");
            AttachGuide(_chkKmAutoChat, "g_autochat_t", "g_autochat_b");
            if (_chkKmAutoChat != null)
            {
                _chkKmAutoChat.Checked += (s, e) => { if (!_isInitializing) SaveSettingsFromUi(); };
                _chkKmAutoChat.Unchecked += (s, e) => { if (!_isInitializing) SaveSettingsFromUi(); };
            }
            AttachGuide(_chkQuestNestFirst, "g_qnest_t", "g_qnest_b");
            AttachGuide(_btnQuestBatchScan, "g_qbatch_t", "g_qbatch_b");
            AttachGuide(_txtExtraArgs, "g_extra_t", "g_extra_b");

            _chkAutoMuteBg.Checked += (s, e) => { if (!_isInitializing) SaveSettingsFromUi(); };
            _chkAutoMuteBg.Unchecked += (s, e) =>
            {
                if (!_isInitializing) SaveSettingsFromUi();
                if (_scrcpyProcess != null && !_scrcpyProcess.HasExited && _lastAutoMuteState)
                {
                    AudioMuteHelper.SetProcessMute(_scrcpyProcess.Id, false);
                    _lastAutoMuteState = false;
                }
            };
            _chkQuestNestFirst.Checked += (s, e) => { if (!_isInitializing) { SaveSettingsFromUi(); RefreshQuestPlannerUi(); } };
            _chkQuestNestFirst.Unchecked += (s, e) => { if (!_isInitializing) { SaveSettingsFromUi(); RefreshQuestPlannerUi(); } };

            _btnGoQuestTab.Click += (s, e) => { _navQuest.IsChecked = true; };
            _bdHomeQuestCard.MouseLeftButtonUp += (s, e) => { _navQuest.IsChecked = true; };
            _btnBottomOpenFolder.Click += BtnOpenRecord_Click;
            _btnToggleLog.Click += (s, e) =>
            {
                bool open = _bdLogDrawer.Visibility != Visibility.Visible;
                _bdLogDrawer.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                _btnToggleLog.Content = open ? Loc.T("btn_toggle_log_close") : Loc.T("btn_toggle_log_open");
            };

            _txtCodexSearch.TextChanged += (s, e) =>
            {
                if (_txtCodexSearchHint != null)
                    _txtCodexSearchHint.Visibility = string.IsNullOrEmpty(_txtCodexSearch.Text) ? Visibility.Visible : Visibility.Collapsed;
                RefreshMonsterCodexUi();
            };
            _cmbCodexRegion.SelectionChanged += (s, e) => RefreshMonsterCodexUi();
            if (_cmbCodexElement != null) _cmbCodexElement.SelectionChanged += (s, e) => RefreshMonsterCodexUi();
            _cmbCodexSpecies.SelectionChanged += (s, e) => RefreshMonsterCodexUi();

            _txtExtraArgs.TextChanged += (s, e) =>
            {
                if (_txtExtraArgsHint != null)
                    _txtExtraArgsHint.Visibility = string.IsNullOrEmpty(_txtExtraArgs.Text) ? Visibility.Visible : Visibility.Collapsed;
            };
            _btnQuestResetDaily.Click += (s, e) =>
            {
                _settings.DailyQuestClearedCount = 0;
                _settings.DailyQuestDateKey = GetDailyQuestDateKey();
                _settings.Save();
                UpdateDailyQuestCounterUi();
                AppendLog("[퀘스트] 오늘 완료 카운터를 0으로 초기화했습니다.");
            };
            AttachGuide(_chkKmNewWheel, "g_newwheel_t", "g_newwheel_b");
            AttachGuide(_chkKmRight, "g_rclick_t", "g_rclick_b");
            AttachGuide(_chkKmRightWheel, "g_rwheel_t", "g_rwheel_b");

            _txtKmNewKey.PreviewKeyDown += (s, e) =>
            {
                Key k = (e.Key == Key.System) ? e.SystemKey : e.Key;
                int vk = KeyInterop.VirtualKeyFromKey(k);
                int mods = 0;
                if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) mods |= 1;
                if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) mods |= 2;
                if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0) mods |= 4;

                // Wait for main key when only a modifier (Ctrl/Shift/Alt) is pressed
                if (vk == 16 || vk == 160 || vk == 161 || vk == 17 || vk == 162 || vk == 163 || vk == 18 || vk == 164 || vk == 165)
                {
                    var mp = new List<string>();
                    if ((mods & 1) != 0 || vk == 17 || vk == 162 || vk == 163) mp.Add("Ctrl");
                    if ((mods & 2) != 0 || vk == 16 || vk == 160 || vk == 161) mp.Add("Shift");
                    if ((mods & 4) != 0 || vk == 18 || vk == 164 || vk == 165) mp.Add("Alt");
                    _txtKmNewKey.Text = string.Join("+", mp.ToArray()) + "+...";
                    _txtKmNewKey.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2563EB"));
                    e.Handled = true;
                    return;
                }

                _pendingNewKeyVk = vk;
                _pendingNewKeyMods = mods;
                _txtKmNewKey.Text = KeyNameHelper.GetComboName(_pendingNewKeyMods, _pendingNewKeyVk);
                _txtKmNewKey.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0F172A"));
                e.Handled = true;
            };
            _txtKmNewKey.PreviewMouseDown += (s, e) =>
            {
                int mvk = 0;
                if (e.ChangedButton == MouseButton.Middle) mvk = 4;
                else if (e.ChangedButton == MouseButton.XButton1) mvk = 5;
                else if (e.ChangedButton == MouseButton.XButton2) mvk = 6;
                if (mvk > 0)
                {
                    int mods = 0;
                    if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) mods |= 1;
                    if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) mods |= 2;
                    if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0) mods |= 4;
                    _pendingNewKeyVk = mvk;
                    _pendingNewKeyMods = mods;
                    _txtKmNewKey.Text = KeyNameHelper.GetComboName(_pendingNewKeyMods, _pendingNewKeyVk);
                    _txtKmNewKey.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0F172A"));
                    e.Handled = true;
                }
            };
            AttachGuide(_txtKmNewKey, "g_newkey_t", "g_newkey_b");

            Action onKmChanged = () =>
            {
                if (_isInitializing || _activeProfile == null) return;
                SyncProfileFromUi();
                if (_keymapOverlay != null) _keymapOverlay.Redraw();
            };
            _chkKmJoy.Checked += (s, e) => onKmChanged();
            _chkKmJoy.Unchecked += (s, e) => onKmChanged();
            _chkKmCam.Checked += (s, e) => onKmChanged();
            _chkKmCam.Unchecked += (s, e) => onKmChanged();
            _chkKmLeft.Checked += (s, e) => onKmChanged();
            _chkKmLeft.Unchecked += (s, e) => onKmChanged();
            _chkKmRight.Checked += (s, e) => onKmChanged();
            _chkKmRight.Unchecked += (s, e) => onKmChanged();
            _chkKmRightWheel.Checked += (s, e) => onKmChanged();
            _chkKmRightWheel.Unchecked += (s, e) => onKmChanged();
            _chkKmHints.Checked += (s, e) => { if (_keymapOverlay != null) _keymapOverlay.SetShowHints(true); SyncFpsOverlay(); UpdateHomeTelemetryUi(); };
            _chkKmHints.Unchecked += (s, e) => { if (_keymapOverlay != null) _keymapOverlay.SetShowHints(false); ReleaseOverlayIfUnused(); UpdateHomeTelemetryUi(); };
            _cmbKmToggleKey.SelectionChanged += (s, e) => onKmChanged();
            _sldKmSensX.ValueChanged += (s, e) =>
            {
                if (_txtKmSensXVal != null) _txtKmSensXVal.Text = _sldKmSensX.Value.ToString("0.00");
                onKmChanged();
            };
            _sldKmSensY.ValueChanged += (s, e) =>
            {
                if (_txtKmSensYVal != null) _txtKmSensYVal.Text = _sldKmSensY.Value.ToString("0.00");
                onKmChanged();
            };
            Action onHintStyleChanged = () =>
            {
                if (_txtHintOpacityVal != null) _txtHintOpacityVal.Text = Math.Round(_sldHintOpacity.Value * 100) + "%";
                if (_txtHintScaleVal != null) _txtHintScaleVal.Text = Math.Round(_sldHintScale.Value * 100) + "%";
                if (_keymapOverlay != null) _keymapOverlay.SetHintAppearance(_sldHintOpacity.Value, _sldHintScale.Value);
            };
            _sldHintOpacity.ValueChanged += (s, e) => onHintStyleChanged();
            _sldHintScale.ValueChanged += (s, e) => onHintStyleChanged();

            _cmbDevices.SelectionChanged += async (s, e) =>
            {
                UpdateUiStates();
                UpdateCommandPreview();
                var dev = _cmbDevices.SelectedItem as DeviceInfo;
                var _ = RefreshConnectionSpeedAsync(dev);
                if (dev != null && dev.State == "device" && dev.Serial != _appsLoadedForSerial)
                    await LoadAppsAsync(false);
            };

            _txtAppSearch.TextChanged += (s, e) =>
            {
                var hint = ((FrameworkElement)Content).FindName("txtAppSearchHint") as TextBlock;
                if (hint != null)
                    hint.Visibility = string.IsNullOrEmpty(_txtAppSearch.Text) ? Visibility.Visible : Visibility.Collapsed;
                FilterApps();
            };

            Action onOptChanged = () =>
            {
                if (_isInitializing) return;
                UpdateUiStates();
                UpdateCommandPreview();
                UpdateHomeTelemetryUi();
            };

            _cmbCodec.SelectionChanged += (s, e) => onOptChanged();
            _txtBitrate.TextChanged += (s, e) => onOptChanged();
            _cmbMaxSize.SelectionChanged += (s, e) => onOptChanged();
            _cmbMaxSize.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent, new TextChangedEventHandler((s, e) => onOptChanged()));
            _cmbMaxFps.SelectionChanged += (s, e) => onOptChanged();
            _cmbMaxFps.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent, new TextChangedEventHandler((s, e) => onOptChanged()));
            _cmbRenderer.SelectionChanged += (s, e) => onOptChanged();
            if (_cmbVideoBuffer != null)
            {
                _cmbVideoBuffer.SelectionChanged += (s, e) => onOptChanged();
                _cmbVideoBuffer.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent, new TextChangedEventHandler((s, e) => onOptChanged()));
            }
            if (_cmbHwDec != null) _cmbHwDec.SelectionChanged += (s, e) => onOptChanged();
            if (_cmbVsync != null) _cmbVsync.SelectionChanged += (s, e) => onOptChanged();

            _rbModeKeymap.Checked += (s, e) => onOptChanged();
            _rbModeGamepad.Checked += (s, e) => onOptChanged();
            _rbModeNormal.Checked += (s, e) => onOptChanged();

            _chkTurnScreenOff.Checked += (s, e) => onOptChanged();
            _chkTurnScreenOff.Unchecked += (s, e) => onOptChanged();
            _chkStayAwake.Checked += (s, e) => onOptChanged();
            _chkStayAwake.Unchecked += (s, e) => onOptChanged();
            _chkLowLatency.Checked += (s, e) => onOptChanged();
            _chkLowLatency.Unchecked += (s, e) => onOptChanged();
            if (_chkRawAudio != null)
            {
                _chkRawAudio.Checked += (s, e) => onOptChanged();
                _chkRawAudio.Unchecked += (s, e) => onOptChanged();
            }
            _chkNoAudio.Checked += (s, e) => onOptChanged();
            _chkNoAudio.Unchecked += (s, e) => onOptChanged();
            _chkAudioSafe.Checked += (s, e) => onOptChanged();
            _chkAudioSafe.Unchecked += (s, e) => onOptChanged();
            _chkFullscreen.Checked += (s, e) => onOptChanged();
            _chkFullscreen.Unchecked += (s, e) => onOptChanged();
            _chkAlwaysOnTop.Checked += (s, e) => { if (!_isInitializing) ApplyAlwaysOnTopLive(true); onOptChanged(); };
            _chkAlwaysOnTop.Unchecked += (s, e) => { if (!_isInitializing) ApplyAlwaysOnTopLive(false); onOptChanged(); };
            _chkRememberWin.Checked += (s, e) => onOptChanged();
            _chkRememberWin.Unchecked += (s, e) => onOptChanged();
            _chkPrintFps.Checked += (s, e) => onOptChanged();
            _chkPrintFps.Unchecked += (s, e) => onOptChanged();
            if (_chkClipboardSync != null)
            {
                _chkClipboardSync.Checked += (s, e) => onOptChanged();
                _chkClipboardSync.Unchecked += (s, e) => onOptChanged();
            }
            _chkGamepadKbAssist.Checked += (s, e) =>
            {
                if (_isInitializing) return;
                _settings.GamepadKeyboardAssist = true;
                _settings.Save();
                if (_activeProfile != null && _activeProfile.IsBuiltIn && _activeProfile.EnableJoystick)
                {
                    for (int i = 0; i < _keymapProfiles.Count; i++)
                    {
                        if (_keymapProfiles[i].Name.Contains("게임패드 보조"))
                        {
                            _cmbKeyProfiles.SelectedIndex = i;
                            break;
                        }
                    }
                }
                if (GetControlMode() == "gamepad" && _scrcpyProcess != null && !_scrcpyProcess.HasExited && _hookEngine != null && !_hookEngine.IsActive)
                    BtnKmStart_Click(null, null);
            };
            _chkGamepadKbAssist.Unchecked += (s, e) =>
            {
                if (_isInitializing) return;
                _settings.GamepadKeyboardAssist = false;
                _settings.Save();
                if (GetControlMode() == "gamepad" && _hookEngine != null && _hookEngine.IsActive)
                    StopKeymap();
            };

            _chkVirtualDisplay.Checked += (s, e) => onOptChanged();
            _chkVirtualDisplay.Unchecked += (s, e) => onOptChanged();
            _cmbVdSpec.SelectionChanged += (s, e) => onOptChanged();
            _cmbVdSpec.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent, new TextChangedEventHandler((s, e) => onOptChanged()));
            _chkNoVdDecorations.Checked += (s, e) => onOptChanged();
            _chkNoVdDecorations.Unchecked += (s, e) => onOptChanged();
            _cmbApps.SelectionChanged += (s, e) => onOptChanged();
        }

        private void AttachGuide(FrameworkElement el, string titleKey, string bodyKey)
        {
            if (el == null) return;
            _guideBindings.Add(Tuple.Create(el, titleKey, bodyKey));
            el.ToolTip = Loc.T(bodyKey);
            el.MouseEnter += (s, e) =>
            {
                _txtGuideTitle.Text = Loc.T(titleKey);
                _txtGuideBody.Text = Loc.T(bodyKey);
            };
            el.MouseLeave += (s, e) =>
            {
                _txtGuideTitle.Text = Loc.T("guide_title");
                _txtGuideBody.Text = Loc.T("guide_body");
            };
        }

        private void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show("브라우저를 열 수 없습니다: " + ex.Message, "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ShowSetupGuideDialog()
        {
            MessageBox.Show(this, Loc.T("dlg_guide_body"), Loc.T("dlg_guide_title"), MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void ShowShortcutsDialog()
        {
            MessageBox.Show(this, Loc.T("dlg_short_body"), Loc.T("dlg_short_title"), MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                _launcherHwnd = hwnd;
                var src = HwndSource.FromHwnd(hwnd);
                if (src != null)
                {
                    src.AddHook(WndProc);
                    var rid = new RAWINPUTDEVICE[]
                    {
                        new RAWINPUTDEVICE
                        {
                            usUsagePage = 0x01, // Generic Desktop
                            usUsage = 0x02,     // Mouse
                            dwFlags = RIDEV_INPUTSINK,
                            hwndTarget = hwnd
                        },
                        new RAWINPUTDEVICE
                        {
                            usUsagePage = 0x0C, // Consumer Control (Xbox Share button)
                            usUsage = 0x01,     // Consumer Control
                            dwFlags = RIDEV_INPUTSINK,
                            hwndTarget = hwnd
                        }
                    };
                    RegisterRawInputDevices(rid, (uint)rid.Length, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE)));
                }
            }
            catch { }
        }

        private bool IsOurOrMirrorWindowFocused()
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero) return false;
            IntPtr launcherHwnd = new WindowInteropHelper(this).Handle;
            if (launcherHwnd != IntPtr.Zero && fg == launcherHwnd) return true;
            if (_chatWindow != null && _chatWindow.IsVisible)
            {
                IntPtr chatHwnd = new WindowInteropHelper(_chatWindow).Handle;
                if (chatHwnd != IntPtr.Zero && fg == chatHwnd) return true;
            }
            if (_scrcpyProcess != null && !_scrcpyProcess.HasExited)
            {
                try
                {
                    IntPtr targetHwnd = GetMirrorWindowHandle();
                    if (targetHwnd != IntPtr.Zero && fg == targetHwnd) return true;
                }
                catch { }
            }
            return false;
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY)
            {
                if (!IsOurOrMirrorWindowFocused())
                    return IntPtr.Zero;
                int id = wParam.ToInt32();
                if (id == HOTKEY_QUEST_SCAN)
                {
                    handled = true;
                    var _ = ScanCurrentQuestAsync(true);
                    return IntPtr.Zero;
                }
                if (id == HOTKEY_QUEST_BATCH)
                {
                    handled = true;
                    var _ = ScanQuestListBatchAsync();
                    return IntPtr.Zero;
                }
                if (id == HOTKEY_SCREENSHOT || id == HOTKEY_SCREENSHOT_ALT)
                {
                    handled = true;
                    if (_scrcpyProcess != null && !_scrcpyProcess.HasExited)
                        BtnScreenshot_Click(null, null);
                    return IntPtr.Zero;
                }
                if (id == HOTKEY_CHAT)
                {
                    handled = true;
                    if (_scrcpyProcess != null && !_scrcpyProcess.HasExited)
                        ToggleChatBar();
                    return IntPtr.Zero;
                }
            }
            if (msg == WM_INPUT)
            {
                bool needMouse = _hookEngine != null && _hookEngine.IsActive && (_hookEngine.IsCameraLocked || _hookEngine.IsWheelDragging);
                bool mirroring = _scrcpyProcess != null && !_scrcpyProcess.HasExited;
                if (needMouse || mirroring)
                {
                    uint headerSize = (uint)Marshal.SizeOf(typeof(RAWINPUTHEADER));
                    uint size = 0;
                    GetRawInputData(lParam, RID_INPUT, null, ref size, headerSize);
                    if (size >= headerSize + 8 && size <= 512)
                    {
                        byte[] buf = new byte[size];
                        if (GetRawInputData(lParam, RID_INPUT, buf, ref size, headerSize) == size)
                        {
                            uint dwType = BitConverter.ToUInt32(buf, 0);
                            if (dwType == RIM_TYPEMOUSE && needMouse && size >= headerSize + 20)
                            {
                                ushort usFlags = BitConverter.ToUInt16(buf, (int)headerSize);
                                if ((usFlags & 0x01) == 0) // Relative mouse movement (MOUSE_MOVE_RELATIVE)
                                {
                                    int dx = BitConverter.ToInt32(buf, (int)headerSize + 12);
                                    int dy = BitConverter.ToInt32(buf, (int)headerSize + 16);
                                    if (dx != 0 || dy != 0)
                                        _hookEngine.OnRawMouseDelta(dx, dy);
                                }
                            }
                            else if (dwType == RIM_TYPEHID && mirroring)
                            {
                                uint dwSizeHid = BitConverter.ToUInt32(buf, (int)headerSize);
                                uint dwCount = BitConverter.ToUInt32(buf, (int)headerSize + 4);
                                int rawOffset = (int)headerSize + 8;
                                if (dwSizeHid >= 2 && dwSizeHid <= 8 && dwCount >= 1 && rawOffset + (int)dwSizeHid <= buf.Length)
                                {
                                    // Xbox Series Share button emits Consumer Control usage 0x00B2 (Record)
                                    bool isShare = false;
                                    if (buf[rawOffset] == 0xB2 && (dwSizeHid < 2 || buf[rawOffset + 1] == 0x00))
                                        isShare = true;
                                    else if (dwSizeHid >= 2 && buf[rawOffset + 1] == 0xB2 && (dwSizeHid < 3 || buf[rawOffset + 2] == 0x00))
                                        isShare = true;

                                    if (isShare && (DateTime.UtcNow - _lastShareShotUtc).TotalMilliseconds > 800)
                                    {
                                        IntPtr targetHwnd = GetMirrorWindowHandle();
                                        if (targetHwnd != IntPtr.Zero && GetForegroundWindow() == targetHwnd)
                                        {
                                            _lastShareShotUtc = DateTime.UtcNow;
                                            BtnScreenshot_Click(null, null);
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
            return IntPtr.Zero;
        }

        private IntPtr GetMirrorWindowHandle()
        {
            if (_scrcpyProcess == null || _scrcpyProcess.HasExited)
            {
                _cachedMirrorHwnd = IntPtr.Zero;
                return IntPtr.Zero;
            }
            if (_cachedMirrorHwnd != IntPtr.Zero && IsWindow(_cachedMirrorHwnd) &&
                (IsWindowVisible(_cachedMirrorHwnd) || IsIconic(_cachedMirrorHwnd)))
            {
                return _cachedMirrorHwnd;
            }
            IntPtr cand = IntPtr.Zero;
            try
            {
                _scrcpyProcess.Refresh();
                cand = _scrcpyProcess.MainWindowHandle;
            }
            catch
            {
                cand = IntPtr.Zero;
            }
            if (cand != IntPtr.Zero && (IsWindowVisible(cand) || IsIconic(cand)))
                _cachedMirrorHwnd = cand;
            else
                _cachedMirrorHwnd = IntPtr.Zero;
            return cand;
        }

        private static void DisableProcessPowerThrottling(IntPtr hProcess)
        {
            if (hProcess == IntPtr.Zero) return;
            try
            {
                var state = new PROCESS_POWER_THROTTLING_STATE
                {
                    Version = 1,
                    ControlMask = PROCESS_POWER_THROTTLING_EXECUTION_SPEED,
                    StateMask = 0
                };
                SetProcessInformation(hProcess, ProcessPowerThrottling, ref state, Marshal.SizeOf(typeof(PROCESS_POWER_THROTTLING_STATE)));
            }
            catch { }
        }

        private void EnableMirrorHiResTimer()
        {
            if (!_mirrorHiResTimer)
            {
                try
                {
                    if (timeBeginPeriod(1) == 0)
                        _mirrorHiResTimer = true;
                }
                catch { }
            }
        }

        private void DisableMirrorHiResTimer()
        {
            if (_mirrorHiResTimer)
            {
                try { timeEndPeriod(1); } catch { }
                _mirrorHiResTimer = false;
            }
        }

        private void ResetSessionMetrics()
        {
            _cachedMirrorHwnd = IntPtr.Zero;
            _sessionFpsSamples = 0;
            _sessionFpsSum = 0;
            _sessionSteadySamples = 0;
            _sessionMinSteadyFps = int.MaxValue;
            _sessionFramesSkipped = 0;
            _sessionPeakSkinTempC = 0.0;
            _sessionPeakApTempC = 0.0;
            _sessionPeakThermalStatus = 0;
            _lastWarnedThermalStatus = 0;
            _sessionBenchmarkEmitted = false;
            _lastTeleTip = "";
            UpdateHomeTelemetryUi();
        }

        private void EmitSessionBenchmarkSummary()
        {
            if (_sessionBenchmarkEmitted) return;
            _sessionBenchmarkEmitted = true;
            if (_sessionFpsSamples <= 0) return;

            double avg = (double)_sessionFpsSum / _sessionFpsSamples;
            int minFps = _sessionSteadySamples > 0 ? _sessionMinSteadyFps : (int)Math.Round(avg);
            string thermalStr = "";
            if (_sessionPeakSkinTempC > 0)
            {
                thermalStr = string.Format(" | 최고 온도 {0:0.0}°C{1}",
                    _sessionPeakSkinTempC,
                    _sessionPeakThermalStatus >= 2 ? " (쓰로틀링 발생)" : " (쓰로틀링 없음)");
            }
            string summary = string.Format("[성능 요약] 평균 {0:0.0}fps | 최저 {1}fps | 프레임 스킵 {2}회{3}",
                avg, minFps, _sessionFramesSkipped, thermalStr);
            AppendLog(summary);

            // Auto-diagnose stuttering cause for user
            string diag = "";
            int vbufMs = 0;
            if (_cmbVideoBuffer != null) int.TryParse(GetSelectedTag(_cmbVideoBuffer, "0"), out vbufMs);
            if (_sessionPeakThermalStatus >= 2 || _sessionPeakSkinTempC >= 42.5)
                diag = "발열 스로틀링이 감지되었습니다. [❄️ 저발열 720p] 프리셋이나 쿨링을 권장합니다.";
            else if (_sessionFramesSkipped >= 8 || (_sessionSteadySamples > 0 && minFps < 48))
            {
                if (vbufMs == 0)
                    diag = "전송 지터/프레임 스킵이 감지되었습니다. 고급 설정의 [영상 버퍼 16ms] 또는 [수직동기 켜기]를 권장합니다.";
                else if (_keymapOverlay != null)
                    diag = "오버레이 사용 중 프레임 변동이 감지되었습니다. '화면 키 힌트'를 끄면 DirectFlip 최저지연으로 전환됩니다.";
                else
                    diag = "일시적 프레임 드랍이 감지되었습니다. 디코더(D3D11VA/SW) 변경 또는 720p 프리셋을 시도해 보세요.";
            }
            else
            {
                diag = string.Format("매우 안정적 (평균 {0:0.0}fps · 스킵 {1}회)", avg, _sessionFramesSkipped);
            }

            if (!string.IsNullOrEmpty(diag))
                AppendLog("[진단] " + diag);
            _lastTeleTip = summary.Replace("[성능 요약] ", "") + " — " + diag;
            UpdateHomeTelemetryUi();
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            try { DisableProcessPowerThrottling(Process.GetCurrentProcess().Handle); } catch { }
            if (!string.IsNullOrEmpty(StorageHelper.StartupWarning))
                AppendLog(StorageHelper.StartupWarning);
            await UpdateScrcpyStatusAsync();
            await RefreshDevicesAsync(false);
            _deviceTimer.Start();
            CheckForUpdatesInBackground();
        }

        private async void CheckForUpdatesInBackground()
        {
            var info = await UpdateChecker.CheckAsync();
            if (info != null && info.HasUpdate)
            {
                _updateInfo = info;
                _updateReleaseUrl = info.ReleaseUrl;
                _btnUpdate.Content = Loc.F("btn_update", info.LatestTag);
                _btnUpdate.ToolTip = Loc.F("btn_update", info.LatestTag);
                _btnUpdate.Visibility = Visibility.Visible;
                AppendLog(string.Format("[Update] New version {0} available!", info.LatestTag));
            }
        }

        private async void BtnUpdate_Click(object sender, RoutedEventArgs e)
        {
            string url = string.IsNullOrEmpty(_updateReleaseUrl) ? UpdateChecker.ReleasesPageUrl : _updateReleaseUrl;
            if (_updateInfo == null || string.IsNullOrEmpty(_updateInfo.ExeDownloadUrl))
            {
                OpenUrl(url);
                return;
            }

            var choice = MessageBox.Show(
                this,
                Loc.F("upd_prompt", _updateInfo.LatestTag),
                Loc.T("upd_title"),
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);

            if (choice == MessageBoxResult.No)
            {
                OpenUrl(url);
                return;
            }
            if (choice != MessageBoxResult.Yes) return;

            _btnUpdate.IsEnabled = false;
            _btnUpdate.Content = Loc.T("btn_updating");
            AppendLog("[Update] Downloading " + _updateInfo.LatestTag + "...");

            var res = await UpdateChecker.DownloadAndApplyUpdateAsync(_updateInfo.ExeDownloadUrl, _updateInfo.ExeSha256);
            if (!res.Item1)
            {
                _btnUpdate.IsEnabled = true;
                _btnUpdate.Content = Loc.F("btn_update", _updateInfo.LatestTag);
                AppendLog("[Update Failed] " + res.Item2);
                var openRes = MessageBox.Show(this, res.Item2 + "\n\nOpen GitHub Releases?", Loc.T("upd_title"), MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (openRes == MessageBoxResult.Yes) OpenUrl(url);
                return;
            }

            AppendLog("[Update] Restarting...");
            Close();
        }

        private void SetQuestHotKeyActive(bool active)
        {
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;
                if (active)
                {
                    if (!_questHotKeyRegistered)
                        _questHotKeyRegistered = RegisterHotKey(hwnd, HOTKEY_QUEST_SCAN, 0, VK_F8);
                    if (!_questBatchHotKeyRegistered)
                        _questBatchHotKeyRegistered = RegisterHotKey(hwnd, HOTKEY_QUEST_BATCH, 0, VK_F7);
                    if (!_screenshotHotKeyRegistered)
                        _screenshotHotKeyRegistered = RegisterHotKey(hwnd, HOTKEY_SCREENSHOT, 0, VK_F9);
                    if (!_screenshotAltHotKeyRegistered)
                        _screenshotAltHotKeyRegistered = RegisterHotKey(hwnd, HOTKEY_SCREENSHOT_ALT, 0, VK_F12);
                    if (!_chatHotKeyRegistered)
                        _chatHotKeyRegistered = RegisterHotKey(hwnd, HOTKEY_CHAT, 0, VK_F2);
                }
                else
                {
                    if (_questHotKeyRegistered)
                    {
                        UnregisterHotKey(hwnd, HOTKEY_QUEST_SCAN);
                        _questHotKeyRegistered = false;
                    }
                    if (_questBatchHotKeyRegistered)
                    {
                        UnregisterHotKey(hwnd, HOTKEY_QUEST_BATCH);
                        _questBatchHotKeyRegistered = false;
                    }
                    if (_screenshotHotKeyRegistered)
                    {
                        UnregisterHotKey(hwnd, HOTKEY_SCREENSHOT);
                        _screenshotHotKeyRegistered = false;
                    }
                    if (_screenshotAltHotKeyRegistered)
                    {
                        UnregisterHotKey(hwnd, HOTKEY_SCREENSHOT_ALT);
                        _screenshotAltHotKeyRegistered = false;
                    }
                    if (_chatHotKeyRegistered)
                    {
                        UnregisterHotKey(hwnd, HOTKEY_CHAT);
                        _chatHotKeyRegistered = false;
                    }
                }
            }
            catch { }
        }

        private void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            _isClosing = true;
            SetQuestHotKeyActive(false);
            _deviceTimer.Stop();
            if (_batteryTimer != null) _batteryTimer.Stop();
            _recordTimer.Stop();
            _overlayTimer.Stop();
            DisableMirrorHiResTimer();
            StopKeymap();
            if (_keymapOverlay != null)
            {
                try { _keymapOverlay.Close(); } catch { }
                _keymapOverlay = null;
            }
            if (_cursorHider != null)
            {
                try { _cursorHider.Close(); } catch { }
                _cursorHider = null;
            }
            if (_chatWindow != null)
            {
                try { _chatWindow.Close(); } catch { }
                _chatWindow = null;
            }
            if (_hookEngine != null) _hookEngine.Dispose();
            if (_controlClient != null) _controlClient.Dispose();
            SaveSettingsFromUi();
            StopRecordingSync(3000);
            StopScrcpy();
        }

        private async Task UpdateScrcpyStatusAsync()
        {
            if (_adb.IsValid)
            {
                string ver = await _adb.GetScrcpyVersionAsync();
                if (!string.IsNullOrEmpty(ver)) _detectedScrcpyVersion = ver;
                _bdScrcpyStatus.Background = MakeFrozenBrush(_isDarkTheme ? "#1D3527" : "#DCFCE7");
                _txtScrcpyStatus.Foreground = MakeFrozenBrush(_isDarkTheme ? "#7DD3A0" : "#166534");
                _txtScrcpyStatus.Text = string.IsNullOrEmpty(ver) ? Loc.T("scrcpy_ready") : Loc.F("scrcpy_ready_ver", ver);
                _bdScrcpyStatus.ToolTip = _adb.ScrcpyDir;
                _btnDownloadScrcpy.Visibility = Visibility.Collapsed;
                AppendLog("[준비] scrcpy 경로 인식 완료: " + _adb.ScrcpyDir);
                if (!string.IsNullOrEmpty(ver) && ScrcpyControlClient.IsExperimentalScrcpyVersion(ver))
                    AppendLog("[안내] 미검증 또는 개발용 scrcpy 버전(" + ver + ")이 감지되었습니다. 제어 연결은 실험적 지원으로 동작합니다.");
            }
            else
            {
                _bdScrcpyStatus.Background = MakeFrozenBrush(_isDarkTheme ? "#331B1B" : "#FEE2E2");
                _txtScrcpyStatus.Foreground = MakeFrozenBrush(_isDarkTheme ? "#FCA5A5" : "#991B1B");
                _txtScrcpyStatus.Text = Loc.T("scrcpy_missing");
                _btnDownloadScrcpy.Visibility = Visibility.Visible;
                AppendLog("[주의] 현재 폴더에 scrcpy.exe가 없습니다. 우측 상단 [scrcpy 다운로드]로 받은 뒤 같은 폴더에 넣거나 [폴더 변경]으로 지정해 주세요.");
            }
            UpdateUiStates();
        }

        private async void BtnSelectFolder_Click(object sender, RoutedEventArgs e)
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = "scrcpy.exe와 adb.exe가 들어있는 폴더를 선택하세요.";
                if (!string.IsNullOrEmpty(_adb.ScrcpyDir) && Directory.Exists(_adb.ScrcpyDir))
                    dlg.SelectedPath = _adb.ScrcpyDir;

                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    _adb.SetDirectory(dlg.SelectedPath);
                    _settings.CustomScrcpyDir = dlg.SelectedPath;
                    _settings.Save();
                    await UpdateScrcpyStatusAsync();
                    await RefreshDevicesAsync(false);
                }
            }
        }

        private string GetEffectiveRecordFolder()
        {
            string folder = (_txtRecordFolder.Text ?? "").Trim();
            if (!string.IsNullOrEmpty(folder)) return folder;
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "recordings");
        }

        private void BtnBrowseRecord_Click(object sender, RoutedEventArgs e)
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = "녹화 영상(.mp4)을 저장할 폴더를 선택하세요.";
                string cur = GetEffectiveRecordFolder();
                if (Directory.Exists(cur)) dlg.SelectedPath = cur;

                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    _txtRecordFolder.Text = dlg.SelectedPath;
                    _settings.RecordFolder = dlg.SelectedPath;
                    _settings.Save();
                    UpdateCommandPreview();
                }
            }
        }

        private void BtnOpenRecord_Click(object sender, RoutedEventArgs e)
        {
            string folder = GetEffectiveRecordFolder();
            try
            {
                if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + folder + "\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                AppendLog("[오류] 녹화 폴더를 열 수 없습니다: " + ex.Message);
            }
        }

        private string GetSelectedTag(ComboBox cmb, string fallback)
        {
            var item = cmb.SelectedItem as ComboBoxItem;
            if (item != null && item.Tag != null)
                return item.Tag.ToString();
            string txt = (cmb.Text ?? "").Trim();
            var m = Regex.Match(txt, @"^\d+");
            return m.Success ? m.Value : fallback;
        }

        private void SwitchPage(string name)
        {
            if (_pageHome == null) return;
            _pageHome.Visibility = name == "home" ? Visibility.Visible : Visibility.Collapsed;
            _pageKeymap.Visibility = name == "keymap" ? Visibility.Visible : Visibility.Collapsed;
            _pageQuest.Visibility = name == "quest" ? Visibility.Visible : Visibility.Collapsed;
            _pageCodex.Visibility = name == "codex" ? Visibility.Visible : Visibility.Collapsed;
            _pageAdvanced.Visibility = name == "advanced" ? Visibility.Visible : Visibility.Collapsed;
        }

        private static bool TryCopyPngToClipboard(string pngPath)
        {
            try
            {
                if (string.IsNullOrEmpty(pngPath) || !File.Exists(pngPath)) return false;
                byte[] bytes = File.ReadAllBytes(pngPath);
                using (var ms = new MemoryStream(bytes))
                {
                    var bmp = new System.Windows.Media.Imaging.BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    bmp.StreamSource = ms;
                    bmp.EndInit();
                    bmp.Freeze();
                    Clipboard.SetImage(bmp);
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsBoundsOnAnyScreen(int x, int y, int w, int h)
        {
            try
            {
                int cx = x + w / 2;
                int cy = y + Math.Min(h / 2, 60);
                foreach (var scr in System.Windows.Forms.Screen.AllScreens)
                {
                    if (scr.WorkingArea.Contains(cx, cy))
                        return true;
                }
            }
            catch { }
            return false;
        }

        private void PersistTrackedWindowBounds()
        {
            if (_settings == null || _trackedWinW < 300 || _trackedWinH < 200) return;
            _settings.LastWinX = _trackedWinX;
            _settings.LastWinY = _trackedWinY;
            _settings.LastWinW = _trackedWinW;
            _settings.LastWinH = _trackedWinH;
            _settings.Save();
        }

        private void AppendLog(string text)
        {
            _txtLog.AppendText(text + Environment.NewLine);
            if (_txtLog.LineCount > 500)
            {
                string all = _txtLog.Text;
                int pos = 0;
                for (int i = 0; i < 100 && pos < all.Length; i++)
                {
                    int next = all.IndexOf(Environment.NewLine, pos, StringComparison.Ordinal);
                    if (next < 0) break;
                    pos = next + Environment.NewLine.Length;
                }
                if (pos > 0 && pos < all.Length)
                    _txtLog.Text = all.Substring(pos);
            }
            _txtLog.ScrollToEnd();
        }

        private void ApplySettingsToUi()
        {
            _txtWifiAddr.Text = _settings.LastWirelessAddress ?? "";
            SelectComboByTag(_cmbCodec, _settings.Codec, 0);
            _txtBitrate.Text = (_settings.BitrateMbps > 0 ? _settings.BitrateMbps : 20).ToString();
            SelectComboByTagOrText(_cmbMaxSize, _settings.MaxSize.ToString());
            SelectComboByTagOrText(_cmbMaxFps, _settings.MaxFps.ToString());
            SelectComboByTag(_cmbRenderer, _settings.RenderDriver, 0);
            if (_cmbVideoEncoder != null)
            {
                if (!string.IsNullOrWhiteSpace(_settings.VideoEncoder))
                    _cmbVideoEncoder.Text = _settings.VideoEncoder;
                else
                    _cmbVideoEncoder.SelectedIndex = 0;
            }
            if (_cmbVideoBuffer != null)
            {
                string vbStr = _settings.VideoBufferMs > 0 ? _settings.VideoBufferMs.ToString() : "0";
                SelectComboByTag(_cmbVideoBuffer, vbStr, 0);
                if (_settings.VideoBufferMs > 0 && GetSelectedTag(_cmbVideoBuffer, "0") != vbStr)
                    _cmbVideoBuffer.Text = vbStr + " ms";
            }
            if (_cmbHwDec != null) SelectComboByTag(_cmbHwDec, _settings.HwDec ?? "auto", 0);
            if (_cmbVsync != null) SelectComboByTag(_cmbVsync, _settings.RenderVsync ?? "auto", 0);
            ApplyTheme(string.Equals(_settings.Theme, "dark", StringComparison.OrdinalIgnoreCase));

            string mode = (_settings.ControlMode ?? "keymap").ToLowerInvariant();
            if (mode == "gamepad") _rbModeGamepad.IsChecked = true;
            else if (mode == "normal") _rbModeNormal.IsChecked = true;
            else _rbModeKeymap.IsChecked = true;

            _chkTurnScreenOff.IsChecked = _settings.TurnScreenOff;
            _chkStayAwake.IsChecked = _settings.StayAwake;
            _chkLowLatency.IsChecked = _settings.LowLatency;
            if (_chkRawAudio != null) _chkRawAudio.IsChecked = _settings.RawPcmAudio;
            _chkNoAudio.IsChecked = _settings.NoAudio;
            _chkAudioSafe.IsChecked = _settings.AudioBufferSafe;
            if (_chkAutoMuteBg != null) _chkAutoMuteBg.IsChecked = _settings.AutoMuteBackground;
            if (_chkClipboardSync != null) _chkClipboardSync.IsChecked = _settings.ClipboardAutosync;
            if (_chkQuestNestFirst != null) _chkQuestNestFirst.IsChecked = _settings.NestQuestsFirst;
            _chkFullscreen.IsChecked = _settings.Fullscreen;
            _chkAlwaysOnTop.IsChecked = _settings.AlwaysOnTop;
            _chkRememberWin.IsChecked = _settings.RememberWindowBounds;
            _chkPrintFps.IsChecked = _settings.PrintFps;
            _chkGamepadKbAssist.IsChecked = _settings.GamepadKeyboardAssist;
            EnsureDailyQuestReset();
            UpdateDailyQuestCounterUi();

            _txtRecordFolder.Text = string.IsNullOrWhiteSpace(_settings.RecordFolder)
                ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "recordings")
                : _settings.RecordFolder;

            _chkVirtualDisplay.IsChecked = _settings.UseVirtualDisplay;
            _cmbVdSpec.Text = string.IsNullOrWhiteSpace(_settings.VirtualDisplaySpec) ? "1920x1080/280" : _settings.VirtualDisplaySpec;
            _chkNoVdDecorations.IsChecked = _settings.NoVdSystemDecorations;
            if (_txtExtraArgs != null)
            {
                _txtExtraArgs.Text = _settings.ExtraScrcpyArgs ?? "";
                if (_txtExtraArgsHint != null)
                    _txtExtraArgsHint.Visibility = string.IsNullOrEmpty(_txtExtraArgs.Text) ? Visibility.Visible : Visibility.Collapsed;
            }

            double ho = _settings.OverlayOpacity >= 0.25 && _settings.OverlayOpacity <= 1.0 ? _settings.OverlayOpacity : 1.0;
            double hs = _settings.OverlayScale >= 0.7 && _settings.OverlayScale <= 1.5 ? _settings.OverlayScale : 1.0;
            _sldHintOpacity.Value = ho;
            _txtHintOpacityVal.Text = Math.Round(ho * 100) + "%";
            _sldHintScale.Value = hs;
            _txtHintScaleVal.Text = Math.Round(hs * 100) + "%";
            if (_chkKmAutoChat != null) _chkKmAutoChat.IsChecked = _settings.AutoChatBarOnInput;

            SelectComboByTag(_cmbLanguage, Loc.CurrentLang, 0);

            _cmbApps.Items.Add(new AppItem { Name = Loc.T("app_none"), PackageName = "" });
            _cmbApps.SelectedIndex = 0;
        }

        private void SaveSettingsFromUi()
        {
            _settings.Language = GetSelectedTag(_cmbLanguage, Loc.CurrentLang);
            _settings.LastWirelessAddress = _txtWifiAddr.Text.Trim();
            _settings.Codec = GetSelectedTag(_cmbCodec, "h264");

            int br;
            _settings.BitrateMbps = int.TryParse(_txtBitrate.Text.Trim(), out br) && br > 0 ? br : 20;

            int ms;
            _settings.MaxSize = int.TryParse(GetSelectedTag(_cmbMaxSize, "0"), out ms) ? ms : 0;

            int fps;
            _settings.MaxFps = int.TryParse(GetSelectedTag(_cmbMaxFps, "0"), out fps) ? fps : 0;

            _settings.ControlMode = GetControlMode();
            if (_activeProfile != null)
                _settings.SelectedKeymapProfile = _activeProfile.Name;

            _settings.RenderDriver = GetSelectedTag(_cmbRenderer, "auto");
            if (_cmbHwDec != null) _settings.HwDec = GetSelectedTag(_cmbHwDec, "auto");
            if (_cmbVsync != null) _settings.RenderVsync = GetSelectedTag(_cmbVsync, "auto");
            _settings.Theme = _isDarkTheme ? "dark" : "light";
            _settings.VideoEncoder = GetSelectedVideoEncoder();
            int vbufSave;
            _settings.VideoBufferMs = int.TryParse(GetSelectedTag(_cmbVideoBuffer, "0"), out vbufSave) ? vbufSave : 0;
            _settings.TurnScreenOff = _chkTurnScreenOff.IsChecked == true;
            _settings.StayAwake = _chkStayAwake.IsChecked == true;
            _settings.LowLatency = _chkLowLatency.IsChecked == true;
            if (_chkRawAudio != null) _settings.RawPcmAudio = _chkRawAudio.IsChecked == true;
            _settings.NoAudio = _chkNoAudio.IsChecked == true;
            _settings.AudioBufferSafe = _chkAudioSafe.IsChecked == true;
            if (_chkAutoMuteBg != null) _settings.AutoMuteBackground = _chkAutoMuteBg.IsChecked == true;
            if (_chkClipboardSync != null) _settings.ClipboardAutosync = _chkClipboardSync.IsChecked == true;
            if (_chkQuestNestFirst != null) _settings.NestQuestsFirst = _chkQuestNestFirst.IsChecked == true;
            _settings.Fullscreen = _chkFullscreen.IsChecked == true;
            _settings.AlwaysOnTop = _chkAlwaysOnTop.IsChecked == true;
            _settings.RememberWindowBounds = _chkRememberWin.IsChecked == true;
            _settings.PrintFps = _chkPrintFps.IsChecked == true;
            _settings.GamepadKeyboardAssist = _chkGamepadKbAssist.IsChecked == true;
            if (_chkKmAutoChat != null) _settings.AutoChatBarOnInput = _chkKmAutoChat.IsChecked == true;
            _settings.RecordFolder = _txtRecordFolder.Text.Trim();
            _settings.UseVirtualDisplay = _chkVirtualDisplay.IsChecked == true;
            _settings.VirtualDisplaySpec = _cmbVdSpec.Text.Trim();
            _settings.NoVdSystemDecorations = _chkNoVdDecorations.IsChecked == true;
            if (_txtExtraArgs != null) _settings.ExtraScrcpyArgs = (_txtExtraArgs.Text ?? "").Trim();
            _settings.OverlayOpacity = Math.Round(_sldHintOpacity.Value, 2);
            _settings.OverlayScale = Math.Round(_sldHintScale.Value, 2);

            var app = _cmbApps.SelectedItem as AppItem;
            if (app != null)
                _settings.StartAppPackage = app.PackageName;

            _settings.Save();
        }

        private void SelectComboByTag(ComboBox cmb, string tag, int defaultIdx)
        {
            for (int i = 0; i < cmb.Items.Count; i++)
            {
                var item = cmb.Items[i] as ComboBoxItem;
                if (item != null && item.Tag != null && item.Tag.ToString() == tag)
                {
                    cmb.SelectedIndex = i;
                    return;
                }
            }
            cmb.SelectedIndex = defaultIdx;
        }

        private void SelectComboByTagOrText(ComboBox cmb, string val)
        {
            for (int i = 0; i < cmb.Items.Count; i++)
            {
                var item = cmb.Items[i] as ComboBoxItem;
                if (item != null && item.Tag != null && item.Tag.ToString() == val)
                {
                    cmb.SelectedIndex = i;
                    return;
                }
            }
            cmb.Text = val;
        }
    }
}
