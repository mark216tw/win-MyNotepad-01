using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace MyNotepad.Services;

public sealed record LaunchRequest(List<string> FilePaths, int? GoToLine);

public sealed class SingleInstanceService : IDisposable
{
    private const uint AsfwAny = unchecked((uint)-1);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeServerProcessId(SafeHandle pipe, out uint serverProcessId);

    private readonly string _mutexName;
    private readonly string _pipeName;
    private Mutex? _mutex;
    private CancellationTokenSource? _cts;
    private Task? _serverTask;

    public bool IsPrimaryInstance { get; private set; }

    public event Action<LaunchRequest>? LaunchRequestReceived;

    public SingleInstanceService(string? instanceKey = null)
    {
        var key = instanceKey ?? $"MyNotepad_{Environment.UserName}";
        _mutexName = $@"Local\{key}_Mutex";
        _pipeName = $"{key}_Pipe";
    }

    public bool TryAcquirePrimary()
    {
        _mutex = new Mutex(initiallyOwned: true, _mutexName, out var createdNew);
        IsPrimaryInstance = createdNew;
        return createdNew;
    }

    public void StartListening()
    {
        if (!IsPrimaryInstance)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        _serverTask = Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await using var server = new NamedPipeServerStream(
                        _pipeName,
                        PipeDirection.In,
                        NamedPipeServerStream.MaxAllowedServerInstances,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

                    await server.WaitForConnectionAsync(token).ConfigureAwait(false);

                    using var reader = new StreamReader(server, Encoding.UTF8);
                    var json = await reader.ReadToEndAsync(token).ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(json))
                    {
                        var request = JsonSerializer.Deserialize(json, AppJsonContext.Default.LaunchRequest);
                        if (request is not null)
                        {
                            LaunchRequestReceived?.Invoke(request);
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("Transient named pipe listener error.", ex);
                }
            }
        }, token);
    }

    public bool SendArgsToPrimary(string[] args, int timeoutMs = 2000)
    {
        var request = ParseArgs(args);
        var json = JsonSerializer.Serialize(request, AppJsonContext.Default.LaunchRequest);

        try
        {
            using var client = new NamedPipeClientStream(".", _pipeName, PipeDirection.Out);
            client.Connect(timeoutMs);

            GrantForegroundPermission(client);

            using var writer = new StreamWriter(client, new UTF8Encoding(false));
            writer.Write(json);
            writer.Flush();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void GrantForegroundPermission(NamedPipeClientStream client)
    {
        try
        {
            if (GetNamedPipeServerProcessId(client.SafePipeHandle, out var serverPid) && serverPid != 0)
            {
                if (AllowSetForegroundWindow(serverPid))
                {
                    return;
                }
            }

            AllowSetForegroundWindow(AsfwAny);
        }
        catch
        {
            // Best-effort foreground handoff to the primary instance
        }
    }

    public static LaunchRequest ParseArgs(string[] args)
    {
        var files = new List<string>();
        int? lineNumber = null;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (string.IsNullOrWhiteSpace(arg))
            {
                continue;
            }

            if (arg.StartsWith("-n", StringComparison.OrdinalIgnoreCase) && arg.Length > 2)
            {
                if (int.TryParse(arg[2..], out var parsed) && parsed > 0)
                {
                    lineNumber = parsed;
                    continue;
                }
            }

            if (arg.Equals("-n", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                if (int.TryParse(args[i + 1], out var parsed) && parsed > 0)
                {
                    lineNumber = parsed;
                    i++;
                    continue;
                }
            }

            if (!arg.StartsWith('-'))
            {
                try
                {
                    files.Add(Path.GetFullPath(arg));
                }
                catch
                {
                    files.Add(arg);
                }
            }
        }

        return new LaunchRequest(files, lineNumber);
    }

    public void Dispose()
    {
        try
        {
            _cts?.Cancel();
            _serverTask?.Wait(TimeSpan.FromMilliseconds(250));
        }
        catch
        {
            // Ignore cancellation errors on shutdown
        }

        _cts?.Dispose();
        _cts = null;

        if (_mutex is not null)
        {
            if (IsPrimaryInstance)
            {
                try
                {
                    _mutex.ReleaseMutex();
                }
                catch
                {
                    // Ignore release error on shutdown
                }
            }

            _mutex.Dispose();
            _mutex = null;
        }
    }
}
