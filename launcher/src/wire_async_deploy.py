# -*- coding: utf-8 -*-
"""把部署改成后台执行 + 进度条。"""
import io

# ---------- 1. 部署调用改成 DeployAsync ----------
P = 'MainForm.cs'
c = io.open(P, encoding='utf-8').read()

OLD = u'''            Cursor = Cursors.WaitCursor;
            _statusLabel.Text = _lang.T("status.deploying");
            DeployResult result;
            try { result = Deployer.Deploy(_game.Root); }
            finally { Cursor = Cursors.Default; }

            if (result.Errors.Count > 0 || result.Message.Length > 0)
            {
                string detail = result.Message;
                if (result.Errors.Count > 0)
                    detail += (detail.Length > 0 ? "\\r\\n" : "") + string.Join("\\r\\n", result.Errors.ToArray());
                MessageBox.Show(this, _lang.T("status.deployFailed", detail), _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            else
            {
                _statusLabel.Text = _lang.T("status.deployDone", result.Copied + result.Overwritten);
            }
            SetGame(_game.Root);'''

NEW = u'''            _statusLabel.Text = _lang.T("status.deploying");
            DeployAsync(delegate(DeployResult result)
            {
                if (result.Errors.Count > 0 || result.Message.Length > 0)
                {
                    string detail = result.Message;
                    if (result.Errors.Count > 0)
                        detail += (detail.Length > 0 ? "\\r\\n" : "") + string.Join("\\r\\n", result.Errors.ToArray());
                    MessageBox.Show(this, _lang.T("status.deployFailed", detail), _lang.T("dialog.error"),
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                else
                {
                    _statusLabel.Text = _lang.T("status.deployDone", result.Copied + result.Overwritten);
                }
                SetGame(_game.Root);
            });'''

if OLD in c:
    c = c.replace(OLD, NEW)
    io.open(P, 'w', encoding='utf-8').write(c)
    print('deploy async wired')
else:
    print('!! deploy block not matched')

# ---------- 2. 语言 ----------
P = 'Lang.cs'
t = io.open(P, encoding='utf-8').read()
if u'deploy.progress.start' not in t:
    anchor = u'            { "status.deploying",'
    extra = (u'            { "deploy.progress.start",   new[] { "准备部署…", "Preparing…" } },\\n'
             u'            { "deploy.progress.running", new[] { "正在复制文件…", "Copying files…" } },\\n')
    t = t.replace(anchor, extra + anchor, 1)
    io.open(P, 'w', encoding='utf-8').write(t)
    print('lang added')
