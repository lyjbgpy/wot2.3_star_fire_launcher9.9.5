// MainForm.CheatPage.cs - 「作弊功能」页
//
// 顺序：秒杀 -> 削血 -> bot 开火 -> 一键全解锁
// 削血固定 F10（实测有效），保留血量可在页面上调。

using System;
using System.Drawing;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        Panel BuildCheatPage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            page.AutoScroll = true;
            page.AutoScrollMinSize = new Size(780, 600);
            int width = 780;

            // ---------- 一、秒杀 ----------
            var kill = AddCard(page, "group.cheatKill", 0, 0, width, 118);
            AddResetButton(kill, width, ResetKillAll);

            _chkKillAll = new CheckBox();
            _chkKillAll.Location = new Point(16, 38);
            _chkKillAll.Size = new Size(360, 22);
            _chkKillAll.Font = new Font(Font.FontFamily, 9f, FontStyle.Bold);
            kill.Controls.Add(_chkKillAll);

            AddRawLabel(kill, _lang.T("cheat.killNote"), 16, 64, width - 32, Color.Gray, null);

            // ---------- 二、削血（紧跟在秒杀下面） ----------
            var weaken = AddCard(page, "group.cheatWeaken", 0, 110, width, 112);
            AddResetButton(weaken, width, ResetWeaken);

            _chkWeaken = new CheckBox();
            _chkWeaken.Location = new Point(16, 38);
            _chkWeaken.Size = new Size(420, 22);
            _chkWeaken.Size = new Size(560, 22);
            _chkWeaken.Text = _lang.T("cheat.weakenDynamic", 5);
            weaken.Controls.Add(_chkWeaken);

            AddLabel(weaken, "cheat.weakenPct", 16, 72, 120);
            _numWeakenPct = AddNum(weaken, 142, 70, 1, 95, 5, 1, 0, 70);
            _numWeakenPct.ValueChanged += delegate { UpdateWeakenText(); };


            // ---------- 三、bot 开火 ----------
            var botFire = AddCard(page, "group.cheatBotShoot", 0, 232, width, 84);
            AddResetButton(botFire, width, ResetBotShoot);

            _chkBotShoot = new CheckBox();
            _chkBotShoot.Location = new Point(16, 38);
            _chkBotShoot.Size = new Size(420, 22);
            _chkBotShoot.Text = _lang.T("bot.shoot");
            botFire.Controls.Add(_chkBotShoot);

            AddRawLabel(botFire, _lang.T("cheat.botShootNote"), 16, 64, width - 32, Color.Gray, null);

            // ---------- 四、一键全解锁 ----------
            var unlock = AddCard(page, "group.cheatUnlock", 0, 326, width, 104);
            AddResetButton(unlock, width, ResetUnlockAll);

            _chkUnlockAll = new CheckBox();
            _chkUnlockAll.Location = new Point(16, 38);
            _chkUnlockAll.Size = new Size(520, 22);
            _chkUnlockAll.Font = new Font(Font.FontFamily, 8.5f, FontStyle.Regular);
            _chkUnlockAll.Text = _lang.T("field.unlockAll");
            unlock.Controls.Add(_chkUnlockAll);

            AddRawLabel(unlock, _lang.T("unlock.hint"), 16, 64, width - 32, Color.Gray, null);
            AddRawLabel(unlock, _lang.T("cheat.unlockNote"), 16, 86, width - 32, Color.Gray, null);


            // ---------- 五、延迟引信弹药 ----------
            var doubleTap = AddCard(page, "group.cheatDoubleTap", 0, 430, width, 118);
            AddResetButton(doubleTap, width, ResetDoubleTap);

            _chkDoubleTap = new CheckBox();
            _chkDoubleTap.Location = new Point(16, 38);
            _chkDoubleTap.Size = new Size(420, 22);
            _chkDoubleTap.Font = new Font(Font.FontFamily, 9f, FontStyle.Bold);
            _chkDoubleTap.Text = _lang.T("cheat.doubleTap");
            doubleTap.Controls.Add(_chkDoubleTap);

            AddLabel(doubleTap, "cheat.doubleTapDelay", 16, 72, 130);
            _numDoubleTapDelay = AddNum(doubleTap, 152, 70, 0.5m, 10m, 2.0m, 0.5m, 1, 70);
            AddRawLabel(doubleTap, "秒", 228, 72, 30, Color.Gray, null);

            AddLabel(doubleTap, "cheat.doubleTapFactor", 280, 72, 150);
            _numDoubleTapFactor = AddNum(doubleTap, 436, 70, 10m, 1000m, 40m, 10m, 0, 60);
            AddRawLabel(doubleTap, "%", 502, 72, 30, Color.Gray, null);

            AddRawLabel(doubleTap, _lang.T("cheat.doubleTapNote"), 16, 96, width - 32, Color.Gray, null);

            page.AutoScrollMinSize = new Size(780, 780);


            return page;
        }

        void ResetKillAll() { _chkKillAll.Checked = true; }
        void ResetWeaken() { _chkWeaken.Checked = true; SetNum(_numWeakenPct, 5.0); UpdateWeakenText(); }
        void ResetBotShoot() { _chkBotShoot.Checked = true; }
        void ResetUnlockAll() { _chkUnlockAll.Checked = false; }
        void ResetDoubleTap()
        {
            _chkDoubleTap.Checked = false;
            SetNum(_numDoubleTapDelay, 2.0);
            SetNum(_numDoubleTapFactor, 40);
        }

        void UpdateWeakenText()
        {
            if (_chkWeaken == null || _numWeakenPct == null) return;
            _chkWeaken.Text = _lang.T("cheat.weakenDynamic", (int)_numWeakenPct.Value);
        }
    }
}
