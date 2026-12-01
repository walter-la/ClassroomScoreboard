using System.Windows;
using System.Windows.Input;

namespace ClassroomScoreboard;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    private void DragWindow(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
            ToggleMaximize(sender, e);
        else if (WindowState == WindowState.Normal)
            DragMove();
    }

    private void ToggleMaximize(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void CloseWindow(object sender, RoutedEventArgs e) => Close();
}
