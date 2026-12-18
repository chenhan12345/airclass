using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace AirClassToolbar.Services;

public enum UxPlayState
{
    Stopped,
    Standby,
    Connected,
    Error
}

public sealed class UxPlayService : IDisposable
{
    private static readonly Regex PinRegex = new(@"(?:PIN[^0-9]{0,20}|pin\s*code[:\s]*)(\d{4})\b|\b(\d{4})\b[^0-9]{0,15}PIN", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private Process? _proc;
    private JobObject? _job;
    private StreamWriter? _logWriter;
    private readonly Queue<string> _recentLines = new();
    private readonly object _sync = new();

    public UxPlayState State { get; private set; } = UxPlayState.Stopped;
    public string LastMessage { get; private set; } = "";

    public event Action<UxPlayState, string>? StateChanged;
    public event Action<string>? PinDetected;
    public event Action? Connected;

    public void Start(AppSettings settings)
    {
        Stop();

        string baseDir = AppContext.BaseDirectory;
        string binDir = Path.Combine(baseDir, "core", "bin");
        string exePath = Path.Combine(binDir, "uxplay.exe");
        string gstPluginPath = Path.Combine(baseDir, "core", "lib", "gstreamer-1.0");
        string gioModulesPath = Path.Combine(baseDir, "core", "lib", "gio", "modules");
        string gstScannerPath = Path.Combine(baseDir, "core", "libexec", "gstreamer-1.0", "gst-plugin-scanner.exe");
        string glibSchemasPath = Path.Combine(baseDir, "core", "share", "glib-2.0", "schemas");
        string sslCertFile = Path.Combine(baseDir, "core", "ssl", "cert.pem");
        string logDir = Path.Combine(baseDir, "logs");
        string logPath = Path.Combine(logDir, "uxplay.log");

        if (!File.Exists(exePath))
        {
            SetState(UxPlayState.Error, "找不到 core\\bin\\uxplay.exe");
            return;
        }

        string safeName = settings.DeviceName.Replace("\"", "").Trim();
        if (string.IsNullOrEmpty(safeName))
            safeName = $"AirClass-{Environment.MachineName}";

        var args = new StringBuilder();
        args.Append($"-n \"{safeName}\"");
        if (settings.EnableHls)
        {
            args.Append(settings.UseHlsPlaybin2 ? " -hls 2" : " -hls");
            args.Append(" -lang zh-TW:zh-Hant:zh:en");
        }
        args.Append(" -vs d3d11videosink");
        if (settings.EnablePin) args.Append(" -pin");
        if (settings.AutoFullscreen) args.Append(" -fs");

        var psi = new ProcessStartInfo
        {
            FileName = exePath,
            Arguments = args.ToString(),
            WorkingDirectory = binDir,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        psi.Environment["GST_PLUGIN_PATH"] = gstPluginPath;
        psi.Environment["GST_PLUGIN_PATH_1_0"] = gstPluginPath;
        psi.Environment["GST_PLUGIN_SYSTEM_PATH"] = "";
        psi.Environment["GST_PLUGIN_SYSTEM_PATH_1_0"] = "";
        if (File.Exists(gstScannerPath))
        {
            psi.Environment["GST_PLUGIN_SCANNER"] = gstScannerPath;
            psi.Environment["GST_PLUGIN_SCANNER_1_0"] = gstScannerPath;
        }
        if (Directory.Exists(gioModulesPath))
        {
            psi.Environment["GIO_EXTRA_MODULES"] = gioModulesPath;
        }
        if (Directory.Exists(glibSchemasPath))
        {
            psi.Environment["GSETTINGS_SCHEMA_DIR"] = glibSchemasPath;
        }
        if (File.Exists(sslCertFile))
        {
            psi.Environment["SSL_CERT_FILE"] = sslCertFile;
            psi.Environment["GTLS_SYSTEM_CA_FILE"] = sslCertFile;
        }
        psi.Environment["GST_REGISTRY"] = Path.Combine(baseDir, "core", "gst-registry.bin");
        psi.Environment["LANG"] = "en_US.UTF-8";
        string curPath = Environment.GetEnvironmentVariable("PATH") ?? "";
        psi.Environment["PATH"] = $"{binDir};{curPath}";

        lock (_sync)
        {
            try
            {
                _job = new JobObject();

                try
                {
                    Directory.CreateDirectory(logDir);
                    _recentLines.Clear();
                    _logWriter = new StreamWriter(logPath, append: false, new UTF8Encoding(false)) { AutoFlush = true };
                    _logWriter.WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] Start: \"{exePath}\" {args}");
                    _logWriter.WriteLine($"WorkingDirectory: {binDir}");
                }
                catch { _logWriter = null; }

                EnsureMdnsResponderReady(binDir);

                var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
                proc.OutputDataReceived += (_, e) => HandleOutput("OUT", e.Data);
                proc.ErrorDataReceived += (_, e) => HandleOutput("ERR", e.Data);
                proc.Exited += (_, _) =>
                {
                    if (ReferenceEquals(_proc, proc))
                    {
                        string detail;
                        lock (_sync)
                        {
                            detail = _recentLines.Count == 0
                                ? "uxplay.exe 已結束"
                                : $"uxplay.exe 已結束：{string.Join(" | ", _recentLines)}";
                        }
                        SetState(UxPlayState.Error, detail);
                    }
                };

                if (!proc.Start())
                {
                    SetState(UxPlayState.Error, "無法啟動 uxplay.exe");
                    return;
                }

                _job.AddProcess(proc);
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();
                _proc = proc;
                SetState(UxPlayState.Standby, $"待命中：{safeName}");
            }
            catch (Exception ex)
            {
                SetState(UxPlayState.Error, ex.Message);
            }
        }
    }

