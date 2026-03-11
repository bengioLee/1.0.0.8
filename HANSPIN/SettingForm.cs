using log4net;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using static HansAuto.SettingConfig2;

namespace HansAuto
{
    public partial class SettingForm : Form
    {
        //引入参数设置类
        private SettingConfig settingconfig;
        private SettingConfig2 settingconfig2;

        public static SettingForm setting;
        PasswordForm passwordform;

        private static readonly ILog log = LogManager.GetLogger(typeof(SettingForm));

        //定义函数对象
        private Function function;

        //定义参数变量
        private string cncip;
        private int cncport;

        private string cmip;
        private int cmport;

        private string comport;

        private ushort pcbdounumber;

        private int jiuzhengX;
        private int jiuzhengY;
        private double jiuzhengR;

        private bool centralpin;
        private bool firstpins;
        private int spaceingplate;
        private int foolhole;
        private int version;

        private double locationx1;
        private double locationy1;
        private double locationx2;
        private double locationy2;

        public SettingForm()
        {
            InitializeComponent();
            setting = this;
        }

        private void SettingForm_Load(object sender, EventArgs e)
        {
            //创建函数对象
            function = new Function();
            passwordform = new PasswordForm();

            //参数变量赋值
            cncip = Properties.Settings.Default.CNCIP;
            cncport = Properties.Settings.Default.CNCPort;

            cmip = Properties.Settings.Default.CompositeManipulatorIP;
            cmport = Properties.Settings.Default.CompositeManipulatorPort;

            comport = Properties.Settings.Default.COMPort;

            pcbdounumber = Properties.Settings.Default.pcbdounumber;

            jiuzhengX = Properties.Settings.Default.jiuzhengX;
            jiuzhengY = Properties.Settings.Default.jiuzhengY;
            jiuzhengR = Properties.Settings.Default.jiuzhengR;

            centralpin = Properties.Settings.Default.CentralPin;
            firstpins = Properties.Settings.Default.FirstPins;
            spaceingplate = Properties.Settings.Default.SpaceingPlate;
            foolhole = Properties.Settings.Default.foolholeposition;
            version = Properties.Settings.Default.CNCVersion;

            locationx1 = Properties.Settings.Default.PlatePlaceLocationX1;
            locationx2 = Properties.Settings.Default.PlatePlaceLocationX2;
            locationy1 = Properties.Settings.Default.PlatePlaceLocationY1;
            locationy2 = Properties.Settings.Default.PlatePlaceLocationY2;

            //新建参数类对象
            settingconfig = new SettingConfig();
            settingconfig2 = new SettingConfig2();

            //将参数类对象付给控件propertyGrid对象
            propertyGrid1.SelectedObject = settingconfig;
            propertyGrid2.SelectedObject = settingconfig2;
        }

        private void Button1_Click(object sender, EventArgs e)
        {
            if (button1.Text == "参数修改")
            {
                function.LogMessage(log, "进行参数修改!", false); 

                button1.Text = "设置保存";
                propertyGrid1.Enabled = true;               
            }
            else
            {
                if (cncip != settingconfig.CncIp || cncport != settingconfig.CncPort 
                    || cmip != settingconfig.CMIP || cmport != settingconfig.CMPort)
                {
                    function.LogMessage(log, "已更改软件通信连接，请重新启动软件生效!", true);                   
                }

                cncip = settingconfig.CncIp;
                cncport = settingconfig.CncPort;

                cmip = settingconfig.CMIP;
                cmport = settingconfig.CMPort;

                comport = settingconfig.ComPort;

                pcbdounumber = settingconfig.PcbdouNumber;

                jiuzhengX = settingconfig.JiuzhengX;
                jiuzhengY = settingconfig.JiuzhengY;
                jiuzhengR = settingconfig.JiuzhengR;

                //变量记忆保存
                Properties.Settings.Default.CNCIP = cncip;
                Properties.Settings.Default.CNCPort = cncport;    
                Properties.Settings.Default.CompositeManipulatorIP = cmip;
                Properties.Settings.Default.CompositeManipulatorPort = cmport;
                Properties.Settings.Default.COMPort = comport;
                Properties.Settings.Default.pcbdounumber = pcbdounumber;
                Properties.Settings.Default.jiuzhengY = jiuzhengY;
                Properties.Settings.Default.jiuzhengX = jiuzhengX;
                Properties.Settings.Default.jiuzhengR = jiuzhengR;
                Properties.Settings.Default.Save();

                //备份配置参数
                UserConfigBackup.BackupUserConfig();

                propertyGrid1.Enabled = false;                
                button1.Text = "参数修改";

                function.LogMessage(log, "参数修改完成!", false);
            }
        }

