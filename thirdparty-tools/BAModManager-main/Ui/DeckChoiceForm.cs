using BAModManager.Core;
using static BAModManager.Core.Loc;

namespace BAModManager.Ui;

/// <summary>Another Steam account is signed in for the first time: whose decks should this PC use? (Lateralus 31 Dec 2026.) Closing it decides nothing.</summary>
internal sealed class DeckChoiceForm : Form
{
    public DeckSync.Choice? Choice { get; private set; }

    public DeckChoiceForm(DeckSync.Offer offer)
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = T("Decks");
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Surface; ForeColor = Theme.Text; Font = Theme.Ui(10f);
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        const int width = 470;
        var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(22, 18, 22, 18), BackColor = Theme.Surface };
        Controls.Add(stack);
        Label Line(string text, Color color, int below) => new() { Text = text, AutoSize = true, MaximumSize = new Size(width, 0), ForeColor = color, UseMnemonic = false, Margin = new Padding(0, 0, 0, below) };
        void Option(string text, string detail, DeckSync.Choice choice, ButtonKind kind = ButtonKind.Secondary)
        {
            var b = Theme.MakeButton(text, kind);
            b.MinimumSize = new Size(width, 38); b.Margin = new Padding(0, 0, 0, 4);
            b.Click += (_, _) => { Choice = choice; Close(); };
            stack.Controls.Add(b);
            stack.Controls.Add(Line(detail, Theme.TextMuted, 14));
        }
        static string Names(IReadOnlyList<string> decks) => string.Join(", ", decks.Take(5)) + (decks.Count > 5 ? ", …" : "");

        stack.Controls.Add(Line(T("You signed in to Steam with another account. Which decks do you want to use on this PC?"), Theme.Text, 14));
        Option(T("Decks of the account you used before ({0})", offer.OtherAccount.Count), Names(offer.OtherAccount), DeckSync.Choice.OtherAccount, ButtonKind.Primary);
        if (offer.ThisAccount.Count > 0)
        {
            Option(T("Decks of the account you are signed in with now ({0})", offer.ThisAccount.Count), Names(offer.ThisAccount), DeckSync.Choice.ThisAccount);
            Option(T("Both together"), T("Two different decks with the same name are both kept; one gets a (2)."), DeckSync.Choice.Both);
        }
        Option(T("Keep the accounts separate"), T("Each account keeps its own decks, as Steam does it."), DeckSync.Choice.Apart);
        stack.Controls.Add(Line(T("Unless you keep them separate, both accounts then always have the same decks. Decks that are not used stay in Deck backups. You can choose again in Settings."), Theme.TextMuted, 0));
        Paint += (_, e) => { using var pen = new Pen(Theme.Accent, 2); e.Graphics.DrawRectangle(pen, 1, 1, ClientSize.Width - 2, ClientSize.Height - 2); };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.UseDarkTitleBar(Handle);
    }
}
