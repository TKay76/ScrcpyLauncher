using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ScrcpyLauncher
{
    public class ScrcpyControlClient : IDisposable
    {
        private sealed class QueuedPacket
        {
            public byte[] Data;
            public bool IsMove;
            public long PointerId;
            public bool PooledTouchBuf;
        }

        private sealed class ControlSession
        {
            public int SessionId;
            public string Serial;
            public int LocalPort;
            public Process ServerProc;
            public TcpClient VideoTcp;
            public NetworkStream VideoStream;
            public TcpClient CtrlTcp;
            public NetworkStream CtrlStream;
            public Thread VideoDrainThread;
            public Thread CtrlDrainThread;
            public Thread SendThread;

            public readonly object QueueLock = new object();
            public readonly LinkedList<QueuedPacket> Queue = new LinkedList<QueuedPacket>();
            public readonly Dictionary<long, LinkedListNode<QueuedPacket>> PendingMoveByPointer = new Dictionary<long, LinkedListNode<QueuedPacket>>();
            public readonly AutoResetEvent WakeSignal = new AutoResetEvent(false);
            public const int MaxQueueSize = 256;

            public volatile bool Active;
            public volatile bool SendStop;
            public int FaultedFlag;
            public bool IsFaulted { get { return Volatile.Read(ref FaultedFlag) != 0; } }
        }

        private readonly AdbService _adb;
        private readonly SemaphoreSlim _connectLock = new SemaphoreSlim(1, 1);
        private static int _nextSessionId = 0;
        private static readonly Random _rng = new Random();
        private static readonly object _rngLock = new object();

        private ControlSession _session;
        private volatile int _screenWidth = 1920;
        private volatile int _screenHeight = 1080;
        private volatile bool _noVideoMode = false;
        private bool _isVirtualDisplay = false;
        private volatile int _nativeLongSide = 0;
        private volatile int _nativeShortSide = 0;
        private int _refreshingNativeSize = 0;

        private readonly object _touchPoolLock = new object();
        private readonly Stack<byte[]> _touchBufPool = new Stack<byte[]>(64);

        private byte[] RentTouchBuf()
        {
            lock (_touchPoolLock)
            {
                if (_touchBufPool.Count > 0) return _touchBufPool.Pop();
            }
            return new byte[32];
        }

        private void ReturnTouchBuf(byte[] buf)
        {
            if (buf == null || buf.Length != 32) return;
            lock (_touchPoolLock)
            {
                if (_touchBufPool.Count < 64) _touchBufPool.Push(buf);
            }
        }

        private const string RemoteServerJar = "/data/local/tmp/huntlink-scrcpy-server.jar";
        private string _pushedSerial = "";
        private string _pushedJarPath = "";
        private long _pushedJarLen = -1;
        private DateTime _pushedJarUtc = DateTime.MinValue;

        public event Action<int, string> ConnectionFaulted;

        public bool IsConnected
        {
            get
            {
                var s = Volatile.Read(ref _session);
                return s != null && s.Active && !s.IsFaulted && !s.SendStop &&
                       s.CtrlStream != null && s.CtrlTcp != null && s.CtrlTcp.Connected;
            }
        }

        public int CurrentSessionId
        {
            get
            {
                var s = Volatile.Read(ref _session);
                return (s != null && s.Active && !s.IsFaulted && !s.SendStop) ? s.SessionId : 0;
            }
        }

        public bool IsNoVideoMode { get { return _noVideoMode; } }
        public int ScreenWidth { get { return _screenWidth; } }
        public int ScreenHeight { get { return _screenHeight; } }

        public ScrcpyControlClient(AdbService adb)
        {
            _adb = adb;
        }

        public static bool IsExperimentalScrcpyVersion(string ver)
        {
            if (string.IsNullOrWhiteSpace(ver)) return false;
            string raw = ver.Trim().TrimStart('v', 'V');
            if (raw.IndexOf('-') >= 0) return true;
            var m = Regex.Match(raw, @"^(\d+)\.(\d+)");
            if (!m.Success) return true;
            int maj;
            if (!int.TryParse(m.Groups[1].Value, out maj)) return true;
            return maj >= 6;
        }

        public void SetScreenSize(int width, int height)
        {
            if (!_noVideoMode) return;
            if (width <= 0 || height <= 0) return;

            ApplyTextureDimensions(width, height);

            // If physical foldable switched between cover & inner display (aspect ratio jump), re-query wm size asynchronously
            var s = Volatile.Read(ref _session);
            string ser = s != null ? s.Serial : "";
            if (!_isVirtualDisplay && _nativeLongSide > 0 && _nativeShortSide > 0 && !string.IsNullOrEmpty(ser))
            {
                double texRatio = (double)Math.Max(width, height) / Math.Max(1, Math.Min(width, height));
                double natRatio = (double)_nativeLongSide / Math.Max(1, _nativeShortSide);
                if (Math.Abs(texRatio - natRatio) > 0.18)
                {
                    RefreshFoldableDisplaySizeInBackground(ser, width, height);
                }
            }
        }

        private void ApplyTextureDimensions(int texW, int texH)
        {
            if (_nativeLongSide <= 0 || _nativeShortSide <= 0)
            {
                if (texW > 0 && texH > 0)
                {
                    _screenWidth = texW;
                    _screenHeight = texH;
                }
                return;
            }

            bool landscape = (texW <= 0 || texH <= 0) ? true : (texW >= texH);
            _screenWidth = landscape ? _nativeLongSide : _nativeShortSide;
            _screenHeight = landscape ? _nativeShortSide : _nativeLongSide;
        }

        private void RefreshFoldableDisplaySizeInBackground(string serial, int latestTexW, int latestTexH)
        {
            if (Interlocked.CompareExchange(ref _refreshingNativeSize, 1, 0) != 0) return;
            Task.Run(async () =>
            {
                try
                {
                    await ProbePhysicalDisplaySizeAsync(serial);
                    ApplyTextureDimensions(latestTexW, latestTexH);
                }
                catch { }
                finally
                {
                    Interlocked.Exchange(ref _refreshingNativeSize, 0);
                }
            });
        }

        private async Task ProbePhysicalDisplaySizeAsync(string serial)
        {
            if (!_adb.IsValid || string.IsNullOrWhiteSpace(serial)) return;
            try
            {
                var res = await _adb.RunAsync(_adb.AdbPath, string.Format("-s \"{0}\" shell wm size", serial), 2500);
                string txt = res.StdOut ?? "";
                int w = 0, h = 0;

                var mOver = Regex.Match(txt, @"Override\s+size:\s*(\d+)x(\d+)", RegexOptions.IgnoreCase);
                if (mOver.Success)
                {
                    int.TryParse(mOver.Groups[1].Value, out w);
                    int.TryParse(mOver.Groups[2].Value, out h);
                }
                else
                {
                    var mPhys = Regex.Match(txt, @"Physical\s+size:\s*(\d+)x(\d+)", RegexOptions.IgnoreCase);
                    if (mPhys.Success)
                    {
                        int.TryParse(mPhys.Groups[1].Value, out w);
                        int.TryParse(mPhys.Groups[2].Value, out h);
                    }
                }

                if (w > 100 && h > 100 && w < 10000 && h < 10000)
                {
                    _nativeLongSide = Math.Max(w, h);
                    _nativeShortSide = Math.Min(w, h);
                }
            }
            catch { }
        }

        private static bool SupportsNoVideoControl(string ver)
        {
            if (string.IsNullOrWhiteSpace(ver)) return true;
            var m = Regex.Match(ver, @"^(\d+)\.(\d+)");
            if (!m.Success) return true;
            int maj, min;
            if (!int.TryParse(m.Groups[1].Value, out maj)) return true;
            if (!int.TryParse(m.Groups[2].Value, out min)) min = 0;
            return (maj > 2) || (maj == 2 && min >= 1);
        }

        private static string NewScid()
        {
            lock (_rngLock)
            {
                return _rng.Next(0x10000000, 0x7FFFFFFF).ToString("x8");
            }
        }

        private static int PickRandomPort(HashSet<int> exclude)
        {
            lock (_rngLock)
            {
                int port;
                int attempts = 0;
                do
                {
                    port = _rng.Next(27200, 27900);
                    attempts++;
                } while (exclude != null && exclude.Contains(port) && attempts < 40);
                return port;
            }
        }

        private async Task<Tuple<bool, int, string>> TryForwardPortAsync(string serial, string scid, int avoidPort)
        {
            var exclude = new HashSet<int>();
            if (avoidPort > 0) exclude.Add(avoidPort);
            string lastErr = "";

            for (int attempt = 0; attempt < 3; attempt++)
            {
                int port = PickRandomPort(exclude);
                exclude.Add(port);

                var fwdRes = await _adb.RunAsync(_adb.AdbPath,
                    string.Format("-s \"{0}\" forward tcp:{1} localabstract:scrcpy_{2}", serial, port, scid), 5000);
                if (fwdRes.ExitCode == 0)
                    return Tuple.Create(true, port, "");
                lastErr = fwdRes.Combined.Trim();
            }
            return Tuple.Create(false, 0, "ADB 포트 포워딩 실패 (3회 시도): " + lastErr);
        }

        public async Task<Tuple<bool, string>> ConnectAsync(string serial, string scrcpyVersion, string displayId, int width, int height)
        {
            await _connectLock.WaitAsync();
            try
            {
                await DisconnectLockedAsync();

                _isVirtualDisplay = !string.IsNullOrWhiteSpace(displayId) && displayId != "0";
                _nativeLongSide = 0;
                _nativeShortSide = 0;

                if (!_adb.IsValid)
                    return Tuple.Create(false, "scrcpy 폴더가 설정되지 않았습니다.");

                string serverJar = Path.Combine(_adb.ScrcpyDir, "scrcpy-server");
                if (!File.Exists(serverJar))
                    return Tuple.Create(false, "scrcpy-server 파일을 찾을 수 없습니다.");

                string ver = (scrcpyVersion ?? "").TrimStart('v', 'V');
                if (string.IsNullOrEmpty(ver)) ver = "3.2";

                var jarInfo = new FileInfo(serverJar);
                bool needPush = _pushedSerial != serial ||
                                !string.Equals(_pushedJarPath, serverJar, StringComparison.OrdinalIgnoreCase) ||
                                _pushedJarLen != jarInfo.Length ||
                                _pushedJarUtc != jarInfo.LastWriteTimeUtc;

                bool skippedPush = !needPush;
                if (needPush)
                {
                    var pushRes = await _adb.RunAsync(_adb.AdbPath,
                        string.Format("-s \"{0}\" push \"{1}\" {2}", serial, serverJar, RemoteServerJar), 8000);
                    if (pushRes.ExitCode != 0)
                        return Tuple.Create(false, "scrcpy-server 전송 실패: " + pushRes.Combined.Trim());
                    _pushedSerial = serial;
                    _pushedJarPath = serverJar;
                    _pushedJarLen = jarInfo.Length;
                    _pushedJarUtc = jarInfo.LastWriteTimeUtc;
                }

                if (!_isVirtualDisplay)
                    await ProbePhysicalDisplaySizeAsync(serial);

                int firstPort = 0;
                if (SupportsNoVideoControl(ver))
                {
                    var pureRes = await ConnectNoVideoOnceAsync(serial, ver, displayId, width, height, 0, p => firstPort = p);
                    if (pureRes.Item1)
                        return pureRes;

                    // If cached push was skipped (e.g. phone rebooted wiping /data/local/tmp), re-push once and retry
                    if (skippedPush)
                    {
                        _pushedSerial = "";
                        var pushRetry = await _adb.RunAsync(_adb.AdbPath,
                            string.Format("-s \"{0}\" push \"{1}\" {2}", serial, serverJar, RemoteServerJar), 8000);
                        if (pushRetry.ExitCode == 0)
                        {
                            _pushedSerial = serial;
                            _pushedJarPath = serverJar;
                            _pushedJarLen = jarInfo.Length;
                            _pushedJarUtc = jarInfo.LastWriteTimeUtc;
                            skippedPush = false;
                            pureRes = await ConnectNoVideoOnceAsync(serial, ver, displayId, width, height, firstPort, p => firstPort = p);
                            if (pureRes.Item1)
                                return pureRes;
                        }
                    }
                }
                else if (skippedPush)
                {
                    _pushedSerial = "";
                    var pushLegacy = await _adb.RunAsync(_adb.AdbPath,
                        string.Format("-s \"{0}\" push \"{1}\" {2}", serial, serverJar, RemoteServerJar), 8000);
                    if (pushLegacy.ExitCode == 0)
                    {
                        _pushedSerial = serial;
                        _pushedJarPath = serverJar;
                        _pushedJarLen = jarInfo.Length;
                        _pushedJarUtc = jarInfo.LastWriteTimeUtc;
                    }
                }

                // Automatic fallback for legacy scrcpy (< 2.1) servers
                return await ConnectLegacyVideoOnceAsync(serial, ver, displayId, firstPort);
            }
            finally
            {
                _connectLock.Release();
            }
        }

        private async Task<Tuple<bool, string>> ConnectNoVideoOnceAsync(string serial, string ver, string displayId, int width, int height, int avoidPort, Action<int> onPortPicked)
        {
            string scid = NewScid();
            var fwd = await TryForwardPortAsync(serial, scid, avoidPort);
            if (!fwd.Item1)
                return Tuple.Create(false, fwd.Item3);

            int port = fwd.Item2;
            if (onPortPicked != null) onPortPicked(port);

            var session = new ControlSession
            {
                SessionId = Interlocked.Increment(ref _nextSessionId),
                Serial = serial,
                LocalPort = port
            };

            string dispArg = string.IsNullOrWhiteSpace(displayId) ? "" : (" display_id=" + displayId);
            string shellCmd = string.Format(
                "CLASSPATH=" + RemoteServerJar + " app_process / com.genymobile.scrcpy.Server {0} scid={1} log_level=warn tunnel_forward=true video=false audio=false control=true clipboard_autosync=false cleanup=false send_device_meta=false send_dummy_byte=true{2}",
                ver, scid, dispArg);

            var psi = new ProcessStartInfo
            {
                FileName = _adb.AdbPath,
                Arguments = string.Format("-s \"{0}\" shell {1}", serial, shellCmd),
                WorkingDirectory = _adb.ScrcpyDir,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            var errBuf = new StringBuilder();
            var proc = new Process { StartInfo = psi };
            proc.OutputDataReceived += (s, e) => { if (e.Data != null) errBuf.AppendLine(e.Data); };
            proc.ErrorDataReceived += (s, e) => { if (e.Data != null) errBuf.AppendLine(e.Data); };
            proc.Start();
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();
            session.ServerProc = proc;

            var connectRes = await Task.Run(() =>
            {
                for (int i = 0; i < 35; i++)
                {
                    Thread.Sleep(60);
                    if (proc.HasExited)
                        return Tuple.Create(false, "제어 서버가 종료됨: " + errBuf.ToString().Trim());

                    TcpClient ctl = null;
                    try
                    {
                        ctl = new TcpClient();
                        ctl.NoDelay = true;
                        ctl.Connect("127.0.0.1", port);
                        var cs = ctl.GetStream();
                        cs.ReadTimeout = 1200;
                        int dummy = cs.ReadByte();
                        if (dummy < 0)
                        {
                            ctl.Close();
                            continue;
                        }

                        cs.ReadTimeout = Timeout.Infinite;
                        _noVideoMode = true;
                        if (_isVirtualDisplay && width > 0 && height > 0)
                        {
                            _nativeLongSide = Math.Max(width, height);
                            _nativeShortSide = Math.Min(width, height);
                        }
                        if (width > 0 && height > 0)
                            ApplyTextureDimensions(width, height);
                        else if (_nativeLongSide > 0 && _nativeShortSide > 0)
                            ApplyTextureDimensions(_nativeLongSide, _nativeShortSide);

                        session.CtrlTcp = ctl;
                        session.CtrlStream = cs;
                        session.Active = true;
                        Volatile.Write(ref _session, session);

                        session.CtrlDrainThread = new Thread(() => DrainControlLoop(session)) { IsBackground = true };
                        session.CtrlDrainThread.Start();

                        session.SendThread = new Thread(() => SendLoop(session)) { IsBackground = true, Priority = ThreadPriority.Highest };
                        session.SendThread.Start();

                        return Tuple.Create(true, string.Format("멀티터치 무부하 제어 연결 완료 (Zero-Encoder {0}x{1}, display={2}, session={3})",
                            _screenWidth, _screenHeight, string.IsNullOrEmpty(displayId) ? "0" : displayId, session.SessionId));
                    }
                    catch
                    {
                        try { if (ctl != null) ctl.Close(); } catch { }
                    }
                }
                return Tuple.Create(false, "");
            });

            if (connectRes.Item1)
                return connectRes;

            await TeardownSessionAsync(session);
            string err = errBuf.ToString().Trim();
            return Tuple.Create(false, string.IsNullOrEmpty(connectRes.Item2)
                ? ("제어 소켓 연결 시간 초과" + (string.IsNullOrEmpty(err) ? "" : ": " + err))
                : connectRes.Item2);
        }

        private async Task<Tuple<bool, string>> ConnectLegacyVideoOnceAsync(string serial, string ver, string displayId, int avoidPort)
        {
            string scid = NewScid();
            var fwd = await TryForwardPortAsync(serial, scid, avoidPort);
            if (!fwd.Item1)
                return Tuple.Create(false, fwd.Item3);

            int port = fwd.Item2;
            var session = new ControlSession
            {
                SessionId = Interlocked.Increment(ref _nextSessionId),
                Serial = serial,
                LocalPort = port
            };

            string dispArg = string.IsNullOrWhiteSpace(displayId) ? "" : (" display_id=" + displayId);
            string shellCmd = string.Format(
                "CLASSPATH=" + RemoteServerJar + " app_process / com.genymobile.scrcpy.Server {0} scid={1} log_level=warn tunnel_forward=true video=true audio=false control=true clipboard_autosync=false cleanup=false max_fps=1 max_size=1024 video_bit_rate=100000 send_device_meta=false send_dummy_byte=true{2}",
                ver, scid, dispArg);

            var psi = new ProcessStartInfo
            {
                FileName = _adb.AdbPath,
                Arguments = string.Format("-s \"{0}\" shell {1}", serial, shellCmd),
                WorkingDirectory = _adb.ScrcpyDir,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            var errBuf = new StringBuilder();
            var proc = new Process { StartInfo = psi };
            proc.OutputDataReceived += (s, e) => { if (e.Data != null) errBuf.AppendLine(e.Data); };
            proc.ErrorDataReceived += (s, e) => { if (e.Data != null) errBuf.AppendLine(e.Data); };
            proc.Start();
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();
            session.ServerProc = proc;

            var connectRes = await Task.Run(() =>
            {
                for (int i = 0; i < 40; i++)
                {
                    Thread.Sleep(100);
                    if (proc.HasExited)
                        return Tuple.Create(false, "제어 서버가 종료됨: " + errBuf.ToString().Trim());

                    TcpClient vid = null;
                    TcpClient ctl = null;
                    try
                    {
                        vid = new TcpClient();
                        vid.NoDelay = true;
                        vid.Connect("127.0.0.1", port);
                        var vs = vid.GetStream();
                        vs.ReadTimeout = 1500;
                        int dummy = vs.ReadByte();
                        if (dummy < 0)
                        {
                            vid.Close();
                            continue;
                        }

                        ctl = new TcpClient();
                        ctl.NoDelay = true;
                        ctl.Connect("127.0.0.1", port);
                        var cs = ctl.GetStream();

                        byte[] meta = ReadExact(vs, 12);
                        if (meta == null)
                        {
                            ctl.Close();
                            vid.Close();
                            continue;
                        }

                        int vw = ReadInt32BE(meta, 4);
                        int vh = ReadInt32BE(meta, 8);

                        _noVideoMode = false;
                        if (vw > 0 && vw < 10000 && vh > 0 && vh < 10000)
                        {
                            _screenWidth = vw;
                            _screenHeight = vh;
                        }

                        vs.ReadTimeout = Timeout.Infinite;
                        session.VideoTcp = vid;
                        session.VideoStream = vs;
                        session.CtrlTcp = ctl;
                        session.CtrlStream = cs;
                        session.Active = true;
                        Volatile.Write(ref _session, session);

                        session.VideoDrainThread = new Thread(() => DrainVideoLoop(session)) { IsBackground = true };
                        session.VideoDrainThread.Start();

                        session.CtrlDrainThread = new Thread(() => DrainControlLoop(session)) { IsBackground = true };
                        session.CtrlDrainThread.Start();

                        session.SendThread = new Thread(() => SendLoop(session)) { IsBackground = true, Priority = ThreadPriority.Highest };
                        session.SendThread.Start();

                        return Tuple.Create(true, string.Format("멀티터치 제어 연결 완료 ({0}x{1}, display={2}, session={3})",
                            _screenWidth, _screenHeight, string.IsNullOrEmpty(displayId) ? "0" : displayId, session.SessionId));
                    }
                    catch
                    {
                        try { if (ctl != null) ctl.Close(); } catch { }
                        try { if (vid != null) vid.Close(); } catch { }
                    }
                }
                return Tuple.Create(false, "");
            });

            if (connectRes.Item1)
                return connectRes;

            await TeardownSessionAsync(session);
            string err = errBuf.ToString().Trim();
            return Tuple.Create(false, string.IsNullOrEmpty(connectRes.Item2)
                ? ("제어 소켓 연결 시간 초과" + (string.IsNullOrEmpty(err) ? "" : ": " + err))
                : connectRes.Item2);
        }

        private void AttachConnectedSessionForTest(TcpClient ctrlClient, int width, int height)
        {
            var prev = Interlocked.Exchange(ref _session, null);
            if (prev != null) StopSessionCore(prev);

            _screenWidth = width > 0 ? width : 1920;
            _screenHeight = height > 0 ? height : 1080;
            _noVideoMode = true;

            var session = new ControlSession
            {
                SessionId = Interlocked.Increment(ref _nextSessionId),
                Serial = "test",
                LocalPort = 0,
                CtrlTcp = ctrlClient,
                CtrlStream = ctrlClient.GetStream(),
                Active = true
            };
            Volatile.Write(ref _session, session);

            session.CtrlDrainThread = new Thread(() => DrainControlLoop(session)) { IsBackground = true };
            session.CtrlDrainThread.Start();

            session.SendThread = new Thread(() => SendLoop(session)) { IsBackground = true, Priority = ThreadPriority.Highest };
            session.SendThread.Start();
        }

        private void DrainVideoLoop(ControlSession s)
        {
            byte[] dump = new byte[4096];
            string faultReason = null;
            try
            {
                while (s.Active && !s.SendStop && s.VideoStream != null)
                {
                    int n = s.VideoStream.Read(dump, 0, dump.Length);
                    if (n <= 0)
                    {
                        faultReason = "비디오 드레인 스트림 종료 (EOF)";
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                faultReason = "비디오 드레인 오류: " + ex.Message;
            }
            if (faultReason != null && s.Active && !s.SendStop && !s.IsFaulted)
                FaultSession(s, faultReason);
        }

        private void DrainControlLoop(ControlSession s)
        {
            byte[] dump = new byte[4096];
            string faultReason = null;
            try
            {
                while (s.Active && !s.SendStop && s.CtrlStream != null)
                {
                    int n = s.CtrlStream.Read(dump, 0, dump.Length);
                    if (n <= 0)
                    {
                        faultReason = "제어 소켓 연결이 종료되었습니다 (EOF)";
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                faultReason = "제어 소켓 읽기 오류: " + ex.Message;
            }
            if (faultReason != null && s.Active && !s.SendStop && !s.IsFaulted)
                FaultSession(s, faultReason);
        }

        private static byte[] ReadExact(NetworkStream s, int count)
        {
            byte[] buf = new byte[count];
            int total = 0;
            while (total < count)
            {
                int n = s.Read(buf, total, count - total);
                if (n <= 0) return null;
                total += n;
            }
            return buf;
        }

        private void SendLoop(ControlSession s)
        {
            try
            {
                while (s.Active && !s.SendStop && !s.IsFaulted)
                {
                    QueuedPacket pkt = null;
                    lock (s.QueueLock)
                    {
                        if (s.Queue.Count > 0)
                        {
                            var first = s.Queue.First;
                            pkt = first.Value;
                            s.Queue.RemoveFirst();
                            if (pkt.IsMove && pkt.PointerId != 0)
                            {
                                LinkedListNode<QueuedPacket> tracked;
                                if (s.PendingMoveByPointer.TryGetValue(pkt.PointerId, out tracked) && ReferenceEquals(tracked, first))
                                    s.PendingMoveByPointer.Remove(pkt.PointerId);
                            }
                        }
                    }

                    if (pkt == null)
                    {
                        try { s.WakeSignal.WaitOne(200); } catch { break; }
                        continue;
                    }

                    if (pkt.Data != null && s.CtrlStream != null)
                    {
                        try
                        {
                            s.CtrlStream.Write(pkt.Data, 0, pkt.Data.Length);
                        }
                        finally
                        {
                            if (pkt.PooledTouchBuf) ReturnTouchBuf(pkt.Data);
                        }
                    }
                    else if (pkt.PooledTouchBuf)
                    {
                        ReturnTouchBuf(pkt.Data);
                    }
                }
            }
            catch (Exception ex)
            {
                if (s.Active && !s.SendStop && !s.IsFaulted)
                    FaultSession(s, "제어 소켓 쓰기 실패: " + ex.Message);
            }
        }

        private void EnqueuePacket(byte[] buf, bool isMove = false, long pointerId = 0, bool pooledTouchBuf = false)
        {
            var s = Volatile.Read(ref _session);
            if (s == null || !s.Active || s.SendStop || s.IsFaulted || buf == null)
            {
                if (pooledTouchBuf) ReturnTouchBuf(buf);
                return;
            }

            bool queueSaturated = false;
            byte[] evictedBuf = null;
            bool returnNew = false;
            lock (s.QueueLock)
            {
                if (!s.Active || s.SendStop || s.IsFaulted)
                {
                    returnNew = pooledTouchBuf;
                }
                else if (isMove)
                {
                    bool coalesced = false;
                    if (pointerId != 0)
                    {
                        LinkedListNode<QueuedPacket> existingMove;
                        if (s.PendingMoveByPointer.TryGetValue(pointerId, out existingMove))
                        {
                            // In-place coalesce keeps strict DOWN -> latest MOVE -> UP order with zero queue growth
                            if (existingMove.Value.PooledTouchBuf) evictedBuf = existingMove.Value.Data;
                            existingMove.Value.Data = buf;
                            existingMove.Value.PooledTouchBuf = pooledTouchBuf;
                            coalesced = true;
                        }
                    }
                    if (!coalesced)
                    {
                        if (s.Queue.Count >= ControlSession.MaxQueueSize)
                        {
                            returnNew = pooledTouchBuf; // Drop excess MOVE without blocking Hook thread
                        }
                        else
                        {
                            var node = s.Queue.AddLast(new QueuedPacket { Data = buf, IsMove = true, PointerId = pointerId, PooledTouchBuf = pooledTouchBuf });
                            if (pointerId != 0) s.PendingMoveByPointer[pointerId] = node;
                        }
                    }
                }
                else
                {
                    // Stop coalescing into earlier MOVEs once DOWN/UP arrives so DOWN->MOVE->UP order never swaps
                    if (pointerId != 0)
                        s.PendingMoveByPointer.Remove(pointerId);

                    if (s.Queue.Count >= ControlSession.MaxQueueSize)
                    {
                        queueSaturated = true;
                        returnNew = pooledTouchBuf;
                    }
                    else
                    {
                        s.Queue.AddLast(new QueuedPacket { Data = buf, IsMove = false, PointerId = pointerId, PooledTouchBuf = pooledTouchBuf });
                    }
                }
            }

            if (evictedBuf != null) ReturnTouchBuf(evictedBuf);
            if (returnNew)
            {
                ReturnTouchBuf(buf);
                if (queueSaturated)
                    FaultSession(s, "송신 큐 포화 (USB/Wi-Fi 응답 없음)");
                return;
            }
            if (evictedBuf != null) return;

            if (queueSaturated)
            {
                FaultSession(s, "송신 큐 포화 (USB/Wi-Fi 응답 없음)");
                return;
            }

            try { s.WakeSignal.Set(); } catch { }
        }

        private void FaultSession(ControlSession s, string reason)
        {
            if (s == null) return;
            if (Interlocked.CompareExchange(ref s.FaultedFlag, 1, 0) != 0) return;
            if (s.SendStop) return;

            s.Active = false;
            var cur = Volatile.Read(ref _session);
            if (ReferenceEquals(cur, s))
                Interlocked.CompareExchange(ref _session, null, s);

            int sid = s.SessionId;
            Task.Run(async () =>
            {
                await TeardownSessionAsync(s);
                var handler = ConnectionFaulted;
                if (handler != null)
                {
                    try { handler(sid, reason); } catch { }
                }
            });
        }

        // action: 0 = ACTION_DOWN, 1 = ACTION_UP, 2 = ACTION_MOVE
        public void InjectTouch(byte action, long pointerId, int normX, int normY)
        {
            if (!IsConnected) return;

            if (normX < 0) normX = 0; else if (normX > 10000) normX = 10000;
            if (normY < 0) normY = 0; else if (normY > 10000) normY = 10000;

            int sw = _screenWidth;
            int sh = _screenHeight;
            if (sw <= 0) sw = 1920;
            if (sh <= 0) sh = 1080;

            int px = (int)Math.Round(normX * (sw / 10000.0));
            int py = (int)Math.Round(normY * (sh / 10000.0));
            if (px >= sw) px = sw - 1;
            if (py >= sh) py = sh - 1;

            ushort pressure = (action == 1) ? (ushort)0 : (ushort)0xFFFF;

            // scrcpy INJECT_TOUCH_EVENT (32 bytes, big-endian, pooled zero-GC buffer)
            byte[] buf = RentTouchBuf();
            buf[0] = 2; // SC_CONTROL_MSG_TYPE_INJECT_TOUCH_EVENT
            buf[1] = action;
            WriteInt64BE(buf, 2, pointerId);
            WriteInt32BE(buf, 10, px);
            WriteInt32BE(buf, 14, py);
            WriteUInt16BE(buf, 18, (ushort)sw);
            WriteUInt16BE(buf, 20, (ushort)sh);
            WriteUInt16BE(buf, 22, pressure);
            WriteInt32BE(buf, 24, 0);
            WriteInt32BE(buf, 28, 0);

            EnqueuePacket(buf, action == 2, pointerId, true);
        }

        // SC_CONTROL_MSG_TYPE_INJECT_KEYCODE (type = 0, 14 bytes):
        // Common Android keycodes: KEYCODE_BACK=4, KEYCODE_ENTER=66, KEYCODE_DEL(Backspace)=67, KEYCODE_ESCAPE=111
        public void InjectKeycode(byte action, int androidKeycode, int metaState = 0)
        {
            if (!IsConnected) return;
            byte[] buf = new byte[14];
            buf[0] = 0; // TYPE_INJECT_KEYCODE
            buf[1] = action;
            WriteInt32BE(buf, 2, androidKeycode);
            WriteInt32BE(buf, 6, 0); // repeat
            WriteInt32BE(buf, 10, metaState);
            EnqueuePacket(buf);
        }

        public void PressReleaseKeycode(int androidKeycode, int metaState = 0)
        {
            InjectKeycode(0, androidKeycode, metaState);
            InjectKeycode(1, androidKeycode, metaState);
        }

        // SC_CONTROL_MSG_TYPE_BACK_OR_SCREEN_ON (type = 4, 2 bytes)
        public void InjectBackOrScreenOn(byte action)
        {
            if (!IsConnected) return;
            byte[] buf = new byte[2];
            buf[0] = 4; // TYPE_BACK_OR_SCREEN_ON
            buf[1] = action;
            EnqueuePacket(buf);
        }

        public void PressBackOrScreenOn()
        {
            InjectBackOrScreenOn(0);
            InjectBackOrScreenOn(1);
        }

        // SC_CONTROL_MSG_TYPE_INJECT_TEXT (type = 1): injects ASCII/UTF-8 text up to 300 bytes per message
        public bool InjectText(string text)
        {
            if (!IsConnected || string.IsNullOrEmpty(text)) return false;
            try
            {
                byte[] textBytes = Encoding.UTF8.GetBytes(text);
                byte[] buf = new byte[5 + textBytes.Length];
                buf[0] = 1; // TYPE_INJECT_TEXT
                WriteInt32BE(buf, 1, textBytes.Length);
                Buffer.BlockCopy(textBytes, 0, buf, 5, textBytes.Length);
                EnqueuePacket(buf);
                return true;
            }
            catch { }
            return false;
        }

        // SC_CONTROL_MSG_TYPE_SET_CLIPBOARD (type = 9): sends UTF-8 Korean/text directly to Android and pastes immediately!
        public bool SetClipboardAndPaste(string text)
        {
            if (!IsConnected || string.IsNullOrEmpty(text)) return false;
            try
            {
                byte[] textBytes = Encoding.UTF8.GetBytes(text);
                byte[] buf = new byte[14 + textBytes.Length];
                buf[0] = 9; // SC_CONTROL_MSG_TYPE_SET_CLIPBOARD
                // bytes 1..8: sequence = 0 (no ack)
                buf[9] = 1; // paste = true
                WriteInt32BE(buf, 10, textBytes.Length);
                Buffer.BlockCopy(textBytes, 0, buf, 14, textBytes.Length);
                EnqueuePacket(buf);
                return true;
            }
            catch { }
            return false;
        }

        // SC_CONTROL_MSG_TYPE_SET_DISPLAY_POWER (type = 10, 2 bytes: 0 = off, 1 = normal/on)
        public bool SetDisplayPower(bool on)
        {
            if (!IsConnected) return false;
            byte[] buf = new byte[2];
            buf[0] = 10; // SC_CONTROL_MSG_TYPE_SET_DISPLAY_POWER
            buf[1] = (byte)(on ? 1 : 0);
            EnqueuePacket(buf);
            return true;
        }

        private static int ReadInt32BE(byte[] b, int o)
        {
            return (b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3];
        }

        private static void WriteUInt16BE(byte[] b, int o, ushort v)
        {
            b[o] = (byte)(v >> 8);
            b[o + 1] = (byte)(v & 0xFF);
        }

        private static void WriteInt32BE(byte[] b, int o, int v)
        {
            b[o] = (byte)(v >> 24);
            b[o + 1] = (byte)(v >> 16);
            b[o + 2] = (byte)(v >> 8);
            b[o + 3] = (byte)(v & 0xFF);
        }

        private static void WriteInt64BE(byte[] b, int o, long v)
        {
            b[o] = (byte)(v >> 56);
            b[o + 1] = (byte)(v >> 48);
            b[o + 2] = (byte)(v >> 40);
            b[o + 3] = (byte)(v >> 32);
            b[o + 4] = (byte)(v >> 24);
            b[o + 5] = (byte)(v >> 16);
            b[o + 6] = (byte)(v >> 8);
            b[o + 7] = (byte)(v & 0xFF);
        }

        private void StopSessionCore(ControlSession s)
        {
            if (s == null) return;
            s.SendStop = true;
            s.Active = false;

            List<byte[]> orphaned = null;
            lock (s.QueueLock)
            {
                if (s.Queue.Count > 0)
                {
                    orphaned = new List<byte[]>(s.Queue.Count);
                    foreach (var q in s.Queue)
                    {
                        if (q.PooledTouchBuf && q.Data != null) orphaned.Add(q.Data);
                    }
                }
                s.Queue.Clear();
                s.PendingMoveByPointer.Clear();
            }
            if (orphaned != null)
            {
                for (int i = 0; i < orphaned.Count; i++) ReturnTouchBuf(orphaned[i]);
            }
            try { s.WakeSignal.Set(); } catch { }

            try { if (s.CtrlStream != null) s.CtrlStream.Dispose(); } catch { }
            try { if (s.CtrlTcp != null) s.CtrlTcp.Close(); } catch { }
            try { if (s.VideoStream != null) s.VideoStream.Dispose(); } catch { }
            try { if (s.VideoTcp != null) s.VideoTcp.Close(); } catch { }

            try
            {
                if (s.ServerProc != null && !s.ServerProc.HasExited)
                {
                    s.ServerProc.Kill();
                    try { s.ServerProc.WaitForExit(800); } catch { }
                }
            }
            catch { }

            try
            {
                if (s.SendThread != null && Thread.CurrentThread != s.SendThread && s.SendThread.IsAlive)
                    s.SendThread.Join(300);
            }
            catch { }
            try
            {
                if (s.CtrlDrainThread != null && Thread.CurrentThread != s.CtrlDrainThread && s.CtrlDrainThread.IsAlive)
                    s.CtrlDrainThread.Join(150);
            }
            catch { }
            try
            {
                if (s.VideoDrainThread != null && Thread.CurrentThread != s.VideoDrainThread && s.VideoDrainThread.IsAlive)
                    s.VideoDrainThread.Join(150);
            }
            catch { }

            try { s.WakeSignal.Dispose(); } catch { }
        }

        private async Task TeardownSessionAsync(ControlSession s)
        {
            if (s == null) return;
            StopSessionCore(s);
            if (!string.IsNullOrEmpty(s.Serial) && s.LocalPort > 0 && _adb.IsValid)
            {
                try
                {
                    await _adb.RunAsync(_adb.AdbPath, string.Format("-s \"{0}\" forward --remove tcp:{1}", s.Serial, s.LocalPort), 2000);
                }
                catch { }
            }
        }

        private async Task DisconnectLockedAsync()
        {
            var s = Interlocked.Exchange(ref _session, null);
            _noVideoMode = false;
            await TeardownSessionAsync(s);
        }

        public async Task DisconnectAsync()
        {
            await _connectLock.WaitAsync();
            try
            {
                await DisconnectLockedAsync();
            }
            finally
            {
                _connectLock.Release();
            }
        }

        public void Disconnect()
        {
            var s = Interlocked.Exchange(ref _session, null);
            _noVideoMode = false;
            StopSessionCore(s);
            if (s != null && !string.IsNullOrEmpty(s.Serial) && s.LocalPort > 0 && _adb.IsValid)
            {
                try
                {
                    _adb.RunAsync(_adb.AdbPath, string.Format("-s \"{0}\" forward --remove tcp:{1}", s.Serial, s.LocalPort), 2000);
                }
                catch { }
            }
        }

        public void Dispose()
        {
            Disconnect();
        }
    }
}
