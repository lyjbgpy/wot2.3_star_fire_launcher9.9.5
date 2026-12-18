// MainForm.Performance.cs - 2.4 风格的性能分页
using System;
using System.Drawing;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        NumericUpDown _numPerfBotPeriod, _numPerfPlayerPeriod, _numPerfLod;
        CheckBox _chkPerfFullPhysics;

        Panel BuildPerformancePage()
        {
            var page = new Panel();
            page.BackColor = Color.Transparent;
            int width = 780;

            var card = AddCard(page, "group.performance", 0, 0, width, 300);
            AddResetButton(card, width, ResetPerformance);

            AddLabel(card, "perf.botPeriod", 20, 48, 190);
            _numPerfBotPeriod = AddNum(card, 220, 46, 0.05m, 0.5m, 0.2m, 0.05m, 2, 80);
            AddRawLabel(card, _lang.T("perf.seconds"), 306, 48, 180, Color.Gray, null);

            AddLabel(card, "perf.playerPeriod", 20, 88, 190);
            _numPerfPlayerPeriod = AddNum(card, 220, 86, 0.01m, 0.1m, 0.03m, 0.01m, 2, 80);
            AddRawLabel(card, _lang.T("perf.seconds"), 306, 88, 180, Color.Gray, null);

            AddLabel(card, "perf.lodRange", 20, 128, 190);
            _numPerfLod = AddNum(card, 220, 126, 80m, 400m, 240m, 10m, 0, 80);
            AddRawLabel(card, _lang.T("perf.meters"), 306, 128, 180, Color.Gray, null);

            _chkPerfFullPhysics = new CheckBox();
            _chkPerfFullPhysics.Location = new Point(20, 168);
            _chkPerfFullPhysics.Size = new Size(420, 24);
            _chkPerfFullPhysics.Text = _lang.T("perf.fullPhysics");
            card.Controls.Add(_chkPerfFullPhysics);

            AddRawLabel(card, _lang.T("perf.note"), 20, 204, width - 40, Color.Gray, null);
            AddRawLabel(card, _lang.T("perf.note2"), 20, 232, width - 40, Color.FromArgb(160, 90, 30), null);

            return page;
        }

        void LoadPerformanceControls()
        {
            if (_config == null || !_config.Loaded) return;
            SetNum(_numPerfBotPeriod, _config.GetNumber("BATTLE_DRIVE_BOT_PERIOD", 0.2));
            SetNum(_numPerfPlayerPeriod, _config.GetNumber("BATTLE_DRIVE_PERIOD", 0.03));
            SetNum(_numPerfLod, _config.GetNumber("BATTLE_DRIVE_LOD_RANGE", 240));
            if (_chkPerfFullPhysics != null)
                _chkPerfFullPhysics.Checked = _config.GetBool("RB7_FULL_DISTANCE_PHYSICS", false);
        }

        void ApplyPerformanceSettings()
        {
            SetIfNum("BATTLE_DRIVE_BOT_PERIOD", (double)_numPerfBotPeriod.Value, true);
            SetIfNum("BATTLE_DRIVE_PERIOD", (double)_numPerfPlayerPeriod.Value, true);
            SetIfNum("BATTLE_DRIVE_LOD_RANGE", (double)_numPerfLod.Value, true);
            SetIfBool("RB7_FULL_DISTANCE_PHYSICS", _chkPerfFullPhysics != null && _chkPerfFullPhysics.Checked);
        }

        void ResetPerformance()
        {
            _loadingValues = true;
            try
            {
                SetNum(_numPerfBotPeriod, 0.2);
                SetNum(_numPerfPlayerPeriod, 0.03);
                SetNum(_numPerfLod, 240);
                if (_chkPerfFullPhysics != null) _chkPerfFullPhysics.Checked = false;
            }
            finally { _loadingValues = false; }
        }
    }
}
