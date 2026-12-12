using static BAModManager.Core.Loc;

namespace BAModManager.Ui;

/// <summary>
/// Lateralus 11 Dec 2026: the self-update closed the launcher without warning. This notice says a launcher update is installed and
/// restarts the launcher after a countdown; "Restart" skips the wait. Closing the notice also restarts, so the update always applies.
/// </summary>
internal sealed class RestartNotice : Form
{
    private readonly Label _text = new() { AutoSize = false, Dock = DockStyle.Fill, ForeColor = Theme.Text, Font = Theme.Ui(10f), Padding = new Padding(0, 0, 0, 8) };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    private readonly string _version;
    private int _left;

    public RestartNotice(string version, int seconds = 10)
    {
        _version = version; _left = seconds;
        Text = T("Launcher update");
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Surface; Padding = new Padding(20);
        ClientSize = new Size(440, 170);
        var restart = Theme.MakeButton(T("Restart"), ButtonKind.Primary);
        restart.Click += (_, _) => Close();
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, BackColor = Theme.Surface };
        buttons.Controls.Add(restart);
        Controls.Add(_text); Controls.Add(buttons);
        AcceptButton = restart;
        _timer.Tick += (_, _) => { if (--_left <= 0) Close(); else ShowCount(); };
        Shown += (_, _) => { ShowCount(); _timer.Start(); };
        FormClosed += (_, _) => _timer.Dispose();
        Paint += (_, e) => { using var pen = new Pen(Theme.Accent, 2); e.Graphics.DrawRectangle(pen, 1, 1, ClientSize.Width - 2, ClientSize.Height - 2); };
    }

    private void ShowCount() =>
        _text.Text = T("Your launcher needs an update to {0}. It will restart automatically in {1} seconds…", _version, _left);
}
