using Opc.Ua;
using OpcUaHelper;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace HansAuto
{
    public partial class MainForm : Form
    {
        //设置切换窗体为全局变量
        PINDrillCreateForm autoonpinform;
        SettingForm settingform;
        AutoUpDownPlateForm compositemanipulatorform;
        PinPictureForm pictureform;

        public MainForm()
        {
            InitializeComponent();
        }

        private void MainForm_Load(object sender, EventArgs e)
        {
            //实例化窗体对象
            autoonpinform = new PINDrillCreateForm();
            settingform = new SettingForm();
            compositemanipulatorform = new AutoUpDownPlateForm();
            pictureform = new PinPictureForm();

            //初始显示为主页compositemanipulatorform
            compositemanipulatorform.TopLevel = false;
            panel3.Controls.Clear();//清空Panel
            panel3.Controls.Add(compositemanipulatorform);//将页面加载到Panel上
            compositemanipulatorform.Show();
            panel3.Resize += new EventHandler(Panel3_Resize);
            compositemanipulatorform.Size = panel3.Size;//将页面大小修改为Panel大小
            CompositeManipulatorToolStripMenuItem.BackColor = System.Drawing.Color.Silver;//Color，表示该项的背景色--主页选项背景颜色

            //备份配置参数
            UserConfigBackup.BackupUserConfig();
        }

        private void Button1_Click(object sender, EventArgs e)
        {
            this.WindowState = FormWindowState.Minimized;//最小化窗口
        }

        private void Button2_Click(object sender, EventArgs e)
        {
            //关闭键加入确认关闭事件
            DialogResult result = MessageBox.Show("是否确认关闭？", "提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result == DialogResult.Yes)
            {
                //备份配置参数
                UserConfigBackup.BackupUserConfig();

                Application.Exit();//关闭窗口
                AutoUpDownPlateForm.compositeManipulatorForm.tmr_cnc.Stop();
                AutoUpDownPlateForm.compositeManipulatorForm.tmr_modbus.Stop();
                Environment.Exit(0);
            }
        }

        private void CompositeManipulatorToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (CompositeManipulatorToolStripMenuItem.Selected == true)
            {
                CompositeManipulatorToolStripMenuItem.BackColor = System.Drawing.Color.Silver;
                AutoToolStripMenuItem.BackColor = DefaultBackColor;
                SettingToolStripMenuItem.BackColor = DefaultBackColor;
                ExitToolStripMenuItem.BackColor = DefaultBackColor;
                pIN布局图ToolStripMenuItem.BackColor = DefaultBackColor;
            }

            compositemanipulatorform.TopLevel = false;
            panel3.Controls.Clear();
            panel3.Controls.Add(compositemanipulatorform);
            compositemanipulatorform.Show();
            panel3.Resize += new EventHandler(Panel3_Resize);
            compositemanipulatorform.Size = panel3.Size;
        }

        private void AutoToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (AutoToolStripMenuItem.Selected == true)
            {
                CompositeManipulatorToolStripMenuItem.BackColor = DefaultBackColor;
                AutoToolStripMenuItem.BackColor = System.Drawing.Color.Silver;
                SettingToolStripMenuItem.BackColor = DefaultBackColor;
                ExitToolStripMenuItem.BackColor = DefaultBackColor;
                pIN布局图ToolStripMenuItem.BackColor = DefaultBackColor;
            }

            autoonpinform.TopLevel = false;
            panel3.Controls.Clear();
            panel3.Controls.Add(autoonpinform);
            autoonpinform.Show();
            panel3.Resize += new EventHandler(Panel3_Resize);
            autoonpinform.Size = panel3.Size;
        }

        private void pIN布局图ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (pIN布局图ToolStripMenuItem.Selected == true)
            {
                CompositeManipulatorToolStripMenuItem.BackColor = DefaultBackColor;
                AutoToolStripMenuItem.BackColor = DefaultBackColor;
                SettingToolStripMenuItem.BackColor = DefaultBackColor;
                ExitToolStripMenuItem.BackColor = DefaultBackColor;
                pIN布局图ToolStripMenuItem.BackColor = System.Drawing.Color.Silver;
            }

            pictureform.TopLevel = false;
            panel3.Controls.Clear();
            panel3.Controls.Add(pictureform);
            pictureform.Show();
            panel3.Resize += new EventHandler(Panel3_Resize);
            pictureform.Size = panel3.Size;
        }

        private void SettingToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (SettingToolStripMenuItem.Selected == true)
            {
                CompositeManipulatorToolStripMenuItem.BackColor = DefaultBackColor;
                AutoToolStripMenuItem.BackColor = DefaultBackColor;
                SettingToolStripMenuItem.BackColor = System.Drawing.Color.Silver;
                ExitToolStripMenuItem.BackColor = DefaultBackColor;
                pIN布局图ToolStripMenuItem.BackColor = DefaultBackColor;
            }

            settingform.TopLevel = false;
            panel3.Controls.Clear();
            panel3.Controls.Add(settingform);
            settingform.Show();
            panel3.Resize += new EventHandler(Panel3_Resize);
            settingform.Size = panel3.Size;
        }      

        #region 将panel的大小赋值给窗体
        private void Panel3_Resize(object sender, EventArgs e)
        {
            if (autoonpinform != null)
            {
                autoonpinform.Size = panel3.Size;
            }

            if (settingform != null)
            {
                settingform.Size = panel3.Size;
            }
        }
        #endregion

        #region 窗体拖动
        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        public static extern bool SendMessage(IntPtr hwnd, int wMsg, int wParam, int lParam);
        public const int WM_SYSCOMMAND = 0x0112;
        public const int SC_MOVE = 0xF010;
        public const int HTCAPTION = 0x0002;

        /// <summary>
        /// 窗体拖动
        /// </summary>
        private void Panel1_MouseDown(object sender, MouseEventArgs e)
        {
            ReleaseCapture();
            SendMessage(this.Handle, WM_SYSCOMMAND, SC_MOVE + HTCAPTION, 0);
        }
        #endregion

        #region 绘制边框
        private void Panel1_Paint(object sender, PaintEventArgs e)
        {
            Pen p = new Pen(Color.FromArgb(109, 155, 241));
            e.Graphics.DrawRectangle(p, 0, 0, this.panel1.Width - 1, this.panel1.Height - 1);
        }
        #endregion
    }
}
