using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using ClassroomScoreboard.Core;
using Microsoft.Win32;

namespace ClassroomScoreboard;

public partial class MainWindow : Window
{
    private const double HorizontalChrome = 32;
    private const double DefaultBoardScale = 0.94;
    private const double DefaultWindowHeight = 695;
    private const double RowFixedWidth = 26 + 74 + 18 + 12 + 44;
    private const double ShortcutSlotWidth = 64;
    private const double MinimumBoardWidth = 430;
    private const double MinimumScoreWidth = 68;

    public static readonly DependencyProperty BoardNameWidthProperty = DependencyProperty.Register(
        nameof(BoardNameWidth), typeof(double), typeof(MainWindow), new PropertyMetadata(106d));
    public static readonly DependencyProperty BoardScoreWidthProperty = DependencyProperty.Register(
        nameof(BoardScoreWidth), typeof(double), typeof(MainWindow), new PropertyMetadata(MinimumScoreWidth));

    public double BoardNameWidth => (double)GetValue(BoardNameWidthProperty);
    public double BoardScoreWidth => (double)GetValue(BoardScoreWidthProperty);

    private readonly ScoreboardViewModel model;
    private readonly DispatcherTimer placementTimer;
    private readonly SoundEffects sound = new();
    private IntPtr handle;
    private WindowPlacement? previousPlacement;
    private ScoreShortcut measuredShortcuts;
    private double normalDesignWidth;
    private bool ready;
    private bool closing;
    private bool closeSaved;
    private bool shutdownRecorded;

