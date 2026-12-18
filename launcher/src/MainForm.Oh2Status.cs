// MainForm.Oh2Status.cs - OH2 11.4 底座 / 语音包状态卡
using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        Label _lblOh2Version, _lblVoiceStatus;
        Panel _oh2Card;

        /// <summary>在主页最下面加一张「OH2 11.4 状态」卡。</summary>
        Panel BuildOh2StatusCard(Panel page, int y, int width)
        {
            var card = AddCard(page, "oh2.status", 0, y, width, 124);
            _oh2Card = card;

            _lblOh2Version = AddRawLabel(card, "", 16, 36, width - 32, Color.FromArgb(60, 66, 74), null);
            _lblVoiceStatus = AddRawLabel(card, "", 16, 58, width - 32, Color.Gray, null);

            var btnRefresh = new Button();
            btnRefresh.Location = new Point(16, 84);
            btnRefresh.Size = new Size(110, 28);
            btnRefresh.Text = _lang.T("oh2.refresh");
            btnRefresh.Click += delegate { RefreshOh2Status(); };
            card.Controls.Add(btnRefresh);

            RefreshOh2Status();
            return card;
        }

        string PayloadModsRoot
        {
            get
            {
                return Path.Combine(Path.Combine(Path.Combine(Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory, "payload"), "res_mods"), "2.3.1.2"),
                    Path.Combine("scripts", Path.Combine("client", Path.Combine("gui", "mods"))));
            }
        }

        int CountFiles(string dir)
        {
            try { return Directory.Exists(dir) ? Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Length : 0; }
            catch { return 0; }
        }

        void RefreshOh2Status()
        {
            if (_lblOh2Version == null) return;

            string root = GameDir;
            string gameMods = string.IsNullOrEmpty(root) ? null :
                Path.Combine(Path.Combine(Path.Combine(Path.Combine(Path.Combine(root, "res_mods"), "2.3.1.2"),
                    "scripts"), Path.Combine("client", Path.Combine("gui", "mods"))));

            int payload = CountFiles(PayloadModsRoot);
            int game = CountFiles(gameMods);

            _lblOh2Version.Text = _lang.T("oh2.version",
                payload, game, game >= payload && payload > 0 ? _lang.T("oh2.latest") : _lang.T("oh2.stale"));

            string audioDir = string.IsNullOrEmpty(root) ? null :
                Path.Combine(Path.Combine(Path.Combine(Path.Combine(root, "res_mods"), "2.3.1.2"), "audioww"));
            int voices = CountFiles(audioDir);

            if (voices >= 80)
                _lblVoiceStatus.Text = _lang.T("oh2.voicesYes", voices);
            else
                _lblVoiceStatus.Text = _lang.T("oh2.voicesNo", voices);
        }

    }
}
