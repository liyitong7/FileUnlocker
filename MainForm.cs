namespace FileLocker;

public class MainForm : Form
{
    readonly string _target;
    ListView _list;
    Button _btnRefresh, _btnUnlock, _btnKill;

    public MainForm(string target)
    {
        _target = target;
        Text = $"占用检测 - {Path.GetFileName(target)}";
        Size = new Size(720, 460);
        StartPosition = FormStartPosition.CenterScreen;

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(8) };
        top.Controls.Add(new Label
        {
            Text = $"目标: {target}",
            AutoSize = true,
            Padding = new Padding(0, 8, 0, 0),
            ForeColor = SystemColors.ControlText
        });

        _list = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false
        };
        _list.Columns.Add("进程名", 200);
        _list.Columns.Add("PID", 80);
        _list.Columns.Add("进程路径", 400);

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, Padding = new Padding(8) };
        _btnRefresh = new Button { Text = "刷新", Width = 90 };
        _btnUnlock = new Button { Text = "优雅解除占用", Width = 130 };
        _btnKill = new Button { Text = "强制结束…", Width = 110 };
        bottom.Controls.AddRange(new Control[] { _btnRefresh, _btnUnlock, _btnKill });

        _btnRefresh.Click += (s, e) => RefreshList();
        _btnUnlock.Click += async (s, e) => await DoUnlock(force: false);
        _btnKill.Click += async (s, e) => await DoUnlock(force: true);

        Controls.Add(_list);
        Controls.Add(bottom);
        Controls.Add(top);

        Load += (s, e) => RefreshList();
    }

    void RefreshList()
    {
        _list.Items.Clear();
        try
        {
            var lockers = FileUsageChecker.FindLockers(_target);
            if (lockers.Count == 0)
            {
                _btnUnlock.Enabled = _btnKill.Enabled = false;
                var it = _list.Items.Add("未发现占用该目标的进程 ✓");
                it.ForeColor = Color.Green;
                return;
            }
            _btnUnlock.Enabled = _btnKill.Enabled = true;
            foreach (var l in lockers)
            {
                var item = _list.Items.Add(l.ProcessName);
                item.SubItems.Add(l.ProcessId.ToString());
                item.SubItems.Add(string.IsNullOrEmpty(l.ProcessPath) ? "(无法获取路径)" : l.ProcessPath);
                item.Tag = l;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "检测失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    async Task DoUnlock(bool force)
    {
        if (_list.SelectedItems.Count == 0) return;
        var info = (LockedFileInfo)_list.SelectedItems[0].Tag;

        if (force)
        {
            var r = MessageBox.Show(
                $"确定要强制结束 {info.ProcessName} (PID {info.ProcessId}) 吗？\n未保存的数据可能丢失！建议先尝试「优雅解除占用」。",
                "警告", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r != DialogResult.Yes) return;
            var (ok, msg) = Unlocker.ForceKill(info.ProcessId);
            MessageBox.Show(msg, ok ? "完成" : "失败");
        }
        else
        {
            var (ok, msg) = Unlocker.TryUnlock(info.ProcessId, info.ProcessName);
            if (!ok)
                msg += "\n\n是否尝试强制结束？";
            var r = MessageBox.Show(msg, ok ? "完成" : "提示",
                ok ? MessageBoxButtons.OK : MessageBoxButtons.YesNo,
                ok ? MessageBoxIcon.Information : MessageBoxIcon.Question);
            if (!ok && r == DialogResult.Yes)
            {
                var (ok2, msg2) = Unlocker.ForceKill(info.ProcessId);
                MessageBox.Show(msg2, ok2 ? "完成" : "失败");
            }
        }
        await Task.Delay(500);
        RefreshList();
    }
}
