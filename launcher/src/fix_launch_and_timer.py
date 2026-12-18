# -*- coding: utf-8 -*-
"""1. 启动游戏后把按钮变灰，游戏退出再恢复，防止重复点击
2. 定时器刷新之前先确认控件还在、下拉没打开，避免切回来时出错
"""
import io

# ---------- 1. LaunchGame 禁用按钮 + 监听退出 ----------
P = 'MainForm.cs'
c = io.open(P, encoding='utf-8').read()

OLD = u'''                psi.UseShellExecute = true;
                Process.Start(psi);
                // 切到战斗记录页，打完回来直接看结果
                try { ShowPage("history"); } catch { }
                _statusLabel.Text = _lang.T("status.launching");
                // 启动器保持打开：方便游戏里切回来改配置、看日志。
                try { Application.DoEvents(); } catch { }'''
NEW = u'''                psi.UseShellExecute = true;
                var gameProc = Process.Start(psi);

                // 按钮变灰，防止连点开出第二个客户端
                SetLaunchButtons(false);
                // 切到战斗记录页，打完回来直接看结果
                try { ShowPage("history"); } catch { }
                _statusLabel.Text = _lang.T("status.launching");
                // 启动器保持打开：方便游戏里切回来改配置、看日志。
                try { Application.DoEvents(); } catch { }

                // 游戏退出后把按钮恢复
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
if OLD in c:
    c = c.replace(OLD, NEW)
    io.open(P, 'w', encoding='utf-8').write(c)
    print('launch buttons disabled on start')
else:
    print('!! LaunchGame block not matched')

# 加辅助方法
if u'void SetLaunchButtons(' not in c:
    ANCHOR = u'        void ShowError(string message)'
    HELPER = u'''        /// <summary>统一控制"保存并启动游戏"的可用性。</summary>
        void SetLaunchButtons(bool enabled)
        {
            if (_btnSaveLaunch != null) _btnSaveLaunch.Enabled = enabled;
            if (_btnSave != null) _btnSave.Enabled = enabled;
        }

'''
    c = io.open(P, encoding='utf-8').read()
    c = c.replace(ANCHOR, HELPER + ANCHOR, 1)
    io.open(P, 'w', encoding='utf-8').write(c)
    print('helper added')

# ---------- 2. 定时器加保护 ----------
P = 'MainForm.History.cs'
c = io.open(P, encoding='utf-8').read()

OLD_T = u'''                try
                {
                    string path = BattleLogPath;'''
NEW_T = u'''                try
                {
                    // 窗口正在关闭或者控件已释放就别碰了
                    if (IsDisposed || Disposing || !IsHandleCreated) return;

                    string path = BattleLogPath;'''
if OLD_T in c:
    c = c.replace(OLD_T, NEW_T, 1)
    print('timer guard added')

# 地图刷新前确认下拉没打开
OLD_M = u'''                        DateTime ms = File.GetLastWriteTime(maps);
                        if (ms != _mapsStamp)
                        {
                            _mapsStamp = ms;
                            RefreshMapList();
                        }'''
NEW_M = u'''                        DateTime ms = File.GetLastWriteTime(maps);
                        if (ms != _mapsStamp)
                        {
                            _mapsStamp = ms;
                            // 用户正拉开下拉框时重建列表会出问题，跳过这次
                            if (_cmbMap != null && !_cmbMap.DroppedDown) RefreshMapList();
                        }'''
if OLD_M in c:
    c = c.replace(OLD_M, NEW_M)
    print('map refresh guarded')

io.open(P, 'w', encoding='utf-8').write(c)
print('done')
