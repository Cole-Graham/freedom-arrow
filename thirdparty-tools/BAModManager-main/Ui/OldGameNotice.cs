using static BAModManager.Core.Loc;

namespace BAModManager.Ui;

/// <summary>Broken Arrow is older than the mod needs (GameVersion.TooOld): says so and opens the game's page in Steam, where the Update button is.</summary>
internal sealed class OldGameNotice : Form
{
    public OldGameNotice()
    {
        Text = T("Broken Arrow needs an update");
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Surface; Padding = new Padding(20);
        ClientSize = new Size(500, 300);
        var text = new Label { AutoSize = false, Dock = DockStyle.Fill, ForeColor = Theme.Text, Font = Theme.Ui(10f), Padding = new Padding(0, 0, 0, 8) };
        text.Text = T("Your Broken Arrow is an older version than Freedom Arrow needs, so the mod would not work.\n\n1. Press \"Open in Steam\".\n2. Press UPDATE there and wait until it is done.\n3. Press PLAY here again.\n\nNo UPDATE button in Steam? Right-click Broken Arrow > Properties > Installed Files > Verify integrity of game files.");
        var open = Theme.MakeButton(T("Open in Steam"), ButtonKind.Primary);
        open.DialogResult = DialogResult.OK;
        var close = Theme.MakeButton(T("Close"), ButtonKind.Secondary);
        close.DialogResult = DialogResult.Cancel;
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, BackColor = Theme.Surface };
        buttons.Controls.Add(open); buttons.Controls.Add(close);
        Controls.Add(text); Controls.Add(buttons);
        AcceptButton = open; CancelButton = close;
        Paint += (_, e) => { using var pen = new Pen(Theme.Accent, 2); e.Graphics.DrawRectangle(pen, 1, 1, ClientSize.Width - 2, ClientSize.Height - 2); };
    }
}
