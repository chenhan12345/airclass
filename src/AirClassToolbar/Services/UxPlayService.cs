using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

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
    private Process? _mdnsProc;
    private JobObject? _job;
    private StreamWriter? _logWriter;
    private string _lastLogLine = "";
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
        if (settings.EnableHls) args.Append(" -hls");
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
        psi.Environment["GST_PLUGIN_SYSTEM_PATH"] = "";
        psi.Environment["GST_REGISTRY"] = Path.Combine(baseDir, "core", "gst-registry.bin");
        psi.Environment["LANG"] = "en_US.UTF-8";
        string curPath = Environment.GetEnvironmentVariable("PATH") ?? "";
        psi.Environment["PATH"] = $"{binDir};{curPath}";

        lock (_sync)
        {
            try
            {
                _job = new JobObject();

                string mdnsExe = Path.Combine(binDir, "mDNSResponder.exe");
                if (Process.GetProcessesByName("mDNSResponder").Length == 0 && File.Exists(mdnsExe))
                {
                    try
                    {
                        var mpsi = new ProcessStartInfo
                        {
                            FileName = mdnsExe,
                            WorkingDirectory = binDir,
                            UseShellExecute = true,
                            Verb = "runas",
                            WindowStyle = ProcessWindowStyle.Hidden
                        };
                        Process.Start(mpsi);
                        System.Threading.Thread.Sleep(500);
                    }
                    catch { }
                }

                try
                {
                    Directory.CreateDirectory(logDir);
                    _lastLogLine = "";
                    _logWriter = new StreamWriter(logPath, append: false, new UTF8Encoding(false)) { AutoFlush = true };
                    _logWriter.WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] Start: \"{exePath}\" {args}");
                    _logWriter.WriteLine($"WorkingDirectory: {binDir}");
                }
                catch { _logWriter = null; }

                var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
                proc.OutputDataReceived += (_, e) => HandleOutput("OUT", e.Data);
                proc.ErrorDataReceived += (_, e) => HandleOutput("ERR", e.Data);
                proc.Exited += (_, _) =>
                {
                    if (ReferenceEquals(_proc, proc))
                    {
                        string detail = string.IsNullOrEmpty(_lastLogLine) ? "uxplay.exe 已結束" : $"uxplay.exe 已結束：{_lastLogLine}";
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
            _lastLogLine = line.Trim();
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
            if (_mdnsProc != null)
            {
                try
                {
                    if (!_mdnsProc.HasExited) _mdnsProc.Kill(entireProcessTree: true);
                }
                catch { }
                try { _mdnsProc.Dispose(); } catch { }
                _mdnsProc = null;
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