    private void HandleOutput(string stream, string? line)
    {
        if (string.IsNullOrWhiteSpace(line)) return;

        lock (_sync)
        {
            _recentLines.Enqueue(line.Trim());
            while (_recentLines.Count > 4)
            {
                _recentLines.Dequeue();
            }
            try
            {
                _logWriter?.WriteLine($"[{DateTime.Now:HH:mm:ss}][{stream}] {line}");
            }
            catch { }
        }

        var m = PinRegex.Match(line);
        if (m.Success)
        {
            string pin = !string.IsNullOrEmpty(m.Groups[1].Value) ? m.Groups[1].Value : m.Groups[2].Value;
            if (!string.IsNullOrEmpty(pin))
            {
                PinDetected?.Invoke(pin);
            }
        }

        if (line.Contains("raop_rtp_mirror", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("Begin streaming", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("connection from", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("Authenticated", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("d3d11", StringComparison.OrdinalIgnoreCase))
        {
            SetState(UxPlayState.Connected, "已連線投影中");
            Connected?.Invoke();
        }
        else if (line.Contains("Connection closed", StringComparison.OrdinalIgnoreCase) ||
                 line.Contains("teardown", StringComparison.OrdinalIgnoreCase) ||
                 line.Contains("client disconnected", StringComparison.OrdinalIgnoreCase))
        {
            SetState(UxPlayState.Standby, "待命中");
        }
    }

    private void EnsureMdnsResponderReady(string binDir)
    {
        if (IsMdnsRunning())
        {
            WriteLog("Bonjour / mDNSResponder 已在背景執行，沿用現有服務（不重複啟動）。");
            return;
        }

        string mdnsExe = Path.Combine(binDir, "mDNSResponder.exe");
        string serviceState = QueryBonjourServiceState();
        WriteLog($"目前 mDNSResponder 未執行，Bonjour Service 狀態：{serviceState}");

        // 1. 若系統已註冊 Bonjour Service（例如已執行過環境設定或安裝過 iTunes），嘗試直接啟動服務
        if (serviceState != "NOT_FOUND")
        {
            try
            {
                var scStart = Process.Start(new ProcessStartInfo
                {
                    FileName = "sc.exe",
                    Arguments = "start \"Bonjour Service\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                scStart?.WaitForExit(3000);
            }
            catch { }

            if (WaitForMdnsReady(2000))
            {
                WriteLog("已透過 sc start 啟動 Bonjour Service 並確認就緒。");
                Thread.Sleep(500);
                return;
            }

            // 可能需要管理員權限才能啟動服務
            try
            {
                var scAdmin = Process.Start(new ProcessStartInfo
                {
                    FileName = "sc.exe",
                    Arguments = "start \"Bonjour Service\"",
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden
                });
                scAdmin?.WaitForExit(5000);
            }
            catch (Exception ex)
            {
                WriteLog($"以系統管理員啟動 Bonjour Service 失敗：{ex.Message}");
            }

            if (WaitForMdnsReady(2000))
            {
                WriteLog("已以管理員權限啟動 Bonjour Service 並確認就緒。");
                Thread.Sleep(500);
                return;
            }
        }

        // 2. 若 Bonjour Service 不存在或指向失效路徑，使用 core\bin\mDNSResponder.exe -install 註冊並啟動
        if (File.Exists(mdnsExe))
        {
            try
            {
                WriteLog($"嘗試執行 \"{mdnsExe}\" -install ...");
                var mpsi = new ProcessStartInfo
                {
                    FileName = mdnsExe,
                    Arguments = "-install",
                    WorkingDirectory = binDir,
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                using var installProc = Process.Start(mpsi);
                installProc?.WaitForExit(8000);
            }
            catch (Exception ex)
            {
                WriteLog($"mDNSResponder.exe -install 失敗：{ex.Message}");
            }

            if (WaitForMdnsReady(2500))
            {
                WriteLog("mDNSResponder.exe -install 成功，等待 500ms 讓 IPC 就緒。");
                Thread.Sleep(500);
                return;
            }
        }

        WriteLog("警告：mDNSResponder 仍未就緒，uxplay.exe 可能會回報 -65563 (ServiceNotRunning)。請以系統管理員執行 01_第一次使用請先執行_環境設定.bat。");
    }

    private static bool IsMdnsRunning()
    {
        return Process.GetProcessesByName("mDNSResponder").Length > 0;
    }

    private static bool WaitForMdnsReady(int timeoutMs)
    {
        int waited = 0;
        while (waited < timeoutMs)
        {
            if (IsMdnsRunning()) return true;
            Thread.Sleep(250);
            waited += 250;
        }
        return IsMdnsRunning();
    }

    private static string QueryBonjourServiceState()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo
            {
                FileName = "sc.exe",
                Arguments = "query \"Bonjour Service\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });
            if (p == null) return "UNKNOWN";
            string output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(2000);
            if (p.ExitCode != 0) return "NOT_FOUND";
            if (output.Contains("RUNNING", StringComparison.OrdinalIgnoreCase)) return "RUNNING";
            if (output.Contains("STOPPED", StringComparison.OrdinalIgnoreCase)) return "STOPPED";
            return "OTHER";
        }
        catch
        {
            return "UNKNOWN";
        }
    }

    private void WriteLog(string message)
    {
        try
        {
            _logWriter?.WriteLine($"[{DateTime.Now:HH:mm:ss}][SYS] {message}");
        }
        catch { }
    }

    private void SetState(UxPlayState state, string msg)
    {
        State = state;
        LastMessage = msg;
        StateChanged?.Invoke(state, msg);
    }

    public void Stop()
    {
        lock (_sync)
        {
            if (_proc != null)
            {
                try
                {
                    if (!_proc.HasExited) _proc.Kill(entireProcessTree: true);
                }
                catch { }
                try { _proc.Dispose(); } catch { }
                _proc = null;
            }
            if (_job != null)
            {
                try { _job.Dispose(); } catch { }
                _job = null;
            }
            if (_logWriter != null)
            {
                try { _logWriter.Dispose(); } catch { }
                _logWriter = null;
            }
            State = UxPlayState.Stopped;
        }
    }

    public void Dispose() => Stop();
}
