using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HansAuto
{
    [DefaultProperty("PKG")]
    class SettingConfig
    {
        //设置84系统连接的IP和端口
        private string ip = Properties.Settings.Default.CNCIP;
        [Category("0 CNC系统连接"), DisplayName("IP"), Description("钻机PC端的IP地址")]
        public string CncIp
        {
            get { return ip; }
            set { ip = value; }
        }
        private int port = Properties.Settings.Default.CNCPort;
        [Category("0 CNC系统连接"), DisplayName("Port"), Description("钻机PC端的端口号")]
        [PasswordPropertyText(true)]
        public int CncPort
        {
            get { return port; }
            set { port = value; }
        }

        //设置复合机械手连接的IP和端口
        private string compositemanipulatorIP = Properties.Settings.Default.CompositeManipulatorIP;
        [Category("1 复合机械手连接"), DisplayName("IP"), DefaultValue("192.168.50.96"), Description("复合机械手IP地址")]
        public string CMIP
        {
            get { return compositemanipulatorIP; }
            set { compositemanipulatorIP = value; }
        }
        private int compositemanipulatorport = Properties.Settings.Default.CompositeManipulatorPort;
        [Category("1 复合机械手连接"), DisplayName("Port"), Description("复合机械手端口号")]
        [PasswordPropertyText(true)]
        public int CMPort
        {
            get { return compositemanipulatorport; }
            set { compositemanipulatorport = value; }
        }

        private string comport = Properties.Settings.Default.COMPort;
        [Category("2 光源串口"), DisplayName("COM"), Description("光源串口号")]
        public string ComPort
        {
            get { return comport; }
            set { comport = value; }
        }

        private ushort pcbdounumber = Properties.Settings.Default.pcbdounumber;
        [Category("3 PCB抖料次数"), DisplayName("NUMBER"), Description("PCB抖料次数")]
        public ushort PcbdouNumber
        {
            get { return pcbdounumber; }
            set { pcbdounumber = value; }
        }

        private int jiuzhengX = Properties.Settings.Default.jiuzhengX;
        [Category("4 钻机放料位补偿"), DisplayName("ΔX"), Description("X方向补偿")]
        public int JiuzhengX
        {
            get { return jiuzhengX; }
            set
            {
                if (value > 5 || value < -5)
                {
                    jiuzhengX = 0;
                }
                else
                {
                    jiuzhengX = value;
                }
            }
        }

        private int jiuzhengY = Properties.Settings.Default.jiuzhengY;
        [Category("4 钻机放料位补偿"), DisplayName("ΔY"), Description("Y方向补偿")]
        public int JiuzhengY
        {
            get { return jiuzhengY; }
            set {
                if (value > 5 || value < -5)
                {
                    jiuzhengY = 0;
                }
                else
                {
                    jiuzhengY = value;
                }               
            }
        }

        private double jiuzhengR = Properties.Settings.Default.jiuzhengR;
        [Category("4 钻机放料位补偿"), DisplayName("ΔR"), Description("角度补偿")]
        public double JiuzhengR
        {
            get { return jiuzhengR; }
            set
            {
                if (value > 1 || value < -1)
                {
                    jiuzhengR = 0;
                }
                else
                {
                    jiuzhengR = value;
                }
            }
        }
    }

    [DefaultProperty("PKG")]
    class SettingConfig2
    {
        private bool centralpin = Properties.Settings.Default.CentralPin;
        [Category("0 钻带零点位置"), DisplayName("是否中心"), Description("钻带零点位置是否位于中心")]
        public bool CentralPin
        {
            get { return centralpin; }
            set { centralpin = value; }
        }

        private bool firstpins = Properties.Settings.Default.FirstPins;
        [Category("1 TWOPIN孔位"), DisplayName("第一套"), Description("是否为第一套孔位")]
        public bool FirstPins
        {
            get { return firstpins; }
            set { firstpins = value; }
        }

        private int spaceingplate = Properties.Settings.Default.SpaceingPlate;
        [Category("2 板孔间距"), DisplayName("板边距"), Description("靶孔离板边距离")]
        public int SpaceingPlate
        {
            get { return spaceingplate; }
            set { spaceingplate = value; }
        }


        public enum FoolHolePosition
        {
            右前,
            右后,
            左前,
            左后
        }

        private int foolhole = Properties.Settings.Default.foolholeposition;
        [Category("3 防呆孔位置"), DisplayName("位置"), Description("防呆孔位置:右前，右后，左前，左后")]
        public FoolHolePosition FoolHole
        {
            get
            {
                if (foolhole == 1)
                {
                    return FoolHolePosition.右前;
                }
                else if (foolhole == 2)
                {
                    return FoolHolePosition.右后;
                }
                else if (foolhole == 3)
                {
                    return FoolHolePosition.左前;
                }
                else
                {
                    return FoolHolePosition.左后;
                }
            }
            set {
                if (value == FoolHolePosition.右前)
                {
                    foolhole = 1;
                }
                else if (value == FoolHolePosition.右后)
                {
                    foolhole = 2;
                }
                else if (value == FoolHolePosition.左前)
                {
                    foolhole = 3;
                }
                else
                {
                    foolhole = 4;
                }
            }
        }

        public enum VersionSetting
        {
            CNC84,
            CNC95
        }

        private int version = Properties.Settings.Default.CNCVersion;
        [Category("4 CNC版本信息"), DisplayName("版本"), Description("")]
        public VersionSetting CNCVersion
        {
            get
            {
                if (version == 0)
                {
                    return VersionSetting.CNC84;
                }
                else
                {
                    return VersionSetting.CNC95;
                }
            }
            set {
                if (value == VersionSetting.CNC84)
                {
                    version = 0;
                }
                else
                {
                    version = 1;
                }
            }
        }

        private double locationx1 = Properties.Settings.Default.PlatePlaceLocationX1;
        [Category("5 第一套台面放置位置"), DisplayName("X1"), Description("第一套台面放置位置")]
        public double LocationX1
        {
            get { return locationx1; }
            set { locationx1 = value; }
        }

        private double locationy1 = Properties.Settings.Default.PlatePlaceLocationY1;
        [Category("5 第一套台面放置位置"), DisplayName("Y1"), Description("第一套台面放置位置")]
        public double LocationY1
        {
            get { return locationy1; }
            set { locationy1 = value; }
        }

        private double locationx2 = Properties.Settings.Default.PlatePlaceLocationX2;
        [Category("6 第二套台面放置位置"), DisplayName("X2"), Description("第二套台面放置位置")]
        public double LocationX2
        {
            get { return locationx2; }
            set { locationx2 = value; }
        }

        private double locationy2 = Properties.Settings.Default.PlatePlaceLocationY2;
        [Category("6 第二套台面放置位置"), DisplayName("Y2"), Description("第二套台面放置位置")]
        public double LocationY2
        {
            get { return locationy2; }
            set { locationy2 = value; }
        }
    }
}
