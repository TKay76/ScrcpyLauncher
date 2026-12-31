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
        private readonly object _questDiskLock = new object();

        private async Task ScanCurrentQuestAsync(bool forceAdd)
        {
            if (_isQuestScanningNow) return;
            if (_scrcpyProcess == null || _scrcpyProcess.HasExited)
            {
                AppendLog("[퀘스트] 미러링이 실행 중일 때만 스캔할 수 있습니다.");
                return;
            }

            _isQuestScanningNow = true;
            try
            {
                IntPtr hwnd = GetMirrorWindowHandle();
                int vidW = _activeDisplayWidth > 0 ? _activeDisplayWidth : (_controlClient != null ? _controlClient.ScreenWidth : 0);
                int vidH = _activeDisplayHeight > 0 ? _activeDisplayHeight : (_controlClient != null ? _controlClient.ScreenHeight : 0);

                var res = await QuestOcrService.ScanQuestDetailFromWindowAsync(hwnd, vidW, vidH);
                if (res.Item1 == null)
                {
                    AppendLog("[퀘스트] " + res.Item2);
                    return;
                }

                QuestEntry entry = res.Item1;
                // Always learn unknown quest titles FIRST even if already 10/10 or duplicate (offload disk flush off UI thread)!
                await Task.Run(() =>
                {
                    lock (_questDiskLock)
                    {
                        QuestOcrService.LearnQuestTitle(entry);
                        QuestOcrService.AppendToQuestLog(entry);
                    }
                });

                string skipToast = null;
                if (_lastQuestScannedEntry != null &&
                    (DateTime.UtcNow - _lastQuestScanUtc).TotalMilliseconds < 1500 &&
                    QuestOcrService.IsLikelyDuplicate(_lastQuestScannedEntry, entry))
                {
                    skipToast = Loc.F("q_dup_skip", _scannedQuests.Count, string.IsNullOrEmpty(entry.Title) ? entry.ObjectiveText : entry.Title);
                }
                if (skipToast == null && _scannedQuests.Count >= 10)
                {
                    skipToast = Loc.T("q_full_skip");
                }

                if (skipToast != null)
                {
                    AppendLog("[퀘스트] " + skipToast);
                    if (_keymapOverlay == null)
                    {
                        _keymapOverlay = new KeymapOverlayWindow();
                        _keymapOverlay.ProfileEdited += () => RefreshKeyListBox();
                        _keymapOverlay.SetShowHints(false);
                    }
                    _keymapOverlay.ShowToast(skipToast);
                    if (!_overlayTimer.IsEnabled) _overlayTimer.Start();
                    SyncFpsOverlay();
                    return;
                }

                _lastQuestScanUtc = DateTime.UtcNow;
                _lastQuestScannedEntry = entry;
                _scannedQuests.Add(entry);
                RefreshQuestPlannerUi();

                int sameCount = 0;
                for (int i = 0; i < _scannedQuests.Count; i++)
                {
                    if (QuestOcrService.IsLikelyDuplicate(_scannedQuests[i], entry))
                        sameCount++;
                }

                string spPart = string.IsNullOrEmpty(entry.Species) ? "" : (" · " + entry.Species);
                string actPart = (string.IsNullOrEmpty(entry.ActionType) || entry.ActionType == "기타") ? "" : (" " + entry.ActionType);
                string wepPart = string.IsNullOrEmpty(entry.WeaponType) ? "" : (" (" + entry.WeaponType + ")");
                string dupPart = sameCount >= 2 ? string.Format(" · 동일 {0}개", sameCount) : "";
                string note = string.Format("[{0}/10] {1}{2}{3}{4}{5}",
                    _scannedQuests.Count, entry.Region, spPart, actPart, wepPart, dupPart);
                if (_scannedQuests.Count >= 10)
                {
                    bool nestFirst = _chkQuestNestFirst != null && _chkQuestNestFirst.IsChecked == true;
            var plans = QuestOcrService.BuildSimultaneousPlans(_scannedQuests, nestFirst);
                    note = string.Format("[10/10 완료] {0}", QuestOcrService.GetTopRecommendation(plans, _scannedQuests.Count));
                }

                AppendLog("[퀘스트] " + note);
                if (_keymapOverlay == null)
                {
                    _keymapOverlay = new KeymapOverlayWindow();
                    _keymapOverlay.ProfileEdited += () => RefreshKeyListBox();
                    _keymapOverlay.SetShowHints(false);
                }
                _keymapOverlay.ShowToast(note);
                if (!_overlayTimer.IsEnabled) _overlayTimer.Start();
                SyncFpsOverlay();
            }
            finally
            {
                _isQuestScanningNow = false;
            }
        }

        private async Task ScanQuestListBatchAsync()
        {
            if (_isQuestScanningNow) return;
            if (_scrcpyProcess == null || _scrcpyProcess.HasExited)
            {
                AppendLog("[퀘스트] 미러링이 실행 중일 때만 목록 일괄 스캔할 수 있습니다.");
                return;
            }

            _isQuestScanningNow = true;
            try
            {
                IntPtr hwnd = GetMirrorWindowHandle();
                int vidW = _activeDisplayWidth > 0 ? _activeDisplayWidth : (_controlClient != null ? _controlClient.ScreenWidth : 0);
                int vidH = _activeDisplayHeight > 0 ? _activeDisplayHeight : (_controlClient != null ? _controlClient.ScreenHeight : 0);

                var res = await QuestOcrService.ScanQuestListFromWindowAsync(hwnd, vidW, vidH);
                if (!string.IsNullOrEmpty(res.ErrorMessage))
                {
                    AppendLog("[퀘스트 일괄] " + res.ErrorMessage);
                    return;
                }

                int addedCnt = QuestOcrService.MergeBatchIntoExisting(_scannedQuests, res.Matched, 10);
                RefreshQuestPlannerUi();

                string unkPart = (res.UnknownTitles != null && res.UnknownTitles.Count > 0)
                    ? string.Format(" (미등록 {0}개: 클릭 후 F8 학습)", res.UnknownTitles.Count)
                    : "";
                string note = addedCnt > 0
                    ? string.Format("⚡ 목록 스캔 +{0}개 추가 (총 {1}/10){2}", addedCnt, _scannedQuests.Count, unkPart)
                    : string.Format("⚡ 새 퀘스트 없음 (총 {0}/10){1}", _scannedQuests.Count, unkPart);

                AppendLog("[퀘스트 일괄] " + note);
                if (res.UnknownTitles != null && res.UnknownTitles.Count > 0)
                    AppendLog("[퀘스트 미등록 제목] " + string.Join(", ", res.UnknownTitles.ToArray()));

                if (_keymapOverlay == null)
                {
                    _keymapOverlay = new KeymapOverlayWindow();
                    _keymapOverlay.ProfileEdited += () => RefreshKeyListBox();
                    _keymapOverlay.SetShowHints(false);
                }
                _keymapOverlay.ShowToast(note);
                if (!_overlayTimer.IsEnabled) _overlayTimer.Start();
                SyncFpsOverlay();
            }
            finally
            {
                _isQuestScanningNow = false;
            }
        }

        private void RefreshQuestPlannerUi()
        {
            if (!_isInitializing)
            {
                var saveSnap = new List<QuestEntry>(_scannedQuests);
                Task.Run(() =>
                {
                    lock (_questDiskLock)
                    {
                        QuestOcrService.SaveActiveQuests(saveSnap);
                    }
                });
            }
            _txtQuestCount.Text = Loc.F("q_count_fmt", _scannedQuests.Count);

            bool nestFirst = _chkQuestNestFirst != null && _chkQuestNestFirst.IsChecked == true;
            var plans = QuestOcrService.BuildSimultaneousPlans(_scannedQuests, nestFirst);
            string topRec = _scannedQuests.Count == 0
                ? Loc.T("q_empty_banner")
                : QuestOcrService.GetTopRecommendation(plans, _scannedQuests.Count);
            _txtQuestBanner.Text = topRec;
            UpdateHomeQuestSummary(topRec);

            if (_scannedQuests.Count == 0 || plans == null || plans.Count == 0)
            {
                _liveQuestRecShort = "";
            }
            else
            {
                var p0 = plans[0];
                string shortRec = !string.IsNullOrEmpty(p0.Header) ? p0.Header : topRec;
                if (shortRec.Length > 42) shortRec = shortRec.Substring(0, 41) + "…";
                _liveQuestRecShort = shortRec;
            }
            UpdateMirrorWindowTitle();

            _pnlQuestPlans.Children.Clear();
            if (_scannedQuests.Count == 0)
            {
                _pnlQuestPlans.Children.Add(new TextBlock
                {
                    Text = Loc.T("q_empty_list"),
                    FontSize = 12,
                    Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#64748B")),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(4, 12, 4, 12)
                });
                return;
            }

            foreach (var plan in plans)
            {
                var capturedPlan = plan;
                bool isNest = plan.IsNestGroup;
                bool isMulti = plan.Count >= 2;
                string accentHex = isNest ? (_isDarkTheme ? "#A78BFA" : "#7C3AED") : (isMulti ? (_isDarkTheme ? "#60A5FA" : "#2563EB") : (_isDarkTheme ? "#64748B" : "#94A3B8"));
                string borderHex = _isDarkTheme
                    ? (isNest ? "#4C3770" : (isMulti ? "#2B4670" : "#334139"))
                    : (isNest ? "#DDD6FE" : (isMulti ? "#BFDBFE" : "#E2E8F0"));
                string bgHex = _isDarkTheme
                    ? (isNest ? "#231E30" : (isMulti ? "#1D2733" : "#202823"))
                    : (isNest ? "#FDFBFF" : (isMulti ? "#FFFFFF" : "#F8FAFC"));

                var card = new Border
                {
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(bgHex)),
                    BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(borderHex)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(9),
                    Margin = new Thickness(0, 0, 0, 8),
                    ClipToBounds = true
                };

                var outerGrid = new Grid();
                outerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
                outerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var accentBar = new Border
                {
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(accentHex)),
                    CornerRadius = new CornerRadius(8, 0, 0, 8)
                };
                Grid.SetColumn(accentBar, 0);
                outerGrid.Children.Add(accentBar);

                var sp = new StackPanel { Margin = new Thickness(11, 8, 10, 8) };

                // Header row: [Region - Species] + Action pill + Weapon pill + Count pill + [✓ 완료]
                var hdrGrid = new Grid();
                hdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                hdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var tagWrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
                tagWrap.Children.Add(new TextBlock
                {
                    Text = plan.RegionTitle + " · " + plan.SpeciesTitle,
                    FontSize = 13,
                    FontWeight = FontWeights.Bold,
                    Foreground = MakeFrozenBrush(_isDarkTheme
                        ? (isNest ? "#DDD6FE" : (isMulti ? "#93C5FD" : "#E2E8F0"))
                        : (isNest ? "#5B21B6" : (isMulti ? "#0F172A" : "#334155"))),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 7, 0)
                });

                // Action Pill (★포획 / ★토벌 / ★사냥)
                string actBg = _isDarkTheme
                    ? (plan.ActionBadge == "★포획" ? "#3A2C12" : (plan.ActionBadge == "★토벌" ? "#3B1A1A" : "#182D49"))
                    : (plan.ActionBadge == "★포획" ? "#FEF3C7" : (plan.ActionBadge == "★토벌" ? "#FEE2E2" : "#DBEAFE"));
                string actFg = _isDarkTheme
                    ? (plan.ActionBadge == "★포획" ? "#FCD34D" : (plan.ActionBadge == "★토벌" ? "#FCA5A5" : "#93C5FD"))
                    : (plan.ActionBadge == "★포획" ? "#B45309" : (plan.ActionBadge == "★토벌" ? "#B91C1C" : "#1D4ED8"));
                tagWrap.Children.Add(new Border
                {
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(actBg)),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(6, 1.5, 6, 1.5),
                    Margin = new Thickness(0, 0, 5, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = plan.ActionBadge,
                        FontSize = 10.5,
                        FontWeight = FontWeights.Bold,
                        Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(actFg))
                    }
                });

                // Weapon Pill (원거리 무기 / 근거리 무기)
                if (!string.IsNullOrEmpty(plan.WeaponBadge))
                {
                    tagWrap.Children.Add(new Border
                    {
                        Background = MakeFrozenBrush(_isDarkTheme ? "#163532" : "#CCFBF1"),
                        CornerRadius = new CornerRadius(5),
                        Padding = new Thickness(6, 1.5, 6, 1.5),
                        Margin = new Thickness(0, 0, 5, 0),
                        VerticalAlignment = VerticalAlignment.Center,
                        Child = new TextBlock
                        {
                            Text = plan.WeaponBadge,
                            FontSize = 10.5,
                            FontWeight = FontWeights.Bold,
                            Foreground = MakeFrozenBrush(_isDarkTheme ? "#5EEAD4" : "#0F766E")
                        }
                    });
                }

                // Count Pill
                tagWrap.Children.Add(new Border
                {
                    Background = MakeFrozenBrush(isMulti ? "#2563EB" : (_isDarkTheme ? "#2B3630" : "#E2E8F0")),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(7, 1.5, 7, 1.5),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = isMulti ? (plan.Count + "개 동시") : "1개",
                        FontSize = 10.5,
                        FontWeight = FontWeights.Bold,
                        Foreground = isMulti ? Brushes.White : MakeFrozenBrush(_isDarkTheme ? "#CBD5E1" : "#475569")
                    }
                });

                Grid.SetColumn(tagWrap, 0);
                hdrGrid.Children.Add(tagWrap);

                var btnDoneGroup = new Button
                {
                    Content = "✓ 완료",
                    Height = 24,
                    Padding = new Thickness(10, 1, 10, 1),
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(isNest ? "#7C3AED" : (isMulti ? "#2563EB" : "#64748B"))),
                    Foreground = Brushes.White,
                    BorderThickness = new Thickness(0),
                    Cursor = Cursors.Hand,
                    Margin = new Thickness(8, 0, 0, 0)
                };
                btnDoneGroup.Click += (s, e) =>
                {
                    int doneCnt = capturedPlan.Quests.Count;
                    foreach (var q in capturedPlan.Quests)
                        _scannedQuests.Remove(q);
                    IncrementDailyQuestCleared(doneCnt);
                    RefreshQuestPlannerUi();
                    AppendLog(string.Format("[퀘스트] {0} 완료 처리! (+{1}건 · 오늘 누적 {2}건 · 남은 퀘스트: {3}/10)",
                        capturedPlan.Header, doneCnt, _settings.DailyQuestClearedCount, _scannedQuests.Count));
                };
                Grid.SetColumn(btnDoneGroup, 1);
                hdrGrid.Children.Add(btnDoneGroup);
                sp.Children.Add(hdrGrid);

                // Target monsters pill strip (omitted for pure Radiant or Nest)
                if (!string.IsNullOrEmpty(plan.TargetMonsters))
                {
                    sp.Children.Add(new Border
                    {
                        Background = MakeFrozenBrush(_isDarkTheme ? "#161E19" : "#F1F5F9"),
                        CornerRadius = new CornerRadius(5),
                        Padding = new Thickness(8, 3.5, 8, 3.5),
                        Margin = new Thickness(0, 6, 0, 4),
                        Child = new TextBlock
                        {
                            Text = plan.TargetMonsters,
                            FontSize = 11,
                            Foreground = MakeFrozenBrush(_isDarkTheme ? "#B8C4BC" : "#475569"),
                            TextWrapping = TextWrapping.Wrap
                        }
                    });
                }

                // Thin divider
                sp.Children.Add(new Border
                {
                    Height = 1,
                    Background = MakeFrozenBrush(_isDarkTheme ? "#2B362F" : "#F1F5F9"),
                    Margin = new Thickness(0, 4, 0, 4)
                });

                // Individual quest rows (clean objective text without [아무 필드] prefix!)
                foreach (var q in plan.Quests)
                {
                    var capturedQ = q;
                    var qRow = new Grid { Margin = new Thickness(2, 2, 0, 2) };
                    qRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    qRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    string prog = string.IsNullOrEmpty(q.Progress) ? "" : (" (" + q.Progress + ")");
                    var tbQ = new TextBlock
                    {
                        Text = "• " + q.ObjectiveText + prog,
                        FontSize = 11.5,
                        Foreground = MakeFrozenBrush(_isDarkTheme ? "#E2DFD7" : "#1E293B"),
                        VerticalAlignment = VerticalAlignment.Center,
                        TextWrapping = TextWrapping.Wrap
                    };
                    Grid.SetColumn(tbQ, 0);
                    qRow.Children.Add(tbQ);

                    var btnDoneOne = new Button
                    {
                        Content = "✓",
                        Width = 22,
                        Height = 20,
                        Padding = new Thickness(0),
                        FontSize = 10.5,
                        FontWeight = FontWeights.Bold,
                        Background = MakeFrozenBrush(_isDarkTheme ? "#2C3831" : "#E2E8F0"),
                        Foreground = MakeFrozenBrush(_isDarkTheme ? "#E2E8F0" : "#334155"),
                        BorderThickness = new Thickness(0),
                        Cursor = Cursors.Hand,
                        Margin = new Thickness(6, 0, 0, 0),
                        ToolTip = "이 퀘스트만 완료 처리"
                    };
                    btnDoneOne.Click += (s, e) =>
                    {
                        _scannedQuests.Remove(capturedQ);
                        IncrementDailyQuestCleared(1);
                        RefreshQuestPlannerUi();
                    };
                    Grid.SetColumn(btnDoneOne, 1);
                    qRow.Children.Add(btnDoneOne);

                    sp.Children.Add(qRow);
                }

                Grid.SetColumn(sp, 1);
                outerGrid.Children.Add(sp);
                card.Child = outerGrid;
                _pnlQuestPlans.Children.Add(card);
            }
        }

        private string GetDailyQuestDateKey()
        {
            // Monster Hunter Outlanders daily reset is 05:00 AM KST (UTC+9 - 5h = UTC+4)
            return DateTime.UtcNow.AddHours(4).ToString("yyyy-MM-dd");
        }

        private void EnsureDailyQuestReset()
        {
            if (_settings == null) return;
            string todayKey = GetDailyQuestDateKey();
            if (_settings.DailyQuestDateKey != todayKey)
            {
                _settings.DailyQuestDateKey = todayKey;
                _settings.DailyQuestClearedCount = 0;
                _settings.Save();
            }
        }

        private void IncrementDailyQuestCleared(int delta)
        {
            if (_settings == null || delta <= 0) return;
            EnsureDailyQuestReset();
            _settings.DailyQuestClearedCount += delta;
            _settings.Save();
            UpdateDailyQuestCounterUi();
        }

        private void UpdateDailyQuestCounterUi()
        {
            if (_txtQuestDaily == null || _settings == null) return;
            EnsureDailyQuestReset();
            _txtQuestDaily.Text = Loc.F("q_daily_fmt", _settings.DailyQuestClearedCount);
            UpdateHomeQuestSummary(null);
        }

        private void UpdateHomeQuestSummary(string recText)
        {
            if (_txtHomeQuestMeta != null && _settings != null)
                _txtHomeQuestMeta.Text = Loc.F("q_home_meta_fmt", _settings.DailyQuestClearedCount, _scannedQuests.Count);
            if (_txtHomeQuestRec != null && recText != null)
                _txtHomeQuestRec.Text = recText;
        }

        private static string FormatCodexElementText(string primaryWeakness)
        {
            if (string.IsNullOrEmpty(primaryWeakness)) return "-";
            if (primaryWeakness == "불") return "🔥 불 ◎";
            if (primaryWeakness == "물") return "💧 물 ◎";
            if (primaryWeakness == "번개") return "⚡ 번개 ◎";
            if (primaryWeakness == "얼음") return "❄️ 얼음 ◎";
            if (primaryWeakness == "용") return "🐉 용 ◎";
            if (primaryWeakness.Contains("번개") && primaryWeakness.Contains("얼음")) return "⚡❄️ 번개·얼음 ◎";
            if (primaryWeakness.Contains("불") && primaryWeakness.Contains("얼음")) return "🔥❄️ 불·얼음 ◎";
            return primaryWeakness + " ◎";
        }

        private void GetCodexElementColors(string primaryWeakness, out string bgHex, out string bdHex, out string fgHex)
        {
            if (_isDarkTheme)
            {
                bgHex = "#212A25"; bdHex = "#38453D"; fgHex = "#DDD8CE";
                if (string.IsNullOrEmpty(primaryWeakness)) return;
                if (primaryWeakness.StartsWith("불")) { bgHex = "#3B1B1B"; bdHex = "#7F1D1D"; fgHex = "#FCA5A5"; }
                else if (primaryWeakness.StartsWith("물")) { bgHex = "#182D49"; bdHex = "#1E40AF"; fgHex = "#93C5FD"; }
                else if (primaryWeakness.StartsWith("번개")) { bgHex = "#382E12"; bdHex = "#854D0E"; fgHex = "#FDE047"; }
                else if (primaryWeakness.StartsWith("얼음")) { bgHex = "#133238"; bdHex = "#155E75"; fgHex = "#67E8F9"; }
                else if (primaryWeakness.StartsWith("용")) { bgHex = "#2D1E47"; bdHex = "#5B21B6"; fgHex = "#C4B5FD"; }
                return;
            }

            bgHex = "#F5F1E8"; bdHex = "#DDD4C3"; fgHex = "#4A443A";
            if (string.IsNullOrEmpty(primaryWeakness)) return;
            if (primaryWeakness.StartsWith("불"))
            {
                bgHex = "#FEF2F2"; bdHex = "#FECACA"; fgHex = "#B91C1C";
            }
            else if (primaryWeakness.StartsWith("물"))
            {
                bgHex = "#EFF6FF"; bdHex = "#BFDBFE"; fgHex = "#1D4ED8";
            }
            else if (primaryWeakness.StartsWith("번개"))
            {
                bgHex = "#FEFCE8"; bdHex = "#FDE047"; fgHex = "#A16207";
            }
            else if (primaryWeakness.StartsWith("얼음"))
            {
                bgHex = "#ECFEFF"; bdHex = "#A5F3FC"; fgHex = "#0E7490";
            }
            else if (primaryWeakness.StartsWith("용"))
            {
                bgHex = "#F5F3FF"; bdHex = "#DDD6FE"; fgHex = "#6D28D9";
            }
        }

        private void RefreshMonsterCodexUi()
        {
            if (_pnlCodexList == null) return;
            _pnlCodexList.Children.Clear();

            string query = _txtCodexSearch != null ? (_txtCodexSearch.Text ?? "").Trim() : "";
            string selRegion = _cmbCodexRegion != null ? GetSelectedTag(_cmbCodexRegion, "") : "";
            string selElement = _cmbCodexElement != null ? GetSelectedTag(_cmbCodexElement, "") : "";
            string selSpecies = _cmbCodexSpecies != null ? GetSelectedTag(_cmbCodexSpecies, "") : "";

            int shown = 0;
            for (int i = 0; i < QuestOcrService.MonsterCatalog.Length; i++)
            {
                var m = QuestOcrService.MonsterCatalog[i];
                if (!string.IsNullOrEmpty(query) &&
                    m.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                    m.Species.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                    (m.PrimaryWeakness ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                    (m.SubWeakness ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                    (m.WeakParts ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                    (m.SpecialEncounter ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                if (!string.IsNullOrEmpty(selRegion))
                {
                    bool hasReg = false;
                    for (int r = 0; r < m.Regions.Length; r++)
                        if (m.Regions[r] == selRegion) { hasReg = true; break; }
                    if (!hasReg) continue;
                }

                if (!string.IsNullOrEmpty(selElement))
                {
                    if (string.IsNullOrEmpty(m.PrimaryWeakness) ||
                        m.PrimaryWeakness.IndexOf(selElement, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                }

                if (!string.IsNullOrEmpty(selSpecies))
                {
                    if (selSpecies == "융광종") { if (!m.IsRadiant) continue; }
                    else if (m.Species != selSpecies) continue;
                }

                shown++;
                var rowCard = new Border
                {
                    Background = MakeFrozenBrush(_isDarkTheme ? (m.IsRadiant ? "#292316" : "#202823") : (m.IsRadiant ? "#FDF6E7" : "#FFFFFF")),
                    BorderBrush = MakeFrozenBrush(_isDarkTheme ? (m.IsRadiant ? "#594521" : "#2D3831") : (m.IsRadiant ? "#E6C98B" : "#E5DEC9")),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12, 8, 12, 8),
                    Margin = new Thickness(0, 0, 0, 6)
                };

                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(185) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var tbName = new TextBlock
                {
                    Text = m.Name,
                    FontSize = 12.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = MakeFrozenBrush(_isDarkTheme ? (m.IsRadiant ? "#F0C66B" : "#F2EFE9") : (m.IsRadiant ? "#8C5E14" : "#1F2922")),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(tbName, 0);
                g.Children.Add(tbName);

                var spBadge = new Border
                {
                    Background = MakeFrozenBrush(_isDarkTheme ? "#1D3527" : "#E6EFE9"),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(6, 2, 6, 2),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = m.Species,
                        FontSize = 11,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = MakeFrozenBrush(_isDarkTheme ? "#7DD3A0" : "#1E462E")
                    }
                };
                Grid.SetColumn(spBadge, 1);
                g.Children.Add(spBadge);

                var weakPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
                string eBg, eBd, eFg;
                GetCodexElementColors(m.PrimaryWeakness, out eBg, out eBd, out eFg);
                var elemRow = new StackPanel { Orientation = Orientation.Horizontal };
                elemRow.Children.Add(new Border
                {
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(eBg)),
                    BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(eBd)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(6, 1.5, 6, 1.5),
                    Child = new TextBlock
                    {
                        Text = FormatCodexElementText(m.PrimaryWeakness),
                        FontSize = 11,
                        FontWeight = FontWeights.Bold,
                        Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(eFg))
                    }
                });
                if (!string.IsNullOrEmpty(m.SubWeakness))
                {
                    elemRow.Children.Add(new TextBlock
                    {
                        Text = "○ " + m.SubWeakness,
                        FontSize = 10.5,
                        Foreground = MakeFrozenBrush(_isDarkTheme ? "#A39C8E" : "#6B6456"),
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(5, 0, 0, 0)
                    });
                }
                weakPanel.Children.Add(elemRow);
                if (!string.IsNullOrEmpty(m.WeakParts))
                {
                    weakPanel.Children.Add(new TextBlock
                    {
                        Text = Loc.F("codex_weak_part_fmt", m.WeakParts),
                        FontSize = 10.5,
                        Foreground = MakeFrozenBrush(_isDarkTheme ? "#8F8A7E" : "#7C7362"),
                        Margin = new Thickness(1, 2, 0, 0)
                    });
                }
                Grid.SetColumn(weakPanel, 2);
                g.Children.Add(weakPanel);

                var regWrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
                if (m.Regions == null || m.Regions.Length == 0)
                {
                    string spText = !string.IsNullOrEmpty(m.SpecialEncounter) ? m.SpecialEncounter : "특수 / 이벤트 전용";
                    regWrap.Children.Add(new Border
                    {
                        Background = MakeFrozenBrush(_isDarkTheme ? "#331B1B" : "#FEF2F2"),
                        BorderBrush = MakeFrozenBrush(_isDarkTheme ? "#612B2B" : "#FECACA"),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(5),
                        Padding = new Thickness(7, 1.5, 7, 1.5),
                        Child = new TextBlock
                        {
                            Text = spText,
                            FontSize = 11,
                            FontWeight = FontWeights.SemiBold,
                            Foreground = MakeFrozenBrush(_isDarkTheme ? "#FCA5A5" : "#991B1B")
                        }
                    });
                }
                else
                {
                    for (int r = 0; r < m.Regions.Length; r++)
                    {
                        regWrap.Children.Add(new Border
                        {
                            Background = MakeFrozenBrush(_isDarkTheme ? "#161B18" : "#F5F1E8"),
                            BorderBrush = MakeFrozenBrush(_isDarkTheme ? "#2D3831" : "#DDD4C3"),
                            BorderThickness = new Thickness(1),
                            CornerRadius = new CornerRadius(5),
                            Padding = new Thickness(7, 1.5, 7, 1.5),
                            Margin = new Thickness(0, 0, 5, 2),
                            Child = new TextBlock
                            {
                                Text = m.Regions[r],
                                FontSize = 11,
                                Foreground = MakeFrozenBrush(_isDarkTheme ? "#DDD8CE" : "#4A443A")
                            }
                        });
                    }
                }
                Grid.SetColumn(regWrap, 3);
                g.Children.Add(regWrap);

                rowCard.Child = g;
                _pnlCodexList.Children.Add(rowCard);
            }

            if (shown == 0)
            {
                _pnlCodexList.Children.Add(new TextBlock
                {
                    Text = "조건에 일치하는 몬스터가 없습니다.",
                    FontSize = 12,
                    Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#8F8677")),
                    Margin = new Thickness(6, 12, 6, 12)
                });
            }
        }

    }
}