    public MainWindow(string directory)
    {
        placementTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(450) };
        placementTimer.Tick += (_, _) => StorePlacement();
        InitializeComponent();
        model = new(new StateStore(directory), Dispatcher);
        previousPlacement = model.Settings.Placement;
        DataContext = model;
        model.Feedback += PlayFeedback;
        model.PropertyChanged += ModelChanged;
    }

    public void Reveal()
    {
        if (WindowState == WindowState.Minimized)
            SystemCommands.RestoreWindow(this);
        Activate();
    }

    private void InitializeNativeWindow(object? sender, EventArgs e)
    {
        var source = (HwndSource)PresentationSource.FromVisual(this);
        handle = source.Handle;
        source.AddHook(NativeWindow.Hook);
    }

    private void FinishLoading(object sender, RoutedEventArgs e)
    {
        MeasureBoard();
        normalDesignWidth = BoardCanvas.Width;
        if (model.Settings.Placement is { } placement)
            NativeWindow.Restore(handle, placement with { Width = WindowWidthForBoard(placement) });
        else
            CenterDefaultWindow();
        SetBackground();
        StartupNotice.Visibility = model.Notice is null ? Visibility.Collapsed : Visibility.Visible;
        ResetShortcutBoxes();
        ready = true;
    }

    private void ModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(model.BackgroundLevel))
            SetBackground();
        if (e.PropertyName == nameof(model.Settings))
        {
            var placement = model.Settings.Placement;
            if (previousPlacement is not null && placement is null && ready)
            {
                placementTimer.Stop();
                if (WindowState != WindowState.Normal)
                    SystemCommands.RestoreWindow(this);
                CenterDefaultWindow();
                placementTimer.Stop();
            }
            previousPlacement = placement;
        }
        if (ready && (e.PropertyName == nameof(model.TeamCount) ||
            (e.PropertyName == nameof(model.Settings) && measuredShortcuts != model.Settings.Shortcuts.Visible)))
            RefreshBoardSize();
        if (e.PropertyName == nameof(model.Audio) && !model.Audio)
            sound.Stop();
    }

    private void CenterDefaultWindow()
    {
        normalDesignWidth = BoardCanvas.Width;
        NativeWindow.Center(handle, (int)Math.Ceiling(HorizontalChrome + BoardCanvas.Width * DefaultBoardScale),
            (int)DefaultWindowHeight, VisualTreeHelper.GetDpi(this).DpiScaleX);
    }

    private void RefreshBoardSize()
    {
        MeasureBoard();
        FitBoard();
        MatchWindowToBoard();
    }

    private void MeasureBoard()
    {
        // Measure unscaled labels so the same column widths work at every window size.
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var nameTypeface = new Typeface(FontFamily, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        var scoreTypeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        double TextWidth(string text, Typeface typeface, double size) =>
            new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, size, Brushes.White, dpi)
                .WidthIncludingTrailingWhitespace;

        var nameWidth = Math.Clamp(Math.Ceiling(model.Teams.Max(team => TextWidth(team.Name, nameTypeface, 35))) + 2, 106, 285);
        var scoreWidth = Math.Clamp(Math.Ceiling(model.Teams.Max(team =>
            TextWidth(team.Score.ToString(CultureInfo.CurrentCulture), scoreTypeface, 55))) + 3, MinimumScoreWidth, 220);
        SetValue(BoardNameWidthProperty, nameWidth);
        SetValue(BoardScoreWidthProperty, scoreWidth);
        measuredShortcuts = model.Settings.Shortcuts.Visible;
        var buttonCount = model.ShortcutOptions.Values.Count(option => option.IsShown);
        BoardCanvas.Width = Math.Max(MinimumBoardWidth,
            RowFixedWidth + nameWidth + scoreWidth + buttonCount * ShortcutSlotWidth + SystemParameters.VerticalScrollBarWidth + 4);
    }

    private double WindowWidthForBoard(WindowPlacement placement)
    {
        if (placement.BoardDesignWidth == BoardCanvas.Width)
            return placement.Width;

        var dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var scale = placement.BoardDesignWidth is double referenceWidth
            ? (placement.Width / dpi - HorizontalChrome) / referenceWidth
            : DefaultBoardScale;
        return Math.Round(Math.Max(MinWidth, HorizontalChrome + BoardCanvas.Width * scale) * dpi);
    }

    private void MatchWindowToBoard()
    {
        if (!ready || WindowState != WindowState.Normal || normalDesignWidth == BoardCanvas.Width ||
            NativeWindow.GetPlacement(handle) is not { } placement)
            return;

        var width = WindowWidthForBoard(placement with { BoardDesignWidth = normalDesignWidth });
        normalDesignWidth = BoardCanvas.Width;
        NativeWindow.Restore(handle, placement with { Width = width });
        PlacementChanged(this, EventArgs.Empty);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        if (ready)
            _ = Dispatcher.BeginInvoke(DispatcherPriority.Loaded, RefreshBoardSize);
    }

    private void SetBackground() => Shell.Background =
        new SolidColorBrush(Color.FromArgb((byte)Math.Round(model.BackgroundLevel * 255 / 100), 14, 24, 43));

    private void FitBoard(object sender, SizeChangedEventArgs e)
        => FitBoard();

    private void FitBoard()
    {
        if (BoardViewport.ActualWidth <= 0 || BoardViewport.ActualHeight <= 0 || !double.IsFinite(BoardCanvas.Width))
            return;

        const double sixRowsWithControls = 580;
        var widthScale = BoardViewport.ActualWidth / BoardCanvas.Width;
        var heightScale = BoardViewport.ActualHeight / sixRowsWithControls;
        // Keep card text readable on short displays; rows scroll under the fixed toolbar.
        var scale = Math.Min(widthScale, Math.Max(0.58, heightScale));
        BoardScale.ScaleX = BoardScale.ScaleY = scale;
        BoardCanvas.Height = BoardViewport.ActualHeight / scale;
    }

    private void PlacementChanged(object? sender, EventArgs e)
    {
        if (!ready || closing || WindowState != WindowState.Normal)
            return;
        placementTimer.Stop();
        placementTimer.Start();
    }

    private void StorePlacement()
    {
        placementTimer.Stop();
        if (handle != IntPtr.Zero && WindowState == WindowState.Normal && NativeWindow.GetPlacement(handle) is { } placement)
            model.SetPlacement(placement with { BoardDesignWidth = normalDesignWidth });
    }

    private void WindowStateChanged(object? sender, EventArgs e)
    {
        var maximized = WindowState == WindowState.Maximized;
        Shell.CornerRadius = new(maximized ? 0 : 16);
        MaximizeButton.Content = maximized ? "❐" : "□";
        System.Windows.Automation.AutomationProperties.SetName(MaximizeButton, maximized ? "還原視窗" : "最大化");
        PlacementChanged(sender, e);
        if (WindowState == WindowState.Normal)
            _ = Dispatcher.BeginInvoke(DispatcherPriority.Loaded, MatchWindowToBoard);
    }

    private void DragWindow(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
            ToggleMaximize(sender, e);
        else if (WindowState == WindowState.Normal)
            DragMove();
    }

    private void ToggleTopmost(object sender, RoutedEventArgs e) => model.Topmost = !model.Topmost;
    private void ToggleMaximize(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized)
            SystemCommands.RestoreWindow(this);
        else
        {
            StorePlacement();
            SystemCommands.MaximizeWindow(this);
        }
    }

    private void MinimizeWindow(object sender, RoutedEventArgs e)
    {
        StorePlacement();
        SystemCommands.MinimizeWindow(this);
    }

    private void CloseWindow(object sender, RoutedEventArgs e) => Close();

    private async void SaveBeforeClosing(object? sender, CancelEventArgs e)
    {
        if (closeSaved || !model.IsWritable)
        {
            sound.Stop();
            return;
        }

        e.Cancel = true;
        if (closing)
            return;

        closing = true;
        IsEnabled = false;
        try
        {
            StorePlacement();
            var save = await model.CloseAsync(!shutdownRecorded);
            shutdownRecorded = true;
            if (save.Error is not null)
            {
                MessageBox.Show(this, $"仍有異動未成功儲存，請排除問題後重試。\n\n{save.Error}",
                    "資料尚未儲存", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            closeSaved = true;
            _ = Dispatcher.BeginInvoke(Close);
        }
        finally
        {
            closing = false;
            IsEnabled = true;
        }
    }

    private void ScoreTeam(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: ShortcutOption option, Tag: TeamRow team })
            model.Score(team.Id, option.Shortcut);
    }

    private void EditName(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: TeamRow team } ||
            RowPart<TextBox>(team, "NameEditor") is not { } editor ||
            RowPart<TextBlock>(team, "TeamName") is not { } name)
            return;
        editor.Text = team.Name;
        editor.Visibility = Visibility.Visible;
        name.Visibility = Visibility.Hidden;
        editor.Focus();
        editor.SelectAll();
    }

    private void NameEditorKey(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox { DataContext: TeamRow team } editor || e.Key is not (Key.Enter or Key.Escape))
            return;
        e.Handled = true;
        if (e.Key == Key.Escape || model.Rename(team.Id, editor.Text))
            EndNameEdit(editor, team);
    }

    private void CancelNameOnBlur(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox { DataContext: TeamRow team, Visibility: Visibility.Visible } editor)
            EndNameEdit(editor, team);
    }

    private void EndNameEdit(TextBox editor, TeamRow team)
    {
        editor.Visibility = Visibility.Collapsed;
        if (RowPart<TextBlock>(team, "TeamName") is { } name)
            name.Visibility = Visibility.Visible;
    }

    private T? RowPart<T>(TeamRow team, string name) where T : FrameworkElement
    {
        if (TeamList.ItemContainerGenerator.ContainerFromItem(team) is not ContentPresenter presenter ||
            !ReferenceEquals(presenter.Content, team))
            return null;

        // Undo can restore a row before WPF's next layout pass applies its data template.
        presenter.ApplyTemplate();
        return FindRowPart<T>(presenter, name);
    }

    private static T? FindRowPart<T>(DependencyObject parent, string name) where T : FrameworkElement
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T element && element.Name == name)
                return element;
            if (FindRowPart<T>(child, name) is { } match)
                return match;
        }
        return null;
    }

    private void ResetShortcutBoxes()
    {
        CustomAddBox.Text = model.Settings.Shortcuts.CustomAdd.ToString(CultureInfo.InvariantCulture);
        CustomDeductBox.Text = model.Settings.Shortcuts.CustomDeduct.ToString(CultureInfo.InvariantCulture);
    }

    private void ShortcutKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ApplyShortcuts();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            ResetShortcutBoxes();
            model.InputStatus = "";
            e.Handled = true;
        }
    }

    private void ShortcutLostFocus(object sender, KeyboardFocusChangedEventArgs e) => ApplyShortcuts();

    private void ApplyShortcuts()
    {
        if (!int.TryParse(CustomAddBox.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var add) ||
            !int.TryParse(CustomDeductBox.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var deduct) ||
            !ScoreShortcuts.IsValidAmount(add) || !ScoreShortcuts.IsValidAmount(deduct))
        {
            model.InputStatus = "自訂分值請填入 1 至 9999 的整數，扣分欄填入要扣除的分值。";
            return;
        }
        model.InputStatus = "";
        model.SetCustomShortcuts(add, deduct);
    }

    private void OpenData(object sender, RoutedEventArgs e)
    {
        try
        {
            if (model.IsWritable)
                Directory.CreateDirectory(model.DirectoryPath);
            Process.Start(new ProcessStartInfo(model.DirectoryPath) { UseShellExecute = true });
        }
        catch (Exception exception) when (StateStore.IsFileError(exception) || exception is Win32Exception)
        {
            model.InputStatus = "無法開啟資料目錄：" + exception.Message;
        }
    }

    private void ExportHistory(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = $"課堂操作紀錄-{DateTime.Now:yyyyMMdd}" };
        if (dialog.ShowDialog(this) != true)
            return;
        try
        {
            HistoryCsv.Write(dialog.FileName, model.HistoryView.Cast<HistoryRow>());
            model.InputStatus = "已匯出目前篩選的紀錄。";
        }
        catch (Exception exception) when (StateStore.IsFileError(exception))
        {
            model.InputStatus = "無法匯出：" + exception.Message;
        }
    }

    private void PreviewAudio(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string kind } && Enum.TryParse<OperationKind>(kind, out var operation))
            sound.Play(operation, model.Settings.Volume);
    }

    private void PlayFeedback(Operation operation)
    {
        if (operation.Kind is not (OperationKind.AddPoints or OperationKind.DeductPoints or OperationKind.Reset or OperationKind.Undo))
            return;
        var settings = model.Settings;
        if (settings.Animate)
            foreach (var change in operation.Changes)
            {
                var team = model.Teams.FirstOrDefault(row => row.Id == change.TeamId);
                if (team is not null)
                    AnimateTeam(team, operation.Kind, change.Delta, settings.Intensity);
            }

        if (settings.Audio && (operation.Kind != OperationKind.Reset || settings.ResetAudio) &&
            (operation.Kind != OperationKind.Undo || settings.UndoAudio))
            sound.Play(operation.Kind, settings.Volume);
    }

    private void AnimateTeam(TeamRow team, OperationKind kind, long? delta, Motion intensity)
    {
        if (RowPart<Border>(team, "Pulse") is not { } pulse ||
            RowPart<Border>(team, "ChangeBadge") is not { } badge ||
            RowPart<TextBlock>(team, "ChangeText") is not { } label ||
            RowPart<TextBlock>(team, "TeamScore") is not { } score)
            return;
        var (color, text) = kind switch
        {
            OperationKind.AddPoints => (Color.FromRgb(100, 246, 160), $"+{delta}"),
            OperationKind.DeductPoints => (Color.FromRgb(255, 125, 148), $"−{-delta}"),
            OperationKind.Undo => (Color.FromRgb(130, 198, 255), "還原"),
            _ => (Color.FromRgb(255, 215, 128), "歸零")
        };

        var factor = intensity switch { Motion.Subtle => 0.65, Motion.Lively => 1.4, _ => 1.0 };
        var duration = TimeSpan.FromMilliseconds(940);
        var brush = new SolidColorBrush(color);
        pulse.BorderBrush = brush;
        pulse.Effect = new DropShadowEffect { Color = color, BlurRadius = 12 * factor, ShadowDepth = 0, Opacity = 0.75 };
        badge.Background = brush;
        label.Text = text;
        var scale = (ScaleTransform)score.RenderTransform;
        var position = (TranslateTransform)badge.RenderTransform;
        if (scale.IsFrozen)
            score.RenderTransform = scale = new ScaleTransform();
        if (position.IsFrozen)
            badge.RenderTransform = position = new TranslateTransform();
        pulse.BeginAnimation(OpacityProperty, new DoubleAnimation(Math.Min(1, 0.85 * factor), 0, duration));
        badge.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, duration) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } });
        position.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -22 * factor, duration));
        foreach (var property in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty })
            scale.BeginAnimation(property, new DoubleAnimation(1 + (kind == OperationKind.DeductPoints ? -0.15 : 0.16) * factor,
                1, TimeSpan.FromMilliseconds(370)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }
}
