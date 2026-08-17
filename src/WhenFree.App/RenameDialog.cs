namespace WhenFree.App;

internal sealed class RenameDialog : Form
{
    private readonly TextBox _nameBox;

    public string NewName => _nameBox.Text.Trim();

    public RenameDialog(string currentName)
    {
        Text = "Rename when free";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(360, 104);
        TopMost = true;

        var label = new Label { Text = "New name:", Location = new Point(12, 10), AutoSize = true };
        _nameBox = new TextBox { Location = new Point(12, 32), Width = 336, Text = currentName };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(192, 66), Width = 75 };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(273, 66), Width = 75 };

        AcceptButton = ok;
        CancelButton = cancel;
        Controls.AddRange(new Control[] { label, _nameBox, ok, cancel });

        Shown += (_, _) =>
        {
            // Preselect the name without its extension, like Explorer's rename.
            int dot = currentName.LastIndexOf('.');
            _nameBox.Select(0, dot > 0 ? dot : currentName.Length);
            _nameBox.Focus();
        };

        FormClosing += (_, e) =>
        {
            if (DialogResult != DialogResult.OK)
                return;
            if (NewName.Length == 0 || NewName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                MessageBox.Show(this, "Please enter a valid file name.", "WhenFree",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.Cancel = true;
            }
        };
    }
}
