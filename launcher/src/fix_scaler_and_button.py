# -*- coding: utf-8 -*-
"""彻底禁用 PageScaler，所有页面改成滚动。

PageScaler 按控件包围盒算基准尺寸，切页时控件还没完成布局，
算出来的 _design 偏大 -> sy < 1 -> 整页纵向压缩 -> 文字叠在一起。
滚动比压缩可靠得多。
"""
import io

# ---------- 1. AddPage 里不再挂 scaler ----------
P = 'MainForm.cs'
c = io.open(P, encoding='utf-8').read()

OLD = u'''            // 页面里全是绝对坐标，挂个缩放器让它跟着窗口变。
            // 必须先 Capture 再挂到父容器上：Capture 记的是建好时的布局。
            // 已经开了 AutoScroll 的页面不缩放——不然滚动区域会被一起压扁。
            if (!page.AutoScroll)
            {
                var scaler = new PageScaler(page);
                scaler.Capture();
                _scalers[key] = scaler;
            }'''
NEW = u'''            // 不挂 PageScaler：它按控件包围盒算基准，切页时常因布局未完成
            // 把 _design 算偏，导致整页被纵向压缩、文字叠在一起。
            // 改成所有页面统一滚动（见下面的 AutoScroll）。'''
if OLD in c:
    c = c.replace(OLD, NEW)
    print('scaler disabled')
else:
    print('!! AddPage scaler block not matched')

# 所有页面统一开滚动
OLD2 = u'''            panel.Controls.Add(page);'''
NEW2 = u'''            // 内容比可视区高时滚动，而不是压缩
            page.AutoScroll = true;
            if (page.AutoScrollMinSize.Height <= 0)
                page.AutoScrollMinSize = new Size(0, 620);

            panel.Controls.Add(page);'''
if OLD2 in c and u'AutoScrollMinSize.Height <= 0' not in c:
    c = c.replace(OLD2, NEW2, 1)
    print('all pages scrollable')

io.open(P, 'w', encoding='utf-8').write(c)

# ---------- 2. 启动按钮：用进程轮询代替 Exited ----------
P = 'MainForm.cs'
c = io.open(P, encoding='utf-8').read()

OLD3 = u'''                // 游戏退出后把按钮恢复
                if (gameProc != null)
                {
                    gameProc.EnableRaisingEvents = true;
                    gameProc.Exited += delegate
                    {
                        try
                        {
                            BeginInvoke(new Action(delegate
                            {
                                SetLaunchButtons(true);
                                _statusLabel.Text = _lang.T("status.gameClosed");
                            }));
                        }
                        catch { }
                    };
                }'''
NEW3 = u'''                // 用轮询判断游戏是否还在跑：UseShellExecute 时拿到的进程
                // 未必是游戏本体，Exited 可能立刻触发，按钮就会马上恢复。
                StartGameWatch();'''
if OLD3 in c:
    c = c.replace(OLD3, NEW3)
    print('launch watch switched to polling')
else:
    print('!! launch watch block not matched')

# 轮询辅助
if u'void StartGameWatch()' not in c:
    ANCHOR = u'        /// <summary>统一控制"保存并启动游戏"的可用性。</summary>'
    HELPER = u'''        /// <summary>游戏进程还在不在（按进程名判断，最可靠）。</summary>
        static bool IsGameRunning()
        {
            try
            {
                var running = Process.GetProcessesByName("WorldOfTanks");
                return running != null && running.Length > 0;
            }
            catch { return false; }
        }

        /// <summary>每 2 秒看一次游戏是否退出，退出后恢复按钮。</summary>
        void StartGameWatch()
        {
            if (_gameWatch != null) return;
            _gameWatch = new Timer();
            _gameWatch.Interval = 2000;
            _gameWatch.Tick += delegate
            {
                try
                {
                    if (IsDisposed || Disposing) return;
                    if (IsGameRunning()) return;
                    SetLaunchButtons(true);
                    _gameWatch.Stop();
                    _gameWatch.Dispose();
                    _gameWatch = null;
                    if (_statusLabel != null) _statusLabel.Text = _lang.T("status.gameClosed");
                }
                catch { }
            };
            _gameWatch.Start();
        }

'''
    c = c.replace(ANCHOR, HELPER + ANCHOR, 1)
    print('polling helper added')

# 字段
if u'Timer _gameWatch;' not in c:
    c = c.replace(u'        Button _btnOpenFolder, _btnSave, _btnSaveLaunch, _btnApplyNextBar;',
                  u'        Button _btnOpenFolder, _btnSave, _btnSaveLaunch, _btnApplyNextBar;\n'
                  u'        Timer _gameWatch;')
    print('watch field added')

io.open(P, 'w', encoding='utf-8').write(c)
print('done')
