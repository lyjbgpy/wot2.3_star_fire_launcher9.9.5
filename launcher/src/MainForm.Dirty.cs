// MainForm.Dirty.cs - 「保存所有设置」按钮的闪烁提醒
//
// 玩家改动任意输入（文本框、下拉框、勾选框、数字框）后，
// 底部「保存所有设置」按钮变成橙色并闪烁，提醒还没保存。
// 保存成功后停止闪烁、恢复原样。

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Oh2Launcher
{
    public partial class MainForm
    {
        bool _dirty;
        Timer _dirtyTimer;
        bool _dirtyPhase;
        Color _btnSaveBack, _btnSaveFore;

        void HookDirtyTracking(Control root)
        {
            if (root == null) return;
            if (_btnSave != null)
            {
                _btnSaveBack = _btnSave.BackColor;
                _btnSaveFore = _btnSave.ForeColor;
            }

            foreach (Control c in root.Controls)
            {
                if (c is TextBoxBase || c is ComboBox || c is CheckBox || c is RadioButton)
                {
                    // 只认玩家操作：下拉框用 SelectionChangeCommitted，勾选框用 Click，
                    // 避免页面首次显示 / 程序填值时被误判成"改过数据"
                    if (c is TextBoxBase) ((TextBoxBase)c).TextChanged += DirtyChanged;
                    else if (c is ComboBox) ((ComboBox)c).SelectionChangeCommitted += DirtyChanged;
                    else if (c is CheckBox) ((CheckBox)c).Click += DirtyChanged;
                    else if (c is RadioButton) ((RadioButton)c).Click += DirtyChanged;
                }
                else if (c is NumericUpDown)
                {
                    ((NumericUpDown)c).ValueChanged += DirtyChanged;
                }

                HookDirtyTracking(c);
            }

        }

        void DirtyChanged(object sender, EventArgs e)
        {
            if (_loadingValues) return;
            MarkDirty();
        }

        void MarkDirty()
        {
            if (_dirty) return;
            _dirty = true;
            _dirtyPhase = true;

            if (_dirtyTimer == null)
            {
                _dirtyTimer = new Timer();
                _dirtyTimer.Interval = 550;
                _dirtyTimer.Tick += delegate { BlinkSaveButton(); };
            }
            _dirtyTimer.Start();
            BlinkSaveButton();
        }

        void ClearDirty()
        {
            _dirty = false;
            if (_dirtyTimer != null) _dirtyTimer.Stop();
            if (_btnSave == null) return;
            _btnSave.Text = _lang.T("btn.save");
            try
            {
                _btnSave.BackColor = _btnSaveBack;
                _btnSave.ForeColor = _btnSaveFore;
            }
            catch { }
        }

        void BlinkSaveButton()
        {
            if (_btnSave == null) return;
            _dirtyPhase = !_dirtyPhase;

            _btnSave.Text = _dirtyPhase ? "● " + _lang.T("btn.save") : _lang.T("btn.save");
            try
            {
                _btnSave.BackColor = _dirtyPhase
                    ? Color.FromArgb(255, 196, 92)
                    : Color.FromArgb(255, 236, 200);
                _btnSave.ForeColor = Color.FromArgb(120, 60, 0);
            }
            catch { }
        }
    }
}
