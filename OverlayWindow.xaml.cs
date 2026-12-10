using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Lensa;

public partial class OverlayWindow : Window
{
    private static readonly int[] ThicknessPresets = [2, 4, 6, 8, 12, 16];

    private enum ActionKind { Add, Remove, Move }

    private sealed record CanvasAction(UIElement Element, ActionKind Kind, double Dx = 0, double Dy = 0);

    private readonly List<CanvasAction> _undoStack = new();
    private readonly List<CanvasAction> _redoStack = new();
    private DrawingTool _currentTool = DrawingTool.Pen;
    private DrawingTool _previousTool = DrawingTool.Pen;
    private System.Windows.Media.Color _currentColor = System.Windows.Media.Color.FromRgb(0xEF, 0x44, 0x44);
    private int _strokeThickness = 4;
    private int _nextStepNumber = 1;
    private bool _isClickThrough;
    private bool _isLoupePinned;

    // Active drawing state
    private bool _isDrawing;
    private System.Windows.Point _startPoint;
    private readonly List<System.Windows.Point> _freehandPoints = new();
    private System.Windows.Shapes.Path? _activePath;
    private Line? _activeLine;
    private System.Windows.Shapes.Rectangle? _activeRect;
    private Ellipse? _activeEllipse;
    private System.Windows.Controls.TextBox? _activeTextBox;

    // Toolbar dragging state
    private bool _isDraggingToolbar;
    private System.Windows.Point _toolbarDragOffset;

    // Active monitor physical bounds & DPI scale for accurate capture
    private System.Drawing.Rectangle _monitorPhysicalBounds;
    private double _dpiScaleX = 1.0;
    private double _dpiScaleY = 1.0;
    private bool _isCapturing;

    public event Action<string>? ScreenshotCaptured;
    public event Action<string, string>? StatusNotification;
    public event Action? OverlayClosed;

    public OverlayWindow()
    {
        InitializeComponent();
    }

    public void ShowOnActiveMonitor()
    {
        NativeMethods.GetCursorPos(out var cursorPt);
        var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(cursorPt.X, cursorPt.Y));
        _monitorPhysicalBounds = screen.Bounds;

        var hMonitor = NativeMethods.MonitorFromPoint(cursorPt, NativeMethods.MONITOR_DEFAULTTONEAREST);
        _dpiScaleX = 1.0;
        _dpiScaleY = 1.0;
        if (NativeMethods.GetDpiForMonitor(hMonitor, 0, out var dpiX, out var dpiY) == 0 && dpiX > 0 && dpiY > 0)
        {
            _dpiScaleX = dpiX / 96.0;
            _dpiScaleY = dpiY / 96.0;
        }

        Left = _monitorPhysicalBounds.Left / _dpiScaleX;
        Top = _monitorPhysicalBounds.Top / _dpiScaleY;
        Width = _monitorPhysicalBounds.Width / _dpiScaleX;
        Height = _monitorPhysicalBounds.Height / _dpiScaleY;

        ClearAnnotations();
        ClearEditSelection();
        HideSelectionOverlay();
        HideLoupe();
        ColorPickerPopup.IsOpen = false;
        SetClickThrough(false);
        if (_currentTool is DrawingTool.RegionCapture or DrawingTool.OcrCopy)
            SelectTool(DrawingTool.Pen);
        FloatingToolbar.Visibility = Visibility.Visible;

