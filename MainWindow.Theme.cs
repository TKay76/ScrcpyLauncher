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
        private void SetComboItemContentByTag(ComboBox cmb, string tag, string content)
        {
            if (cmb == null) return;
            bool wasSelected = false;
            int selIdx = cmb.SelectedIndex;
            for (int i = 0; i < cmb.Items.Count; i++)
            {
                var item = cmb.Items[i] as ComboBoxItem;
                if (item != null && item.Tag != null && string.Equals(item.Tag.ToString(), tag, StringComparison.OrdinalIgnoreCase))
                {
                    item.Content = content;
                    if (i == selIdx) wasSelected = true;
                }
            }
            if (wasSelected && cmb.IsEditable)
                cmb.Text = content;
        }

        private void SetTextByName(FrameworkElement root, string name, string text)
        {
            var tb = root.FindName(name) as TextBlock;
            if (tb != null) tb.Text = text;
        }

        private void ApplyLanguage()
        {
            var root = Content as FrameworkElement;
            if (root == null) return;

            Title = Loc.T("win_title");
            _btnDownloadScrcpy.Content = Loc.T("btn_download_scrcpy");
            _btnSetupGuide.Content = Loc.T("btn_setup_guide");
            _btnShortcuts.Content = Loc.T("btn_shortcuts");
            _btnSelectFolder.Content = Loc.T("btn_folder");
            if (_updateInfo != null && _updateInfo.HasUpdate)
                _btnUpdate.Content = Loc.F("btn_update", _updateInfo.LatestTag);

            if (_adb != null)
            {
                if (_adb.IsValid)
                    _txtScrcpyStatus.Text = string.IsNullOrEmpty(_detectedScrcpyVersion) ? Loc.T("scrcpy_ready") : Loc.F("scrcpy_ready_ver", _detectedScrcpyVersion);
                else
                    _txtScrcpyStatus.Text = Loc.T("scrcpy_missing");
            }

            SetTextByName(root, "txtModeKmTitle", Loc.T("mode_km_title"));
            SetTextByName(root, "txtModeKmSub", Loc.T("mode_km_sub"));
            SetTextByName(root, "txtModeGpTitle", Loc.T("mode_gp_title"));
            SetTextByName(root, "txtModeGpSub", Loc.T("mode_gp_sub"));
            SetTextByName(root, "txtModeNmTitle", Loc.T("mode_nm_title"));
            SetTextByName(root, "txtModeNmSub", Loc.T("mode_nm_sub"));

            SetTextByName(root, "txtNavHome", Loc.T("tab_conn"));
            SetTextByName(root, "txtNavKeymap", Loc.T("tab_keymap"));
            SetTextByName(root, "txtNavQuest", Loc.T("tab_quest"));
            SetTextByName(root, "txtNavCodex", Loc.T("tab_codex"));
            SetTextByName(root, "txtNavAdvanced", Loc.T("tab_advanced"));

            SetTextByName(root, "lblPresetsTitle", Loc.T("lbl_presets_title"));
            if (_btnPreset1080 != null) _btnPreset1080.Content = Loc.T("preset_1080");
            if (_btnPresetCool != null) _btnPresetCool.Content = Loc.T("preset_cool");
            if (_btnPreset1440 != null) _btnPreset1440.Content = Loc.T("preset_1440");
            if (_btnPresetMonitor != null) _btnPresetMonitor.Content = Loc.T("preset_monitor");
            if (_btnPresetNative != null) _btnPresetNative.Content = Loc.T("preset_native");
            if (_btnPresetWifi != null) _btnPresetWifi.Content = Loc.T("preset_wifi");
            if (_chkAutoMuteBg != null) _chkAutoMuteBg.Content = Loc.T("chk_auto_mute_bg");
            if (_chkClipboardSync != null) _chkClipboardSync.Content = Loc.T("chk_clipboard_sync");
            if (_chkQuestNestFirst != null) _chkQuestNestFirst.Content = Loc.T("chk_quest_nest_first");
            SetTextByName(root, "lblHomeQuestTitle", Loc.T("lbl_home_quest"));
            if (_btnGoQuestTab != null) _btnGoQuestTab.Content = Loc.T("btn_go_quest");
            SetTextByName(root, "lblQuickOpts", Loc.T("lbl_quick_opts"));
            if (_btnBottomOpenFolder != null) _btnBottomOpenFolder.Content = Loc.T("btn_bottom_folder");
            if (_btnToggleLog != null && _bdLogDrawer != null)
                _btnToggleLog.Content = _bdLogDrawer.Visibility == Visibility.Visible ? Loc.T("btn_toggle_log_close") : Loc.T("btn_toggle_log_open");

            SetTextByName(root, "lblQuestSec1", Loc.T("q_sec1"));
            SetTextByName(root, "lblQuestSec2", Loc.T("q_sec2"));
            if (_btnQuestBatchScan != null) _btnQuestBatchScan.Content = Loc.T("q_btn_batch");
            if (_btnQuestScanOne != null) _btnQuestScanOne.Content = Loc.T("q_btn_one");
            if (_btnQuestUndo != null) _btnQuestUndo.Content = Loc.T("q_btn_undo");
            if (_btnQuestResetDaily != null) _btnQuestResetDaily.Content = Loc.T("q_btn_reset");
            if (_btnQuestClear != null) _btnQuestClear.Content = Loc.T("q_btn_clear");

            SetTextByName(root, "lblCodexTitle", Loc.T("codex_title"));
            SetTextByName(root, "txtCodexSearchHint", Loc.T("codex_search_hint"));
            if (_cmbCodexRegion != null && _cmbCodexRegion.Items.Count > 0)
            {
                var c0 = _cmbCodexRegion.Items[0] as ComboBoxItem;
                if (c0 != null) c0.Content = Loc.T("codex_all_regions");
            }
            if (_cmbCodexElement != null)
            {
                SetComboItemContentByTag(_cmbCodexElement, "", Loc.T("codex_elem_all"));
                SetComboItemContentByTag(_cmbCodexElement, "불", Loc.T("codex_elem_fire"));
                SetComboItemContentByTag(_cmbCodexElement, "물", Loc.T("codex_elem_water"));
                SetComboItemContentByTag(_cmbCodexElement, "번개", Loc.T("codex_elem_thunder"));
                SetComboItemContentByTag(_cmbCodexElement, "얼음", Loc.T("codex_elem_ice"));
                SetComboItemContentByTag(_cmbCodexElement, "용", Loc.T("codex_elem_dragon"));
            }
            if (_cmbCodexSpecies != null && _cmbCodexSpecies.Items.Count > 0)
            {
                var s0 = _cmbCodexSpecies.Items[0] as ComboBoxItem;
                if (s0 != null) s0.Content = Loc.T("codex_all_species");
                var sLast = _cmbCodexSpecies.Items[_cmbCodexSpecies.Items.Count - 1] as ComboBoxItem;
                if (sLast != null) sLast.Content = Loc.T("codex_radiant_only");
            }

            SetTextByName(root, "lblExtraArgs", Loc.T("lbl_extra_args"));
            SetTextByName(root, "txtExtraArgsHint", Loc.T("hint_extra_args"));
            SetTextByName(root, "lblAdvSec3", Loc.T("lbl_adv_sec3"));
            UpdateDailyQuestCounterUi();
            if (_txtQuestCount != null) _txtQuestCount.Text = Loc.F("q_count_fmt", _scannedQuests.Count);

            SetTextByName(root, "txtSec1Title", Loc.T("sec1_title"));
            _btnRefreshDevices.Content = Loc.T("btn_refresh");
            _btnUsbToWifi.Content = Loc.T("btn_usb_wifi");
            _btnDisconnectWifi.Content = Loc.T("btn_wifi_disc");
            _btnRestartAdb.Content = Loc.T("btn_adb_restart");
            var expW = root.FindName("expWireless") as Expander;
            if (expW != null) expW.Header = Loc.T("exp_wireless");
            SetTextByName(root, "lblPairAddr", Loc.T("lbl_pair_addr"));
            SetTextByName(root, "lblPairCode", Loc.T("lbl_pair_code"));
            _btnPair.Content = Loc.T("btn_pair");
            SetTextByName(root, "lblWifiAddr", Loc.T("lbl_wifi_addr"));
            _btnWifiConnect.Content = Loc.T("btn_wifi_conn");

            SetTextByName(root, "txtSec2Title", Loc.T("sec2_title"));
            SetTextByName(root, "lblCodec", Loc.T("lbl_codec"));
            SetTextByName(root, "lblMaxSize", Loc.T("lbl_maxsize"));
            SetTextByName(root, "lblRenderer", Loc.T("lbl_renderer"));
            SetTextByName(root, "lblVideoEncoder", Loc.T("lbl_video_encoder"));
            if (_btnListEncoders != null) _btnListEncoders.Content = Loc.T("btn_list_encoders");
            SetTextByName(root, "lblVideoBuffer", Loc.T("lbl_video_buffer"));
            SetTextByName(root, "lblHwDec", Loc.T("lbl_hwdec"));
            SetTextByName(root, "lblVsync", Loc.T("lbl_vsync"));
            SetComboItemContentByTag(_cmbVideoEncoder, "", Loc.T("cmb_encoder_auto"));
            SetComboItemContentByTag(_cmbVideoBuffer, "0", Loc.T("cmb_vbuf_0"));
            SetComboItemContentByTag(_cmbHwDec, "auto", Loc.T("cmb_hwdec_auto"));
            SetComboItemContentByTag(_cmbHwDec, "d3d11va", Loc.T("cmb_hwdec_d3d11"));
            SetComboItemContentByTag(_cmbHwDec, "disabled", Loc.T("cmb_hwdec_sw"));
            SetComboItemContentByTag(_cmbVsync, "auto", Loc.T("cmb_vsync_auto"));
            SetComboItemContentByTag(_cmbVsync, "0", Loc.T("cmb_vsync_off"));
            SetComboItemContentByTag(_cmbVsync, "1", Loc.T("cmb_vsync_on"));
            SetComboItemContentByTag(_cmbRenderer, "direct3d11", Loc.T("cmb_renderer_d3d11"));
            _chkTurnScreenOff.Content = Loc.T("chk_screen_off");
            _chkStayAwake.Content = Loc.T("chk_stay_awake");
            _chkLowLatency.Content = Loc.T("chk_low_latency");
            if (_chkRawAudio != null) _chkRawAudio.Content = Loc.T("chk_raw_audio");
            _chkNoAudio.Content = Loc.T("chk_no_audio");
            _chkAudioSafe.Content = Loc.T("chk_audio_safe");
            _chkFullscreen.Content = Loc.T("chk_fullscreen");
            _chkAlwaysOnTop.Content = Loc.T("chk_always_on_top");
            _chkRememberWin.Content = Loc.T("chk_remember_win");
            _chkPrintFps.Content = Loc.T("chk_fps_overlay");
            SetTextByName(root, "lblRecFolder", Loc.T("lbl_rec_folder"));
            _btnBrowseRecord.Content = Loc.T("btn_browse");
            _btnOpenRecord.Content = Loc.T("btn_open_folder");

            SetTextByName(root, "txtSec3Title", Loc.T("sec3_title"));
            _chkVirtualDisplay.Content = Loc.T("chk_vd");
            _chkNoVdDecorations.Content = Loc.T("chk_no_decor");
            SetTextByName(root, "lblApp", Loc.T("lbl_app"));
            SetTextByName(root, "txtAppSearchHint", Loc.T("hint_app_search"));
            _btnRefreshApps.Content = Loc.T("btn_load_apps");

            _txtKmModeWarning.Text = Loc.T("km_warn");
            if (_chkGamepadKbAssist != null) _chkGamepadKbAssist.Content = Loc.T("chk_gamepad_kb_assist");
            SetTextByName(root, "txtKmSec1", Loc.T("km_sec1"));
            _btnReloadProfiles.Content = Loc.T("btn_refresh");
            _btnImportKmp.Content = Loc.T("btn_import_kmp");
            _btnSaveProfile.Content = Loc.T("btn_save");
            _btnSaveAsProfile.Content = Loc.T("btn_save_as");
            _btnRenameProfile.Content = Loc.T("btn_rename");
            _btnDeleteProfile.Content = Loc.T("btn_delete");
            _btnExportCode.Content = Loc.T("btn_copy_code");
            _btnImportCode.Content = Loc.T("btn_import_code");
            SetTextByName(root, "lblHotkeyHint", Loc.T("lbl_hotkey_hint"));

            SetTextByName(root, "txtKmSec2", Loc.T("km_sec2"));
            _chkKmJoy.Content = Loc.T("chk_km_joy");
            _chkKmCam.Content = Loc.T("chk_km_cam");
            _chkKmLeft.Content = Loc.T("chk_km_left");
            _chkKmRight.Content = Loc.T("chk_km_right");
            _chkKmRightWheel.Content = Loc.T("chk_km_right_wheel");
            _chkKmHints.Content = Loc.T("chk_km_hints");
            if (_chkKmAutoChat != null) _chkKmAutoChat.Content = Loc.T("chk_km_autochat");
            SetTextByName(root, "lblCamToggle", Loc.T("lbl_cam_toggle"));
            SetTextByName(root, "lblSensX", Loc.T("lbl_sens_x"));
            SetTextByName(root, "lblSensY", Loc.T("lbl_sens_y"));
            SetTextByName(root, "lblHintOp", Loc.T("lbl_hint_op"));
            SetTextByName(root, "lblHintSc", Loc.T("lbl_hint_sc"));
            _btnKmEditOverlay.Content = Loc.T("btn_edit_overlay");
            _btnKmStart.Content = (_hookEngine != null && _hookEngine.IsActive && _hookEngine.IsPaused)
                ? Loc.T("btn_km_resume")
                : Loc.T("btn_km_reconnect");
            _btnKmStop.Content = Loc.T("btn_km_pause");

            SetTextByName(root, "txtKmSec3", Loc.T("km_sec3"));
            if (_pendingNewKeyVk <= 0) _txtKmNewKey.Text = Loc.T("hint_new_key");
            _chkKmNewWheel.Content = Loc.T("chk_new_wheel");
            _btnKmAddKey.Content = Loc.T("btn_add_key");
            _btnKmDelKey.Content = Loc.T("btn_del_key");

            _txtGuideTitle.Text = Loc.T("guide_title");
            _txtGuideBody.Text = Loc.T("guide_body");
            foreach (var gb in _guideBindings)
                gb.Item1.ToolTip = Loc.T(gb.Item3);
            var bdQuestDaily = root.FindName("bdQuestDaily") as Border;
            if (bdQuestDaily != null) bdQuestDaily.ToolTip = Loc.T("q_daily_tip");

            // Localize dropdown items & empty-device / none-app placeholders
            SetComboItemContentByTag(_cmbCodec, "h264", Loc.T("cmb_h264"));
            SetComboItemContentByTag(_cmbCodec, "h265", Loc.T("cmb_h265"));
            SetComboItemContentByTag(_cmbMaxSize, "0", Loc.T("cmb_maxsize_0"));
            SetComboItemContentByTag(_cmbMaxFps, "0", Loc.T("cmb_maxfps_0"));
            SetComboItemContentByTag(_cmbRenderer, "auto", Loc.T("cmb_renderer_auto"));
            if (_devices.Count == 0 && _cmbDevices != null && _cmbDevices.Items.Count == 1 && _cmbDevices.Items[0] is string)
            {
                _cmbDevices.Items[0] = Loc.T("dev_none");
                _cmbDevices.SelectedIndex = 0;
            }
            if (_cmbApps != null)
            {
                for (int i = 0; i < _cmbApps.Items.Count; i++)
                {
                    var ai = _cmbApps.Items[i] as AppItem;
                    if (ai != null && string.IsNullOrEmpty(ai.PackageName))
                    {
                        bool sel = (_cmbApps.SelectedIndex == i);
                        _cmbApps.Items[i] = new AppItem { Name = Loc.T("app_none"), PackageName = "" };
                        if (sel) _cmbApps.SelectedIndex = i;
                        break;
                    }
                }
            }
            if (_scannedQuests.Count == 0 && _pnlQuestPlans != null)
                RefreshQuestPlannerUi();
            var curDev = _cmbDevices != null ? _cmbDevices.SelectedItem as DeviceInfo : null;
            if (curDev != null && curDev.State == "device")
            {
                var _ = RefreshConnectionSpeedAsync(curDev);
            }

            _btnStop.Content = Loc.T("btn_stop");
            if (_btnScreenOff != null) _btnScreenOff.Content = Loc.T("btn_screen_off");
            _btnScreenshot.Content = Loc.T("btn_screenshot");
            SetTextByName(root, "lblLog", Loc.T("lbl_log"));
            _btnCopyCmd.Content = Loc.T("btn_copy_cmd");
            _btnClearLog.Content = Loc.T("btn_clear_log");

            UpdateModeSummary();
            UpdateRecordButtonAppearance();
            RefreshKeyListBox();
            if (_btnThemeToggle != null)
                _btnThemeToggle.Content = Loc.T(_isDarkTheme ? "btn_theme_light" : "btn_theme_dark");
            if (_txtTeleTitle != null) _txtTeleTitle.Text = Loc.T("tele_title");
            if (_lblTeleSpec != null) _lblTeleSpec.Text = Loc.T("tele_lbl_spec");
            if (_lblTeleFps != null) _lblTeleFps.Text = Loc.T("tele_lbl_fps");
            if (_lblTeleSkip != null) _lblTeleSkip.Text = Loc.T("tele_lbl_skip");
            if (_lblTeleTemp != null) _lblTeleTemp.Text = Loc.T("tele_lbl_temp");
            UpdateHomeTelemetryUi();
            if (_keymapOverlay != null) _keymapOverlay.RefreshLanguage();
            if (_chatWindow != null) _chatWindow.RefreshLanguage();
        }

        private static void SetThemeBrush(ResourceDictionary res, string key, string hex)
        {
            if (res != null) res[key] = MakeFrozenBrush(hex);
        }

        public void ApplyTheme(bool isDark)
        {
            _isDarkTheme = isDark;
            var root = Content as FrameworkElement;
            if (root != null && root.Resources != null)
            {
                var r = root.Resources;
                if (isDark)
                {
                    SetThemeBrush(r, "BgCanvas", "#111512");
                    SetThemeBrush(r, "BgSidebar", "#161B18");
                    SetThemeBrush(r, "BgCard", "#1B221E");
                    SetThemeBrush(r, "BgCardAlt", "#212A25");
                    SetThemeBrush(r, "BgCardHover", "#232C27");
                    SetThemeBrush(r, "BgInput", "#141916");
                    SetThemeBrush(r, "BgInputReadonly", "#171C19");
                    SetThemeBrush(r, "BgSubtle", "#212823");
                    SetThemeBrush(r, "BgBtnHover", "#2A342E");
                    SetThemeBrush(r, "BgNavHover", "#232C27");
                    SetThemeBrush(r, "BdCard", "#2D3831");
                    SetThemeBrush(r, "BdInput", "#38453D");
                    SetThemeBrush(r, "BdInputHover", "#526459");
                    SetThemeBrush(r, "FgPrimary", "#F2EFE9");
                    SetThemeBrush(r, "FgBody", "#DDD8CE");
                    SetThemeBrush(r, "FgMuted", "#A39C8E");
                    SetThemeBrush(r, "FgHint", "#757063");
                    SetThemeBrush(r, "AccentGreenBg", "#2C5E3F");
                    SetThemeBrush(r, "AccentGreenHover", "#35714C");
                    SetThemeBrush(r, "AccentGreenPressed", "#224A31");
                    SetThemeBrush(r, "AccentGreenSoftBg", "#1D3527");
                    SetThemeBrush(r, "AccentGreenSoftBd", "#2F5841");
                    SetThemeBrush(r, "AccentGreenSoftFg", "#7DD3A0");
                    SetThemeBrush(r, "AccentGoldSoftBg", "#2E2513");
                    SetThemeBrush(r, "AccentGoldSoftBd", "#594521");
                    SetThemeBrush(r, "AccentGoldSoftFg", "#F0C66B");
                    SetThemeBrush(r, "AccentRedSoftBg", "#331B1B");
                    SetThemeBrush(r, "AccentRedSoftBd", "#612B2B");
                    SetThemeBrush(r, "AccentRedSoftFg", "#FCA5A5");
                    SetThemeBrush(r, "ScrollThumb", "#3D4B43");
                    SetThemeBrush(r, "ScrollThumbHover", "#54685D");
                    SetThemeBrush(r, "LogDrawerBg", "#0D110E");
                }
                else
                {
                    SetThemeBrush(r, "BgCanvas", "#F5F1E8");
                    SetThemeBrush(r, "BgSidebar", "#ECE5D5");
                    SetThemeBrush(r, "BgCard", "#FFFDF8");
                    SetThemeBrush(r, "BgCardAlt", "#FBF8F1");
                    SetThemeBrush(r, "BgCardHover", "#FBF8F1");
                    SetThemeBrush(r, "BgInput", "#FFFFFF");
                    SetThemeBrush(r, "BgInputReadonly", "#F5F1E8");
                    SetThemeBrush(r, "BgSubtle", "#EFE9DC");
                    SetThemeBrush(r, "BgBtnHover", "#F3ECE0");
                    SetThemeBrush(r, "BgNavHover", "#E3DAC8");
                    SetThemeBrush(r, "BdCard", "#DDD4C3");
                    SetThemeBrush(r, "BdInput", "#D4C9B4");
                    SetThemeBrush(r, "BdInputHover", "#B8AD96");
                    SetThemeBrush(r, "FgPrimary", "#1F2922");
                    SetThemeBrush(r, "FgBody", "#2C2822");
                    SetThemeBrush(r, "FgMuted", "#5C5548");
                    SetThemeBrush(r, "FgHint", "#8F8677");
                    SetThemeBrush(r, "AccentGreenBg", "#2C5E3F");
                    SetThemeBrush(r, "AccentGreenHover", "#234B32");
                    SetThemeBrush(r, "AccentGreenPressed", "#1A3A26");
                    SetThemeBrush(r, "AccentGreenSoftBg", "#E6EFE9");
                    SetThemeBrush(r, "AccentGreenSoftBd", "#B8D0C0");
                    SetThemeBrush(r, "AccentGreenSoftFg", "#1E462E");
                    SetThemeBrush(r, "AccentGoldSoftBg", "#FDF6E7");
                    SetThemeBrush(r, "AccentGoldSoftBd", "#E6C98B");
                    SetThemeBrush(r, "AccentGoldSoftFg", "#8C5E14");
                    SetThemeBrush(r, "AccentRedSoftBg", "#FEF2F2");
                    SetThemeBrush(r, "AccentRedSoftBd", "#FECACA");
                    SetThemeBrush(r, "AccentRedSoftFg", "#B91C1C");
                    SetThemeBrush(r, "ScrollThumb", "#C7BCA8");
                    SetThemeBrush(r, "ScrollThumbHover", "#A89C85");
                    SetThemeBrush(r, "LogDrawerBg", "#1B241E");
                }
            }

            Background = MakeFrozenBrush(isDark ? "#111512" : "#F5F1E8");
            if (_btnThemeToggle != null)
                _btnThemeToggle.Content = Loc.T(isDark ? "btn_theme_light" : "btn_theme_dark");
            if (_bdScrcpyStatus != null && _txtScrcpyStatus != null)
            {
                bool scOk = _adb != null && _adb.IsValid;
                _bdScrcpyStatus.Background = MakeFrozenBrush(isDark ? (scOk ? "#1D3527" : "#331B1B") : (scOk ? "#DCFCE7" : "#FEE2E2"));
                _txtScrcpyStatus.Foreground = MakeFrozenBrush(isDark ? (scOk ? "#7DD3A0" : "#FCA5A5") : (scOk ? "#166534" : "#991B1B"));
                if (!isDark && scOk) _bdScrcpyStatus.BorderBrush = MakeFrozenBrush("#C8DBC9");
                else if (isDark) _bdScrcpyStatus.BorderBrush = MakeFrozenBrush(scOk ? "#2F5841" : "#612B2B");
            }

            HighlightActiveVisualPreset();
            UpdateRecordButtonAppearance();
            RefreshMonsterCodexUi();
            RefreshQuestPlannerUi();
            UpdateHomeTelemetryUi();
        }

        private void UpdateHomeTelemetryUi()
        {
            if (_txtTeleSpec == null) return;
            try
            {
                bool useVd = _chkVirtualDisplay != null && _chkVirtualDisplay.IsChecked == true;
                string resTxt = useVd ? (_cmbVdSpec != null ? _cmbVdSpec.Text.Split('/')[0].Trim() : "1080p") : "Native";
                if (resTxt == "1920x1080") resTxt = "1080p";
                else if (resTxt == "1280x720") resTxt = "720p";
                else if (resTxt == "1600x900") resTxt = "900p";
                else if (resTxt == "2560x1440") resTxt = "1440p";

                string codec = _cmbCodec != null ? GetSelectedTag(_cmbCodec, "h264").ToUpperInvariant() : "H264";
                string br = _txtBitrate != null ? _txtBitrate.Text.Trim() : "20";
                string vbuf = _cmbVideoBuffer != null ? GetSelectedTag(_cmbVideoBuffer, "0") : "0";
                string bufTag = (vbuf != "0" && !string.IsNullOrEmpty(vbuf)) ? (" · B" + vbuf) : "";
                string rawTag = (_chkRawAudio != null && _chkRawAudio.IsChecked == true) ? " · RAW" : "";
                _txtTeleSpec.Text = string.Format("{0} · {1} {2}M{3}{4}", resTxt, codec, br, bufTag, rawTag);

                bool running = _scrcpyProcess != null && !_scrcpyProcess.HasExited;
                if (running)
                {
                    bool ovVisible = _keymapOverlay != null && _keymapOverlay.IsVisible;
                    _txtTeleStatus.Text = Loc.T(ovVisible ? "tele_running_ov" : "tele_running_df");
                    _bdTeleStatus.Background = MakeFrozenBrush(_isDarkTheme ? (ovVisible ? "#2E2513" : "#1D3527") : (ovVisible ? "#FDF6E7" : "#E6EFE9"));
                    _bdTeleStatus.BorderBrush = MakeFrozenBrush(_isDarkTheme ? (ovVisible ? "#594521" : "#2F5841") : (ovVisible ? "#E6C98B" : "#B8D0C0"));
                    _txtTeleStatus.Foreground = MakeFrozenBrush(_isDarkTheme ? (ovVisible ? "#F0C66B" : "#7DD3A0") : (ovVisible ? "#8C5E14" : "#1E462E"));
                    _txtTeleFps.Text = string.IsNullOrEmpty(_liveFpsText) ? "--" : (_liveFpsText + " fps");
                    _txtTeleSkip.Text = _sessionFramesSkipped + "회";
                }
                else
                {
                    _txtTeleStatus.Text = Loc.T("tele_idle");
                    _bdTeleStatus.Background = MakeFrozenBrush(_isDarkTheme ? "#212823" : "#EFE9DC");
                    _bdTeleStatus.BorderBrush = MakeFrozenBrush(_isDarkTheme ? "#38453D" : "#D4C9B4");
                    _txtTeleStatus.Foreground = MakeFrozenBrush(_isDarkTheme ? "#A39C8E" : "#5C5548");
                    if (_sessionFpsSamples <= 0)
                    {
                        _txtTeleFps.Text = "--";
                        _txtTeleSkip.Text = "0회";
                    }
                }

                _txtTeleTemp.Text = string.IsNullOrEmpty(_liveBattText) ? "--" : _liveBattText;
                _txtTeleTip.Text = string.IsNullOrEmpty(_lastTeleTip) ? Loc.T("tele_tip_idle") : _lastTeleTip;
            }
            catch { }
        }

        private void ApplyVisualPreset(string presetId)
        {
            bool prev = _isInitializing;
            _isInitializing = true;
            try
            {
                if (presetId == "1080p")
                {
                    SelectComboByTag(_cmbCodec, "h264", 0);
                    _txtBitrate.Text = "20";
                    _chkVirtualDisplay.IsChecked = true;
                    _cmbVdSpec.Text = "1920x1080/280";
                    _chkNoVdDecorations.IsChecked = true;
                    _chkLowLatency.IsChecked = false;
                    _chkAudioSafe.IsChecked = false;
                    if (_chkRawAudio != null) _chkRawAudio.IsChecked = true;
                }
                else if (presetId == "cool720")
                {
                    SelectComboByTag(_cmbCodec, "h264", 0);
                    _txtBitrate.Text = "10";
                    _chkVirtualDisplay.IsChecked = true;
                    _cmbVdSpec.Text = "1280x720/187";
                    _chkNoVdDecorations.IsChecked = true;
                    _chkLowLatency.IsChecked = false;
                    _chkAudioSafe.IsChecked = false;
                    if (_chkRawAudio != null) _chkRawAudio.IsChecked = true;
                }
                else if (presetId == "1440p")
                {
                    SelectComboByTag(_cmbCodec, "h265", 1);
                    _txtBitrate.Text = "20";
                    _chkVirtualDisplay.IsChecked = true;
                    _cmbVdSpec.Text = "2560x1440/373";
                    _chkNoVdDecorations.IsChecked = true;
                    _chkLowLatency.IsChecked = false;
                    _chkAudioSafe.IsChecked = false;
                    if (_chkRawAudio != null) _chkRawAudio.IsChecked = true;
                }
                else if (presetId == "monitor")
                {
                    var scr = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
                    int mw = scr.Width;
                    int mh = scr.Height;
                    // Cap ultra-high 4K+ height to 1440p preserving exact monitor aspect ratio so mobile GPU stays smooth
                    if (mh > 1440)
                    {
                        double scale = 1440.0 / mh;
                        mw = ((int)Math.Round(mw * scale) / 8) * 8;
                        mh = 1440;
                    }
                    int dpi = Math.Max(220, Math.Min(420, (int)Math.Round(mh * 280.0 / 1080.0)));
                    SelectComboByTag(_cmbCodec, mw >= 2560 ? "h265" : "h264", mw >= 2560 ? 1 : 0);
                    _txtBitrate.Text = "20";
                    _chkVirtualDisplay.IsChecked = true;
                    _cmbVdSpec.Text = string.Format("{0}x{1}/{2}", mw, mh, dpi);
                    _chkNoVdDecorations.IsChecked = true;
                    _chkLowLatency.IsChecked = false;
                    _chkAudioSafe.IsChecked = false;
                    if (_chkRawAudio != null) _chkRawAudio.IsChecked = true;
                }
                else if (presetId == "native")
                {
                    SelectComboByTag(_cmbCodec, "h264", 0);
                    _txtBitrate.Text = "20";
                    _chkVirtualDisplay.IsChecked = false;
                    _chkLowLatency.IsChecked = false;
                    _chkAudioSafe.IsChecked = false;
                    if (_chkRawAudio != null) _chkRawAudio.IsChecked = true;
                }
                else if (presetId == "wifi")
                {
                    SelectComboByTag(_cmbCodec, "h265", 1);
                    _txtBitrate.Text = "12";
                    _chkLowLatency.IsChecked = false;
                    _chkAudioSafe.IsChecked = true;
                    if (_chkRawAudio != null) _chkRawAudio.IsChecked = false;
                }
                if (_settings != null) _settings.SelectedVisualPreset = presetId;
            }
            finally
            {
                _isInitializing = prev;
            }
            HighlightActiveVisualPreset();
            UpdateUiStates();
            UpdateCommandPreview();
            SaveSettingsFromUi();
            UpdateHomeTelemetryUi();
            AppendLog("[프리셋] 화면 프리셋 적용됨: " + presetId);
        }

        private void HighlightActiveVisualPreset()
        {
            if (_btnPreset1080 == null) return;
            string cur = _settings != null ? (_settings.SelectedVisualPreset ?? "1080p") : "1080p";
            var map = new Tuple<string, Button>[]
            {
                Tuple.Create("1080p", _btnPreset1080),
                Tuple.Create("cool720", _btnPresetCool),
                Tuple.Create("1440p", _btnPreset1440),
                Tuple.Create("monitor", _btnPresetMonitor),
                Tuple.Create("native", _btnPresetNative),
                Tuple.Create("wifi", _btnPresetWifi)
            };

            foreach (var pair in map)
            {
                if (pair.Item2 == null) continue;
                bool active = pair.Item1 == cur;
                pair.Item2.Background = active ? BrPresetActiveBg : (_isDarkTheme ? BrDarkPresetIdleBg : BrPresetIdleBg);
                pair.Item2.Foreground = active ? BrPresetActiveFg : (_isDarkTheme ? BrDarkPresetIdleFg : BrPresetIdleFg);
                pair.Item2.BorderBrush = active ? BrPresetActiveBd : (_isDarkTheme ? BrDarkPresetIdleBd : BrPresetIdleBd);
            }
        }

    }
}
