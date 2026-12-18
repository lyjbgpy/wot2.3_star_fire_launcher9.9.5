// MainForm.Oh2Options.cs - OH2 11.4 新增选项（独立小卡，单独保存）
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        NumericUpDown _nuAmmo, _nuAmmoCap, _nuDailyX3;
        CheckBox _ckRamming, _ckBotRoutes, _ckFarGround, _ckSupport, _ckCrossNation;
        Label _lblOh2OptStatus;

        Panel BuildOh2OptionsCard(Panel page, int x, int y, int width)
        {
            var card = AddCard(page, "oh2opt.title", x, y, width, 250);
            AddResetButton(card, width, ResetOh2Options);

            _nuAmmo = AddNumber(card, "oh2opt.ammo", 16, 58, 1m, 10m, 0.5m);
            _nuAmmoCap = AddNumber(card, "oh2opt.ammoCap", 270, 58, 0m, 200m, 1m);
            _nuDailyX3 = AddNumber(card, "oh2opt.dailyX3", 500, 58, 0m, 20m, 1m);

            _ckRamming = AddCheck(card, "oh2opt.ramming", 16, 102, 460);
            AddRawLabel(card, _lang.T("oh2opt.rammingNote"), 36, 124, width - 60, Color.Gray, null);

            _ckBotRoutes = AddCheck(card, "oh2opt.botRoutes", 16, 156, 240);
            _ckFarGround = AddCheck(card, "oh2opt.farGround", 270, 156, 240);

            _ckSupport = AddCheck(card, "oh2opt.support", 16, 184, 240);
            _ckCrossNation = AddCheck(card, "oh2opt.crossNation", 270, 184, 320);
            AddRawLabel(card, _lang.T("oh2opt.supportNote"), 36, 206, width - 60, Color.Gray, null);

            _lblOh2OptStatus = AddRawLabel(card, "", 16, 236, width - 32, Color.Gray, null);

            LoadOh2Options();
            return card;
        }

        ConfigFile LoadConfigFile()
        {
            if (_config != null && _config.Loaded) return _config;
            string root = GameDir;
            if (string.IsNullOrEmpty(root)) return null;
            string path = Path.Combine(Path.Combine(Path.Combine(Path.Combine(Path.Combine(Path.Combine(
                root, "res_mods"), "2.3.1.2"), "scripts"), Path.Combine("client", Path.Combine("gui", "mods"))),
                Path.Combine("offhangar2", "config.json")));
            if (!File.Exists(path)) return null;
            var cfg = new ConfigFile(path);
            return cfg.Load() ? cfg : null;
        }
        NumericUpDown AddNumber(Control parent, string labelKey, int x, int y, decimal min, decimal max, decimal step)
        {
            var lbl = AddRawLabel(parent, _lang.T(labelKey), x, y - 18, 220, Color.Gray, null);
            lbl.Tag = labelKey;

            var nu = new NumericUpDown();
            nu.Location = new Point(x, y);
            nu.Size = new Size(120, 23);
            nu.Minimum = min;
            nu.Maximum = max;
            nu.Increment = step;
            nu.DecimalPlaces = step < 1m ? 1 : 0;
            parent.Controls.Add(nu);
            return nu;
        }

        CheckBox AddCheck(Control parent, string labelKey, int x, int y, int width)
        {
            var ck = new CheckBox();
            ck.Location = new Point(x, y);
            ck.Size = new Size(width, 22);
            ck.Text = _lang.T(labelKey);
            parent.Controls.Add(ck);
            return ck;
        }

        void LoadOh2Options()
        {
            if (_nuAmmo == null) return;
            var cfg = LoadConfigFile();
            if (cfg == null || !cfg.Loaded)
            {
                if (_lblOh2OptStatus != null)
                    _lblOh2OptStatus.Text = _lang.T("oh2opt.noConfig");
                return;
            }

            _nuAmmo.Value = Clamp((decimal)cfg.GetNumber("BATTLE_AMMO_MULTIPLIER", 1.0), _nuAmmo);
            _nuAmmoCap.Value = Clamp((decimal)cfg.GetNumber("BATTLE_AMMO_MULTIPLIER_CAP", 0), _nuAmmoCap);
            _nuDailyX3.Value = Clamp((decimal)cfg.GetNumber("PREMIUM_DAILY_X3_USES", 5), _nuDailyX3);

            _ckRamming.Checked = cfg.GetBool("OH2_RAMMING", false);
            _ckBotRoutes.Checked = cfg.GetBool("OH2_BOT_ROUTES", true);
            _ckFarGround.Checked = cfg.GetBool("OH2_FAR_GROUND", true);
            _ckSupport.Checked = cfg.GetBool("BOTS_SUPPORT_REQUEST", false);
            _ckCrossNation.Checked = cfg.GetBool("SPECIAL_CREW_CROSS_NATION", true);

            if (_lblOh2OptStatus != null)
                _lblOh2OptStatus.Text = _lang.T("oh2opt.loaded");
        }

        void ResetOh2Options()
        {
            _loadingValues = true;
            try
            {
                _nuAmmo.Value = 1.0m;
                _nuAmmoCap.Value = 0m;
                _nuDailyX3.Value = 5m;
                _ckRamming.Checked = false;
                _ckBotRoutes.Checked = true;
                _ckFarGround.Checked = true;
                _ckSupport.Checked = false;
                _ckCrossNation.Checked = true;
            }
            finally { _loadingValues = false; }
            SaveOh2Options();
        }

        static decimal Clamp(decimal v, NumericUpDown nu)
        {
            if (v < nu.Minimum) return nu.Minimum;
            if (v > nu.Maximum) return nu.Maximum;
            return v;
        }

        void SaveOh2Options()
        {
            var cfg = LoadConfigFile();
            if (cfg == null || !cfg.Loaded)
            {
                MessageBox.Show(this, _lang.T("oh2opt.noConfig"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            cfg.Set("BATTLE_AMMO_MULTIPLIER", (double)_nuAmmo.Value);
            cfg.Set("BATTLE_AMMO_MULTIPLIER_CAP", (double)_nuAmmoCap.Value);
            cfg.Set("PREMIUM_DAILY_X3_USES", (double)_nuDailyX3.Value);
            cfg.Set("OH2_RAMMING", _ckRamming.Checked);
            cfg.Set("OH2_BOT_ROUTES", _ckBotRoutes.Checked);
            cfg.Set("OH2_FAR_GROUND", _ckFarGround.Checked);
            cfg.Set("BOTS_SUPPORT_REQUEST", _ckSupport.Checked);
            cfg.Set("SPECIAL_CREW_CROSS_NATION", _ckCrossNation.Checked);

            string err;
            if (!cfg.Save(out err))
            {
                MessageBox.Show(this, err, _lang.T("dialog.error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            _lblOh2OptStatus.Text = _lang.T("oh2opt.saved");
            LogLine("OH2 11.4 选项已保存");
        }
    }
}
