using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace DragonPet;

internal sealed record QuotaWindow(string Label, double? Remaining, DateTimeOffset? Reset);
internal sealed record AccountStatus(IReadOnlyList<QuotaWindow> Windows, string Source);
internal static class ChatStatus
{
    public static async Task<AccountStatus> ReadAccountAsync(CancellationToken cancellation)
    {
        try
        {
            string? executable = FindCodex();
            if (executable is null) return new([], "未找到 Codex CLI");
            var info = new ProcessStartInfo(executable, "app-server")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = new UTF8Encoding(false),
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            };
            using var server = new Process { StartInfo = info };
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            timeout.CancelAfter(TimeSpan.FromSeconds(12));
            try
            {
                server.Start();
                server.ErrorDataReceived += (_, _) => { };
                server.BeginErrorReadLine();
                var token = timeout.Token;
                await server.StandardInput.WriteLineAsync(
                    """{"id":1,"method":"initialize","params":{"clientInfo":{"name":"dragon_pet","title":"GPT 桌宠","version":"0.1.0"}}}""".AsMemory(), token);
                await server.StandardInput.FlushAsync(token);
                await ReadResponseAsync(server, 1, token);
                await server.StandardInput.WriteLineAsync("""{"method":"initialized"}""".AsMemory(), token);
                await server.StandardInput.WriteLineAsync(
                    """{"id":2,"method":"account/read","params":{"refreshToken":false}}""".AsMemory(), token);
                await server.StandardInput.FlushAsync(token);
                var status = await ReadResponseAsync(server, 2, token);
                if (!status.TryGetProperty("account", out var account) || account.ValueKind != JsonValueKind.Object ||
                    PropertyString(account, "type") != "chatgpt")
                    return new([], "Codex 尚未使用 ChatGPT 账号登录");
                await server.StandardInput.WriteLineAsync("""{"id":3,"method":"account/rateLimits/read"}""".AsMemory(), token);
                await server.StandardInput.FlushAsync(token);
                var windows = ParseQuota(await ReadResponseAsync(server, 3, token));
                return new(windows, windows.Count > 0 ? "ChatGPT 账号 · 来源为 Codex" : "此账号暂未返回可显示的额度");
            }
            finally
            {
                try { if (!server.HasExited) server.Kill(entireProcessTree: true); }
                catch (Exception error) when (error is InvalidOperationException or Win32Exception) { }
            }
        }
        catch (Exception error) when (error is IOException or InvalidOperationException or Win32Exception
            or UnauthorizedAccessException or OperationCanceledException or JsonException)
        {
            return new([], "暂时无法读取 Codex 账号额度");
        }
    }

    private static string? FindCodex()
    {
        foreach (var path in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            if (string.IsNullOrWhiteSpace(path)) continue;
            string candidate = Path.Combine(Environment.ExpandEnvironmentVariables(path.Trim('"')), "codex.exe");
            if (Path.IsPathFullyQualified(candidate) && File.Exists(candidate)) return candidate;
        }
        string home = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string npm = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string[] installed =
        [
            Path.Combine(npm, "npm", "node_modules", "@openai", "codex", "node_modules", "@openai",
                "codex-win32-x64", "vendor", "x86_64-pc-windows-msvc", "codex", "codex.exe"),
            Path.Combine(home, "Microsoft", "WinGet", "Links", "codex.exe")
        ];
        foreach (var candidate in installed)
            if (File.Exists(candidate)) return candidate;
        foreach (var process in Process.GetProcessesByName("Codex"))
        {
            using (process)
            {
                try
                {
                    if (process.MainModule?.FileName is not string entry) continue;
                    string directory = Path.GetDirectoryName(entry)!;
                    string appServer = Path.Combine(directory, "resources", "codex.exe");
                    if (File.Exists(appServer)) return appServer;
                    if (directory.EndsWith("\\resources", StringComparison.OrdinalIgnoreCase)) return entry;
                }
                catch (Exception error) when (error is InvalidOperationException or Win32Exception) { }
            }
        }
        return null;
    }

    private static async Task<JsonElement> ReadResponseAsync(Process server, int id, CancellationToken token)
    {
        while (await server.StandardOutput.ReadLineAsync(token) is string line)
        {
            using var json = JsonDocument.Parse(line);
            var root = json.RootElement;
            if (!root.TryGetProperty("id", out var reply) || reply.ValueKind != JsonValueKind.Number ||
                !reply.TryGetInt32(out int actual) || actual != id) continue;
            if (root.TryGetProperty("result", out var result)) return result.Clone();
            break;
        }
        throw new IOException("Codex did not return a result for request " + id);
    }

    internal static IReadOnlyList<QuotaWindow> ParseQuota(JsonElement result)
    {
        var windows = new List<QuotaWindow>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (result.TryGetProperty("rateLimitsByLimitId", out var buckets) && buckets.ValueKind == JsonValueKind.Object)
            foreach (var bucket in buckets.EnumerateObject()) AddBucket(bucket.Name, bucket.Value);
        if (result.TryGetProperty("rateLimits", out var primary))
            AddBucket(PropertyString(primary, "limitId") ?? "codex", primary);
        return windows;

        void AddBucket(string id, JsonElement bucket)
        {
            if (bucket.ValueKind != JsonValueKind.Object || !ids.Add(id)) return;
            string name = PropertyString(bucket, "limitName") ?? (id == "codex" ? "用量额度" : id);
            AddWindow("primary", "短时");
            AddWindow("secondary", "长期");

            void AddWindow(string key, string fallback)
            {
                if (!bucket.TryGetProperty(key, out var window) || window.ValueKind != JsonValueKind.Object) return;
                double? remaining = null;
                if (window.TryGetProperty("usedPercent", out var used) && used.ValueKind == JsonValueKind.Number &&
                    used.TryGetDouble(out double number) && number >= 0)
                    remaining = Math.Clamp(100 - number, 0, 100);
                DateTimeOffset? reset = null;
                if (window.TryGetProperty("resetsAt", out var date) && date.ValueKind == JsonValueKind.Number &&
                    date.TryGetInt64(out long seconds) && seconds is > 0 and <= 253402300799)
                    reset = DateTimeOffset.FromUnixTimeSeconds(seconds);
                if (remaining is null && reset is null) return;
                string period = fallback;
                if (window.TryGetProperty("windowDurationMins", out var duration) && duration.ValueKind == JsonValueKind.Number &&
                    duration.TryGetInt32(out int minutes) && minutes > 0)
                {
                    period = minutes % 1440 == 0 ? $"{minutes / 1440} 天" :
                        minutes % 60 == 0 ? $"{minutes / 60} 小时" : $"{minutes} 分钟";
                }
                windows.Add(new(name + " · " + period, remaining, reset));
            }
        }
    }

    private static string? PropertyString(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString() : null;
}

