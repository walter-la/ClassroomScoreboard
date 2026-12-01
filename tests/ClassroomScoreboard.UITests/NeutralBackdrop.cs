using System.Drawing;
using System.Windows.Forms;

internal sealed class NeutralBackdrop : IDisposable
{
    private readonly Thread desktopThread;
    private readonly Form backdrop;

    public NeutralBackdrop()
    {
        var ready = new TaskCompletionSource<Form>(TaskCreationOptions.RunContinuationsAsynchronously);
        desktopThread = new Thread(() =>
        {
            try
            {
                using var form = new Form
                {
                    Text = "ClassroomScoreboard test backdrop",
                    FormBorderStyle = FormBorderStyle.None,
                    StartPosition = FormStartPosition.Manual,
                    Bounds = Screen.PrimaryScreen!.Bounds,
                    BackColor = Color.FromArgb(64, 86, 114),
                    ShowInTaskbar = false
                };
                form.Paint += (_, e) =>
                {
                    using var brush = new SolidBrush(Color.FromArgb(87, 113, 144));
                    for (var x = 0; x < form.Width; x += 144)
                        e.Graphics.FillRectangle(brush, x, 0, 72, form.Height);
                };
                form.Shown += (_, _) => ready.SetResult(form);
                Application.Run(form);
            }
            catch (Exception exception)
            {
                ready.TrySetException(exception);
            }
        }) { IsBackground = true };
        desktopThread.SetApartmentState(ApartmentState.STA);
        desktopThread.Start();
        backdrop = ready.Task.WaitAsync(TimeSpan.FromSeconds(8)).GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        if (!backdrop.IsDisposed)
            backdrop.BeginInvoke(backdrop.Close);
        desktopThread.Join(TimeSpan.FromSeconds(3));
    }
}
