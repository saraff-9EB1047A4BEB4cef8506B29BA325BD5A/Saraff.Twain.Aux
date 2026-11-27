using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace Saraff.Twain.Aux.Transport;

/// <summary>
/// Starts the host as the interactive desktop user (explorer.exe token) using
/// CreateProcessAsUser. Intended for Windows services / IIS / non-interactive processes.
/// </summary>
public sealed class ImpersonatedProcessTransport : IAuxTransport
{
    private const uint CreateUnicodeEnvironment = 0x00000400;
    private const uint CreateNoWindow = 0x08000000;
    private const uint StartfUseStdHandles = 0x00000100;
    private const uint StartfUseShowWindow = 0x00000001;
    private const uint HandleFlagInherit = 0x00000001;
    private const uint TokenAllAccess = 0x000F01FF;
    private const uint TokenAssignPrimary = 0x0001;
    private const uint TokenDuplicate = 0x0002;
    private const uint TokenQuery = 0x0008;
    private const uint TokenAdjustSessionId = 0x0100;
    private const uint TokenAdjustPrivileges = 0x0020;
    private const uint SePrivilegeEnabled = 0x00000002;
    private const int SecurityImpersonation = 2;
    private const int TokenPrimary = 1;
    private const int TokenSessionId = 12;
    private const uint WaitObject0 = 0;
    private const uint WaitTimeout = 0x102;
    private const int SwHide = 0;

    private readonly SafeProcessHandle _process;
    private readonly FileStream _input;
    private readonly FileStream _output;
    private readonly FileStream _error;
    private readonly Task _errorReader;
    private readonly StringBuilder _errorLog = new StringBuilder();
    private readonly object _errorSync = new object();
    private int _disposed;

    private ImpersonatedProcessTransport(
        SafeProcessHandle process,
        FileStream input,
        FileStream output,
        FileStream error,
        int processId)
    {
        this._process = process;
        this._input = input;
        this._output = output;
        this._error = error;
        this.ProcessId = processId;
        this._errorReader = Task.Run(this.ReadErrorAsync);
    }

    public Stream Input => this._input;

    public Stream Output => this._output;

    public int ProcessId { get; }

    public string ErrorLog
    {
        get
        {
            lock (this._errorSync)
            {
                return this._errorLog.ToString();
            }
        }
    }

    public static ImpersonatedProcessTransport Start(
        string fileName,
        string? workingDirectory = null,
        string? arguments = null,
        string? desktop = null)
    {
        var hostPath = Path.GetFullPath(fileName);
        if (!File.Exists(hostPath))
        {
            throw new FileNotFoundException("Host executable not found.", hostPath);
        }

        IntPtr token = IntPtr.Zero;
        IntPtr environment = IntPtr.Zero;
        IntPtr childStdin = IntPtr.Zero;
        IntPtr parentStdin = IntPtr.Zero;
        IntPtr parentStdout = IntPtr.Zero;
        IntPtr childStdout = IntPtr.Zero;
        IntPtr parentStderr = IntPtr.Zero;
        IntPtr childStderr = IntPtr.Zero;
        var info = new ProcessInformation();

        try
        {
            EnablePrivilege("SeAssignPrimaryTokenPrivilege");
            EnablePrivilege("SeIncreaseQuotaPrivilege");

            token = AcquireInteractiveToken();
            if (!CreateEnvironmentBlock(out environment, token, false))
            {
                environment = IntPtr.Zero;
            }

            var security = new SecurityAttributes
            {
                nLength = Marshal.SizeOf<SecurityAttributes>(),
                bInheritHandle = 1
            };

            CreateInheritablePipe(out childStdin, out parentStdin, ref security);
            CreateInheritablePipe(out childStdout, out parentStdout, ref security, childEndIsRead: false);
            CreateInheritablePipe(out childStderr, out parentStderr, ref security, childEndIsRead: false);

            var startup = new StartupInfo
            {
                cb = Marshal.SizeOf<StartupInfo>(),
                lpDesktop = desktop ?? "winsta0\\default",
                dwFlags = StartfUseStdHandles | StartfUseShowWindow,
                wShowWindow = SwHide,
                hStdInput = childStdin,
                hStdOutput = childStdout,
                hStdError = childStderr
            };

            var commandLine = "\"" + hostPath + "\"" +
                              (string.IsNullOrWhiteSpace(arguments) ? string.Empty : " " + arguments);
            var creationFlags = CreateUnicodeEnvironment | CreateNoWindow;

            if (!CreateProcessAsUser(
                    token,
                    hostPath,
                    commandLine,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    true,
                    creationFlags,
                    environment,
                    workingDirectory ?? Path.GetDirectoryName(hostPath),
                    ref startup,
                    out info))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "CreateProcessAsUser failed.");
            }

            CloseHandle(ref childStdin);
            CloseHandle(ref childStdout);
            CloseHandle(ref childStderr);
            CloseHandle(ref info.hThread);
            if (environment != IntPtr.Zero)
            {
                DestroyEnvironmentBlock(environment);
                environment = IntPtr.Zero;
            }

