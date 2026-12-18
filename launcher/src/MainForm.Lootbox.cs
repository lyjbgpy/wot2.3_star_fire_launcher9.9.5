// MainForm.Lootbox.cs - 宝箱价格与概率
//
// 价格存在 SHOP_LOOTBOX_BUNDLES 里，格式是 [[数量, 金币], ...]，是个嵌套
// 数组。界面只开放 4 档（1/5/10/50），写入时按同样格式重建。
//
// 概率：LOOTBOX_TANK_CHANCE 和 LOOTBOX_CREW_BOOK_CHANCE 两项可改，道具那
// 部分是剩下的（100% 减掉前两项），游戏端就是这么算的，所以只读显示。

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        NumericUpDown _numBoxGold1, _numBoxGold5, _numBoxGold10, _numBoxGold50;
        NumericUpDown _numBoxTankChance, _numBoxBookChance;
        NumericUpDown _numBoxWinsPerBox;
        Label _lblBoxItemChance;

        /// <summary>读 SHOP_LOOTBOX_BUNDLES，返回 (数量, 金币) 列表。</summary>
        List<int[]> ReadBundles(object raw)
        {
            var result = new List<int[]>();
            var list = raw as IList<object>;
            if (list == null) return result;

            foreach (var entry in list)
            {
                var pair = entry as IList<object>;
                if (pair == null || pair.Count < 2) continue;
                int count = (int)ConfigFile.ToNumber(pair[0], 0);
                int gold = (int)ConfigFile.ToNumber(pair[1], 0);
                if (count > 0) result.Add(new int[] { count, gold });
            }
            return result;
        }

        /// <summary>把界面上的 4 档价格写回 SHOP_LOOTBOX_BUNDLES。</summary>
        void WriteBundles()
        {
            var counts = new int[] { 1, 5, 10, 50 };
            var boxes = new NumericUpDown[]
            {
                _numBoxGold1, _numBoxGold5, _numBoxGold10, _numBoxGold50
            };

            var list = new List<object>();
            for (int i = 0; i < counts.Length; i++)
            {
                if (boxes[i] == null) continue;
                var pair = new List<object>();
                pair.Add(new JsonNumber(counts[i], false));
                pair.Add(new JsonNumber((double)(int)boxes[i].Value, false));
                list.Add(pair);
            }
            _config.Set("SHOP_LOOTBOX_BUNDLES", list);
        }

        /// <summary>从 config 把宝箱数据填到界面。</summary>
        void FillLootboxControls()
        {
            if (_numBoxGold1 == null || _config == null || !_config.Loaded) return;

            int[] fallbackGold = { 200, 500, 800, 2000 };
            int[] fallbackCount = { 1, 5, 10, 50 };

            _loadingValues = true;
            try
            {
                var bundles = ReadBundles(_config.Get("SHOP_LOOTBOX_BUNDLES"));
                NumericUpDown[] boxes = { _numBoxGold1, _numBoxGold5, _numBoxGold10, _numBoxGold50 };

                for (int i = 0; i < boxes.Length; i++)
                {
                    int gold = fallbackGold[i];
                    if (bundles != null)
                    {
                        // 按"数量"匹配，而不是按位置——用户可能改过档位
                        foreach (var bundle in bundles)
                            if (bundle[0] == fallbackCount[i]) { gold = bundle[1]; break; }
                    }
                    SetNum(boxes[i], gold);
                }

                double tank = _config.GetNumber("LOOTBOX_TANK_CHANCE", 0.12);
                double book = _config.GetNumber("LOOTBOX_CREW_BOOK_CHANCE", 0.35);
                SetNum(_numBoxTankChance, Math.Round(tank * 100.0, 1));
                SetNum(_numBoxBookChance, Math.Round(book * 100.0, 1));
                if (_numBoxWinsPerBox != null)
                    SetNum(_numBoxWinsPerBox, _config.GetNumber("LOOTBOX_WINS_PER_BOX", 1));
            }
            finally
            {
                _loadingValues = false;
            }
            UpdateItemChance();
        }

        /// <summary>道具概率 = 100% - 坦克 - 手册。</summary>
        void UpdateItemChance()
        {
            if (_lblBoxItemChance == null || _numBoxTankChance == null) return;

            double tank = (double)_numBoxTankChance.Value;
            double book = _numBoxBookChance == null ? 0.0 : (double)_numBoxBookChance.Value;
            double rest = 100.0 - tank - book;

            if (rest < 0.0)
            {
                _lblBoxItemChance.Text = "0%";
                _lblBoxItemChance.ForeColor = Color.FromArgb(200, 38, 38);
            }
            else
            {
                _lblBoxItemChance.Text = rest.ToString("0.#") + "%";
                _lblBoxItemChance.ForeColor = Color.FromArgb(30, 36, 46);
            }
        }

        /// <summary>保存宝箱设置。返回 false 表示校验没过。</summary>
        bool ApplyLootboxSettings()
        {
            if (_numBoxTankChance == null || _config == null || !_config.Loaded) return true;

            double tank = (double)_numBoxTankChance.Value;
            double book = (double)_numBoxBookChance.Value;
            if (tank + book > 100.0)
            {
                MessageBox.Show(this, _lang.T("lootbox.badSum"), _lang.T("dialog.warn"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            WriteBundles();
            SetIfNum("LOOTBOX_TANK_CHANCE", Math.Round(tank / 100.0, 4), true);
            SetIfNum("LOOTBOX_CREW_BOOK_CHANCE", Math.Round(book / 100.0, 4), true);

            // 打几局给一个宝箱（游戏自带兜底是 5，这里默认 1）
            if (_numBoxWinsPerBox != null)
                SetIfNum("LOOTBOX_WINS_PER_BOX", (double)(int)_numBoxWinsPerBox.Value, false);
            return true;
        }
    }
}