internal static class NativeMethods
{
    private const uint MoveOnly = 0x0001 | 0x0004 | 0x0010 | 0x0200;
    private const uint NoWindowPosChanging = 0x0400;

    [StructLayout(LayoutKind.Sequential)]
    public struct Point { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rectangle { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public Rectangle Monitor, Work; public int Flags; }

    [DllImport("user32.dll")] public static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint handle, out Rectangle rect);
    [DllImport("user32.dll")] private static extern nint MonitorFromPoint(Point point, uint flags);
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint handle, uint flags);
    [DllImport("user32.dll")] private static extern nint MonitorFromRect(in Rectangle rect, uint flags);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int metric);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(nint hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] private static extern int SetWindowLong(nint hwnd, int index, int value);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool SetWindowPos(nint handle, nint after,
        int x, int y, int width, int height, uint flags);
    public static bool StaysOnCurrentMonitor(nint handle, int x, int y)
    {
        if (!GetWindowRect(handle, out var current)) return false;
        const uint nearestMonitor = 2;
        nint monitor = MonitorFromWindow(handle, nearestMonitor);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (monitor == 0 || !GetMonitorInfo(monitor, ref info)) return false;
        int width = current.Right - current.Left, height = current.Bottom - current.Top;
        int overlapWidth = Math.Max(0, Math.Min(x + width, info.Monitor.Right) - Math.Max(x, info.Monitor.Left));
        int overlapHeight = Math.Max(0, Math.Min(y + height, info.Monitor.Bottom) - Math.Max(y, info.Monitor.Top));
        // Allow the transparent margins off-screen while keeping DPI handoffs out of the fast path.
        return (long)overlapWidth * overlapHeight * 4 > (long)width * height * 3;
    }

    public static bool MoveWindow(nint handle, int x, int y, bool? sameMonitor = null)
    {
        // Retain the notification that lets WPF synchronize a move that can also change the DPI.
        uint flags = (sameMonitor ?? StaysOnCurrentMonitor(handle, x, y)) ? MoveOnly | NoWindowPosChanging : MoveOnly;
        return SetWindowPos(handle, 0, x, y, 0, 0, flags);
    }

    internal static bool IsOnWindowMonitor(nint handle, System.Windows.Rect bounds)
    {
        var rect = new Rectangle { Left = (int)Math.Floor(bounds.Left), Top = (int)Math.Floor(bounds.Top),
            Right = (int)Math.Ceiling(bounds.Right), Bottom = (int)Math.Ceiling(bounds.Bottom) };
        const uint nearest = 2;
        return MonitorFromWindow(handle, nearest) == MonitorFromRect(in rect, nearest);
    }

    internal static bool PlaceWindow(nint handle, System.Windows.Point origin, System.Windows.Size size)
    {
        const uint noSize = 0x0001;
        return SetWindowPos(handle, 0, (int)Math.Round(origin.X), (int)Math.Round(origin.Y),
            (int)Math.Ceiling(size.Width), (int)Math.Ceiling(size.Height), MoveOnly & ~noSize);
    }

    public static bool IsLeftButtonDown() => (GetAsyncKeyState(GetSystemMetrics(23) == 0 ? 0x01 : 0x02) & 0x8000) != 0;

    public static void AvoidActivation(nint handle)
    {
        const int extendedStyle = -20;
        const int noActivate = 0x08000000;
        SetWindowLong(handle, extendedStyle, GetWindowLong(handle, extendedStyle) | noActivate);
    }

    public static void MakeClickThrough(nint handle)
    {
        const int extendedStyle = -20;
        const int noActivate = 0x08000000;
        const int transparent = 0x00000020;
        SetWindowLong(handle, extendedStyle, GetWindowLong(handle, extendedStyle) | noActivate | transparent);
    }

    public static System.Drawing.Rectangle WorkArea(int x, int y) => MonitorBounds(x, y, true);

    public static System.Drawing.Rectangle DisplayArea(int x, int y) => MonitorBounds(x, y, false);

    public static int DesktopBottom() => GetSystemMetrics(77) + GetSystemMetrics(79);

    private static System.Drawing.Rectangle MonitorBounds(int x, int y, bool workArea)
    {
        nint monitor = MonitorFromPoint(new Point { X = x, Y = y }, 2);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info)) return new(0, 0, 1024, 768);
        Rectangle area = workArea ? info.Work : info.Monitor;
        return System.Drawing.Rectangle.FromLTRB(area.Left, area.Top, area.Right, area.Bottom);
    }

    public static System.Drawing.Rectangle? WindowBounds(nint handle) =>
        GetWindowRect(handle, out var rect) && rect.Right > rect.Left && rect.Bottom > rect.Top
            ? System.Drawing.Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom) : null;

    public static System.Windows.Size? WindowSize(nint handle) =>
        WindowBounds(handle) is { } rect ? new(rect.Width, rect.Height) : null;
}
