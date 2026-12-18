// MainForm.Crew.cs - 批量换特殊乘员（女性车长）
//
// 启动器不能直接改游戏里的乘员（乘员在 account.dat 里，是 pickle，
// 手工改有写坏存档的风险）。所以这里只写一个"请求文件"，
// 由游戏里的 mod（aifix_stats）在后台读取并调用 OH2 的
// recruits.applySpecialCrew，改完再写结果文件。

using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        const string CrewRequestName = "oh2_crew_request.json";

        void OnApplyFemaleCrewAll()
        {
            string root = GameRootOrNull();
            if (string.IsNullOrEmpty(root))
            {
                MessageBox.Show(this, _lang.T("dialog.notReady"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string path = Path.Combine(root, CrewRequestName);
            string json =
                "{\r\n" +
                "  \"all\": true,\r\n" +
                "  \"tag\": \"women1\",\r\n" +
                "  \"wholeCrew\": true\r\n" +
                "}\r\n";

            try
            {
                File.WriteAllText(path, json, new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, _lang.T("dialog.error"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            _statusLabel.Text = _lang.T("crew.queued");
            LogLine("已写入乘员请求：" + path);
            MessageBox.Show(this, _lang.T("crew.queuedMsg"), _lang.T("dialog.info"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}