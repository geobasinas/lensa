using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using Forms = System.Windows.Forms;

namespace Lensa;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstanceMutex;
    private HwndSource? _hotkeySource;
    private OverlayWindow? _overlayWindow;
    private Forms.NotifyIcon? _trayIcon;
    private bool _isDrawingMode;

    protected override void OnStartup(StartupEventArgs e)
    {
        _singleInstanceMutex = new Mutex(true, "Lensa_SingleInstance_Mutex", out var createdNew);
        if (!createdNew)
        {
            Shutdown();
            return;
        }

        base.OnStartup(e);

        _overlayWindow = new OverlayWindow();
        _overlayWindow.ScreenshotCaptured += OnScreenshotCaptured;
        _overlayWindow.StatusNotification += (title, message) =>
            _trayIcon?.ShowBalloonTip(2000, $"Lensa — {title}", message, Forms.ToolTipIcon.Info);
        _overlayWindow.OverlayClosed += OnOverlayClosed;

        InitializeTrayIcon();
        RegisterGlobalHotkeys();
    }

    private void InitializeTrayIcon()
    {
        var menu = TrayUi.BuildContextMenu(
            onToggleDrawing: ToggleDrawingMode,
            onOpenFolder: OpenCapturesFolder,
            onToggleStartup: StartupManager.SetEnabled,
            isStartupEnabled: StartupManager.IsEnabled(),
            onExit: Shutdown);

        _trayIcon = new Forms.NotifyIcon
        {
            Icon = TrayUi.CreateAppIcon(),
            Text = "Lensa — Press Alt+Shift+D to draw",
            ContextMenuStrip = menu,
            Visible = true
        };

        _trayIcon.MouseClick += (_, args) =>
        {
            if (args.Button == Forms.MouseButtons.Left)
                ToggleDrawingMode();
        };
    }

    private void RegisterGlobalHotkeys()
    {
        var parameters = new HwndSourceParameters("LensaHotkeyHost")
        {
            Width = 0,
            Height = 0,
            PositionX = 0,
            PositionY = 0,
            WindowStyle = 0
        };

        _hotkeySource = new HwndSource(parameters);
        _hotkeySource.AddHook(WndProc);

        var registered = NativeMethods.RegisterHotKey(
            _hotkeySource.Handle,
            NativeMethods.HOTKEY_TOGGLE_ID,
            NativeMethods.MOD_ALT | NativeMethods.MOD_SHIFT | NativeMethods.MOD_NOREPEAT,
            NativeMethods.VK_D);

        if (!registered)
        {
            _trayIcon?.ShowBalloonTip(
                3000,
                "Lensa",
                "Could not register Alt+Shift+D (already in use by another app). Use the tray icon instead.",
                Forms.ToolTipIcon.Warning);
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY)
        {
            var id = wParam.ToInt32();
            if (id == NativeMethods.HOTKEY_TOGGLE_ID)
            {
                ToggleDrawingMode();
                handled = true;
            }
            else if (id == NativeMethods.HOTKEY_CLEAR_ID && _isDrawingMode)
            {
                _overlayWindow?.ClearAndClose();
                handled = true;
            }
            else if (id == NativeMethods.HOTKEY_CLICKTHROUGH_ID && _isDrawingMode)
            {
                _overlayWindow?.ToggleClickThrough();
                handled = true;
            }
        }
        return IntPtr.Zero;
    }

    private async void ToggleDrawingMode()
    {
        if (_overlayWindow == null)
            return;

        if (!_isDrawingMode)
        {
            _isDrawingMode = true;
            if (_hotkeySource != null)
            {
                NativeMethods.RegisterHotKey(
                    _hotkeySource.Handle,
                    NativeMethods.HOTKEY_CLEAR_ID,
                    NativeMethods.MOD_SHIFT | NativeMethods.MOD_NOREPEAT,
                    NativeMethods.VK_ESCAPE);
                NativeMethods.RegisterHotKey(
                    _hotkeySource.Handle,
                    NativeMethods.HOTKEY_CLICKTHROUGH_ID,
                    NativeMethods.MOD_ALT | NativeMethods.MOD_SHIFT | NativeMethods.MOD_NOREPEAT,
                    NativeMethods.VK_P);
            }
            _overlayWindow.ShowOnActiveMonitor();
        }
        else
        {
            await _overlayWindow.CaptureAndCloseAsync();
        }
    }

    private void OnOverlayClosed()
    {
        _isDrawingMode = false;
        if (_hotkeySource != null)
        {
            NativeMethods.UnregisterHotKey(_hotkeySource.Handle, NativeMethods.HOTKEY_CLEAR_ID);
            NativeMethods.UnregisterHotKey(_hotkeySource.Handle, NativeMethods.HOTKEY_CLICKTHROUGH_ID);
        }
    }

    private void OnScreenshotCaptured(string filePath)
    {
        var fileName = Path.GetFileName(filePath);
        _trayIcon?.ShowBalloonTip(
            2000,
            "Lensa — Captured",
            $"Copied to clipboard & saved {fileName}",
            Forms.ToolTipIcon.Info);
    }

    private static void OpenCapturesFolder()
    {
        Directory.CreateDirectory(ScreenCaptureService.SaveDirectory);
        Process.Start(new ProcessStartInfo
        {
            FileName = ScreenCaptureService.SaveDirectory,
            UseShellExecute = true
        });
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_hotkeySource != null)
        {
            NativeMethods.UnregisterHotKey(_hotkeySource.Handle, NativeMethods.HOTKEY_TOGGLE_ID);
            NativeMethods.UnregisterHotKey(_hotkeySource.Handle, NativeMethods.HOTKEY_CLEAR_ID);
            NativeMethods.UnregisterHotKey(_hotkeySource.Handle, NativeMethods.HOTKEY_CLICKTHROUGH_ID);
            _hotkeySource.RemoveHook(WndProc);
            _hotkeySource.Dispose();
        }

        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }

        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }
}
