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
        private void LoadKeymapProfiles(string selectName = null)
        {
            _keymapProfiles.Clear();
            _keymapProfiles.AddRange(KeymapProfile.GetBuiltInPresets());
            _keymapProfiles.AddRange(KeymapProfile.LoadCustomProfiles());

            _cmbKeyProfiles.Items.Clear();
            for (int i = 0; i < _keymapProfiles.Count; i++)
            {
                _keymapProfiles[i].SlotIndex = i + 1;
                _cmbKeyProfiles.Items.Add(_keymapProfiles[i]);
            }

            _cmbKeyProfiles.DisplayMemberPath = "DisplayName";
            if (_cmbKeyProfiles.Items.Count > 0)
            {
                string want = !string.IsNullOrEmpty(selectName)
                    ? selectName
                    : (_settings != null ? _settings.SelectedKeymapProfile : "");
                int pick = 0;
                if (!string.IsNullOrEmpty(want))
                {
                    for (int i = 0; i < _keymapProfiles.Count; i++)
                    {
                        if (_keymapProfiles[i].Name == want) { pick = i; break; }
                    }
                }
                _cmbKeyProfiles.SelectedIndex = pick;
                _activeProfile = _keymapProfiles[pick];
                ApplyProfileToUi();
                UpdateModeSummary();
                UpdateUiStates();
            }
        }

        private void ApplyProfileToUi()
        {
            if (_activeProfile == null) return;
            bool prevInit = _isInitializing;
            _isInitializing = true;
            try
            {
                _chkKmJoy.IsChecked = _activeProfile.EnableJoystick;
                _chkKmCam.IsChecked = _activeProfile.EnableMouseCamera;
                _chkKmLeft.IsChecked = _activeProfile.EnableLeftClick;
                _chkKmRight.IsChecked = _activeProfile.EnableRightClick;
                _chkKmRightWheel.IsChecked = _activeProfile.RightClickIsWheelDrag;
                _chkKmRightWheel.IsEnabled = _activeProfile.EnableRightClick;
                SelectComboByTag(_cmbKmToggleKey, _activeProfile.CameraToggleVk.ToString(), 0);
                double sx = Math.Max(0.1, Math.Min(3.0, _activeProfile.CameraSensX > 0 ? _activeProfile.CameraSensX : 1.0));
                double sy = Math.Max(0.1, Math.Min(3.0, _activeProfile.CameraSensY > 0 ? _activeProfile.CameraSensY : 1.0));
                _sldKmSensX.Value = sx;
                _txtKmSensXVal.Text = sx.ToString("0.00");
                _sldKmSensY.Value = sy;
                _txtKmSensYVal.Text = sy.ToString("0.00");
                RefreshKeyListBox();
            }
            finally
            {
                _isInitializing = prevInit;
            }
        }

        private void SyncProfileFromUi()
        {
            if (_activeProfile == null) return;
            _activeProfile.EnableJoystick = _chkKmJoy.IsChecked == true;
            _activeProfile.EnableMouseCamera = _chkKmCam.IsChecked == true;
            _activeProfile.EnableLeftClick = _chkKmLeft.IsChecked == true;
            _activeProfile.EnableRightClick = _chkKmRight.IsChecked == true;
            _activeProfile.RightClickIsWheelDrag = _chkKmRightWheel.IsChecked == true;
            _chkKmRightWheel.IsEnabled = _activeProfile.EnableRightClick;

            int tk;
            if (int.TryParse(GetSelectedTag(_cmbKmToggleKey, "18"), out tk))
                _activeProfile.CameraToggleVk = tk;

            _activeProfile.CameraSensX = Math.Round(_sldKmSensX.Value, 2);
            _activeProfile.CameraSensY = Math.Round(_sldKmSensY.Value, 2);
        }

        private void RefreshKeyListBox()
        {
            _lstKmKeys.Items.Clear();
            if (_activeProfile == null) return;
            foreach (var k in _activeProfile.Keys)
                _lstKmKeys.Items.Add(k);
        }

        private async void BtnKmStart_Click(object sender, RoutedEventArgs e)
        {
            if (_isConnectingKeymap) return;
            var dev = _cmbDevices.SelectedItem as DeviceInfo;
            if (dev == null || dev.State != "device" || _scrcpyProcess == null || _scrcpyProcess.HasExited)
            {
                if (sender != null)
                    MessageBox.Show("먼저 [연결 및 영상] 탭에서 미러링을 시작해 주세요.", "안내", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (_activeProfile == null) return;

            // Instant 0ms resume when paused (preserves active control socket + manual left-click routing!)
            if (_hookEngine != null && _hookEngine.IsActive && _hookEngine.IsPaused && _controlClient != null && _controlClient.IsConnected)
            {
                SyncProfileFromUi();
                _hookEngine.KeyboardOnlyAssist = (GetControlMode() == "gamepad");
                _hookEngine.SetProfile(_activeProfile);
                _hookEngine.SetPaused(false);
                if (_keymapOverlay != null)
                {
                    _keymapOverlay.SetShowHints(_chkKmHints.IsChecked == true);
                    _keymapOverlay.SetProfile(_activeProfile);
                    _keymapOverlay.ShowToast("▶ 키 매핑 재개됨");
                }
                if (!_overlayTimer.IsEnabled) _overlayTimer.Start();
                AppendLog("[키 매핑] 재개되었습니다.");
                UpdateUiStates();
                return;
            }

            int myMirrorGen = _mirrorSessionId;
            var mirrorProc = _scrcpyProcess;

            _isConnectingKeymap = true;
            try
            {
                SyncProfileFromUi();
                _btnKmStart.IsEnabled = false;

                // Virtual Display Fail-Safe: verify display_id before opening control socket so touches NEVER leak to main phone display (id=0)!
                if (_activeSessionUsesVd && string.IsNullOrEmpty(_activeDisplayId))
                {
                    await Task.Delay(250);
                    if (myMirrorGen != _mirrorSessionId || !ReferenceEquals(_scrcpyProcess, mirrorProc) || mirrorProc.HasExited)
                        return;

                    if (string.IsNullOrEmpty(_activeDisplayId))
                    {
                        var afterSnap = await _adb.GetDisplaySnapshotAsync(dev.Serial);
                        if (myMirrorGen != _mirrorSessionId || !ReferenceEquals(_scrcpyProcess, mirrorProc) || mirrorProc.HasExited)
                            return;

                        int expW = _activeDisplayWidth > 0 ? _activeDisplayWidth : _preVdSpecW;
                        int expH = _activeDisplayHeight > 0 ? _activeDisplayHeight : _preVdSpecH;
                        string resolvedId = AdbService.ResolveNewVirtualDisplayId(_preVdDisplaySnapshot, afterSnap, expW, expH);
                        if (!string.IsNullOrEmpty(resolvedId))
                        {
                            _activeDisplayId = resolvedId;
                            AppendLog("[키 매핑] dumpsys display 대조로 가상 디스플레이 ID 확인됨: id=" + resolvedId);
                        }
                        else
                        {
                            AppendLog("[키 매핑 차단] 가상 디스플레이 ID를 확정하지 못했습니다. 본체 화면 오작동 방지를 위해 키 매핑을 시작하지 않습니다.");
                            if (_keymapOverlay != null)
                                _keymapOverlay.ShowToast("⚠ 가상 디스플레이 ID 미감지 — 키매핑 차단됨");
                            return;
                        }
                    }
                }

                AppendLog("[키 매핑] 멀티터치 제어 소켓 연결 중...");

                var res = await _controlClient.ConnectAsync(dev.Serial, _detectedScrcpyVersion, _activeDisplayId, _activeDisplayWidth, _activeDisplayHeight);
                AppendLog("[키 매핑] " + res.Item2);
                if (!res.Item1)
                    return;

                // Verify mirroring session is still the SAME live process after async ConnectAsync (prevent orphan server!)
                if (myMirrorGen != _mirrorSessionId || !ReferenceEquals(_scrcpyProcess, mirrorProc) || _scrcpyProcess == null || _scrcpyProcess.HasExited)
                {
                    AppendLog("[키 매핑] 미러링이 종료되어 연결된 제어 서버를 정리합니다.");
                    await _controlClient.DisconnectAsync();
                    return;
                }

                // Post-connect sanity verification for Virtual Display: confirm display still exists!
                if (_activeSessionUsesVd && !string.IsNullOrEmpty(_activeDisplayId))
                {
                    var postSnap = await _adb.GetDisplaySnapshotAsync(dev.Serial);
                    if (myMirrorGen != _mirrorSessionId || !ReferenceEquals(_scrcpyProcess, mirrorProc) || _scrcpyProcess == null || _scrcpyProcess.HasExited)
                    {
                        await _controlClient.DisconnectAsync();
                        return;
                    }
                    if (postSnap != null && postSnap.Count > 0 && !postSnap.ContainsKey(_activeDisplayId))
                    {
                        AppendLog("[키 매핑 차단] 가상 디스플레이(id=" + _activeDisplayId + ")가 종료되어 제어 연결을 해제합니다.");
                        await _controlClient.DisconnectAsync();
                        return;
                    }
                }

                bool kbAssistOnly = (GetControlMode() == "gamepad");
                if (kbAssistOnly && _activeProfile != null && _activeProfile.IsBuiltIn && _activeProfile.EnableJoystick)
                {
                    for (int i = 0; i < _keymapProfiles.Count; i++)
                    {
                        if (_keymapProfiles[i].Name.Contains("게임패드 보조"))
                        {
                            _cmbKeyProfiles.SelectedIndex = i;
                            _activeProfile = _keymapProfiles[i];
                            break;
                        }
                    }
                }
                _hookEngine.KeyboardOnlyAssist = kbAssistOnly;
                _hookEngine.SetProfile(_activeProfile);
                _hookEngine.SetTargetWindow(GetMirrorWindowHandle());
                int hookErr;
                if (!_hookEngine.Start(out hookErr))
                {
                    AppendLog(string.Format("[키 매핑 오류] 저수준 입력 훅 설치 실패 (Win32 Error={0}) — 관리자 권한 창이나 보안 프로그램 간섭을 확인하세요.", hookErr));
                    await _controlClient.DisconnectAsync();
                    return;
                }

                if (_keymapOverlay == null)
                {
                    _keymapOverlay = new KeymapOverlayWindow();
                    _keymapOverlay.ProfileEdited += () => RefreshKeyListBox();
                }
                _keymapOverlay.SetShowHints(_chkKmHints.IsChecked == true);
                _keymapOverlay.SetHintAppearance(_sldHintOpacity.Value, _sldHintScale.Value);
                _keymapOverlay.SetProfile(_activeProfile);
                _keymapOverlay.SetEditMode(false);
                if (!_overlayTimer.IsEnabled) _overlayTimer.Start();

                if (kbAssistOnly)
                    AppendLog(string.Format("[키 매핑] 게임패드 키보드 보조 매핑 활성화! (프로파일: {0} · WASD/마우스 제외)", _activeProfile.Name));
                else
                    AppendLog(string.Format("[키 매핑] 활성화 완료! (프로파일: {0} / 시점 토글: {1})",
                        _activeProfile.Name, KeyNameHelper.GetName(_activeProfile.CameraToggleVk)));
            }
            finally
            {
                _isConnectingKeymap = false;
                UpdateUiStates();
            }
        }

        private void HandleControlConnectionFaulted(int faultSessionId, string reason)
        {
            int curSid = _controlClient != null ? _controlClient.CurrentSessionId : 0;
            if (curSid != 0 && curSid != faultSessionId) return; // Stale fault from older session

            if (_hookEngine != null)
            {
                _hookEngine.ResetLocalStateOnFault();
                if (_hookEngine.IsActive) _hookEngine.Stop();
            }
            if (_cursorHider != null)
                _cursorHider.HideSafe();
            if (_keymapOverlay != null && !_keymapOverlay.IsEditMode && _scrcpyProcess != null && !_scrcpyProcess.HasExited)
                _keymapOverlay.ShowToast("⚠ 제어 연결 끊김 — [수동 재연결]을 눌러주세요");
            AppendLog("[제어 연결 단절] " + (string.IsNullOrEmpty(reason) ? "연결이 종료되었습니다." : reason));
            UpdateUiStates();
        }

        private void PauseKeymap()
        {
            if (_hookEngine == null || !_hookEngine.IsActive || _hookEngine.IsPaused) return;
            _hookEngine.SetPaused(true);
            if (_cursorHider != null)
                _cursorHider.HideSafe();
            if (_keymapOverlay != null)
                _keymapOverlay.ShowToast("⏸ 키 매핑 일시중지 (일반 클릭 가능)");
            AppendLog("[키 매핑] 일시중지되었습니다. (일반 마우스 클릭은 유지됩니다)");
            UpdateUiStates();
        }

        private void StopKeymap()
        {
            if (_hookEngine != null && _hookEngine.IsActive)
            {
                _hookEngine.Stop();
                AppendLog("[키 매핑] 중지되었습니다.");
            }
            if (_controlClient != null && _controlClient.IsConnected)
                _controlClient.Disconnect();
            if (_keymapOverlay != null && !_keymapOverlay.IsEditMode && _keymapOverlay.IsVisible)
                _keymapOverlay.Hide();
            if (_cursorHider != null)
                _cursorHider.HideSafe();
            UpdateUiStates();
        }

        private void BtnImportKmp_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "LDPlayer 키매핑 파일(.kmp) 선택",
                Filter = "LDPlayer Keymap (*.kmp)|*.kmp|All files (*.*)|*.*"
            };
            if (Directory.Exists(@"C:\LDPlayer"))
                dlg.InitialDirectory = @"C:\LDPlayer";

            if (dlg.ShowDialog() == true)
            {
                try
                {
                    var imported = KeymapProfile.ImportFromLdKmp(dlg.FileName);
                    imported.SaveCustom();
                    imported.SlotIndex = _keymapProfiles.Count + 1;
                    _keymapProfiles.Add(imported);
                    _cmbKeyProfiles.Items.Add(imported);
                    _cmbKeyProfiles.SelectedItem = imported;
                    AppendLog(string.Format("[키 매핑] LDPlayer 프리셋 불러오기 완료: {0} (키 {1}개)", imported.Name, imported.Keys.Count));
                }
                catch (Exception ex)
                {
                    MessageBox.Show("불러오기 실패: " + ex.Message, "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnSaveProfile_Click(object sender, RoutedEventArgs e)
        {
            if (_activeProfile == null) return;
            SyncProfileFromUi();
            if (_activeProfile.IsBuiltIn)
            {
                BtnSaveAsProfile_Click(sender, e);
                return;
            }
            _activeProfile.SaveCustom();
            AppendLog("[키 매핑] 프로파일 저장 완료: " + _activeProfile.Name);
        }

        private void BtnSaveAsProfile_Click(object sender, RoutedEventArgs e)
        {
            if (_activeProfile == null) return;
            SyncProfileFromUi();
            string defaultName = _activeProfile.Name.Replace("[기본] ", "") + " (커스텀)";
            string newName = PromptTextDialog("다른 이름으로 프로파일 저장", "새 프로파일 이름을 입력하세요 (예: 태도, 헤비보우건, 활):", defaultName);
            if (string.IsNullOrWhiteSpace(newName)) return;

            var copy = _activeProfile.Clone(newName.Trim());
            copy.SaveCustom();
            LoadKeymapProfiles(copy.Name);
            AppendLog("[키 매핑] 새 프로파일 저장 완료: " + copy.Name);
        }

        private void BtnRenameProfile_Click(object sender, RoutedEventArgs e)
        {
            if (_activeProfile == null || _activeProfile.IsBuiltIn) return;
            string newName = PromptTextDialog("프로파일 이름 변경", "변경할 프로파일 이름을 입력하세요:", _activeProfile.Name);
            if (string.IsNullOrWhiteSpace(newName) || newName.Trim() == _activeProfile.Name) return;

            SyncProfileFromUi();
            _activeProfile.Name = newName.Trim();
            _activeProfile.SaveCustom();
            LoadKeymapProfiles(_activeProfile.Name);
            AppendLog("[키 매핑] 프로파일 이름 변경 완료: " + newName.Trim());
        }

        private void BtnDeleteProfile_Click(object sender, RoutedEventArgs e)
        {
            if (_activeProfile == null || _activeProfile.IsBuiltIn) return;
            var res = MessageBox.Show(this, "'" + _activeProfile.Name + "' 프로파일을 삭제할까요?", "프로파일 삭제", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (res != MessageBoxResult.Yes) return;

            string deletedName = _activeProfile.Name;
            _activeProfile.DeleteCustomFile();
            LoadKeymapProfiles();
            AppendLog("[키 매핑] 프로파일 삭제 완료: " + deletedName);
        }

        private void BtnExportCode_Click(object sender, RoutedEventArgs e)
        {
            if (_activeProfile == null) return;
            try
            {
                SyncProfileFromUi();
                string code = _activeProfile.ExportToShareCode();
                Clipboard.SetText(code);
                AppendLog(string.Format("[키 매핑] 프리셋 공유 코드 복사 완료: {0} ({1}자)", _activeProfile.Name, code.Length));
                MessageBox.Show(this,
                    "현재 프로파일의 공유 코드가 클립보드에 복사되었습니다!\n\n커뮤니티나 메신저에 그대로 붙여넣어 공유할 수 있습니다.",
                    "프리셋 코드 복사 완료", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "코드 복사 실패: " + ex.Message, "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnImportCode_Click(object sender, RoutedEventArgs e)
        {
            string prefill = "";
            try
            {
                if (Clipboard.ContainsText())
                {
                    string clip = Clipboard.GetText().Trim();
                    if (clip.StartsWith("SLKM2:", StringComparison.OrdinalIgnoreCase) ||
                        clip.StartsWith("SLKM1:", StringComparison.OrdinalIgnoreCase))
                        prefill = clip;
                }
            }
            catch { }

            string input = PromptTextDialog("프리셋 코드 불러오기", "공유받은 프리셋 코드(SLKM2:... 또는 SLKM1:...)를 붙여넣으세요:", prefill);
            if (string.IsNullOrWhiteSpace(input)) return;

            try
            {
                var imported = KeymapProfile.ImportFromShareCode(input);
                imported.SaveCustom();
                LoadKeymapProfiles(imported.Name);
                AppendLog(string.Format("[키 매핑] 프리셋 코드 불러오기 완료: {0} (키 {1}개)", imported.Name, imported.Keys.Count));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "프리셋 코드 불러오기 실패:\n" + ex.Message, "오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private string PromptTextDialog(string title, string message, string defaultValue)
        {
            var win = new Window
            {
                Title = title,
                Width = 390,
                Height = 165,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize,
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F8FAFC")),
                FontFamily = FontFamily
            };

            var stack = new StackPanel { Margin = new Thickness(16) };
            stack.Children.Add(new TextBlock { Text = message, FontSize = 12, Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1E293B")), Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap });
            var tb = new TextBox { Text = defaultValue ?? "", Height = 30, Padding = new Thickness(6, 4, 6, 4), FontSize = 12.5, Margin = new Thickness(0, 0, 0, 12) };
            stack.Children.Add(tb);

            var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var btnOk = new Button { Content = "확인", Width = 76, Height = 28, IsDefault = true, Margin = new Thickness(0, 0, 6, 0), Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2563EB")), Foreground = Brushes.White, BorderThickness = new Thickness(0), Cursor = Cursors.Hand };
            var btnCancel = new Button { Content = "취소", Width = 76, Height = 28, IsCancel = true, Cursor = Cursors.Hand };
            btnOk.Click += (s, ev) => { win.DialogResult = true; win.Close(); };
            btnPanel.Children.Add(btnOk);
            btnPanel.Children.Add(btnCancel);
            stack.Children.Add(btnPanel);

            win.Content = stack;
            win.Loaded += (s, ev) => { tb.Focus(); tb.SelectAll(); };
            return win.ShowDialog() == true ? tb.Text : null;
        }

        private void BtnKmEditOverlay_Click(object sender, RoutedEventArgs e)
        {
            if (_scrcpyProcess == null || _scrcpyProcess.HasExited || _activeProfile == null)
            {
                MessageBox.Show("미러링이 실행 중일 때만 화면 위에서 키를 배치할 수 있습니다.", "안내", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (_keymapOverlay == null)
            {
                _keymapOverlay = new KeymapOverlayWindow();
                _keymapOverlay.ProfileEdited += () => RefreshKeyListBox();
            }
            _keymapOverlay.SetShowHints(_chkKmHints.IsChecked == true);
            _keymapOverlay.SetHintAppearance(_sldHintOpacity.Value, _sldHintScale.Value);
            _keymapOverlay.SetProfile(_activeProfile);
            _keymapOverlay.SetEditMode(!_keymapOverlay.IsEditMode);
            if (!_overlayTimer.IsEnabled) _overlayTimer.Start();
            SyncFpsOverlay();
        }

        private void BtnKmAddKey_Click(object sender, RoutedEventArgs e)
        {
            if (_activeProfile == null) return;
            if (_pendingNewKeyVk <= 0)
            {
                MessageBox.Show("왼쪽 입력 칸을 클릭한 뒤 매핑할 키보드 키(또는 조합키/마우스 4·5)를 눌러주세요.", "안내", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            // Replace existing key bind if same (Modifiers + VkCode) already exists so duplicates never shadow each other
            KeyBindItem existingKey = null;
            for (int i = 0; i < _activeProfile.Keys.Count; i++)
            {
                var k = _activeProfile.Keys[i];
                if (k.Modifiers == _pendingNewKeyMods && k.VkCode == _pendingNewKeyVk)
                {
                    existingKey = k;
                    break;
                }
            }
            if (existingKey != null)
            {
                existingKey.Label = (_txtKmNewLabel.Text ?? "").Trim();
                existingKey.IsWheelDrag = _chkKmNewWheel.IsChecked == true;
            }
            else
            {
                var item = new KeyBindItem
                {
                    VkCode = _pendingNewKeyVk,
                    Modifiers = _pendingNewKeyMods,
                    Label = (_txtKmNewLabel.Text ?? "").Trim(),
                    X = 5000,
                    Y = 5000,
                    IsWheelDrag = _chkKmNewWheel.IsChecked == true,
                    WheelRadius = 1500
                };
                _activeProfile.Keys.Add(item);
            }
            RefreshKeyListBox();
            if (_keymapOverlay != null) _keymapOverlay.Redraw();
            _pendingNewKeyVk = 0;
            _pendingNewKeyMods = 0;
            _txtKmNewKey.Text = Loc.T("hint_new_key");
            _txtKmNewKey.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#64748B"));
            _txtKmNewLabel.Text = "";
            _chkKmNewWheel.IsChecked = false;
        }

        private void BtnKmDelKey_Click(object sender, RoutedEventArgs e)
        {
            if (_activeProfile == null) return;
            var sel = _lstKmKeys.SelectedItem as KeyBindItem;
            if (sel == null) return;
            _activeProfile.Keys.Remove(sel);
            RefreshKeyListBox();
            if (_keymapOverlay != null) _keymapOverlay.Redraw();
        }

        private void ToggleChatBar()
        {
            if (_scrcpyProcess == null || _scrcpyProcess.HasExited) return;
            IntPtr hwnd = GetMirrorWindowHandle();

            if (_chatWindow == null)
            {
                _chatWindow = new ChatInputWindow();
                _chatWindow.TextSubmitted += (text) =>
                {
                    _lastChatBarClosedUtc = DateTime.UtcNow;
                    SendChatTextToGameAsync(text);
                };
                _chatWindow.Cancelled += () =>
                {
                    _lastChatBarClosedUtc = DateTime.UtcNow;
                    if (_scrcpyProcess != null && !_scrcpyProcess.HasExited)
                    {
                        IntPtr mh = GetMirrorWindowHandle();
                        if (mh != IntPtr.Zero) try { SetForegroundWindow(mh); } catch { }
                    }
                };
            }

            if (_chatWindow.IsVisible)
            {
                _lastChatBarClosedUtc = DateTime.UtcNow;
                _chatWindow.Hide();
                if (hwnd != IntPtr.Zero) SetForegroundWindow(hwnd);
                return;
            }

            if (_hookEngine != null && _hookEngine.IsActive)
                _hookEngine.ReleaseForOverlay();

            _chatWindow.OpenForTarget(hwnd);
        }

        private void PastePcClipboardToGame()
        {
            try
            {
                if (_controlClient == null || !_controlClient.IsConnected) return;
                if (!Clipboard.ContainsText()) return;
                string clip = Clipboard.GetText();
                if (string.IsNullOrEmpty(clip)) return;
                if (_controlClient.SetClipboardAndPaste(clip))
                    AppendLog("[클립보드] Ctrl+V 붙여넣기 완료");
            }
            catch { }
        }

        private async void ProbeAndroidImeAndAutoOpenChatAsync()
        {
            if (_chkKmAutoChat != null && _chkKmAutoChat.IsChecked != true) return;
            if ((DateTime.UtcNow - _lastChatBarClosedUtc).TotalMilliseconds < 950) return;
            if (_scrcpyProcess == null || _scrcpyProcess.HasExited || !_adb.IsValid) return;
            if (_hookEngine == null || !_hookEngine.IsActive || _hookEngine.KeyboardOnlyAssist || _hookEngine.IsCameraLocked) return;
            if (_chatWindow != null && _chatWindow.IsVisible) return;
            var dev = _cmbDevices != null ? _cmbDevices.SelectedItem as DeviceInfo : null;
            if (dev == null || dev.State != "device") return;

            int seq = ++_imeProbeSeq;
            try
            {
                // Allow ~220ms after UI tap UP for the game to focus its EditText and open Android's InputMethod
                await Task.Delay(220);
                if (seq != _imeProbeSeq) return;
                if ((DateTime.UtcNow - _lastChatBarClosedUtc).TotalMilliseconds < 950) return;
                if (_scrcpyProcess == null || _scrcpyProcess.HasExited) return;
                if (_hookEngine == null || !_hookEngine.IsActive || _hookEngine.IsCameraLocked) return;
                if (_chatWindow != null && _chatWindow.IsVisible) return;

                IntPtr targetHwnd = GetMirrorWindowHandle();
                if (targetHwnd == IntPtr.Zero || GetForegroundWindow() != targetHwnd) return;

                var res = await _adb.RunAsync(_adb.AdbPath,
                    string.Format("-s \"{0}\" shell \"dumpsys input_method | grep -iE 'mShowRequested=|mInputShown=|isInputShown=|mImeWindowVis='\"", dev.Serial), 1200);
                if (seq != _imeProbeSeq) return;
                if (_chatWindow != null && _chatWindow.IsVisible) return;
                if (_hookEngine == null || !_hookEngine.IsActive || _hookEngine.IsCameraLocked) return;
                if (GetForegroundWindow() != targetHwnd) return;

                string txt = res.StdOut ?? "";
                // If user just clicked outside an EditText, Android immediately sets mShowRequested=false even while keyboard animates closed!
                if (Regex.IsMatch(txt, @"mShowRequested\s*=\s*false", RegexOptions.IgnoreCase))
                    return;

                bool imeVisible = Regex.IsMatch(txt, @"(?:mInputShown|isInputShown)\s*=\s*true", RegexOptions.IgnoreCase) ||
                                  Regex.IsMatch(txt, @"mImeWindowVis\s*=\s*(?:0x[0-9a-f]*[2367abef]|[2367])\b", RegexOptions.IgnoreCase);
                if (imeVisible)
                {
                    ToggleChatBar();
                }
            }
            catch { }
        }

        private class PcClipboardSnapshot
        {
            public bool Captured;
            public bool WasEmpty;
            public string Text;
            public System.Windows.Media.Imaging.BitmapSource Image;
            public string[] FileDrops;
        }

        private PcClipboardSnapshot CapturePcClipboardSnapshot()
        {
            try
            {
                var snap = new PcClipboardSnapshot();
                if (Clipboard.ContainsFileDropList())
                {
                    var list = Clipboard.GetFileDropList();
                    if (list != null && list.Count > 0)
                    {
                        var arr = new string[list.Count];
                        list.CopyTo(arr, 0);
                        snap.FileDrops = arr;
                        snap.Captured = true;
                        return snap;
                    }
                }
                if (Clipboard.ContainsImage())
                {
                    var img = Clipboard.GetImage();
                    if (img != null)
                    {
                        var wb = new System.Windows.Media.Imaging.WriteableBitmap(img);
                        if (wb.CanFreeze) wb.Freeze();
                        snap.Image = wb;
                        snap.Captured = true;
                        return snap;
                    }
                }
                if (Clipboard.ContainsText())
                {
                    snap.Text = Clipboard.GetText();
                    snap.Captured = true;
                    return snap;
                }
                var dataObj = Clipboard.GetDataObject();
                if (dataObj == null)
                {
                    snap.WasEmpty = true;
                    snap.Captured = true;
                    return snap;
                }
                string[] formats = dataObj.GetFormats(false);
                if (formats == null || formats.Length == 0)
                {
                    snap.WasEmpty = true;
                    snap.Captured = true;
                    return snap;
                }
                return null;
            }
            catch
            {
                return null;
            }
        }

        private async Task<bool> TryRestorePcClipboardSnapshotAsync(PcClipboardSnapshot snap)
        {
            if (snap == null || !snap.Captured) return false;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                bool failed = false;
                try
                {
                    if (snap.FileDrops != null && snap.FileDrops.Length > 0)
                    {
                        var col = new System.Collections.Specialized.StringCollection();
                        col.AddRange(snap.FileDrops);
                        Clipboard.SetFileDropList(col);
                    }
                    else if (snap.Image != null)
                    {
                        Clipboard.SetImage(snap.Image);
                    }
                    else if (snap.Text != null)
                    {
                        Clipboard.SetText(snap.Text);
                    }
                    else if (snap.WasEmpty)
                    {
                        Clipboard.Clear();
                    }
                    return true;
                }
                catch
                {
                    failed = true;
                }
                if (failed && attempt < 2)
                    await Task.Delay(40);
            }
            return false;
        }

        private async Task RestorePcClipboardAfterChatAsync(PcClipboardSnapshot snap, string sentText, int seq, bool usedPcClipboardDirect)
        {
            if (snap == null || !snap.Captured || string.IsNullOrEmpty(sentText)) return;
            if (snap.Text == sentText) return;

            if (usedPcClipboardDirect)
            {
                await Task.Delay(260);
                if (seq != _chatClipRestoreSeq || _isClosing) return;
                try
                {
                    if (Clipboard.ContainsText() && Clipboard.GetText() == sentText)
                        await TryRestorePcClipboardSnapshotAsync(snap);
                }
                catch { }

                await Task.Delay(260);
                if (seq != _chatClipRestoreSeq || _isClosing) return;
                try
                {
                    if (Clipboard.ContainsText() && Clipboard.GetText() == sentText)
                        await TryRestorePcClipboardSnapshotAsync(snap);
                }
                catch { }
                return;
            }

            for (int i = 0; i < 16; i++)
            {
                await Task.Delay(60);
                if (seq != _chatClipRestoreSeq || _isClosing) return;
                bool matched = false;
                try
                {
                    matched = Clipboard.ContainsText() && Clipboard.GetText() == sentText;
                }
                catch { }
                if (matched)
                {
                    await Task.Delay(35);
                    if (seq != _chatClipRestoreSeq || _isClosing) return;
                    bool stillMatched = false;
                    try
                    {
                        stillMatched = Clipboard.ContainsText() && Clipboard.GetText() == sentText;
                    }
                    catch { }
                    if (stillMatched)
                        await TryRestorePcClipboardSnapshotAsync(snap);
                    return;
                }
            }
        }

        private async void SendChatTextToGameAsync(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            try
            {
                IntPtr hwnd = GetMirrorWindowHandle();

                // In Pure Gamepad mode (--keyboard=disabled), lazily connect Zero-Encoder control socket on first F2 chat submit!
                if (_controlClient != null && !_controlClient.IsConnected && GetControlMode() == "gamepad" && _adb.IsValid)
                {
                    for (int w = 0; w < 30 && _isConnectingKeymap && !_controlClient.IsConnected; w++)
                        await Task.Delay(100);
                    if (!_controlClient.IsConnected && !_isConnectingKeymap)
                    {
                        var dev = _cmbDevices != null ? _cmbDevices.SelectedItem as DeviceInfo : null;
                        if (dev != null && dev.State == "device")
                        {
                            _isConnectingKeymap = true;
                            try
                            {
                                var connRes = await _controlClient.ConnectAsync(dev.Serial, _detectedScrcpyVersion, _activeDisplayId, _activeDisplayWidth, _activeDisplayHeight);
                                if (!connRes.Item1)
                                    AppendLog("[채팅·검색 오류] 제어 소켓 연결 실패: " + connRes.Item2);
                            }
                            finally
                            {
                                _isConnectingKeymap = false;
                                UpdateUiStates();
                            }
                        }
                    }
                }

                // Primary path (Keymap & Gamepad modes — ScrcpyControlClient keeps clipboard_autosync=false):
                // Restore game window focus first, inject & paste through our single control socket,
                // and when scrcpy clipboard autosync is ON, back up & restore the PC clipboard so F2 chat doesn't overwrite it!
                if (_controlClient != null && _controlClient.IsConnected)
                {
                    if (hwnd != IntPtr.Zero)
                    {
                        SetForegroundWindow(hwnd);
                        await Task.Delay(45);
                    }
                    bool syncEnabled = (_chkClipboardSync == null || _chkClipboardSync.IsChecked == true);
                    PcClipboardSnapshot clipSnap = syncEnabled ? CapturePcClipboardSnapshot() : null;
                    if (_controlClient.SetClipboardAndPaste(text))
                    {
                        AppendLog("[채팅·검색] 전송 완료: " + text);
                        if (syncEnabled && clipSnap != null)
                        {
                            var _ = RestorePcClipboardAfterChatAsync(clipSnap, text, ++_chatClipRestoreSeq, false);
                        }
                        return;
                    }
                }

                if (GetControlMode() != "normal")
                {
                    AppendLog("[채팅·검색 오류] 제어 소켓이 연결되지 않아 전송할 수 없습니다. [수동 재연결] 후 다시 시도해 주세요.");
                    return;
                }

                // Fallback for Normal mode (when auxiliary control client is not connected):
                // Back up PC clipboard, set chat text and send Ctrl+V to focused scrcpy window, then restore PC clipboard!
                PcClipboardSnapshot fallbackSnap = CapturePcClipboardSnapshot();
                try { Clipboard.SetText(text); } catch { }
                if (hwnd != IntPtr.Zero)
                {
                    SetForegroundWindow(hwnd);
                    await Task.Delay(65);
                    keybd_event(0x11, 0, 0, UIntPtr.Zero);               // Ctrl down
                    keybd_event(0x56, 0, 0, UIntPtr.Zero);               // V down
                    keybd_event(0x56, 0, KEYEVENTF_KEYUP, UIntPtr.Zero); // V up
                    keybd_event(0x11, 0, KEYEVENTF_KEYUP, UIntPtr.Zero); // Ctrl up
                }
                if (fallbackSnap != null)
                {
                    var _ = RestorePcClipboardAfterChatAsync(fallbackSnap, text, ++_chatClipRestoreSeq, true);
                }
                AppendLog("[채팅·검색] 붙여넣기 전송 완료: " + text);
            }
            catch (Exception ex)
            {
                AppendLog("[채팅·검색 오류] " + ex.Message);
            }
        }

    }
}
