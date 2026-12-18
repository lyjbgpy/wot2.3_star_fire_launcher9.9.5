# -*- coding: utf-8 -*-
"""底部按钮重排：第一排 打开游戏目录 / 应用修改 / 应用到下一局；
第二排 将所有设置保存为默认设置 / 清空玩家设置的默认设置 / 保存并启动游戏。"""
import io

P = r'MainForm.cs'
c = io.open(P, encoding='utf-8').read()

START = c.find('        void BuildBottomButtons(Panel bar)')
if START < 0:
    print('!! BuildBottomButtons not found')
    raise SystemExit(1)

# 找到函数结束：下一处 "\n        Button MakeBarButton"
END = c.find('        Button MakeBarButton(', START)
if END < 0:
    print('!! end not found')
    raise SystemExit(1)

NEW = u'''        void BuildBottomButtons(Panel bar)
        {
            // 第一排：打开目录 / 应用修改 / 应用到下一局
            _btnOpenFolder = MakeBarButton(bar, "", 14, 120);
            _btnOpenFolder.Click += delegate { OnOpenFolder(); };

            _btnSave = MakeBarButton(bar, "", 146, 120);
            _btnSave.Click += delegate { ApplyToConfig(); };

            _btnApplyNextBar = MakeBarButton(bar, "", 278, 140);
            _btnApplyNextBar.Click += delegate { OnApplyNextBattle(); };

            var barNote = new Label();
            barNote.Location = new Point(430, 6);
            barNote.Size = new Size(330, 40);
            barNote.ForeColor = Color.FromArgb(200, 30, 30);
            barNote.Font = new Font(Font.FontFamily, 8f, FontStyle.Regular);
            barNote.Text = _lang.T("nextBattle.barNote");
            bar.Controls.Add(barNote);

            // 第二排：保存为默认 / 清空默认 / 保存并启动
            _btnSaveLaunch = new Button();
            _btnSaveLaunch.Size = new Size(140, 36);
            _btnSaveLaunch.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnSaveLaunch.Location = new Point(bar.Width - 154, 52);
            _btnSaveLaunch.Font = new Font(Font.FontFamily, 9f, FontStyle.Bold);
            _btnSaveLaunch.Click += delegate
            {
                if (_game != null && _game.IsUsable && !ResModsComplete())
                {
                    if (MessageBox.Show(this, _lang.T("launch.notDeployed"), _lang.T("dialog.warn"),
                            MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) == DialogResult.OK)
                        OnDeploy(true);
                    return;
                }
                if (ApplyToConfig()) LaunchGame();
            };
            bar.Controls.Add(_btnSaveLaunch);

            _btnResetAll = new Button();
            _btnResetAll.Size = new Size(200, 36);
            _btnResetAll.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnResetAll.Location = new Point(_btnSaveLaunch.Left - 208, 52);
            _btnResetAll.Click += delegate { OnResetToOriginals(); };
            bar.Controls.Add(_btnResetAll);

            _btnSaveDefaults = new Button();
            _btnSaveDefaults.Size = new Size(200, 36);
            _btnSaveDefaults.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnSaveDefaults.Location = new Point(_btnSaveLaunch.Left - 416, 52);
            _btnSaveDefaults.Click += delegate { OnSaveAsDefaults(); };
            bar.Controls.Add(_btnSaveDefaults);
        }

'''

c = c[:START] + NEW + c[END:]
io.open(P, 'w', encoding='utf-8').write(c)
print('bottom buttons rebuilt')
