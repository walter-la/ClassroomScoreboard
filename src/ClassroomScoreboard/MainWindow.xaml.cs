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
    private readonly ScoreboardViewModel model;
    private readonly DispatcherTimer placementTimer;
    private readonly SoundEffects sound = new();
    private IntPtr handle;
    private WindowPlacement? previousPlacement;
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
        if (model.Settings.Placement is { } placement)
            NativeWindow.Restore(handle, placement);
        else
            NativeWindow.Center(handle, 990, 695, VisualTreeHelper.GetDpi(this).DpiScaleX);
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
                NativeWindow.Center(handle, 990, 695, VisualTreeHelper.GetDpi(this).DpiScaleX);
                placementTimer.Stop();
            }
            previousPlacement = placement;
        }
        if (e.PropertyName == nameof(model.Audio) && !model.Audio)
            sound.Stop();
    }

    private void SetBackground() => Shell.Background =
        new SolidColorBrush(Color.FromArgb((byte)Math.Round(model.BackgroundLevel * 255 / 100), 14, 24, 43));

    private void FitBoard(object sender, SizeChangedEventArgs e)
    {
        if (BoardViewport.ActualWidth <= 0 || BoardViewport.ActualHeight <= 0)
            return;

        const double designWidth = 1040;
        const double sixRowsWithControls = 580;
        var widthScale = BoardViewport.ActualWidth / designWidth;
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
            model.SetPlacement(placement);
    }

    private void WindowStateChanged(object? sender, EventArgs e)
    {
        var maximized = WindowState == WindowState.Maximized;
        Shell.CornerRadius = new(maximized ? 0 : 16);
        MaximizeButton.Content = maximized ? "❐" : "□";
        System.Windows.Automation.AutomationProperties.SetName(MaximizeButton, maximized ? "還原視窗" : "最大化");
        PlacementChanged(sender, e);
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
        if (sender is Button { Tag: string shortcut, DataContext: TeamRow team })
            model.Score(team.Id, shortcut);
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
        Shortcut1.Text = model.Settings.AddOne.ToString(CultureInfo.InvariantCulture);
        Shortcut2.Text = model.Settings.AddTwo.ToString(CultureInfo.InvariantCulture);
        Shortcut3.Text = model.Settings.AddThree.ToString(CultureInfo.InvariantCulture);
        Shortcut4.Text = model.Settings.Deduct.ToString(CultureInfo.InvariantCulture);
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
        var boxes = new[] { Shortcut1, Shortcut2, Shortcut3, Shortcut4 };
        var values = new int[boxes.Length];
        for (var i = 0; i < boxes.Length; i++)
        {
            if (int.TryParse(boxes[i].Text, NumberStyles.None, CultureInfo.InvariantCulture, out values[i]) && values[i] is >= 1 and <= 9999)
                continue;
            model.InputStatus = "快捷計分請輸入 1 至 9999 的整數，扣分欄填入扣除的分值。";
            return;
        }
        model.InputStatus = "";
        model.SetShortcuts(values[0], values[1], values[2], values[3]);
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
