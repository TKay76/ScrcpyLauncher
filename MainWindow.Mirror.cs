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
        private void ReleaseOverlayIfUnused()
        {
            if (_keymapOverlay == null) return;
            if (_keymapOverlay.IsEditMode || _keymapOverlay.HasActiveToast) return;
            if (_hookEngine != null && _hookEngine.IsActive && !_hookEngine.IsPaused && _chkKmHints != null && _chkKmHints.IsChecked == true)
                return;
            try { _keymapOverlay.Close(); } catch { }
            _keymapOverlay = null;
        }

        private async Task RefreshDevicesAsync(bool silent)
        {
            if (!_adb.IsValid || _isRefreshingDevices) return;
            _isRefreshingDevices = true;
            try
            {
                var found = await _adb.GetDevicesAsync();
                var prevDev = _cmbDevices.SelectedItem as DeviceInfo;
                string prevSerial = prevDev != null ? prevDev.Serial : "";

                bool changed = found.Count != _devices.Count ||
                               found.Zip(_devices, (a, b) => a.Serial == b.Serial && a.State == b.State).Any(eq => !eq);

                if (changed || !silent)
                {
                    _devices = found;
                    _cmbDevices.Items.Clear();

                    if (_devices.Count == 0)
                    {
                        _cmbDevices.Items.Add(Loc.T("dev_none"));
                        _cmbDevices.SelectedIndex = 0;
                    }
                    else
                    {
                        int selectIdx = 0;
                        for (int i = 0; i < _devices.Count; i++)
                        {
                            _cmbDevices.Items.Add(_devices[i]);
                            if (_devices[i].Serial == prevSerial) selectIdx = i;
                        }
                        _cmbDevices.SelectedIndex = selectIdx;
                    }

                    if (!silent)
                        AppendLog(string.Format("[기기] 연결된 기기 {0}대 확인됨", _devices.Count));
                }
            }
            finally
            {
                _isRefreshingDevices = false;
                UpdateUiStates();
            }
        }

        private async Task RefreshConnectionSpeedAsync(DeviceInfo dev)
        {
            if (_pnlConnStatus == null) return;
            int seq = ++_connProbeSeq;
            if (dev == null || dev.State != "device")
            {
                _pnlConnStatus.Visibility = Visibility.Collapsed;
                return;
            }

            try
            {
                var info = await ConnectionInfoHelper.ProbeAsync(_adb, dev);
                if (seq != _connProbeSeq) return;
                if (info == null)
                {
                    _pnlConnStatus.Visibility = Visibility.Collapsed;
                    return;
                }

                string bg = "#E6EFE9", bd = "#B8D0C0", fg = "#1E462E";
                if (info.Tier == "mid")
                {
                    bg = "#FDF6E7"; bd = "#E6C98B"; fg = "#8C5E14";
                }
                else if (info.Tier == "warn")
                {
                    bg = "#FEF2F2"; bd = "#FECACA"; fg = "#B91C1C";
                }

                _bdConnBadge.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(bg));
                _bdConnBadge.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(bd));
                _txtConnBadge.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(fg));
                _txtConnBadge.Text = info.BadgeText;
                _txtConnDetail.Text = info.DetailText;
                _pnlConnStatus.ToolTip = info.TooltipText;
                _pnlConnStatus.Visibility = Visibility.Visible;

                await RefreshBatteryBadgeAsync(dev);
            }
            catch
            {
                if (seq == _connProbeSeq)
                    _pnlConnStatus.Visibility = Visibility.Collapsed;
            }
        }

        private async Task RefreshBatteryBadgeAsync(DeviceInfo dev)
        {
            if (_bdBattBadge == null || _isProbingBattery) return;
            if (dev == null || dev.State != "device")
            {
                _bdBattBadge.Visibility = Visibility.Collapsed;
                return;
            }

            _isProbingBattery = true;
            try
            {
                var batt = await ConnectionInfoHelper.ProbeBatteryAsync(_adb, dev);
                var cur = _cmbDevices != null ? _cmbDevices.SelectedItem as DeviceInfo : null;
                if (cur == null || cur.Serial != dev.Serial || batt == null)
                {
                    if (batt == null) _bdBattBadge.Visibility = Visibility.Collapsed;
                    return;
                }

                string bg = "#E6EFE9", bd = "#B8D0C0", fg = "#1E462E";
                if (batt.Tier == "warm")
                {
                    bg = "#FDF6E7"; bd = "#E6C98B"; fg = "#8C5E14";
                }
                else if (batt.Tier == "hot")
                {
                    bg = "#FEF2F2"; bd = "#FECACA"; fg = "#B91C1C";
                }

                _bdBattBadge.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(bg));
                _bdBattBadge.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(bd));
                _txtBattBadge.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(fg));
                _txtBattBadge.Text = batt.BadgeText;
                _bdBattBadge.ToolTip = batt.TooltipText;
                _bdBattBadge.Visibility = Visibility.Visible;
                _liveBattText = batt.BadgeText;
                if (_scrcpyProcess != null && !_scrcpyProcess.HasExited)
                {
                    double skin = batt.SkinTempC > 0 ? batt.SkinTempC : batt.TempC;
                    if (skin > _sessionPeakSkinTempC) _sessionPeakSkinTempC = skin;
                    if (batt.ApTempC > _sessionPeakApTempC) _sessionPeakApTempC = batt.ApTempC;
                    if (batt.ThermalStatus > _sessionPeakThermalStatus) _sessionPeakThermalStatus = batt.ThermalStatus;
                    if (batt.ThermalStatus >= 2 && batt.ThermalStatus > _lastWarnedThermalStatus)
                    {
                        _lastWarnedThermalStatus = batt.ThermalStatus;
                        AppendLog(string.Format("[발열 경고] 기기 발열 쓰로틀링 감지 (단계 {0} · 표면 {1:0.0}°C)", batt.ThermalStatus, skin));
                    }
                }
                UpdateMirrorWindowTitle();
                UpdateHomeTelemetryUi();
            }
            catch
            {
                _bdBattBadge.Visibility = Visibility.Collapsed;
            }
            finally
            {
                _isProbingBattery = false;
            }
        }

        private async void BtnUsbToWifi_Click(object sender, RoutedEventArgs e)
        {
            var dev = _cmbDevices.SelectedItem as DeviceInfo;
            if (dev == null || dev.IsWifi || dev.State != "device")
            {
                MessageBox.Show("먼저 USB로 연결된 기기를 선택해 주세요.", "안내", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _btnUsbToWifi.IsEnabled = false;
            AppendLog("[무선 전환] USB 기기(" + dev.Serial + ")의 Wi-Fi IP를 조회하고 무선 연결을 시도합니다...");
            try
            {
                var res = await _adb.SwitchUsbToWifiAsync(dev.Serial);
                AppendLog("[무선 전환] " + res.Item2);
                if (res.Item1)
                {
                    _txtWifiAddr.Text = res.Item3;
                    await RefreshDevicesAsync(false);
                    foreach (var item in _cmbDevices.Items)
                    {
                        var d = item as DeviceInfo;
                        if (d != null && d.Serial == res.Item3)
                        {
                            _cmbDevices.SelectedItem = item;
                            break;
                        }
                    }
                }
            }
            finally
            {
                _btnUsbToWifi.IsEnabled = true;
                UpdateUiStates();
            }
        }

        private async void BtnDisconnectWifi_Click(object sender, RoutedEventArgs e)
        {
            if (!_adb.IsValid) return;
            var dev = _cmbDevices.SelectedItem as DeviceInfo;
            string target = (dev != null && dev.IsWifi) ? dev.Serial : "";

            _btnDisconnectWifi.IsEnabled = false;
            AppendLog(string.IsNullOrEmpty(target) ? "[무선 해제] 모든 무선 연결을 해제합니다..." : "[무선 해제] " + target + " 연결을 해제합니다...");
            try
            {
                var res = await _adb.DisconnectWirelessAsync(target);
                AppendLog("[무선 해제 결과] " + res.Combined.Trim());
                await RefreshDevicesAsync(false);
            }
            finally
            {
                _btnDisconnectWifi.IsEnabled = true;
                UpdateUiStates();
            }
        }

        private async void BtnRestartAdb_Click(object sender, RoutedEventArgs e)
        {
            if (!_adb.IsValid) return;
            StopScrcpy();
            _btnRestartAdb.IsEnabled = false;
            AppendLog("[ADB] ADB 서버를 재시작하는 중입니다...");
            try
            {
                var res = await _adb.RestartAdbServerAsync();
                string msg = res.Combined.Trim();
                AppendLog("[ADB] 재시작 완료" + (string.IsNullOrEmpty(msg) ? "" : ": " + msg));
                _appsLoadedForSerial = "";
                await RefreshDevicesAsync(false);
            }
            finally
            {
                _btnRestartAdb.IsEnabled = true;
                UpdateUiStates();
            }
        }

        private async void BtnPair_Click(object sender, RoutedEventArgs e)
        {
            string addr = _txtPairAddr.Text.Trim();
            string code = _txtPairCode.Text.Trim();
            if (string.IsNullOrEmpty(addr) || string.IsNullOrEmpty(code))
            {
                MessageBox.Show("페어링 팝업의 IP:포트와 6자리 코드를 모두 입력해 주세요.", "안내", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _btnPair.IsEnabled = false;
            AppendLog("[페어링] " + addr + " 페어링 시도 중...");
            try
            {
                var res = await _adb.PairWirelessAsync(addr, code);
                AppendLog("[페어링 결과] " + res.Combined.Trim());
            }
            finally
            {
                _btnPair.IsEnabled = true;
            }
        }

        private async void BtnWifiConnect_Click(object sender, RoutedEventArgs e)
        {
            string addr = _txtWifiAddr.Text.Trim();
            if (string.IsNullOrEmpty(addr))
            {
                MessageBox.Show("무선 디버깅 IP:포트를 입력해 주세요. (예: 192.168.0.20:5555)", "안내", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _btnWifiConnect.IsEnabled = false;
            AppendLog("[무선 연결] " + addr + " 연결 시도 중...");
            try
            {
                var res = await _adb.ConnectWirelessAsync(addr);
                AppendLog("[무선 연결 결과] " + res.Combined.Trim());
                await RefreshDevicesAsync(false);
            }
            finally
            {
                _btnWifiConnect.IsEnabled = true;
            }
        }

        private async Task LoadAppsAsync(bool manual)
        {
            var dev = _cmbDevices.SelectedItem as DeviceInfo;
            if (!_adb.IsValid || dev == null || dev.State != "device" || _isLoadingApps)
                return;

            _isLoadingApps = true;
            _btnRefreshApps.IsEnabled = false;
            if (manual) AppendLog("[앱 목록] 설치된 앱 목록을 불러오는 중...");

            try
            {
                var apps = await _adb.GetInstalledAppsAsync(dev.Serial);
                _allApps = apps;
                _appsLoadedForSerial = dev.Serial;

                // Auto-select Monster Hunter Outlanders for first-time users if no app is saved yet
                if (string.IsNullOrEmpty(_settings.StartAppPackage) && _allApps != null && _allApps.Count > 0)
                {
                    AppItem mho = _allApps.FirstOrDefault(a =>
                        string.Equals(a.PackageName, "com.garena.game.mho", StringComparison.OrdinalIgnoreCase));
                    if (mho == null)
                    {
                        mho = _allApps.FirstOrDefault(a =>
                            (a.PackageName != null && (a.PackageName.IndexOf("outlanders", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                       a.PackageName.IndexOf(".mho", StringComparison.OrdinalIgnoreCase) >= 0)) ||
                            (a.Name != null && (a.Name.IndexOf("outlanders", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                a.Name.Contains("아웃랜더스") || a.Name.Contains("アウトランダーズ"))));
                    }
                    if (mho != null)
                    {
                        _settings.StartAppPackage = mho.PackageName;
                        _settings.Save();
                        AppendLog("[앱 목록] 몬스터헌터 아웃랜더스 자동 선택됨: " + mho.PackageName);
                    }
                }

                FilterApps(_settings.StartAppPackage);
                AppendLog(string.Format("[앱 목록] 사용자 설치 앱 {0}개를 불러왔습니다.", _allApps.Count));
            }
            finally
            {
                _isLoadingApps = false;
                _btnRefreshApps.IsEnabled = true;
            }
        }

        private void FilterApps(string preferredPackage = null)
        {
            string query = (_txtAppSearch.Text ?? "").Trim();
            string currentPkg = preferredPackage;
            if (currentPkg == null)
            {
                var cur = _cmbApps.SelectedItem as AppItem;
                currentPkg = cur != null ? cur.PackageName : "";
            }

            _cmbApps.Items.Clear();
            var noneItem = new AppItem { Name = Loc.T("app_none"), PackageName = "" };
            _cmbApps.Items.Add(noneItem);

            int selectIdx = 0;
            foreach (var app in _allApps)
            {
                if (!string.IsNullOrEmpty(query) &&
                    app.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                    app.PackageName.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                int idx = _cmbApps.Items.Add(app);
                if (!string.IsNullOrEmpty(currentPkg) && app.PackageName == currentPkg)
                    selectIdx = idx;
            }

            _cmbApps.SelectedIndex = selectIdx;
            UpdateCommandPreview();
        }

        private string GetSelectedVideoEncoder()
        {
            if (_cmbVideoEncoder == null) return "";
            var item = _cmbVideoEncoder.SelectedItem as ComboBoxItem;
            if (item != null && item.Tag != null)
                return item.Tag.ToString().Trim();
            string txt = (_cmbVideoEncoder.Text ?? "").Trim();
            if (string.IsNullOrEmpty(txt) || txt.StartsWith("자동") || txt.StartsWith("Auto") || txt.StartsWith("自動"))
                return "";
            return txt;
        }

        private async Task LoadVideoEncodersAsync()
        {
            var dev = _cmbDevices.SelectedItem as DeviceInfo;
            if (!_adb.IsValid || dev == null || dev.State != "device")
            {
                AppendLog("[진단] 기기가 연결된 상태에서 인코더를 조회할 수 있습니다.");
                return;
            }
            string codec = GetSelectedTag(_cmbCodec, "h264");
            _btnListEncoders.IsEnabled = false;
            AppendLog(string.Format("[진단] {0} ({1}) 영상 인코더 목록 조회 중...", dev.Model, codec));
            try
            {
                var res = await _adb.GetVideoEncodersAsync(dev.Serial, codec);
                var list = res.Item1;
                string prev = GetSelectedVideoEncoder();

                _cmbVideoEncoder.Items.Clear();
                _cmbVideoEncoder.Items.Add(new ComboBoxItem { Content = Loc.T("cmb_encoder_auto"), Tag = "" });
                int selIdx = 0;
                for (int i = 0; i < list.Count; i++)
                {
                    var ci = new ComboBoxItem { Content = list[i], Tag = list[i] };
                    int idx = _cmbVideoEncoder.Items.Add(ci);
                    if (string.Equals(list[i], prev, StringComparison.OrdinalIgnoreCase))
                        selIdx = idx;
                }
                _cmbVideoEncoder.SelectedIndex = selIdx;

                if (list.Count > 0)
                    AppendLog(string.Format("[진단] 사용 가능한 {0} 인코더 ({1}개): {2}", codec, list.Count, string.Join(", ", list.ToArray())));
                else
                    AppendLog("[진단] 인코더 목록을 가져오지 못했습니다. (로그 참고)");

                // Open log drawer automatically so user can inspect the full diagnostic output
                if (_bdLogDrawer != null && _bdLogDrawer.Visibility != Visibility.Visible)
                {
                    _bdLogDrawer.Visibility = Visibility.Visible;
                    if (_btnToggleLog != null) _btnToggleLog.Content = Loc.T("btn_toggle_log_close");
                }
            }
            catch (Exception ex)
            {
                AppendLog("[진단 오류] " + ex.Message);
            }
            finally
            {
                _btnListEncoders.IsEnabled = true;
            }
        }

        private string BuildScrcpyArguments(string explicitRecordFilePath)
        {
            var args = new List<string>();

            var dev = _cmbDevices.SelectedItem as DeviceInfo;
            if (dev != null && !string.IsNullOrEmpty(dev.Serial))
                args.Add(string.Format("-s \"{0}\"", dev.Serial));

            string codec = GetSelectedTag(_cmbCodec, "h264");
            args.Add("--video-codec=" + codec);

            string enc = GetSelectedVideoEncoder();
            if (!string.IsNullOrEmpty(enc))
                args.Add("--video-encoder=" + enc);

            int vbuf;
            if (int.TryParse(GetSelectedTag(_cmbVideoBuffer, "0"), out vbuf) && vbuf > 0)
                args.Add("--video-buffer=" + vbuf);

            int bitrate;
            if (int.TryParse(_txtBitrate.Text.Trim(), out bitrate) && bitrate > 0)
                args.Add("-b" + bitrate + "M");

            bool useVd = _chkVirtualDisplay.IsChecked == true;
            if (!useVd)
            {
                int maxSize;
                if (int.TryParse(GetSelectedTag(_cmbMaxSize, "0"), out maxSize) && maxSize > 0)
                    args.Add("-m" + maxSize);
            }

            int maxFps;
            if (int.TryParse(GetSelectedTag(_cmbMaxFps, "0"), out maxFps) && maxFps > 0)
                args.Add("--max-fps=" + maxFps);

            string renderer = GetSelectedTag(_cmbRenderer, "auto");
            if (renderer != "auto")
                args.Add("--render-driver=" + renderer);

            string hwdec = _cmbHwDec != null ? GetSelectedTag(_cmbHwDec, "auto") : "auto";
            if (hwdec != "auto")
                args.Add("--hwdec=" + hwdec);

            if (_chkTurnScreenOff.IsChecked == true) args.Add("-S");
            if (_chkStayAwake.IsChecked == true) args.Add("-w");
            if (_chkLowLatency.IsChecked == true) args.Add("--video-codec-options=low-latency=1,priority=0,max-bframes=0");
            if (_chkNoAudio.IsChecked == true)
            {
                args.Add("--no-audio");
            }
            else
            {
                bool isUsb = (dev == null || !dev.IsWifi);
                if (_chkRawAudio != null && _chkRawAudio.IsChecked == true && isUsb && string.IsNullOrEmpty(explicitRecordFilePath))
                    args.Add("--audio-codec=raw");
                if (_chkAudioSafe.IsChecked == true)
                    args.Add("--audio-buffer=120");
            }
            args.Add("--no-mipmaps");
            if (_chkFullscreen.IsChecked == true) args.Add("-f");
            // Note: Windowed bounds restore is applied via Win32 SetWindowPos once the window is visible
            // so physical pixel dimensions never inflate on 125%/150%/200% or mixed-DPI multi-monitor setups!
            if (_chkAlwaysOnTop.IsChecked == true) args.Add("--always-on-top");
            if (_chkPrintFps.IsChecked == true) args.Add("--print-fps");

            string mode = GetControlMode();
            if (mode == "keymap")
            {
                // Pure video/audio monitor mode: InputHookEngine + ScrcpyControlClient act as the exclusive single input gateway
                // (prevents unmapped-key MHO resolution blur; ScrcpyControlClient keeps clipboard_autosync=false so only scrcpy.exe handles optional clipboard autosync!)
                args.Add("--mouse=disabled");
                args.Add("--keyboard=disabled");
            }
            else if (mode == "gamepad")
            {
                // Also disable SDK keyboard in Gamepad mode: live Android logcat proved any stray PC key press injects a KeyEvent
                // that triggers ViewRootImpl.setInTouchMode(false) on Unreal GameActivity and blurs MHO resolution!
                // (F2 Korean/English chat lazily attaches the Zero-Encoder control socket instead.)
                args.Add("-G");
                args.Add("--mouse-bind=-hsn:++++");
                args.Add("--keyboard=disabled");
            }
            if (_chkClipboardSync != null && _chkClipboardSync.IsChecked != true)
                args.Add("--no-clipboard-autosync");
            // Note: --keyboard=uhid is intentionally omitted so Android tablets (Galaxy Tab DeX / Lenovo Y700 / Xiaoxin ZUI)
            // never auto-switch to PC/DeX mode, Alt+O works natively, and Korean chat works cleanly via the F2 mini chat bar!

            if (useVd)
            {
                string spec = (_cmbVdSpec.Text ?? "").Trim();
                if (string.IsNullOrEmpty(spec))
                    args.Add("--new-display");
                else
                    args.Add("--new-display=" + spec);

                if (_chkNoVdDecorations.IsChecked == true)
                    args.Add("--no-vd-system-decorations");
            }

            var selectedApp = _cmbApps.SelectedItem as AppItem;
            if (selectedApp != null && !string.IsNullOrEmpty(selectedApp.PackageName))
                args.Add("--start-app=" + selectedApp.PackageName);

            string extra = _txtExtraArgs != null ? (_txtExtraArgs.Text ?? "").Trim() : "";
            if (!string.IsNullOrEmpty(extra))
                args.Add(extra);

            return string.Join(" ", args);
        }

        private string GetControlMode()
        {
            if (_rbModeGamepad.IsChecked == true) return "gamepad";
            if (_rbModeNormal.IsChecked == true) return "normal";
            return "keymap";
        }

        private void UpdateModeSummary()
        {
            string mode = GetControlMode();
            if (mode == "keymap")
            {
                _btnStart.Content = Loc.T("btn_start_km");
                string pName = _activeProfile != null ? _activeProfile.Name : "-";
                _txtModeSummary.Text = Loc.F("summary_km",
                    pName, _activeProfile != null ? KeyNameHelper.GetName(_activeProfile.CameraToggleVk) : "Alt");
                _txtModeSummary.Visibility = Visibility.Visible;
                if (_bdKmModeWarning != null) _bdKmModeWarning.Visibility = Visibility.Collapsed;
            }
            else if (mode == "gamepad")
            {
                _btnStart.Content = Loc.T("btn_start_gp");
                _txtModeSummary.Text = Loc.T("summary_gp");
                _txtModeSummary.Visibility = Visibility.Visible;
                if (_bdKmModeWarning != null) _bdKmModeWarning.Visibility = Visibility.Visible;
                if (_chkGamepadKbAssist != null) _chkGamepadKbAssist.Visibility = Visibility.Visible;
            }
            else
            {
                _btnStart.Content = Loc.T("btn_start_nm");
                _txtModeSummary.Text = Loc.T("summary_nm");
                _txtModeSummary.Visibility = Visibility.Visible;
                if (_bdKmModeWarning != null) _bdKmModeWarning.Visibility = Visibility.Visible;
                if (_chkGamepadKbAssist != null) _chkGamepadKbAssist.Visibility = Visibility.Collapsed;
            }
        }

        private void UpdateCommandPreview()
        {
            UpdateModeSummary();
        }

        private void UpdateUiStates()
        {
            bool running = _scrcpyProcess != null && !_scrcpyProcess.HasExited;
            bool recording = _recordProcess != null && !_recordProcess.HasExited;
            var dev = _cmbDevices.SelectedItem as DeviceInfo;
            bool hasDevice = dev != null && dev.State == "device";
            bool hasAnyWifi = _devices.Any(d => d.IsWifi);
            bool useVd = _chkVirtualDisplay.IsChecked == true;

            _cmbMaxSize.IsEnabled = !useVd;
            _cmbVdSpec.IsEnabled = useVd;
            _chkNoVdDecorations.IsEnabled = useVd;
            if (_chkRawAudio != null) _chkRawAudio.IsEnabled = (_chkNoAudio.IsChecked != true);

            _btnUsbToWifi.IsEnabled = _adb.IsValid && hasDevice && !dev.IsWifi && !running && !recording;
            _btnDisconnectWifi.IsEnabled = _adb.IsValid && hasAnyWifi && !running && !recording;
            _btnRestartAdb.IsEnabled = _adb.IsValid;
            _btnStart.IsEnabled = _adb.IsValid && hasDevice && !running;
            _btnStop.IsEnabled = running;
            if (_btnScreenOff != null) _btnScreenOff.IsEnabled = running && _adb.IsValid && hasDevice;
            _btnScreenshot.IsEnabled = _adb.IsValid && hasDevice;
            _btnRecordToggle.IsEnabled = recording || (_adb.IsValid && hasDevice);
            bool kmActive = _hookEngine != null && _hookEngine.IsActive;
            bool kmPaused = kmActive && _hookEngine.IsPaused;
            _btnKmStart.IsEnabled = _adb.IsValid && hasDevice && running && (!kmActive || kmPaused);
            _btnKmStart.Content = kmPaused ? Loc.T("btn_km_resume") : Loc.T("btn_km_reconnect");
            _btnKmStop.IsEnabled = kmActive && !kmPaused;
            _btnKmEditOverlay.IsEnabled = running && _activeProfile != null;
            bool isCustomProfile = _activeProfile != null && !_activeProfile.IsBuiltIn;
            if (_btnRenameProfile != null) _btnRenameProfile.IsEnabled = isCustomProfile;
            if (_btnDeleteProfile != null) _btnDeleteProfile.IsEnabled = isCustomProfile;
            UpdateRecordButtonAppearance();
        }

        private void UpdateRecordButtonAppearance()
        {
            bool recording = _recordProcess != null && !_recordProcess.HasExited;
            if (recording)
            {
                var elapsed = DateTime.Now - _recordStartTime;
                _btnRecordToggle.Content = Loc.F("btn_rec_stop", elapsed.ToString(@"mm\:ss"));
                _btnRecordToggle.Background = BrRecActiveBg;
                _btnRecordToggle.Foreground = Brushes.White;
                _btnRecordToggle.BorderBrush = BrRecActiveBd;
            }
            else
            {
                _btnRecordToggle.Content = Loc.T("btn_rec_start");
                _btnRecordToggle.Background = _isDarkTheme ? BrDarkRecIdleBg : BrRecIdleBg;
                _btnRecordToggle.Foreground = _isDarkTheme ? BrDarkRecIdleFg : BrRecIdleFg;
                _btnRecordToggle.BorderBrush = _isDarkTheme ? BrDarkRecIdleBd : BrRecIdleBd;
            }
        }

        private async void BtnStart_Click(object sender, RoutedEventArgs e)
        {
            if (!_adb.IsValid)
            {
                MessageBox.Show("scrcpy.exe 폴더를 먼저 지정해 주세요.", "오류", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            bool useVd = _chkVirtualDisplay.IsChecked == true;
            bool noDecor = _chkNoVdDecorations.IsChecked == true;
            var app = _cmbApps.SelectedItem as AppItem;
            bool hasApp = app != null && !string.IsNullOrEmpty(app.PackageName);

            if (useVd && noDecor && !hasApp)
            {
                var r = MessageBox.Show(
                    "'DeX / 시스템 UI 건너뛰기'를 켠 상태에서 실행할 앱을 선택하지 않으면 검은 화면만 뜰 수 있습니다.\n그래도 계속 실행할까요?",
                    "주의",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (r != MessageBoxResult.Yes) return;
            }

            SaveSettingsFromUi();

            // Briefly wake device before launching scrcpy so touch input focus activates even if screen was off
            var dev = _cmbDevices.SelectedItem as DeviceInfo;
            Dictionary<string, string> preVdSnap = null;
            int myMirrorGen = ++_mirrorSessionId;
            if (dev != null && dev.State == "device")
            {
                _btnStart.IsEnabled = false;
                await _adb.WakeDeviceAsync(dev.Serial);
                await Task.Delay(350);
                if (useVd)
                    preVdSnap = await _adb.GetDisplaySnapshotAsync(dev.Serial);
            }

            if (myMirrorGen != _mirrorSessionId)
                return;

            int specW = 0, specH = 0;
            if (useVd)
            {
                var mSpec = Regex.Match((_cmbVdSpec.Text ?? "").Trim(), @"^(\d+)x(\d+)");
                if (mSpec.Success)
                {
                    int.TryParse(mSpec.Groups[1].Value, out specW);
                    int.TryParse(mSpec.Groups[2].Value, out specH);
                }
            }

            string args = BuildScrcpyArguments(null);
            AppendLog("--------------------------------------------------");
            AppendLog("[실행] scrcpy.exe " + args);

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = _adb.ScrcpyPath,
                    Arguments = args,
                    WorkingDirectory = _adb.ScrcpyDir,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };
                // Prevent SDL2 & SDL3 (scrcpy 3.x/5.x) from minimizing fullscreen window on Alt-Tab focus loss
                psi.EnvironmentVariables["SDL_VIDEO_MINIMIZE_ON_FOCUS_LOSS"] = "0";
                psi.EnvironmentVariables["SDL_HINT_VIDEO_MINIMIZE_ON_FOCUS_LOSS"] = "0";
                string vsync = _cmbVsync != null ? GetSelectedTag(_cmbVsync, "auto") : "auto";
                if (vsync == "0" || vsync == "1")
                {
                    psi.EnvironmentVariables["SDL_HINT_RENDER_VSYNC"] = vsync;
                    psi.EnvironmentVariables["SDL_RENDER_VSYNC"] = vsync;
                }

                var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
                _scrcpyProcess = proc;
                proc.OutputDataReceived += (s, ev) => { if (ev.Data != null) HandleScrcpyOutput(ev.Data, myMirrorGen); };
                proc.ErrorDataReceived += (s, ev) => { if (ev.Data != null) HandleScrcpyOutput(ev.Data, myMirrorGen); };
                proc.Exited += (s, ev) =>
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (!ReferenceEquals(_scrcpyProcess, proc)) return;
                        ++_mirrorSessionId;
                        PersistTrackedWindowBounds();
                        DisableMirrorHiResTimer();
                        EmitSessionBenchmarkSummary();
                        AppendLog("[종료] scrcpy가 종료되었습니다.");
                        _bdFpsBadge.Visibility = Visibility.Collapsed;
                        SetQuestHotKeyActive(false);
                        StopKeymap();
                        HideMirrorOverlays();
                        _activeDisplayId = "";
                        _activeDisplayWidth = 0;
                        _activeDisplayHeight = 0;
                        _activeSessionUsesVd = false;
                        _preVdDisplaySnapshot = null;
                        _cachedMirrorHwnd = IntPtr.Zero;
                        _lastTitleHwnd = IntPtr.Zero;
                        _lastAppliedMirrorTitle = "";
                        _scrcpyProcess = null;
                        if (!_isClosing)
                        {
                            if (_batteryTimer != null) _batteryTimer.Interval = TimeSpan.FromSeconds(15);
                            if (!_deviceTimer.IsEnabled) _deviceTimer.Start();
                        }
                        UpdateUiStates();
                        UpdateHomeTelemetryUi();
                    }));
                };

                _trackedWinW = 0;
                _trackedWinH = 0;
                _pendingWinBoundsRestore = (_chkFullscreen.IsChecked != true &&
                                            _chkRememberWin.IsChecked == true &&
                                            _settings != null &&
                                            _settings.LastWinW >= 300 &&
                                            _settings.LastWinH >= 200 &&
                                            IsBoundsOnAnyScreen(_settings.LastWinX, _settings.LastWinY, _settings.LastWinW, _settings.LastWinH));
                _activeDisplayId = "";
                _activeDisplayWidth = 0;
                _activeDisplayHeight = 0;
                _activeSessionUsesVd = useVd;
                _preVdDisplaySnapshot = preVdSnap;
                _preVdSpecW = specW;
                _preVdSpecH = specH;
                _autoKeymapTriggered = false;
                ResetSessionMetrics();
                proc.Start();
                try { proc.PriorityClass = ProcessPriorityClass.AboveNormal; } catch { }
                try { DisableProcessPowerThrottling(proc.Handle); } catch { }
                EnableMirrorHiResTimer();
                _deviceTimer.Stop();
                if (_batteryTimer != null) _batteryTimer.Interval = TimeSpan.FromSeconds(60);
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();
                SetQuestHotKeyActive(IsOurOrMirrorWindowFocused());
                _overlayTimer.Interval = TimeSpan.FromMilliseconds(GetControlMode() == "keymap" ? 150 : 400);
                _overlayTimer.Start();
                UpdateUiStates();
                UpdateHomeTelemetryUi();
            }
            catch (Exception ex)
            {
                DisableMirrorHiResTimer();
                if (!_isClosing)
                {
                    if (_batteryTimer != null) _batteryTimer.Interval = TimeSpan.FromSeconds(15);
                    if (!_deviceTimer.IsEnabled) _deviceTimer.Start();
                }
                AppendLog("[오류] 실행 실패: " + ex.Message);
                _cachedMirrorHwnd = IntPtr.Zero;
                _scrcpyProcess = null;
                UpdateUiStates();
            }
        }

        private static string BuildUniqueMediaPath(string dir, string prefix, string ext, out string outFileName)
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            outFileName = string.Format("{0}_{1}{2}", prefix, stamp, ext);
            string full = Path.Combine(dir, outFileName);
            int n = 2;
            while (File.Exists(full))
            {
                outFileName = string.Format("{0}_{1}_{2}{3}", prefix, stamp, n++, ext);
                full = Path.Combine(dir, outFileName);
            }
            return full;
        }

        private async void BtnScreenOff_Click(object sender, RoutedEventArgs e)
        {
            if (_scrcpyProcess == null || _scrcpyProcess.HasExited || _controlClient == null) return;
            var dev = _cmbDevices != null ? _cmbDevices.SelectedItem as DeviceInfo : null;
            if (!_adb.IsValid || dev == null || dev.State != "device") return;

            if (_btnScreenOff != null) _btnScreenOff.IsEnabled = false;
            try
            {
                if (!_controlClient.IsConnected)
                {
                    for (int w = 0; w < 30 && _isConnectingKeymap && !_controlClient.IsConnected; w++)
                        await Task.Delay(100);

                    if (!_controlClient.IsConnected && !_isConnectingKeymap)
                    {
                        _isConnectingKeymap = true;
                        try
                        {
                            var connRes = await _controlClient.ConnectAsync(dev.Serial, _detectedScrcpyVersion, _activeDisplayId, _activeDisplayWidth, _activeDisplayHeight);
                            if (!connRes.Item1)
                            {
                                AppendLog("[화면 끄기 오류] 제어 소켓 연결 실패: " + connRes.Item2);
                                return;
                            }
                        }
                        finally
                        {
                            _isConnectingKeymap = false;
                        }
                    }
                }

                if (_controlClient.SetDisplayPower(false))
                {
                    AppendLog("[화면 끄기] 폰 물리 화면을 껐습니다. (가상 디스플레이 유지)");
                    IntPtr hwnd = GetMirrorWindowHandle();
                    if (hwnd != IntPtr.Zero) SetForegroundWindow(hwnd);
                }
                else
                {
                    AppendLog("[화면 끄기 오류] 제어 소켓이 준비되지 않았습니다.");
                }
            }
            catch (Exception ex)
            {
                AppendLog("[화면 끄기 오류] " + ex.Message);
            }
            finally
            {
                UpdateUiStates();
            }
        }

        private async void BtnScreenshot_Click(object sender, RoutedEventArgs e)
        {
            if (_isCapturingScreenshot) return;
            var dev = _cmbDevices.SelectedItem as DeviceInfo;
            if (!_adb.IsValid || dev == null || dev.State != "device")
            {
                if (sender != null)
                    MessageBox.Show("먼저 연결된 기기를 선택해 주세요.", "안내", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string saveDir = GetEffectiveRecordFolder();
            try
            {
                if (!Directory.Exists(saveDir)) Directory.CreateDirectory(saveDir);
            }
            catch (Exception ex)
            {
                MessageBox.Show("저장 폴더를 생성할 수 없습니다: " + ex.Message, "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            string fileName;
            string fullPath = BuildUniqueMediaPath(saveDir, "screenshot", ".png", out fileName);

            _isCapturingScreenshot = true;
            _btnScreenshot.IsEnabled = false;
            AppendLog("[캡처] 화면을 캡처하는 중...");
            try
            {
                // If scrcpy window is open and visible (especially for --new-display virtual screens), capture client DC and encode PNG off the UI thread
                bool capturedFromWindow = false;
                if (_scrcpyProcess != null && !_scrcpyProcess.HasExited)
                {
                    IntPtr hwnd = GetMirrorWindowHandle();
                    if (hwnd != IntPtr.Zero && !IsIconic(hwnd))
                    {
                        var capBmp = TryCaptureWindowClientBitmap(hwnd);
                        if (capBmp != null)
                        {
                            capturedFromWindow = await Task.Run(() =>
                            {
                                try
                                {
                                    using (capBmp)
                                    {
                                        capBmp.Save(fullPath, System.Drawing.Imaging.ImageFormat.Png);
                                    }
                                    return File.Exists(fullPath) && new FileInfo(fullPath).Length > 1024;
                                }
                                catch { return false; }
                            });
                        }
                    }
                }

                bool savedOk = false;
                string finalSavedPath = fullPath;
                if (capturedFromWindow)
                {
                    savedOk = true;
                }
                else
                {
                    var res = await _adb.CaptureScreenshotAsync(dev.Serial, fullPath, _activeDisplayId);
                    if (res.Item1)
                    {
                        savedOk = true;
                        finalSavedPath = res.Item2;
                    }
                    else
                    {
                        AppendLog("[캡처 실패] " + res.Item2);
                    }
                }

                if (savedOk)
                {
                    bool copiedClip = TryCopyPngToClipboard(finalSavedPath);
                    AppendLog((copiedClip ? "[캡처] 저장 및 클립보드 복사 완료: " : "[캡처] 화면 저장 완료: ") + finalSavedPath);

                    // Avoid creating a topmost transparent overlay in pure Gamepad/Normal mode (keeps Lossless Scaling hook clean)
                    if (_scrcpyProcess != null && !_scrcpyProcess.HasExited &&
                        (_keymapOverlay != null || GetControlMode() == "keymap"))
                    {
                        if (_keymapOverlay == null)
                        {
                            _keymapOverlay = new KeymapOverlayWindow();
                            _keymapOverlay.ProfileEdited += () => RefreshKeyListBox();
                            _keymapOverlay.SetShowHints(false);
                        }
                        _keymapOverlay.ShowToast(copiedClip
                            ? ("📸 스샷 저장 + 클립보드 복사됨 (" + fileName + ")")
                            : ("📸 스크린샷 저장됨 (" + fileName + ")"));
                        if (!_overlayTimer.IsEnabled) _overlayTimer.Start();
                        SyncFpsOverlay();
                    }
                }
            }
            finally
            {
                _isCapturingScreenshot = false;
                UpdateUiStates();
            }
        }

        private System.Drawing.Bitmap TryCaptureWindowClientBitmap(IntPtr hwnd)
        {
            try
            {
                RECT rc;
                if (!GetClientRect(hwnd, out rc)) return null;
                int w = rc.Right - rc.Left;
                int h = rc.Bottom - rc.Top;
                if (w <= 0 || h <= 0) return null;

                var bmp = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                bool ok = false;
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    IntPtr hdc = g.GetHdc();
                    try { ok = PrintWindow(hwnd, hdc, 3); } // PW_CLIENTONLY (1) | PW_RENDERFULLCONTENT (2)
                    finally { g.ReleaseHdc(hdc); }
                }
                if (!ok)
                {
                    bmp.Dispose();
                    return null;
                }
                return bmp;
            }
            catch
            {
                return null;
            }
        }

        private async void BtnRecordToggle_Click(object sender, RoutedEventArgs e)
        {
            if (_isStoppingRecording) return;
            if (_recordProcess != null && !_recordProcess.HasExited)
                await StopRecordingAsync();
            else
                StartRecording();
        }

        private void StartRecording()
        {
            var dev = _cmbDevices.SelectedItem as DeviceInfo;
            if (!_adb.IsValid || dev == null || dev.State != "device")
            {
                MessageBox.Show("먼저 연결된 기기를 선택해 주세요.", "안내", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string saveDir = GetEffectiveRecordFolder();
            try
            {
                if (!Directory.Exists(saveDir)) Directory.CreateDirectory(saveDir);
            }
            catch (Exception ex)
            {
                MessageBox.Show("저장 폴더를 생성할 수 없습니다: " + ex.Message, "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            string recFileName;
            _currentRecordPath = BuildUniqueMediaPath(saveDir, "record", ".mp4", out recFileName);

            var recArgs = new List<string>();
            recArgs.Add(string.Format("-s \"{0}\"", dev.Serial));
            recArgs.Add("--no-window");
            recArgs.Add("--no-control");

            if (!string.IsNullOrEmpty(_activeDisplayId))
                recArgs.Add("--display-id=" + _activeDisplayId);

            string codec = GetSelectedTag(_cmbCodec, "h264");
            recArgs.Add("--video-codec=" + codec);

            int bitrate;
            if (int.TryParse(_txtBitrate.Text.Trim(), out bitrate) && bitrate > 0)
                recArgs.Add("-b" + bitrate + "M");

            if (_chkNoAudio.IsChecked == true)
                recArgs.Add("--no-audio");

            recArgs.Add(string.Format("--record=\"{0}\"", _currentRecordPath));

            string argLine = string.Join(" ", recArgs);
            AppendLog("[녹화 시작] " + _currentRecordPath);

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = _adb.ScrcpyPath,
                    Arguments = argLine,
                    WorkingDirectory = _adb.ScrcpyDir,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };

                var recProc = new Process { StartInfo = psi, EnableRaisingEvents = true };
                string recPath = _currentRecordPath;
                _recordProcess = recProc;
                recProc.OutputDataReceived += (s, ev) =>
                {
                    if (ev.Data != null && (ev.Data.IndexOf("Recording", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                            ev.Data.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase) >= 0))
                        Dispatcher.BeginInvoke(new Action(() => AppendLog("[녹화] " + ev.Data)));
                };
                recProc.ErrorDataReceived += (s, ev) =>
                {
                    if (ev.Data != null && ev.Data.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase) >= 0)
                        Dispatcher.BeginInvoke(new Action(() => AppendLog("[녹화 오류] " + ev.Data)));
                };
                recProc.Exited += (s, ev) =>
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (!ReferenceEquals(_recordProcess, recProc)) return;
                        _recordTimer.Stop();
                        if (!string.IsNullOrEmpty(recPath) && File.Exists(recPath) && new FileInfo(recPath).Length > 0)
                            AppendLog("[녹화] 저장 완료: " + recPath);
                        _recordProcess = null;
                        UpdateUiStates();
                        UpdateHomeTelemetryUi();
                    }));
                };

                _recordStartTime = DateTime.Now;
                recProc.Start();
                recProc.BeginOutputReadLine();
                recProc.BeginErrorReadLine();
                _recordTimer.Start();
                UpdateUiStates();
            }
            catch (Exception ex)
            {
                AppendLog("[녹화 오류] 시작 실패: " + ex.Message);
                _recordProcess = null;
                _recordTimer.Stop();
                UpdateUiStates();
            }
        }

        private void FinalizeRecordProcessCore(Process proc, int waitMs)
        {
            if (proc == null) return;
            try
            {
                if (!proc.HasExited)
                {
                    bool gracefullyStopped = false;
                    bool attached = false;
                    try
                    {
                        // Detach any inherited console first so AttachConsole succeeds when launched from a terminal
                        try { FreeConsole(); } catch { }
                        attached = AttachConsole((uint)proc.Id);
                        if (attached)
                        {
                            SetConsoleCtrlHandler(null, true);
                            GenerateConsoleCtrlEvent(0, 0);
                            gracefullyStopped = proc.WaitForExit(waitMs);
                        }
                    }
                    catch { }
                    finally
                    {
                        if (attached)
                        {
                            try { FreeConsole(); } catch { }
                            try { SetConsoleCtrlHandler(null, false); } catch { }
                        }
                    }

                    if (!gracefullyStopped && !proc.HasExited)
                    {
                        try { proc.Kill(); } catch { }
                        try { proc.WaitForExit(1000); } catch { }
                    }
                }
            }
            catch { }
        }

        private async Task StopRecordingAsync()
        {
            if (_recordProcess == null || _isStoppingRecording) return;
            var proc = _recordProcess;
            _isStoppingRecording = true;
            _recordTimer.Stop();
            _btnRecordToggle.IsEnabled = false;
            AppendLog("[녹화] 녹화를 마무리하고 저장하는 중...");
            try
            {
                await Task.Run(() => FinalizeRecordProcessCore(proc, 6000));
            }
            finally
            {
                _recordProcess = null;
                _isStoppingRecording = false;
                UpdateUiStates();
            }
        }

        private void StopRecordingSync(int waitMs)
        {
            if (_recordProcess == null) return;
            var proc = _recordProcess;
            _recordTimer.Stop();
            try
            {
                FinalizeRecordProcessCore(proc, waitMs);
            }
            finally
            {
                _recordProcess = null;
                UpdateUiStates();
            }
        }

        private void HandleScrcpyOutput(string line, int mirrorGen)
        {
            // Fast off-thread parse of frequent FPS ticks to minimize UI Dispatcher regex overhead
            var mf = RxFps.Match(line);
            if (mf.Success)
            {
                int fps;
                if (int.TryParse(mf.Groups[1].Value, out fps))
                {
                    int skipped = 0;
                    if (mf.Groups[2].Success) int.TryParse(mf.Groups[2].Value, out skipped);
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (mirrorGen != _mirrorSessionId) return;
                        if (skipped > 0) _sessionFramesSkipped += skipped;
                        if (fps > 0)
                        {
                            _sessionFpsSamples++;
                            _sessionFpsSum += fps;
                            if (_sessionFpsSamples > 2 && fps >= 15)
                            {
                                _sessionSteadySamples++;
                                if (fps < _sessionMinSteadyFps) _sessionMinSteadyFps = fps;
                            }
                        }
                        _bdFpsBadge.Visibility = Visibility.Visible;
                        _txtFpsBadge.Text = _sessionFramesSkipped > 0
                            ? string.Format("FPS: {0} (스킵 {1})", fps, _sessionFramesSkipped)
                            : ("FPS: " + fps);
                        _liveFpsText = fps.ToString();
                        UpdateMirrorWindowTitle();
                        UpdateHomeTelemetryUi();
                        if (!_overlayTimer.IsEnabled) _overlayTimer.Start();
                    }));
                    return;
                }
            }

            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (mirrorGen != _mirrorSessionId) return;

                var md = RxNewDisplay.Match(line);
                if (md.Success)
                {
                    int w, h;
                    if (int.TryParse(md.Groups[1].Value, out w) && int.TryParse(md.Groups[2].Value, out h))
                    {
                        if (_activeDisplayWidth > 0 && _activeDisplayHeight > 0 && (_activeDisplayWidth != w || _activeDisplayHeight != h))
                            if (_hookEngine != null && _hookEngine.IsActive) _hookEngine.ReleaseAllTouchesForResize();
                        _activeDisplayWidth = w;
                        _activeDisplayHeight = h;
                        _controlClient.SetScreenSize(w, h);
                    }
                    _activeDisplayId = md.Groups[3].Value;
                }
                else
                {
                    var mt = RxTexture.Match(line);
                    if (mt.Success)
                    {
                        int w, h;
                        if (int.TryParse(mt.Groups[1].Value, out w) && int.TryParse(mt.Groups[2].Value, out h))
                        {
                            int newW = w, newH = h;
                            if (!string.IsNullOrEmpty(_activeDisplayId) && _activeDisplayWidth > 0 && _activeDisplayHeight > 0)
                            {
                                int longSide = Math.Max(_activeDisplayWidth, _activeDisplayHeight);
                                int shortSide = Math.Min(_activeDisplayWidth, _activeDisplayHeight);
                                bool landscape = (w >= h);
                                newW = landscape ? longSide : shortSide;
                                newH = landscape ? shortSide : longSide;
                            }

                            // Release active touches in OLD coordinates BEFORE switching coordinate system on rotation/fold!
                            if (_activeDisplayWidth > 0 && _activeDisplayHeight > 0 && (_activeDisplayWidth != newW || _activeDisplayHeight != newH))
                            {
                                if (_hookEngine != null && _hookEngine.IsActive)
                                    _hookEngine.ReleaseAllTouchesForResize();
                            }

                            _activeDisplayWidth = newW;
                            _activeDisplayHeight = newH;
                            _controlClient.SetScreenSize(w, h);
                        }

                        // Auto-start keymap in Keymap mode, or in Gamepad mode if Keyboard Assist is checked
                        string curMode = GetControlMode();
                        bool wantAutoKm = (curMode == "keymap") || (curMode == "gamepad" && _chkGamepadKbAssist != null && _chkGamepadKbAssist.IsChecked == true);
                        if (!_autoKeymapTriggered && wantAutoKm && _hookEngine != null && !_hookEngine.IsActive)
                        {
                            _autoKeymapTriggered = true;
                            BtnKmStart_Click(null, null);
                        }
                    }
                }

                if (line.IndexOf("FPS counter stopped", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _bdFpsBadge.Visibility = Visibility.Collapsed;
                    _liveFpsText = "";
                    UpdateMirrorWindowTitle();
                    UpdateHomeTelemetryUi();
                    return;
                }

                AppendLog(line);
            }));
        }

        private void HideMirrorOverlays()
        {
            if (_scrcpyProcess == null || _scrcpyProcess.HasExited)
                _overlayTimer.Stop();
            if (_keymapOverlay != null && _keymapOverlay.IsVisible)
                _keymapOverlay.Hide();
            if (_cursorHider != null)
                _cursorHider.HideSafe();
        }

        private void UpdateMirrorWindowTitle(IntPtr hwndOverride = default(IntPtr))
        {
            try
            {
                if (_scrcpyProcess == null || _scrcpyProcess.HasExited) return;
                IntPtr hwnd = hwndOverride;
                if (hwnd == IntPtr.Zero)
                    hwnd = GetMirrorWindowHandle();
                if (hwnd == IntPtr.Zero) return;

                bool showProfile = _activeProfile != null && !string.IsNullOrWhiteSpace(_activeProfile.Name) &&
                    ((_rbModeKeymap != null && _rbModeKeymap.IsChecked == true) ||
                     (_rbModeGamepad != null && _rbModeGamepad.IsChecked == true && _chkGamepadKbAssist != null && _chkGamepadKbAssist.IsChecked == true));
                string profName = showProfile ? _activeProfile.Name : "";
                int qCount = _scannedQuests != null ? _scannedQuests.Count : 0;
                string qRec = (qCount > 0 && !string.IsNullOrEmpty(_liveQuestRecShort)) ? _liveQuestRecShort : "";

                if (hwnd == _lastTitleHwnd &&
                    showProfile == _lastTitleShowProfile &&
                    profName == _lastTitleProfileName &&
                    _liveFpsText == _lastTitleFps &&
                    _liveBattText == _lastTitleBatt &&
                    qCount == _lastTitleQuestCount &&
                    qRec == _lastTitleQuestRec)
                {
                    return;
                }

                _lastTitleHwnd = hwnd;
                _lastTitleShowProfile = showProfile;
                _lastTitleProfileName = profName;
                _lastTitleFps = _liveFpsText;
                _lastTitleBatt = _liveBattText;
                _lastTitleQuestCount = qCount;
                _lastTitleQuestRec = qRec;

                var parts = new List<string>(5);
                parts.Add("HuntLink");

                if (showProfile)
                    parts.Add("[" + profName + "]");

                if (!string.IsNullOrEmpty(_liveFpsText))
                    parts.Add(_liveFpsText + " FPS");

                if (!string.IsNullOrEmpty(_liveBattText))
                    parts.Add(_liveBattText);

                if (qCount > 0 && !string.IsNullOrEmpty(qRec))
                    parts.Add("📋 " + qRec);

                string title = string.Join("  |  ", parts.ToArray());
                if (title != _lastAppliedMirrorTitle)
                {
                    _lastAppliedMirrorTitle = title;
                    SetWindowText(hwnd, title);
                }
            }
            catch { }
        }

        private void SyncFpsOverlay()
        {
            if (_scrcpyProcess == null || _scrcpyProcess.HasExited)
            {
                _liveFpsText = "";
                _lastAppliedMirrorTitle = "";
                _lastTitleHwnd = IntPtr.Zero;
                _lastAutoMuteState = false;
                _pendingWinBoundsRestore = false;
                SetQuestHotKeyActive(false);
                HideMirrorOverlays();
                return;
            }

            try
            {
                IntPtr targetHwnd = GetMirrorWindowHandle();
                if (targetHwnd != IntPtr.Zero)
                    UpdateMirrorWindowTitle(targetHwnd);
                if (_launcherHwnd == IntPtr.Zero)
                    _launcherHwnd = new WindowInteropHelper(this).Handle;
                IntPtr launcherHwnd = _launcherHwnd;

                // ② Dynamically register F2/F7/F8/F12 hotkeys ONLY while scrcpy / HuntLink / ChatInputWindow is focused!
                SetQuestHotKeyActive(IsOurOrMirrorWindowFocused());

                // F3: Auto-Mute scrcpy audio when switching to another window (Alt+Tab)
                if (_chkAutoMuteBg != null && _chkAutoMuteBg.IsChecked == true && targetHwnd != IntPtr.Zero)
                {
                    IntPtr fg = GetForegroundWindow();
                    IntPtr chatHwnd = (_chatWindow != null && _chatWindow.IsVisible) ? new WindowInteropHelper(_chatWindow).Handle : IntPtr.Zero;
                    bool isGameFocused = (fg == targetHwnd) || (chatHwnd != IntPtr.Zero && fg == chatHwnd);
                    bool shouldMute = !isGameFocused;
                    if (shouldMute != _lastAutoMuteState)
                    {
                        if (AudioMuteHelper.SetProcessMute(_scrcpyProcess.Id, shouldMute))
                            _lastAutoMuteState = shouldMute;
                    }
                }

                // ④ DPI-invariant physical window bounds restore & tracking (uses outer GetWindowRect + SetWindowPos)
                if (targetHwnd != IntPtr.Zero && IsWindowVisible(targetHwnd) && !IsIconic(targetHwnd) && !IsZoomed(targetHwnd) &&
                    (GetWindowLong(targetHwnd, GWL_STYLE) & WS_CAPTION) != 0)
                {
                    if (_pendingWinBoundsRestore)
                    {
                        _pendingWinBoundsRestore = false;
                        if (_chkFullscreen.IsChecked != true && _settings != null &&
                            _settings.LastWinW >= 300 && _settings.LastWinH >= 200 &&
                            IsBoundsOnAnyScreen(_settings.LastWinX, _settings.LastWinY, _settings.LastWinW, _settings.LastWinH))
                        {
                            SetWindowPos(targetHwnd, IntPtr.Zero, _settings.LastWinX, _settings.LastWinY,
                                _settings.LastWinW, _settings.LastWinH, SWP_NOZORDER | SWP_NOACTIVATE);
                        }
                    }
                    else
                    {
                        RECT wrc;
                        if (GetWindowRect(targetHwnd, out wrc))
                        {
                            int ww = wrc.Right - wrc.Left;
                            int wh = wrc.Bottom - wrc.Top;
                            if (ww >= 300 && wh >= 200)
                            {
                                _trackedWinX = wrc.Left;
                                _trackedWinY = wrc.Top;
                                _trackedWinW = ww;
                                _trackedWinH = wh;
                            }
                        }
                    }
                }

                int vidW = _activeDisplayWidth > 0 ? _activeDisplayWidth : (_controlClient != null ? _controlClient.ScreenWidth : 0);
                int vidH = _activeDisplayHeight > 0 ? _activeDisplayHeight : (_controlClient != null ? _controlClient.ScreenHeight : 0);

                if (_hookEngine != null && _hookEngine.IsActive)
                {
                    _hookEngine.SetTargetWindow(targetHwnd);
                    _hookEngine.SetVideoSize(vidW, vidH);
                    if (_hookEngine.RefreshCameraClipRect() && _cursorHider != null && targetHwnd != IntPtr.Zero)
                        _cursorHider.ShowAtScreenPoint(_hookEngine.CenterScreenX, _hookEngine.CenterScreenY, targetHwnd);
                    _hookEngine.CheckFocusSafety();
                }

                if (_keymapOverlay != null)
                {
                    if (_keymapOverlay.IsEditMode || _keymapOverlay.HasActiveToast || (_hookEngine.IsActive && !_hookEngine.IsPaused && _chkKmHints.IsChecked == true))
                        _keymapOverlay.SyncToTargetWindow(targetHwnd, launcherHwnd, vidW, vidH);
                    else
                        ReleaseOverlayIfUnused();
                }

                // Adaptive background poll interval: fast 150ms when keymap/overlay active, low-overhead 400ms otherwise
                int wantMs = ((_hookEngine != null && _hookEngine.IsActive) || _keymapOverlay != null) ? 150 : 400;
                if ((int)_overlayTimer.Interval.TotalMilliseconds != wantMs)
                    _overlayTimer.Interval = TimeSpan.FromMilliseconds(wantMs);
            }
            catch
            {
                HideMirrorOverlays();
            }
        }

        private void ApplyAlwaysOnTopLive(bool top)
        {
            try
            {
                IntPtr hwnd = GetMirrorWindowHandle();
                if (hwnd != IntPtr.Zero)
                {
                    SetWindowPos(hwnd, top ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0,
                        SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                }
            }
            catch { }
        }

        private void StopScrcpy()
        {
            PersistTrackedWindowBounds();
            try
            {
                if (_scrcpyProcess != null && !_scrcpyProcess.HasExited)
                {
                    // Close main window gracefully first so MP4 recording finalizes cleanly
                    if (!_scrcpyProcess.CloseMainWindow() || !_scrcpyProcess.WaitForExit(1500))
                    {
                        _scrcpyProcess.Kill();
                    }
                    AppendLog("[중지] 사용자가 미러링을 중지했습니다.");
                }
            }
            catch { }
            finally
            {
                ++_mirrorSessionId;
                DisableMirrorHiResTimer();
                EmitSessionBenchmarkSummary();
                _activeDisplayId = "";
                _activeDisplayWidth = 0;
                _activeDisplayHeight = 0;
                _activeSessionUsesVd = false;
                _preVdDisplaySnapshot = null;
                _cachedMirrorHwnd = IntPtr.Zero;
                _lastTitleHwnd = IntPtr.Zero;
                _lastAppliedMirrorTitle = "";
                _scrcpyProcess = null;
                _bdFpsBadge.Visibility = Visibility.Collapsed;
                HideMirrorOverlays();
                if (!_isClosing)
                {
                    if (_batteryTimer != null) _batteryTimer.Interval = TimeSpan.FromSeconds(15);
                    if (!_deviceTimer.IsEnabled) _deviceTimer.Start();
                }
                UpdateUiStates();
                UpdateHomeTelemetryUi();
            }
        }

    }
}
