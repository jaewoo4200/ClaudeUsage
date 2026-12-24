using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>
/// Whether anybody can see the desktop, and which windows Windows hides without closing them, for
/// example on another virtual desktop. Lives as long as the app.
/// </summary>
internal sealed class ScreenState
{
    private const uint EventObjectCloaked = 0x8017;
    private const uint EventObjectUncloaked = 0x8018;
    private const uint DwmwaCloaked = 14;
    private const uint DeviceNotifyCallback = 2;
    private const uint DisplayIsOff = 0;
    private static readonly Guid ConsoleDisplayState = new("6fe69556-704a-47a0-8f24-c28d936fda47");
    private static readonly Lazy<ScreenState> Shared = new(Connect);

    private static ScreenState? _replacement;

    private readonly Func<nint, bool> _isCloaked;
    private WinEventCallback? _windowCallback;
    private PowerCallback? _powerCallback;
    private bool _isLocked;
    private bool _isDisconnected;
    private bool _isSuspended;
    private bool _isDisplayOff;

    internal ScreenState(Func<nint, bool> isCloaked)
    {
        _isCloaked = isCloaked;
    }

    private delegate void WinEventCallback(
        nint hook, uint eventId, nint window, int objectId, int childId, uint thread, uint time);

    private delegate uint PowerCallback(nint context, uint type, nint setting);

    /// <summary>
    /// Use it first on the UI thread, which delivers the window events. Tests set their own state,
    /// because they also run while the display of the PC is off.
    /// </summary>
    public static ScreenState Current
    {
        get => _replacement ?? Shared.Value;
        internal set => _replacement = value;
    }

    /// <summary>Raised on any thread.</summary>
    public event EventHandler? Changed;

    public bool IsViewable => !Volatile.Read(ref _isLocked)
        && !Volatile.Read(ref _isDisconnected)
        && !Volatile.Read(ref _isSuspended)
        && !Volatile.Read(ref _isDisplayOff);

    public bool IsCloaked(nint window) => _isCloaked(window);

    internal void OnSessionSwitch(SessionSwitchReason reason)
    {
        switch (reason)
        {
            case SessionSwitchReason.SessionLock:
                Set(ref _isLocked, true);
                break;
            case SessionSwitchReason.SessionUnlock:
                Set(ref _isLocked, false);
                break;
            case SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect:
                Set(ref _isDisconnected, true);
                break;
            case SessionSwitchReason.ConsoleConnect or SessionSwitchReason.RemoteConnect:
                Set(ref _isDisconnected, false);
                break;
        }
    }

    internal void OnPowerModeChanged(PowerModes mode)
    {
        if (mode is PowerModes.Suspend or PowerModes.Resume)
        {
            Set(ref _isSuspended, mode == PowerModes.Suspend);
        }
    }

    internal void OnDisplayStateChanged(uint state) => Set(ref _isDisplayOff, state == DisplayIsOff);

    internal void OnWindowCloakChanged() => Changed?.Invoke(this, EventArgs.Empty);

    private void Set(ref bool field, bool value)
    {
        if (Volatile.Read(ref field) == value)
        {
            return;
        }

        Volatile.Write(ref field, value);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static ScreenState Connect()
    {
        var state = new ScreenState(QueryCloaked);
        SystemEvents.SessionSwitch += (_, e) => state.OnSessionSwitch(e.Reason);
        SystemEvents.PowerModeChanged += (_, e) => state.OnPowerModeChanged(e.Mode);
        state.WatchWindows();
        state.WatchDisplay();
        return state;
    }

    // Without this hook, only a change of visibility or window state would tell that a window went
    // to another desktop. A failure therefore costs power but breaks nothing.
    private void WatchWindows()
    {
        _windowCallback = (_, _, _, objectId, _, _, _) =>
        {
            if (objectId == 0)
            {
                OnWindowCloakChanged();
            }
        };
        _ = SetWinEventHook(
            EventObjectCloaked,
            EventObjectUncloaked,
            0,
            _windowCallback,
            (uint)Environment.ProcessId,
            0,
            0);
    }

    private void WatchDisplay()
    {
        _powerCallback = (_, _, setting) =>
        {
            if (setting != 0)
            {
                var change = Marshal.PtrToStructure<PowerBroadcastSetting>(setting);
                if (change.Setting == ConsoleDisplayState)
                {
                    OnDisplayStateChanged(change.Data);
                }
            }

            return 0;
        };
        var recipient = new PowerSubscription
        {
            Callback = Marshal.GetFunctionPointerForDelegate(_powerCallback),
        };
        var setting = ConsoleDisplayState;
        _ = PowerSettingRegisterNotification(ref setting, DeviceNotifyCallback, ref recipient, out _);
    }

    private static bool QueryCloaked(nint window) =>
        DwmGetWindowAttribute(window, DwmwaCloaked, out var cloaked, sizeof(uint)) == 0 && cloaked != 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerSubscription
    {
        public nint Callback;
        public nint Context;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerBroadcastSetting
    {
        public Guid Setting;
        public uint DataLength;
        public uint Data;
    }

    [DllImport("user32.dll")]
    private static extern nint SetWinEventHook(
        uint firstEvent, uint lastEvent, nint module, WinEventCallback callback, uint process, uint thread, uint flags);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint window, uint attribute, out uint value, int size);

    [DllImport("powrprof.dll")]
    private static extern uint PowerSettingRegisterNotification(
        ref Guid setting, uint flags, ref PowerSubscription recipient, out nint registration);
}