        #region 屏蔽焦点事件-回车和空格
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if ((keyData == Keys.Enter || keyData == Keys.Space) && button1.Focused)
            {
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        #endregion

        private void button2_Click(object sender, EventArgs e)
        {
            if (button2.Text == "工艺参数")
            {
                passwordform.ReturnValue = "0";
                //输入密码
                passwordform.ShowDialog();

                if (passwordform.ReturnValue != "1")
                {
                    return;
                }

                function.LogMessage(log, "进行工艺参数修改!", false);
                button2.Text = "参数保存";
                propertyGrid2.Enabled = true;
            }
            else
            {
                if (centralpin != settingconfig2.CentralPin)
                {
                    function.LogMessage(log, "TWOPIN位置工艺参数修改为" + settingconfig2.CentralPin, false);
                }

                if (spaceingplate != settingconfig2.SpaceingPlate)
                {
                    function.LogMessage(log, "板孔间距工艺参数修改为" + settingconfig2.SpaceingPlate, false);
                }

                int curfoolhole;
                if (settingconfig2.FoolHole == FoolHolePosition.右前)
                {
                    curfoolhole = 1;
                    function.LogMessage(log, "防呆孔位置修改为右前", false);
                }
                else if(settingconfig2.FoolHole == FoolHolePosition.右后)
                {
                    curfoolhole = 2;
                    function.LogMessage(log, "防呆孔位置修改为右后", false);
                }
                else if (settingconfig2.FoolHole == FoolHolePosition.左前)
                {
                    curfoolhole = 3;
                    function.LogMessage(log, "防呆孔位置修改为左前", false);
                }
                else
                {
                    curfoolhole = 4;
                    function.LogMessage(log, "防呆孔位置修改为左后", false);
                }

                if (firstpins != settingconfig2.FirstPins)
                {
                    if (settingconfig2.FirstPins)
                    {
                        function.LogMessage(log, "TWOPIN孔位修改为第一套", false);
                    }
                    else
                    {
                        function.LogMessage(log, "TWOPIN孔位修改为第二套", false);
                    }                    
                }

                int curversion;
                if (settingconfig2.CNCVersion == VersionSetting.CNC84)
                {
                    curversion = 0;
                    function.LogMessage(log, "版本修改为CNC84", false);
                }
                else
                {
                    curversion = 1;
                    function.LogMessage(log, "版本修改为CNC95", false);
                }

                centralpin = settingconfig2.CentralPin;
                firstpins = settingconfig2.FirstPins;
                spaceingplate = settingconfig2.SpaceingPlate;
                foolhole = curfoolhole;
                version = curversion;

                locationx1 = settingconfig2.LocationX1;
                locationy1 = settingconfig2.LocationY1;
                locationx2 = settingconfig2.LocationX2;
                locationy2 = settingconfig2.LocationY2;

                Properties.Settings.Default.CentralPin = centralpin;
                Properties.Settings.Default.FirstPins = firstpins;
                Properties.Settings.Default.SpaceingPlate = spaceingplate;
                Properties.Settings.Default.foolholeposition = foolhole;
                Properties.Settings.Default.CNCVersion = version;

                Properties.Settings.Default.PlatePlaceLocationX1 = locationx1;
                Properties.Settings.Default.PlatePlaceLocationY1 = locationy1;
                Properties.Settings.Default.PlatePlaceLocationX2 = locationx2;
                Properties.Settings.Default.PlatePlaceLocationY2 = locationy2;

                Properties.Settings.Default.Save();

                //备份配置参数
                UserConfigBackup.BackupUserConfig();

                propertyGrid2.Enabled = false;
                button2.Text = "工艺参数";
            }         
        }
    }
}