        Show();
        Activate();
        Focus();

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            var toolbarWidth = FloatingToolbar.ActualWidth;
            var left = Math.Max(16, (Width - toolbarWidth) / 2.0);
            FloatingToolbar.Margin = new Thickness(left, 24, 0, 0);
        });
    }

    public async Task CaptureAndCloseAsync(System.Drawing.Rectangle? customPhysicalBounds = null)
    {
        if (_isCapturing || !IsVisible)
            return;

        _isCapturing = true;
        try
        {
            CommitActiveTextBox();
            ClearEditSelection();
            HideSelectionOverlay();
            HideLoupe();
            ColorPickerPopup.IsOpen = false;
            SetClickThrough(false);
            FloatingToolbar.Visibility = Visibility.Collapsed;

            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
            await Task.Delay(50);

            var captureBounds = customPhysicalBounds ?? _monitorPhysicalBounds;
            var savedPath = ScreenCaptureService.CaptureAndSave(captureBounds);

            ClearAnnotations();
            Hide();
            ScreenshotCaptured?.Invoke(savedPath);
            OverlayClosed?.Invoke();
        }
        catch (Exception ex)
        {
            StatusNotification?.Invoke("Capture Failed", ex.Message);
        }
        finally
        {
            FloatingToolbar.Visibility = Visibility.Visible;
            _isCapturing = false;
        }
    }

    public void ClearAndClose()
    {
        CommitActiveTextBox(cancel: true);
        HideSelectionOverlay();
        HideLoupe();
        ColorPickerPopup.IsOpen = false;
        SetClickThrough(false);
        ClearAnnotations();
        Hide();
        OverlayClosed?.Invoke();
    }

    public void ToggleClickThrough() => SetClickThrough(!_isClickThrough);

    public void SetClickThrough(bool enabled)
    {
        _isClickThrough = enabled;
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            var exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
            if (enabled)
                NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE, exStyle | NativeMethods.WS_EX_TRANSPARENT);
            else
                NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE, exStyle & ~NativeMethods.WS_EX_TRANSPARENT);
        }

        FloatingToolbar.Opacity = enabled ? 0.5 : 1.0;
        ClickThroughBanner.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        var styleKey = enabled ? "ActiveToolButtonStyle" : "ToolButtonStyle";
        ClickThroughButton.Style = (Style)FindResource(styleKey);
    }

    private void ClearAnnotations()
    {
        DrawingCanvas.Children.Clear();
        _undoStack.Clear();
        _redoStack.Clear();
        _nextStepNumber = 1;
        UpdateHistoryButtonStates();
    }

    private void UpdateHistoryButtonStates()
    {
        UndoButton.IsEnabled = _undoStack.Count > 0;
        RedoButton.IsEnabled = _redoStack.Count > 0;
        ClearCanvasButton.IsEnabled = DrawingCanvas.Children.Count > 0;
    }

    private void SetThickness(int value)
    {
        _strokeThickness = Math.Clamp(value, 1, 24);
        ThicknessText.Text = _strokeThickness.ToString();
        ApplyStyleToSelectedShape(thickness: _strokeThickness);
    }

    private void SelectTool(DrawingTool tool)
    {
        CommitActiveTextBox();
        ClearEditSelection();
        HideSelectionOverlay();
        if (tool == DrawingTool.Eyedropper && _currentTool != DrawingTool.Eyedropper)
            _previousTool = _currentTool;
        _currentTool = tool;

        var defaultStyle = (Style)FindResource("ToolButtonStyle");
        var activeStyle = (Style)FindResource("ActiveToolButtonStyle");

        MoveButton.Style = tool == DrawingTool.Move ? activeStyle : defaultStyle;
        EditButton.Style = tool == DrawingTool.Edit ? activeStyle : defaultStyle;
        PenButton.Style = tool == DrawingTool.Pen ? activeStyle : defaultStyle;
        HighlighterButton.Style = tool == DrawingTool.Highlighter ? activeStyle : defaultStyle;
        LineButton.Style = tool == DrawingTool.Line ? activeStyle : defaultStyle;
        ArrowButton.Style = tool == DrawingTool.Arrow ? activeStyle : defaultStyle;
        RectangleButton.Style = tool == DrawingTool.Rectangle ? activeStyle : defaultStyle;
        EllipseButton.Style = tool == DrawingTool.Ellipse ? activeStyle : defaultStyle;
        TextButton.Style = tool == DrawingTool.Text ? activeStyle : defaultStyle;
        StepBadgeButton.Style = tool == DrawingTool.StepBadge ? activeStyle : defaultStyle;
        RulerButton.Style = tool == DrawingTool.Ruler ? activeStyle : defaultStyle;
        EyedropperButton.Style = tool == DrawingTool.Eyedropper ? activeStyle : defaultStyle;
        EraserButton.Style = tool == DrawingTool.Eraser ? activeStyle : defaultStyle;
        OcrButton.Style = tool == DrawingTool.OcrCopy ? activeStyle : defaultStyle;
        RegionCaptureButton.Style = tool == DrawingTool.RegionCapture ? activeStyle : defaultStyle;

        DrawingCanvas.Cursor = tool switch
        {
            DrawingTool.Text => System.Windows.Input.Cursors.IBeam,
            DrawingTool.Move => System.Windows.Input.Cursors.Hand,
            DrawingTool.Edit => System.Windows.Input.Cursors.Arrow,
            _ => System.Windows.Input.Cursors.Cross
        };
    }

    private void HideSelectionOverlay()
    {
        SelectionRect.Visibility = Visibility.Collapsed;
        SelectionSizeBadge.Visibility = Visibility.Collapsed;
    }
}
