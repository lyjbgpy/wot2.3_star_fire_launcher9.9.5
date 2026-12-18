# -*- coding: utf-8 -*-
"""DeployAllMods 改成后台线程 + 进度条。"""
import io

P = r'MainForm.DeployAll.cs'
c = io.open(P, encoding='utf-8').read()

OLD = u'''            Cursor = Cursors.WaitCursor;
            _statusLabel.Text = _lang.T("deployAll.running", pending.Count);
            int ok = 0, failed = 0;
            var failedNames = new List<string>();
            try
            {
                foreach (var m in pending)
                {
                    bool done;
                    try { done = DeploySingleMod(m.Path, true); }
                    catch { done = false; }
                    if (done) ok++;
                    else { failed++; failedNames.Add(m.Name); }
                }
            }
            finally { Cursor = Cursors.Default; }

            RefreshModRepoList();
            RefreshPlayerData();

            string detail = _lang.T("deployAll.result", ok, failed);
            if (failedNames.Count > 0)
                detail += "\\r\\n\\r\\n" + string.Join("\\r\\n", failedNames.ToArray());

            _statusLabel.Text = detail;
            MessageBox.Show(this, detail,
                failed > 0 ? _lang.T("dialog.warn") : _lang.T("dialog.info"),
                MessageBoxButtons.OK,
                failed > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);'''

NEW = u'''            _statusLabel.Text = _lang.T("deployAll.running", pending.Count);

            var bar = _barDeployAllMods;
            if (bar != null) { bar.Value = 0; bar.Visible = true; }

            var ui = System.Threading.SynchronizationContext.Current;
            int total = pending.Count;
            var list = new List<RepoMod>(pending);

            System.Threading.Tasks.Task.Run(delegate
            {
                int ok = 0, failed = 0;
                var failedNames = new List<string>();

                for (int i = 0; i < list.Count; i++)
                {
                    bool done;
                    try { done = DeploySingleMod(list[i].Path, true); }
                    catch { done = false; }
                    if (done) ok++;
                    else { failed++; failedNames.Add(list[i].Name); }

                    int finished = i + 1;
                    int pct = total > 0 ? finished * 100 / total : 100;
                    if (pct > 100) pct = 100;
                    string name = list[i].Name;
                    if (ui != null)
                    {
                        int capturedPct = pct;
                        int capturedFin = finished;
                        ui.Post(delegate
                        {
                            try
                            {
                                if (bar != null) bar.Value = capturedPct;
                                _statusLabel.Text = string.Format("{0}  {1}/{2}", name, capturedFin, total);
                            }
                            catch { }
                        }, null);
                    }
                }

                int okFinal = ok, failedFinal = failed;
                var namesFinal = failedNames;
                if (ui != null)
                {
                    ui.Post(delegate
                    {
                        try { if (bar != null) bar.Visible = false; } catch { }

                        RefreshModRepoList();
                        RefreshPlayerData();

                        string detail = _lang.T("deployAll.result", okFinal, failedFinal);
                        if (namesFinal.Count > 0)
                            detail += "\\r\\n\\r\\n" + string.Join("\\r\\n", namesFinal.ToArray());

                        _statusLabel.Text = detail;
                        MessageBox.Show(this, detail,
                            failedFinal > 0 ? _lang.T("dialog.warn") : _lang.T("dialog.info"),
                            MessageBoxButtons.OK,
                            failedFinal > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
                    }, null);
                }
            });'''

if OLD in c:
    c = c.replace(OLD, NEW)
    io.open(P, 'w', encoding='utf-8').write(c)
    print('DeployAllMods made async')
else:
    print('!! block not matched')
