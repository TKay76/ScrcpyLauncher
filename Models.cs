using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace ScrcpyLauncher
{
    public class DeviceInfo
    {
        public string Serial { get; set; }
        public string State { get; set; }
        public string Model { get; set; }
        public bool IsWifi { get; set; }

        public string MaskedSerial
        {
            get
            {
                if (string.IsNullOrEmpty(Serial)) return "";
                if (IsWifi || Serial.Contains(":")) return Serial;
                if (Serial.Length >= 6)
                    return Serial.Substring(0, 3) + "••••" + Serial.Substring(Serial.Length - 2);
                if (Serial.Length > 2)
                    return Serial.Substring(0, 1) + "••••";
                return "••••";
            }
        }

        public string DisplayName
        {
            get
            {
                string conn = IsWifi ? "Wi-Fi" : "USB";
                string masked = MaskedSerial;
                string name = string.IsNullOrWhiteSpace(Model) ? masked : Model.Replace("_", " ");
                if (State != "device")
                    return string.Format("{0} ({1} · {2}) — {3}", name, conn, State, masked);
                return string.Format("{0} ({1}) — {2}", name, conn, masked);
            }
        }

        public override string ToString()
        {
            return DisplayName;
        }
    }

    public class AppItem
    {
        public string Name { get; set; }
        public string PackageName { get; set; }
        public bool IsSystem { get; set; }

        public string DisplayText
        {
            get
            {
                if (string.IsNullOrEmpty(PackageName))
                    return Name;
                if (string.IsNullOrWhiteSpace(Name) || Name == PackageName)
                    return PackageName;
                return string.Format("{0}  ({1})", Name, PackageName);
            }
        }

        public override string ToString()
        {
            return DisplayText;
        }
    }

    public class LauncherSettings
    {
        public string CustomScrcpyDir { get; set; }
        public string LastWirelessAddress { get; set; }
        public string ControlMode { get; set; } // "keymap", "gamepad", "normal"
        public string SelectedKeymapProfile { get; set; }
        public string Codec { get; set; }
        public int BitrateMbps { get; set; }
        public int MaxSize { get; set; }
        public int MaxFps { get; set; }
        public string RenderDriver { get; set; }
        public bool TurnScreenOff { get; set; }
        public bool StayAwake { get; set; }
        public bool UhidGamepad { get; set; }
        public bool LowLatency { get; set; }
        public bool NoAudio { get; set; }
        public bool Fullscreen { get; set; }
        public bool AlwaysOnTop { get; set; }
        public bool PrintFps { get; set; }
        public bool DisableRightClickBack { get; set; }
        public bool KeymapExclusiveInput { get; set; }
        public bool GamepadKeyboardAssist { get; set; }
        public bool UseVirtualDisplay { get; set; }
        public string VirtualDisplaySpec { get; set; }
        public bool NoVdSystemDecorations { get; set; }
        public string StartAppPackage { get; set; }
        public string RecordFolder { get; set; }
        public double OverlayOpacity { get; set; }
        public double OverlayScale { get; set; }
        public string Language { get; set; }
        public int DailyQuestClearedCount { get; set; }
        public string DailyQuestDateKey { get; set; }
        public bool AudioBufferSafe { get; set; }
        public bool RememberWindowBounds { get; set; }
        public int LastWinX { get; set; }
        public int LastWinY { get; set; }
        public int LastWinW { get; set; }
        public int LastWinH { get; set; }
        public string ExtraScrcpyArgs { get; set; }
        public string SelectedVisualPreset { get; set; }
        public bool NestQuestsFirst { get; set; }
        public bool AutoMuteBackground { get; set; }
        public string VideoEncoder { get; set; }
        public int VideoBufferMs { get; set; }
        public bool AutoChatBarOnInput { get; set; }
        public bool RawPcmAudio { get; set; }
        public string Theme { get; set; }
        public string HwDec { get; set; }
        public string RenderVsync { get; set; }
        public bool ClipboardAutosync { get; set; }

        public LauncherSettings()
        {
            CustomScrcpyDir = "";
            LastWirelessAddress = "";
            ControlMode = "keymap";
            SelectedKeymapProfile = "";
            Codec = "h264";
            BitrateMbps = 20;
            MaxSize = 0;
            MaxFps = 0;
            RenderDriver = "auto";
            TurnScreenOff = true;
            StayAwake = true;
            UhidGamepad = false;
            LowLatency = false;
            NoAudio = false;
            Fullscreen = false;
            AlwaysOnTop = false;
            PrintFps = true; // Title-bar FPS has 0% overlay/DWM overhead!
            DisableRightClickBack = true;
            KeymapExclusiveInput = true;
            GamepadKeyboardAssist = false;
            UseVirtualDisplay = true;
            VirtualDisplaySpec = "1920x1080/280";
            NoVdSystemDecorations = true;
            StartAppPackage = "";
            RecordFolder = "";
            OverlayOpacity = 1.0;
            OverlayScale = 1.0;
            Language = "";
            DailyQuestClearedCount = 0;
            DailyQuestDateKey = "";
            AudioBufferSafe = false;
            RememberWindowBounds = true;
            LastWinX = -32000;
            LastWinY = -32000;
            LastWinW = 0;
            LastWinH = 0;
            ExtraScrcpyArgs = "";
            SelectedVisualPreset = "1080p";
            AutoChatBarOnInput = true;
            RawPcmAudio = true;
            Theme = "light";
            HwDec = "auto";
            RenderVsync = "auto";
            ClipboardAutosync = true;
        }

        public static string GetSettingsPath()
        {
            return Path.Combine(StorageHelper.DataDir, "scrcpy_launcher_settings.json");
        }

        public static LauncherSettings Load()
        {
            try
            {
                string path = GetSettingsPath();
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path, Encoding.UTF8);
                    var serializer = new JavaScriptSerializer();
                    var loaded = serializer.Deserialize<LauncherSettings>(json);
                    if (loaded != null)
                    {
                        if (string.IsNullOrWhiteSpace(loaded.Theme)) loaded.Theme = "light";
                        if (string.IsNullOrWhiteSpace(loaded.HwDec)) loaded.HwDec = "auto";
                        if (string.IsNullOrWhiteSpace(loaded.RenderVsync)) loaded.RenderVsync = "auto";
                        return loaded;
                    }
                }
            }
            catch (Exception ex)
            {
                StorageHelper.NotifyStorageError("설정 파일 로드 실패: " + ex.Message);
            }
            return new LauncherSettings();
        }

        public void Save()
        {
            try
            {
                string path = GetSettingsPath();
                var serializer = new JavaScriptSerializer();
                string json = serializer.Serialize(this);
                string err;
                StorageHelper.WriteAllTextAtomic(path, json, new UTF8Encoding(false), out err);
            }
            catch (Exception ex)
            {
                StorageHelper.NotifyStorageError("설정 저장 실패: " + ex.Message);
            }
        }
    }

    public static class StorageHelper
    {
        private static readonly object _initLock = new object();
        private static string _resolvedDataDir = null;

        public static event Action<string> OnStorageError;
        public static string StartupWarning { get; private set; }

        internal static void NotifyStorageError(string msg)
        {
            if (OnStorageError != null && !string.IsNullOrEmpty(msg))
            {
                try { OnStorageError(msg); } catch { }
            }
        }

        public static string DataDir
        {
            get
            {
                if (_resolvedDataDir != null) return _resolvedDataDir;
                lock (_initLock)
                {
                    if (_resolvedDataDir == null)
                        _resolvedDataDir = ResolveDataDir();
                    return _resolvedDataDir;
                }
            }
        }

        public static bool ProbeDirectoryWritable(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return false;
            string tmp = Path.Combine(dir, ".huntlink_probe_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp");
            string moved = tmp + ".mv";
            try
            {
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                byte[] probe = Encoding.UTF8.GetBytes("ok");
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    fs.Write(probe, 0, probe.Length);
                    fs.Flush(true);
                }
                if (File.Exists(moved)) File.Delete(moved);
                File.Move(tmp, moved);
                File.Delete(moved);
                return true;
            }
            catch
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                try { if (File.Exists(moved)) File.Delete(moved); } catch { }
                return false;
            }
        }

        private static bool HasAnyUserData(string dir)
        {
            try
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return false;
                return File.Exists(Path.Combine(dir, "scrcpy_launcher_settings.json")) ||
                       File.Exists(Path.Combine(dir, "quests_active.json")) ||
                       File.Exists(Path.Combine(dir, "quest_title_db.json")) ||
                       (Directory.Exists(Path.Combine(dir, "keymaps")) && Directory.GetFiles(Path.Combine(dir, "keymaps"), "*.json").Length > 0);
            }
            catch { return false; }
        }

        private static string ResolveDataDir()
        {
            string exeDir = (AppDomain.CurrentDomain.BaseDirectory ?? "").TrimEnd('\\', '/');
            if (string.IsNullOrEmpty(exeDir)) exeDir = Environment.CurrentDirectory;

            string localApp = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HuntLink");
            string fallbackMarker = Path.Combine(localApp, "storage_fallback.marker");

            bool exeWritable = ProbeDirectoryWritable(exeDir);
            bool exeHasData = HasAnyUserData(exeDir);
            bool localHasData = HasAnyUserData(localApp);
            bool hasMarker = File.Exists(fallbackMarker);

            if (exeWritable)
            {
                if (hasMarker && localHasData && !exeHasData)
                {
                    StartupWarning = "[저장소 안내] 이전 LocalAppData 폴백 데이터(" + localApp + ")를 계속 사용합니다. 포터블 폴더로 옮기려면 해당 파일을 실행 폴더로 복사한 뒤 storage_fallback.marker를 삭제하세요.";
                    return localApp;
                }
                if (exeHasData && localHasData)
                {
                    StartupWarning = "[저장소 주의] 실행 폴더와 LocalAppData(" + localApp + ") 양쪽에 설정 데이터가 있습니다. 데이터 분기를 막기 위해 실행 폴더 데이터를 우선 사용합니다.";
                }
                return exeDir;
            }

            try
            {
                if (!Directory.Exists(localApp)) Directory.CreateDirectory(localApp);
                string markerErr;
                WriteAllTextAtomic(fallbackMarker, DateTime.UtcNow.ToString("o") + "|" + exeDir, new UTF8Encoding(false), out markerErr);
            }
            catch { }
            StartupWarning = "[저장소] 실행 폴더에 쓰기 권한이 없어 사용자 데이터를 LocalAppData(" + localApp + ")에 저장합니다.";
            return localApp;
        }

        public static bool WriteAllTextAtomic(string path, string content, Encoding encoding, out string error)
        {
            error = "";
            if (string.IsNullOrEmpty(path))
            {
                error = "빈 파일 경로";
                return false;
            }
            string tmp = path + ".tmp";
            string bak = path + ".bak";
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                byte[] bytes = (encoding ?? new UTF8Encoding(false)).GetBytes(content ?? "");
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }

                if (File.Exists(path))
                    File.Replace(tmp, path, bak, true);
                else
                    File.Move(tmp, path);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                NotifyStorageError(string.Format("[저장 오류] {0}: {1}", Path.GetFileName(path), ex.Message));
                return false;
            }
        }
    }
}
