using WhenFree.Core.Models;
using WhenFree.Core.Queue;

namespace WhenFree.App;

/// <summary>
/// The optional small window: three drag-and-drop zones on top, the pending
/// queue below. Closing it hides it — the tray app keeps running.
/// </summary>
internal sealed class MainForm : Form
{
    private readonly JsonQueueStore _store;
    private readonly WorkerHost _worker;
    private readonly ListView _list;
    private readonly Button _cancelButton;
    private readonly System.Windows.Forms.Timer _refresh;

    public MainForm(JsonQueueStore store, WorkerHost worker)
    {
        _store = store;
        _worker = worker;

        Text = "WhenFree";
        Icon = TrayIconFactory.Create();
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(580, 420);
        Size = new Size(580, 420);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 128));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        var zones = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3 };
        for (int i = 0; i < 3; i++)
            zones.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        zones.Controls.Add(CreateDropZone("Delete when free", Color.FromArgb(253, 231, 233), JobOperation.Delete), 0, 0);
        zones.Controls.Add(CreateDropZone("Move when free…", Color.FromArgb(230, 242, 251), JobOperation.Move), 1, 0);
        zones.Controls.Add(CreateDropZone("Rename when free…", Color.FromArgb(232, 246, 232), JobOperation.Rename), 2, 0);

        _list = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            ShowItemToolTips = true,
            Margin = new Padding(10, 4, 10, 0),
        };
        _list.Columns.Add("Operation", 80);
        _list.Columns.Add("Name", 180);
        _list.Columns.Add("Status", 170);
        _list.Columns.Add("Tries", 45);
        _list.Columns.Add("Next try", 60);
        _list.SelectedIndexChanged += (_, _) => UpdateCancelEnabled();

        var hint = new Label
        {
            Text = "Drop files above, or right-click any file in Explorer → WhenFree.",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            ForeColor = SystemColors.GrayText,
        };
        _cancelButton = new Button
        {
            Text = "Cancel selected",
            AutoSize = true,
            Anchor = AnchorStyles.Right,
            Enabled = false,
        };
        _cancelButton.Click += (_, _) => CancelSelected();

        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(10, 0, 10, 8) };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottom.Controls.Add(hint, 0, 0);
        bottom.Controls.Add(_cancelButton, 1, 0);

        root.Controls.Add(zones, 0, 0);
        root.Controls.Add(_list, 0, 1);
        root.Controls.Add(bottom, 0, 2);
        Controls.Add(root);

        // Refresh only while visible; hidden the window costs nothing.
        _refresh = new System.Windows.Forms.Timer { Interval = 1000 };
        _refresh.Tick += (_, _) => RefreshList();
        VisibleChanged += (_, _) =>
        {
            if (Visible)
            {
                RefreshList();
                _refresh.Start();
            }
            else
            {
                _refresh.Stop();
            }
        };
        Disposed += (_, _) => _refresh.Dispose();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnFormClosing(e);
    }

    private Control CreateDropZone(string title, Color color, JobOperation operation)
    {
        var zone = new Label
        {
            Dock = DockStyle.Fill,
            Text = title + "\n\ndrop files or folders here",
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = color,
            BorderStyle = BorderStyle.FixedSingle,
            AllowDrop = true,
            Margin = new Padding(10),
        };
        zone.DragEnter += (_, e) =>
            e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true
                ? DragDropEffects.Copy
                : DragDropEffects.None;
        zone.DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] paths && paths.Length > 0)
                HandleDrop(operation, paths);
        };
        return zone;
    }

    private void HandleDrop(JobOperation operation, string[] paths)
    {
        switch (operation)
        {
            case JobOperation.Delete:
                foreach (string path in paths)
                    TryQueue(JobOperation.Delete, path, destination: null);
                break;

            case JobOperation.Move:
            {
                using var dialog = new FolderBrowserDialog
                {
                    Description = "Move to…",
                    UseDescriptionForTitle = true,
                    ShowNewFolderButton = true,
                };
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                foreach (string path in paths)
                {
                    string destination = Path.Combine(dialog.SelectedPath, DisplayName(path));
                    if (!PathsEqual(destination, path))
                        TryQueue(JobOperation.Move, path, destination);
                }
                break;
            }

            case JobOperation.Rename:
                foreach (string path in paths)
                {
                    using var dialog = new RenameDialog(DisplayName(path));
                    if (dialog.ShowDialog(this) != DialogResult.OK)
                        continue;
                    string destination = Path.Combine(Path.GetDirectoryName(path.TrimEnd('\\'))!, dialog.NewName);
                    if (!PathsEqual(destination, path))
                        TryQueue(JobOperation.Rename, path, destination);
                }
                break;
        }
        RefreshList();
    }

    private void TryQueue(JobOperation operation, string source, string? destination)
    {
        source = Path.GetFullPath(source);
        if (!File.Exists(source) && !Directory.Exists(source))
            return;
        if (_store.ContainsEquivalent(operation, source, destination))
            return;

        var now = DateTimeOffset.Now;
        _store.Save(new QueuedJob
        {
            Operation = operation,
            Source = source,
            Destination = destination,
            CreatedAt = now,
            NextAttemptAt = now,
        });
        _worker.Wake();
    }

    private void RefreshList()
    {
        IReadOnlyList<QueuedJob> jobs = _store.LoadAll();
        var selectedIds = _list.SelectedItems.Cast<ListViewItem>()
            .Select(i => (string)i.Tag!)
            .ToHashSet();

        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (QueuedJob job in jobs)
        {
            TimeSpan untilNext = job.NextAttemptAt - DateTimeOffset.Now;
            string next = untilNext <= TimeSpan.Zero ? "now" : $"{Math.Ceiling(untilNext.TotalSeconds):0} s";
            string status = job.AttemptCount == 0 ? "queued" : job.LastError ?? "waiting";
            var item = new ListViewItem(new[]
            {
                job.Operation.ToString(),
                DisplayName(job.Source),
                status,
                job.AttemptCount.ToString(),
                next,
            })
            {
                Tag = job.Id,
                ToolTipText = job.Source + (job.Destination is null ? "" : "\n→ " + job.Destination),
            };
            if (selectedIds.Contains(job.Id))
                item.Selected = true;
            _list.Items.Add(item);
        }
        _list.EndUpdate();
        UpdateCancelEnabled();
    }

    private void CancelSelected()
    {
        foreach (ListViewItem item in _list.SelectedItems)
            _store.Remove((string)item.Tag!);
        _worker.Wake();
        RefreshList();
    }

    private void UpdateCancelEnabled() => _cancelButton.Enabled = _list.SelectedItems.Count > 0;

    private static string DisplayName(string path) => Path.GetFileName(path.TrimEnd('\\'));

    private static bool PathsEqual(string a, string b)
        => string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
}