            CloseHandle(ref token);

            var process = new SafeProcessHandle(info.hProcess, ownsHandle: true);
            info.hProcess = IntPtr.Zero;

            var input = new FileStream(new SafeFileHandle(parentStdout, ownsHandle: true), FileAccess.Read, 81920, isAsync: false);
            parentStdout = IntPtr.Zero;
            var output = new FileStream(new SafeFileHandle(parentStdin, ownsHandle: true), FileAccess.Write, 81920, isAsync: false);
            parentStdin = IntPtr.Zero;
            var error = new FileStream(new SafeFileHandle(parentStderr, ownsHandle: true), FileAccess.Read, 81920, isAsync: false);
            parentStderr = IntPtr.Zero;

            return new ImpersonatedProcessTransport(process, input, output, error, info.dwProcessId);
        }
        catch
        {
            CloseHandle(ref info.hThread);
            CloseHandle(ref info.hProcess);
            CloseHandle(ref childStdin);
            CloseHandle(ref childStdout);
            CloseHandle(ref childStderr);
            CloseHandle(ref parentStdin);
            CloseHandle(ref parentStdout);
            CloseHandle(ref parentStderr);
            CloseHandle(ref token);
            if (environment != IntPtr.Zero)
            {
                DestroyEnvironmentBlock(environment);
                environment = IntPtr.Zero;
            }
            throw;
        }
    }

    public async Task<int> WaitForExitAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var wait = WaitForSingleObject(this._process, 250);
            if (wait == WaitObject0)
            {
                return GetExitCode(this._process);
            }

            if (wait != WaitTimeout)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "WaitForSingleObject failed.");
            }

            await Task.Yield();
        }
    }

    public void Kill()
    {
        try
        {
            if (WaitForSingleObject(this._process, 0) == WaitTimeout)
            {
                TerminateProcess(this._process, 1);
            }
        }
        catch
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref this._disposed, 1) != 0)
        {
            return;
        }

        try
        {
            this._output.Dispose();
        }
        catch
        {
        }

        try
        {
            if (WaitForSingleObject(this._process, 1000) == WaitTimeout)
            {
                TerminateProcess(this._process, 1);
            }
        }
        catch
        {
        }

        try
        {
            await Task.WhenAny(this._errorReader, Task.Delay(250)).ConfigureAwait(false);
        }
        catch
        {
        }

        this._input.Dispose();
        this._error.Dispose();
        this._process.Dispose();
    }

    private async Task ReadErrorAsync()
    {
        try
        {
            using var reader = new StreamReader(this._error, Encoding.UTF8, true, 81920);
            while (true)
            {
                var line = await reader.ReadLineAsync().ConfigureAwait(false);
                if (line is null)
                {
                    break;
                }

                lock (this._errorSync)
                {
                    if (this._errorLog.Length > 64 * 1024)
                    {
                        this._errorLog.Clear();
                    }

                    this._errorLog.AppendLine(line);
                }
            }
        }
        catch
        {
        }
    }

    private static IntPtr AcquireInteractiveToken()
    {
        var session = WTSGetActiveConsoleSessionId();
        if (session == uint.MaxValue)
        {
            throw new InvalidOperationException("There is no active console session.");
        }

        if (WTSQueryUserToken(session, out var sessionToken) && sessionToken != IntPtr.Zero)
        {
            return sessionToken;
        }

        using var explorer = FindExplorer(session);
        if (explorer is null)
        {
            throw new InvalidOperationException("Could not find explorer.exe for the active session.");
        }

        if (!OpenProcessToken(
                explorer.Handle,
                TokenDuplicate | TokenAssignPrimary | TokenQuery | TokenAdjustSessionId,
                out var sourceToken))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "OpenProcessToken failed.");
        }

        try
        {
            if (!DuplicateTokenEx(
                    sourceToken,
                    TokenAllAccess,
                    IntPtr.Zero,
                    SecurityImpersonation,
                    TokenPrimary,
                    out var primaryToken))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "DuplicateTokenEx failed.");
            }

            SetTokenInformation(primaryToken, TokenSessionId, ref session, sizeof(uint));
            return primaryToken;
        }
        finally
        {
            CloseHandle(sourceToken);
        }
    }

    private static Process? FindExplorer(uint session)
    {
        var processes = Process.GetProcessesByName("explorer");
        Process? fallback = null;
        foreach (var process in processes)
        {
            if (process.SessionId == (int)session)
            {
                foreach (var other in processes)
                {
                    if (!ReferenceEquals(other, process))
                    {
                        other.Dispose();
                    }
                }

                return process;
            }

            if (fallback is null)
            {
                fallback = process;
            }
            else
            {
                process.Dispose();
            }
        }

        return fallback;
    }

    private static void CreateInheritablePipe(
        out IntPtr childEnd,
        out IntPtr parentEnd,
        ref SecurityAttributes security,
        bool childEndIsRead = true)
    {
        var readEnd = IntPtr.Zero;
        var writeEnd = IntPtr.Zero;
        if (!CreatePipe(out readEnd, out writeEnd, ref security, 0))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "CreatePipe failed.");
        }

        childEnd = childEndIsRead ? readEnd : writeEnd;
        parentEnd = childEndIsRead ? writeEnd : readEnd;

        if (!SetHandleInformation(parentEnd, HandleFlagInherit, 0))
        {
            CloseHandle(ref readEnd);
            CloseHandle(ref writeEnd);
            throw new Win32Exception(Marshal.GetLastWin32Error(), "SetHandleInformation failed.");
        }
    }

    private static void EnablePrivilege(string name)
    {
        if (!OpenProcessToken(GetCurrentProcess(), TokenAdjustPrivileges | TokenQuery, out var token))
        {
            return;
        }

        try
        {
            if (LookupPrivilegeValue(null, name, out var luid))
            {
                var privileges = new TokenPrivileges
                {
                    PrivilegeCount = 1,
                    Luid = luid,
                    Attributes = SePrivilegeEnabled
                };
                AdjustTokenPrivileges(token, false, ref privileges, 0, IntPtr.Zero, IntPtr.Zero);
            }
        }
        finally
        {
            CloseHandle(token);
        }
    }

    private static int GetExitCode(SafeProcessHandle process)
    {
        return GetExitCodeProcess(process, out var exitCode) ? unchecked((int)exitCode) : -1;
    }

    private static void CloseHandle(ref IntPtr handle)
    {
        if (handle != IntPtr.Zero)
        {
            CloseHandle(handle);
            handle = IntPtr.Zero;
        }
    }

    private static void CloseHandle(IntPtr handle)
    {
        if (handle != IntPtr.Zero)
        {
            CloseHandleNative(handle);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SecurityAttributes
    {
        public int nLength;
        public IntPtr lpSecurityDescriptor;
        public int bInheritHandle;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int cb;
        public string? lpReserved;
        public string? lpDesktop;
        public string? lpTitle;
        public int dwX;
        public int dwY;
        public int dwXSize;
        public int dwYSize;
        public int dwXCountChars;
        public int dwYCountChars;
        public int dwFillAttribute;
        public uint dwFlags;
        public short wShowWindow;
        public short cbReserved2;
        public IntPtr lpReserved2;
        public IntPtr hStdInput;
        public IntPtr hStdOutput;
        public IntPtr hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public IntPtr hProcess;
        public IntPtr hThread;
        public int dwProcessId;
        public int dwThreadId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Luid
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TokenPrivileges
    {
        public int PrivilegeCount;
        public Luid Luid;
        public uint Attributes;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcessAsUser(
        IntPtr hToken,
        string? lpApplicationName,
        string lpCommandLine,
        IntPtr lpProcessAttributes,
        IntPtr lpThreadAttributes,
        bool bInheritHandles,
        uint dwCreationFlags,
        IntPtr lpEnvironment,
        string? lpCurrentDirectory,
        ref StartupInfo lpStartupInfo,
        out ProcessInformation lpProcessInformation);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CreatePipe(
        out IntPtr hReadPipe,
        out IntPtr hWritePipe,
        ref SecurityAttributes lpPipeAttributes,
        uint nSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetHandleInformation(IntPtr hObject, uint dwMask, uint dwFlags);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll", EntryPoint = "CloseHandle", SetLastError = true)]
    private static extern bool CloseHandleNative(IntPtr hObject);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WTSGetActiveConsoleSessionId();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(SafeProcessHandle hHandle, uint dwMilliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetExitCodeProcess(SafeProcessHandle hProcess, out uint lpExitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool TerminateProcess(SafeProcessHandle hProcess, uint uExitCode);

    [DllImport("wtsapi32.dll", SetLastError = true)]
    private static extern bool WTSQueryUserToken(uint sessionId, out IntPtr phToken);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool DuplicateTokenEx(
        IntPtr hExistingToken,
        uint dwDesiredAccess,
        IntPtr lpTokenAttributes,
        int impersonationLevel,
        int tokenType,
        out IntPtr phNewToken);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool SetTokenInformation(
        IntPtr tokenHandle,
        int tokenInformationClass,
        ref uint tokenInformation,
        int tokenInformationLength);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool LookupPrivilegeValue(string? lpSystemName, string lpName, out Luid lpLuid);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool AdjustTokenPrivileges(
        IntPtr tokenHandle,
        bool disableAllPrivileges,
        ref TokenPrivileges newState,
        int bufferLength,
        IntPtr previousState,
        IntPtr returnLength);

    [DllImport("userenv.dll", SetLastError = true)]
    private static extern bool CreateEnvironmentBlock(out IntPtr lpEnvironment, IntPtr hToken, bool bInherit);

    [DllImport("userenv.dll", SetLastError = true)]
    private static extern bool DestroyEnvironmentBlock(IntPtr lpEnvironment);

    private delegate void CloseHandleDelegate(IntPtr handle);
}
