using log4net;
using Modbus.Device;
using Opc.Ua;
using OpcUaHelper;
using System;
using System.Drawing;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml.Linq;

namespace HansAuto
{
    public partial class AutoUpDownPlateForm : Form
    {
        public static AutoUpDownPlateForm compositeManipulatorForm;

        private static readonly ILog log = LogManager.GetLogger(typeof(AutoUpDownPlateForm));
      
        //定义异步线程对象
        public readonly System.Timers.Timer tmr_cnc = new System.Timers.Timer();

        public readonly System.Timers.Timer tmr_modbus = new System.Timers.Timer();

        //锁
        static object cnclock = new object(), lock2 = new object(), modbuslock = new object();
        static object lock1 = new object();

        //定义OPC对象
        private OpcUaClient opcUaClient;

        //定义modbus对象
        private TcpClient client;
        private ModbusIpMaster master;

        //定义串口通信
        public SerialPort serialPort;

        //定义函数对象
        private Function function;

        //重新连接次数
        private int connectnumber = 0;
        private int connectnumber1 = 0;

        //设置标志位，监测机台动作完成情况
        private int sign = 0;        
        private int sign2 = 0;
        private int rastersign = 0;//光栅报警标志

        //设置循环生产参数
        private int cirproduction2;//总趟数
        private int curproduction2 = 0;//当前生产
        private int ngnumber = 0;
        private int oknumber = 0;

        //是否进行探距
        private int flage1 = 0;

        //光源变量
        public bool flag = false;
        public int redcolor = -1;
        public int greencolor = -1;
        public int bluecolor = -1;

        public int lightstate = 0;

        //上料后拍照结果标志
        private ushort affterupdatecam = 0;

        public AutoUpDownPlateForm()
        {
            InitializeComponent();
            compositeManipulatorForm = this;
            // 新增的扫码钩子 安装全局键盘钩子
            _hookId = SetHook(_hookProc);
            FormClosing += (s, e) => UnhookWindowsHookEx(_hookId);
            EventManager.RegisterEvent("DoReloadInfo", Reloadinfo);
            //创建函数对象
            function = new Function();
        }

        private void CompositeManipulatorForm_Load(object sender, EventArgs e)
        {            
            platewidth.Text = Properties.Settings.Default.textBox_platewidth.ToString();
            platelength.Text = Properties.Settings.Default.textBox_platelength.ToString();
            PCBthickness.Text = Properties.Settings.Default.PCBthickness.ToString();
            platedistance.Text = Properties.Settings.Default.distancehole.ToString();

            totalnumber2.Text = Properties.Settings.Default.totalnumber2.ToString();            
            currentnumber2.Text = Properties.Settings.Default.currentnumber2.ToString();
                     
            textBox_OK.Text = Properties.Settings.Default.OKNumber.ToString();
            textBox_NG.Text = Properties.Settings.Default.NGNumber.ToString();
            checkBox_Scan.Checked = Properties.Settings.Default.EnableScan;
            function.LogMessage(log, $"扫码功能已{(checkBox_Scan.Checked ? "开启" : "关闭")}", false);
            
            try
            {
                function.LogMessage(log,"CNC连接中...",false);

                //实例化连接对象
                opcUaClient = new OpcUaClient
                {
                    UserIdentity = new UserIdentity("service", "worker")
                };

                //使用CancellationTokenSource实现超时
                using (var cts = new CancellationTokenSource(1000))
                {
                    // 创建连接任务
                    var connectTask = Task.Run(() =>
                    {
                        try
                        {
                            // 调用基类连接方法
                            opcUaClient.ConnectServer("opc.tcp://" + Properties.Settings.Default.CNCIP + ":" + Properties.Settings.Default.CNCPort);//连接OPC服务器;
                        }
                        catch
                        {

                        }
                    }, cts.Token);                   
                }               
            }
            catch (Exception)
            {

            }
            finally
            {
                ////实时提取对象的参数设置
                //tmr_cnc.Elapsed += (o, a) =>
                //{
                //    MyTimer_CNC();
                //};
                //tmr_cnc.Interval = 500;
                //tmr_cnc.AutoReset = true; //true-一直循环 ，false-循环一次   
                //tmr_cnc.Enabled = true;
            }

            try
            {
                function.LogMessage(log, "机械手连接中...", false);

                client = new TcpClient();
                client.ConnectAsync(Properties.Settings.Default.CompositeManipulatorIP, Properties.Settings.Default.CompositeManipulatorPort);
                master = ModbusIpMaster.CreateIp(client);
                client.ReceiveTimeout = 300;
            }
            catch (Exception)
            {

            }
            finally
            {
                //实时提取对象的参数设置
                tmr_modbus.Elapsed += (o, a) =>
                {
                    MyTimer_Modbus();
                };
                tmr_modbus.Interval = 500;
                tmr_modbus.AutoReset = true; //true-一直循环 ，false-循环一次   
                tmr_modbus.Enabled = true;
            }

            //连接光源
            OpenLight();

            textBox1.Text = "等待操作中......";

        }

        private void CompositeManipulatorForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            Properties.Settings.Default.totalnumber2 = Convert.ToInt32(totalnumber2.Text);
            Properties.Settings.Default.currentnumber2 = Convert.ToInt32(currentnumber2.Text);

            Properties.Settings.Default.OKNumber = Convert.ToInt32(textBox_OK.Text);
            Properties.Settings.Default.NGNumber = Convert.ToInt32(textBox_NG.Text);
            Properties.Settings.Default.Save();

            //备份配置参数
            UserConfigBackup.BackupUserConfig();

            //取消所有节点订阅
            opcUaClient.RemoveAllSubscription();
        }

        #region 实时提取信息函数
        /// <summary>
        /// 实时提取信息函数
        /// </summary>
        private void MyTimer_CNC()
        {
            lock (cnclock)
            {
                if (InvokeRequired)
                {
                    this.Invoke(new Action(() => {
                        tmr_cnc.Stop();
                        
                        try
                        {
                            string value;
                            //钻机工作情况
                            if (Properties.Settings.Default.CNCVersion == 0)
                            {
                                value = opcUaClient.ReadNode<string>("ns=4;s=Working/StatusMessage");                                
                            }
                            else
                            {
                                value = opcUaClient.ReadNode<string>("ns=4;s=UI/origin/RosiInfo/BlockText");
                            }

                            if (value != null)
                            {
                                textBox6.Text = value;
                                //CNC连接状态
                                textBox_state.Text = "已连接";
                                textBox_state.ForeColor = SystemColors.WindowText;
                            }
                            else
                            {
                                textBox6.Text = "CNC服务器无效";
                                //CNC连接状态
                                textBox_state.Text = "CNC服务器无效";
                                textBox_state.ForeColor = Color.Red;
                            }

                            //生产程序
                            if (Properties.Settings.Default.CNCVersion == 0)
                            {
                                value = opcUaClient.ReadNode<string>("ns=4;s=Protocol/DDE/ActProgram");
                            }
                            else
                            {
                                value = opcUaClient.ReadNode<string>("ns=4;s=UI/origin/FilesAndPaths/ProgramFiles/ProgramGroup/Program");
                            }
                           
                            if (value != null)
                            {
                                textBox_currentdrl.Text = value;
                                textBox_currentdrl.ForeColor = SystemColors.WindowText;
                            }
                            else
                            {
                                //生产程序
                                textBox_currentdrl.Text = "未连接CNC服务器，无法读取钻带";
                                textBox_currentdrl.ForeColor = Color.Red;
                            }

                            tmr_cnc.Start();

                            connectnumber1 = 0;
                        }
                        catch (Exception)
                        {
                            connectnumber1++;
                            var cts = new CancellationTokenSource(150);
                            try
                            {
                                if (connectnumber1 == 1)
                                {
                                    textBox_state.ForeColor = Color.Red;

                                    textBox6.Text = "尝试连接中";

                                    //生产程序
                                    textBox_currentdrl.Text = "断开连接";
                                    textBox_currentdrl.ForeColor = Color.Red;
                                }

                                tmr_cnc.Stop();                                
                                textBox_state.Text = "尝试第" + connectnumber + "连接中...";

                                //实例化连接对象
                                opcUaClient = new OpcUaClient
                                {
                                    UserIdentity = new UserIdentity("service", "worker")
                                };

                                //使用CancellationTokenSource实现超时
                                using (cts)
                                {
                                    // 创建连接任务
                                    var connectTask = Task.Run(() =>
                                    {
                                        try
                                        {
                                            // 调用基类连接方法
                                            opcUaClient.ConnectServer("opc.tcp://" + Properties.Settings.Default.CNCIP + ":" + Properties.Settings.Default.CNCPort);//连接OPC服务器;
                                        }
                                        catch
                                        {

                                        }
                                    }, cts.Token);
                                }

                                tmr_cnc.Start();
                            }
                            catch (Exception)
                            {
                                cts.Dispose(); // 释放资源
                                tmr_cnc.Start();
                            }
                        }
                    }));
                }
                else
                {
                    textBox_state.Text = "CNC无法连接，重启尝试";
                    textBox_state.ForeColor = Color.Red;

                    //生产程序
                    textBox_currentdrl.Text = "断开连接";
                    textBox_currentdrl.ForeColor = Color.Red;

                    tmr_cnc.Stop();//线程结束   

                    function.LogMessage(log, "CNC无法连接,禁止跨线程直接访问控件!", true);                   
                }
            }           
        }

        private void MyTimer_Modbus()
        {
            lock (modbuslock)
            {
                if (InvokeRequired)
                {
                    this.Invoke(new Action(() => {
                        tmr_modbus.Stop();

                        //机械手连接状态
                        try
                        {
                            tmr_modbus.Start();

                            //是否出现报警
                            ushort[] registers1 = master.ReadHoldingRegisters(01, 50, 1);
                            if (registers1[0] == 1)
                            {
                                textBox_compositemanipulator.Text = "已连接---机械手告警";
                                textBox_compositemanipulator.ForeColor = Color.Red;
                            }
                            else
                            {
                                textBox_compositemanipulator.Text = "已连接---正常";
                                textBox_compositemanipulator.ForeColor = SystemColors.WindowText;
                            }

                            //上料后拍照是否成功标志
                            affterupdatecam = master.ReadHoldingRegisters(01, 4, 1)[0];//1成功，0失败

                            if (lightstate == 1)
                            {
                                if (button1.Text == "关闭光源")
                                {
                                    button1.Text = "打开光源";
                                    button1.BackColor = SystemColors.ControlLight;
                                    //关闭光源
                                    SendDataHEX(0x28, 0x00);
                                    lightstate = 0;
                                }
                            }

                            connectnumber = 0;
                        }
                        catch (Exception)
                        {
                            connectnumber++;

                            try
                            {
                                if (connectnumber == 1)
                                {
                                    textBox_compositemanipulator.ForeColor = Color.Red;
                                }

                                tmr_modbus.Stop();
                                client.Close();
                                master.Dispose();
                                textBox_compositemanipulator.Text = "尝试第" + connectnumber + "连接中...";

                                client = new TcpClient();
                                client.ConnectAsync(Properties.Settings.Default.CompositeManipulatorIP, Properties.Settings.Default.CompositeManipulatorPort);
                                master = ModbusIpMaster.CreateIp(client);
                                client.ReceiveTimeout = 300;
                                tmr_modbus.Start();
                            }
                            catch (Exception)
                            {
                                tmr_modbus.Start();
                            }
                        }
                    }));
                }
                else
                {
                    textBox_compositemanipulator.Text = "机械臂无法连接，重启尝试";
                    textBox_compositemanipulator.ForeColor = Color.Red;

                    tmr_modbus.Stop();//线程结束   

                    function.LogMessage(log, "机械臂无法连接,禁止跨线程直接访问控件!", true);
                }
            }            
        }
        #endregion

        /// <summary>
        /// 钻带文件清除
        /// </summary>
        public void DRL_Delete()
        {
            //确认删除文件
            DialogResult result = MessageBox.Show("是否确认删除PIN钻带？", "提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result == DialogResult.Yes)
            {
                try
                {
                    if (opcUaClient == null || !opcUaClient.Connected)
                    {
                        function.LogMessage(log, "PIN钻带清除失败---未连接，检查钻机通信连接!", true);
                        return;
                    }

                    if (ReadNodeText())
                    {                            
                        //未报警
                        if (Properties.Settings.Default.CNCVersion == 0)
                        {
                            opcUaClient.CallMethodByNodeId("ns=4;s=CncProgramControl", "ns=4;s=CncProgramControl/executeCommand", "CM@@@");
                        }
                        else
                        {
                            opcUaClient.CallMethodByNodeId("ns=4;s=UI/Method/RPCTable/RPCCommandTable", "ns=4;s=UI/Method/RPCTable/RPCCommandTable/RPC_CNCCOMMAND", "CM@@@");
                        }

                        function.LogMessage(log, "PIN钻带清除成功!", true);
                    }
                    else
                    {
                        function.LogMessage(log, "PIN钻带清除失败---钻机出现报警!", true);
                    }
                }
                catch (Exception)
                {
                    function.LogMessage(log, "PIN钻带清除失败---钻机未连接!", true);
                }
            }
        }

        /// <summary>
        /// 钻带文件导入
        /// </summary>
        public async void DRL_Import(string name)
        {
            //文件生成，确认是否导入
            DialogResult result = MessageBox.Show("是否导入钻机改后文件？", "提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result == DialogResult.Yes)
            {
                try
                {
                    if (opcUaClient == null || !opcUaClient.Connected)
                    {
                        function.LogMessage(log, "改后文件导入失败---未连接，检查钻机通信连接!", true);
                        return;
                    }

                    //未报警
                    if (ReadNodeText())
                    {
                        if (Properties.Settings.Default.CNCVersion == 0)
                        {
                            //NOAOPR
                            opcUaClient.CallMethodByNodeId("ns=4;s=CncProgramControl", "ns=4;s=CncProgramControl/executeCommand", "NOAOPR");

                            //清除原有钻带
                            opcUaClient.CallMethodByNodeId("ns=4;s=CncProgramControl", "ns=4;s=CncProgramControl/executeCommand", "CM@@@");

                            //清除原有零点
                            opcUaClient.CallMethodByNodeId("ns=4;s=CncProgramControl", "ns=4;s=CncProgramControl/executeCommand", "FAXY");

                            function.WaitFunctions(1);

                            opcUaClient.CallMethodByNodeId("ns=4;s=DataInput", "ns=4;s=DataInput/load part program", name);
                        }
                        else
                        {
                            //NOAOPR
                            opcUaClient.CallMethodByNodeId("ns=4;s=UI/Method/RPCTable/RPCCommandTable", "ns=4;s=UI/Method/RPCTable/RPCCommandTable/RPC_CNCCOMMAND", "NOAOPR");

                            Thread.Sleep(1000);

                            //清除原有钻带
                            opcUaClient.CallMethodByNodeId("ns=4;s=UI/Method/RPCTable/RPCCommandTable", "ns=4;s=UI/Method/RPCTable/RPCCommandTable/RPC_CNCCOMMAND", "CM@@@");

                            Thread.Sleep(1000);

                            //清除原有零点
                            opcUaClient.CallMethodByNodeId("ns=4;s=UI/Method/RPCTable/RPCCommandTable", "ns=4;s=UI/Method/RPCTable/RPCCommandTable/RPC_CNCCOMMAND", "FAXY");

                            Thread.Sleep(1000);

                            opcUaClient.CallMethodByNodeId("ns=4;s=UI/Method/RPCTable/RPCCommandTable", "ns=4;s=UI/Method/RPCTable/RPCCommandTable/RPC_LOAD", name, "PROGRAM");
                        }   

                        Task linewaitError = new Task(() => { StateWaitError3(); });
                        linewaitError.Start();
                        await linewaitError;

                        if (sign != 1)
                        {
                            function.LogMessage(log, "改后文件导入失败!", true);
                        }
                        else
                        {
                            function.LogMessage(log, "改后文件导入成功!", true);
                        }                        
                    }
                    else
                    {
                        function.LogMessage(log, "改后文件导入失败---钻机出现报警!", true);
                    }
                }
                catch (Exception)
                {
                    function.LogMessage(log, "改后文件导入失败---钻机未连接!", true);
                }
            }
        }                                            

        private async void Upplate_Click(object sender, EventArgs e)
        {           
            if (upplate.BackColor != Color.SeaGreen)
            {
                function.LogMessage(log, "请检查其他操作是否完成，完成后点击解锁按钮!", true);
                return;
            }

            if (platedistance.Text == "0")
            {
                function.LogMessage(log, "请先生成改后PIN文件，再执行!", true);
                return;
            }

            //读取相关状态是否到位
            if (!ReadState())
            {
                return;
            }

            try
            {
                if (platewidth.Text == "" || platelength.Text == "" || Convert.ToDouble(platewidth.Text) == 0 || Convert.ToDouble(platelength.Text) == 0)
                {
                    function.LogMessage(log, "请设置板材宽度和板材长度(总趟数不为0)!", true);
                    return;
                }
            }
            catch (Exception)
            {
                function.LogMessage(log, "板材宽度或板材长度输入格式错误!", true);
                return;
            }

            try
            {
                if (PCBthickness.Text == "" || Convert.ToDouble(PCBthickness.Text) == 0)
                {
                    function.LogMessage(log, "请设置PCB厚度(厚度不为0)!", true);
                    return;
                }
            }
            catch (Exception)
            {
                function.LogMessage(log, "PCB厚度输入格式错误!", true);
                return;
            }

            if (check_productionloop2.Checked && startloop2.BackColor == Color.Yellow)
            {
                if (upplate.BackColor == Color.SeaGreen && startprocess.BackColor == SystemColors.Control && downplate.BackColor == SystemColors.Control)
                {
                    flage1 = 1;
                }
                else
                {
                    flage1 = 0;
                }
            }
            else
            {
                if (upplate.BackColor == Color.SeaGreen)
                {
                    flage1 = 1;
                }
                else
                {
                    flage1 = 0;
                }
            }

            //提前拍照未过时弹窗报错
            if (flage1 == 0)
            {
                if (affterupdatecam == 0)
                {
                    startprocess.BackColor = SystemColors.Control;
                    downplate.BackColor = SystemColors.Control;
                    NGplate.BackColor = SystemColors.Control;
                    function.LogMessage(log, "错误---上料到台面拍照出错，查看板材是否偏移或无料!", true);  
                    return;
                }
            }
           
            if (button1.Text == "打开光源")
            {               
                //打开光源
                int reslutedata = SendDataHEX(0x28, 0xFF);

                if (reslutedata == -1)
                {
                    function.LogMessage(log, "错误---光源已断开连接!", true);
                    lightsatus.Text = "光源断开";
                    lightsatus.ForeColor = Color.Red;
                    button4.Text = "连接";
                    button4.BackColor = SystemColors.ControlLight;
                    serialPort.Close();
                    return;
                }

                button1.Text = "关闭光源";
                button1.BackColor = Color.SeaGreen;
            }

            startprocess.BackColor = SystemColors.Control;
            downplate.BackColor = SystemColors.Control;
            NGplate.BackColor = SystemColors.Control;
            upplate.BackColor = Color.Yellow;
            try
            {               
                //检查钻机是否出现报警                
                function.LogMessage(log, "上料等待钻机响应中---检查钻机是否报警!", false);
                Task linewaitError = new Task(() => { StateWaitError1(); });
                linewaitError.Start();
                await linewaitError;

                if (sign != 1)
                {
                    function.LogMessage(log, "钻机错误未解决，请等待错误解决再上料!", true);
                    upplate.BackColor = Color.SeaGreen;
                    return;
                }

                //等待吸附关闭和到达P位信号
                function.LogMessage(log, "等待吸附关闭和到达P位信号!", false);
                linewaitError = new Task(() => { CloseAdsorptionWait(); });
                linewaitError.Start();
                await linewaitError;

                if (sign != 1)
                {
                    function.LogMessage(log, "吸附关闭等待超时，检查吸附是否关闭及是否到P位!", true);
                    upplate.BackColor = Color.SeaGreen;
                    return;
                }

                ////移动台面到上料位置---上料平台已在P位，无需退P              
                //opcUaClient.CallMethodByNodeId("ns=4;s=CncProgramControl", "ns=4;s=CncProgramControl/executeCommand", "P");

                //异步等待机械手空闲
                function.LogMessage(log, "上料等待机械手空闲中!", false);
                Task linewait12 = new Task(() => { StateWait12(); });
                linewait12.Start();
                await linewait12;

                if (sign != 1)
                {
                    function.LogMessage(log, "等待机械手空闲超时，重新点击上料!", true);
                    upplate.BackColor = Color.SeaGreen;
                    return;
                }

                //第一趟或出现错误后需探测距离
                if (curproduction2 == 1 || flage1 == 1 || affterupdatecam == 0)
                {
                    master.WriteSingleRegister(1, 108, 1);
                }

                ushort bux = (ushort)(Properties.Settings.Default.jiuzhengX + 5);
                ushort buy = (ushort)(Properties.Settings.Default.jiuzhengY + 5);
                ushort bur = (ushort)(Math.Floor((Properties.Settings.Default.jiuzhengR + 1)*1000));
                //发送补偿值
                master.WriteSingleRegister(1, 135, bux);
                master.WriteSingleRegister(1, 136, buy);
                Thread.Sleep(200);
                master.WriteSingleRegister(1, 139, bur);

                //发送孔间距
                master.WriteSingleRegister(1, 134, Convert.ToUInt16(Math.Floor(Convert.ToDouble(platedistance.Text))));

                if (!Properties.Settings.Default.FirstPins)
                {
                    //发送防呆孔距离
                    master.WriteSingleRegister(1, 137, Convert.ToUInt16(Math.Floor(Properties.Settings.Default.foolholedistance)));
                    //使用第二套
                    master.WriteSingleRegister(1, 138, 2);
                }
                else
                {
                    //发送防呆孔距离
                    master.WriteSingleRegister(1, 137, Convert.ToUInt16(Math.Floor(Properties.Settings.Default.foolholedistance)));
                    //使用第一套
                    master.WriteSingleRegister(1, 138, 1);
                }

                //发送PCB厚度
                master.WriteSingleRegister(1, 109, Convert.ToUInt16(Math.Floor(Convert.ToDouble(PCBthickness.Text) * 1000)));
                //发送板材宽度
                master.WriteSingleRegister(1, 106, Convert.ToUInt16(Math.Floor(Convert.ToDouble(platewidth.Text))));
                //发送板材长度
                master.WriteSingleRegister(1, 107, Convert.ToUInt16(Math.Floor(Convert.ToDouble(platelength.Text))));
                //发送抖料次数
                master.WriteSingleRegister(1, 119, Properties.Settings.Default.pcbdounumber);

                //上料
                await master.WriteSingleRegisterAsync(01, 100, 1);
                function.WaitFunctions_ms(400);
                await master.WriteSingleRegisterAsync(01, 100, 0);
                master.WriteSingleRegister(1, 108, 0);

                //等待机械手上料到台面
                function.LogMessage(log, "上料等待机械手上料到台面!", false);
                Task linewait13 = new Task(() => { StateWait13(); });
                linewait13.Start();
                await linewait13;

                if (sign == 2)
                {
                    function.LogMessage(log, "上料到台面出错，解决问题后重新上料!", true);
                    upplate.BackColor = Color.SeaGreen;
                    return;
                }

                if (sign == 106)
                {
                    function.LogMessage(log, "上料掉板，解决问题后重新上料!", true);
                    upplate.BackColor = Color.SeaGreen;
                    return;
                }

                if (sign != 1)
                {
                    function.LogMessage(log, "上料到台面超时，重新点击上料!", true);
                    upplate.BackColor = Color.SeaGreen;
                    return;
                }

                upplate.BackColor = SystemColors.MenuHighlight;
                startprocess.BackColor = Color.SeaGreen;

                function.LogMessage(log, "机械手上料完成!", false);

                //循环加工
                if (check_productionloop2.Checked && startloop2.BackColor == Color.Yellow)
                {
                    function.LogMessage(log, "进行循环加工!", false);

                    //启动加工
                    Startprocess_Click(sender, e);
                }
            }
            catch (Exception)
            {
                function.LogMessage(log, "错误---通信错误!", true);         
                upplate.BackColor = Color.SeaGreen;
            }
        }

        public void StateWait12()
        {
            sign = 0;
            while (sign == 0)
            {
                ushort[] state = master.ReadHoldingRegisters(01, 1, 1);//机械手准备就绪
                if (state[0] == 0)
                {
                    //许可上料
                    sign = 1;
                    break;
                }

                state = master.ReadHoldingRegisters(01, 50, 1);//告警状态
                if (state[0] == 1)
                {
                    //告警
                    sign = 2;
                    break;
                }
            }
        }

        public void StateWait13()
        {
            sign = 0;
            ushort[] statelight;
            lightstate = 0;
            rastersign = 0;
            while (sign == 0)
            {
                statelight = master.ReadHoldingRegisters(01, 18, 1);//关闭光源
                if (statelight[0] == 1 && lightstate == 0)
                {
                    if (button1.Text == "关闭光源")
                    {
                        lightstate = 1;
                    }
                }

                ushort[] state = master.ReadHoldingRegisters(01, 2, 1);//等待上料机械手上料完成
                if (state[0] == 1)
                {
                    //机械手上料完成
                    sign = 1;
                    break;
                }

                if (state[0] == 2)
                {
                    //机械手上料出错
                    sign = 2;
                    break;
                }

                if (state[0] == 106)
                {
                    //机械手上料掉板出错
                    sign = 106;
                    break;
                }

                state = master.ReadHoldingRegisters(01, 50, 1);//告警状态
                if (state[0] == 1)
                {
                    //告警
                    sign = 2;
                    break;
                }

                if (rastersign == 0)
                {
                    if (master.ReadHoldingRegisters(01, 28, 1)[0] == 1)
                    {
                        function.LogMessage(log, "光栅报警，请点击继续程序进行恢复!", true);
                        rastersign = 1;
                    }
                }
            }
        }

        private async void Startprocess_Click(object sender, EventArgs e)
        {
            //判断其他操作是否完成
            if (startprocess.BackColor != Color.SeaGreen)
            {
                function.LogMessage(log, "请检查其他操作是否完成，完成后点击解锁按钮!", true);
                return;
            }

            //读取相关状态是否到位
            if (!ReadState())
            {
                return;
            }

            try
            {
                if (platewidth.Text == "" || platelength.Text == "" || Convert.ToDouble(platewidth.Text) == 0 || Convert.ToDouble(platelength.Text) == 0)
                {
                    function.LogMessage(log, "请设置板材宽度和板材长度(总趟数不为0)!", true);
                    return;
                }
            }
            catch (Exception)
            {
                function.LogMessage(log, "板材宽度或板材长度输入格式错误!", true);
                return;
            }

            try
            {
                if (PCBthickness.Text == "" || Convert.ToDouble(PCBthickness.Text) == 0)
                {
                    function.LogMessage(log, "请设置PCB厚度(厚度不为0)!", true);
                    return;
                }
            }
            catch (Exception)
            {
                function.LogMessage(log, "PCB厚度输入格式错误!", true);
                return;
            }           

            if (textBox_currentdrl.Text == "" || textBox_currentdrl.Text == null)
            {
                function.LogMessage(log, "请先进行PIN计算，导入新的改后PIN文件!", true);
                return;
            }

            upplate.BackColor = SystemColors.Control;
            downplate.BackColor = SystemColors.Control;
            NGplate.BackColor = SystemColors.Control;
            startprocess.BackColor = Color.Yellow;

            try
            {
                //检查钻机是否出现报警               
                function.LogMessage(log, "等待钻机加工中---检查钻机是否报警!", false);
                Task linewaitError = new Task(() => { StateWaitError1(); });
                linewaitError.Start();
                await linewaitError;

                if (sign != 1)
                {
                    function.LogMessage(log, "钻机错误未解决，请等待错误解决再点击启动加工!", true);                    
                    startprocess.BackColor = Color.SeaGreen;
                    return;
                }

                //启动加工
                function.LogMessage(log, "钻机加工中!", false);
                if (Properties.Settings.Default.CNCVersion == 0)
                {
                    opcUaClient.CallMethodByNodeId("ns=4;s=CncProgramControl", "ns=4;s=CncProgramControl/pressStartKey");
                }
                else
                {
                    opcUaClient.CallMethodByNodeId("ns=4;s=UI/Method/RPCTable/RPCCommandTable", "ns=4;s=UI/Method/RPCTable/RPCCommandTable/RPC_START");
                }

                //第一次确认是否加工完成                
                linewaitError = new Task(() => { StartWait(); });
                linewaitError.Start();
                await linewaitError;
               
                //第二次确认是否到P位并且吸附关闭
                if (sign2 == 1)
                {
                    function.LogMessage(log, "加工到100%，等待到P位并且吸附关闭!", false);

                    linewaitError = new Task(() => { StartWait2(); });
                    linewaitError.Start();
                    await linewaitError;
                }

                //CCD识别失败去NG板位
                if (sign2 == 4) 
                {
                    function.LogMessage(log, "CCD识别失败去NG板位!", false);

                    string name = Path.GetFullPath(textBox_currentdrl.Text);
                    if (Properties.Settings.Default.CNCVersion == 0)
                    {
                        opcUaClient.CallMethodByNodeId("ns=4;s=CncProgramControl", "ns=4;s=CncProgramControl/executeCommand", "NOAOPR");

                        function.WaitFunctions_ms(300);

                        opcUaClient.CallMethodByNodeId("ns=4;s=CncProgramControl", "ns=4;s=CncProgramControl/executeCommand", "P");

                        function.WaitFunctions_ms(300);

                        //关闭吸附
                        opcUaClient.CallMethodByNodeId("ns=4;s=CncProgramControl", "ns=4;s=CncProgramControl/executeCommand", "M54");

                        //等待吸附关闭和到达P位信号
                        function.LogMessage(log, "等待吸附关闭和到达P位信号!", false);
                        linewaitError = new Task(() => { CloseAdsorptionWait(); });
                        linewaitError.Start();
                        await linewaitError;

                        function.WaitFunctions_ms(300);

                        opcUaClient.CallMethodByNodeId("ns=4;s=CncProgramControl", "ns=4;s=CncProgramControl/executeCommand", "CM@@@FAXY");

                        Thread.Sleep(500);
                      
                        opcUaClient.CallMethodByNodeId("ns=4;s=DataInput", "ns=4;s=DataInput/load part program", name);

                        if (sign != 1)
                        {
                            function.LogMessage(log, "吸附关闭等待超时，检查吸附是否关闭及是否到P位!", true);
                            startprocess.BackColor = SystemColors.MenuHighlight;
                            NGplate.BackColor = Color.SeaGreen;
                            return;
                        }
                    }
                    else
                    {
                        opcUaClient.CallMethodByNodeId("ns=4;s=UI/Method/RPCTable/RPCCommandTable", "ns=4;s=UI/Method/RPCTable/RPCCommandTable/RPC_ABORT");

                        Thread.Sleep(1200);

                        opcUaClient.CallMethodByNodeId("ns=4;s=UI/Method/RPCTable/RPCCommandTable", "ns=4;s=UI/Method/RPCTable/RPCCommandTable/RPC_CNCCOMMAND", "NOAOPRP");
                       
                        Thread.Sleep(1500);

                        //关闭吸附
                        opcUaClient.CallMethodByNodeId("ns=4;s=UI/Method/RPCTable/RPCCommandTable", "ns=4;s=UI/Method/RPCTable/RPCCommandTable/RPC_CNCCOMMAND", "SCRP,SCADMOFFVACUUM");

                        //95吸附是否关闭到位
                        function.LogMessage(log, "等待吸附关闭到位信号!", false);
                        linewaitError = new Task(() => { FinshOrErrorState(20, 120); });
                        linewaitError.Start();
                        await linewaitError;

                        //吸附关闭出错
                        if (sign != 1)
                        {
                            function.LogMessage(log, "吸附关闭等待超时!", true);
                            startprocess.BackColor = SystemColors.MenuHighlight;
                            NGplate.BackColor = Color.SeaGreen;
                            return;
                        }

                        //等待PLC吸附关闭和到达P位信号
                        function.LogMessage(log, "等待吸附关闭和到达P位信号!", false);
                        linewaitError = new Task(() => { CloseAdsorptionWait(); });
                        linewaitError.Start();
                        await linewaitError;

                        if (sign != 1)
                        {
                            function.LogMessage(log, "吸附关闭等待超时，检查吸附是否关闭及是否到P位!", true);
                            startprocess.BackColor = SystemColors.MenuHighlight;
                            NGplate.BackColor = Color.SeaGreen;
                            return;
                        }
                    }

                    //循环加工
                    if (check_productionloop2.Checked && startloop2.BackColor == Color.Yellow)
                    {                                              
                        linewaitError = new Task(() => { StateWaitError2(); });
                        linewaitError.Start();
                        await linewaitError;

                        startprocess.BackColor = SystemColors.MenuHighlight;
                        NGplate.BackColor = Color.SeaGreen;

                        if (sign == 1)
                        {                       
                            //NG板位
                            function.LogMessage(log, "加工NG，准备NG下料!", false);
                            NGplate_Click(sender, e);
                        }
                        else
                        {
                            function.LogMessage(log, "错误---钻机报警未解决!", false);                            
                        }

                        return;
                    }
                    else
                    {
                        linewaitError = new Task(() => { StartWaitEnd(); });
                        linewaitError.Start();
                        await linewaitError;

                        //暂停程序
                        function.LogMessage(log, "暂停程序!", false);
                        master.WriteSingleRegister(1, 63, 1);
                        function.WaitFunctions_ms(150);
                        master.WriteSingleRegister(1, 63, 0);
                        function.LogMessage(log, "CCD识别失败，选择重新启动加工或者选择NG下料!", true);
                        startprocess.BackColor = Color.SeaGreen;
                        NGplate.BackColor = Color.SeaGreen;
                        return;
                    }                  
                }

                if (sign2 == 2)
                {
                    //暂停程序
                    function.LogMessage(log, "暂停程序!", false);
                    master.WriteSingleRegister(1, 63, 1);
                    function.WaitFunctions_ms(150);
                    master.WriteSingleRegister(1, 63, 0);
                    function.LogMessage(log, "加工过程中出错，重新启动加工!", true);
                    startprocess.BackColor = Color.SeaGreen;
                    return;
                }

                if (sign2 != 1)
                {
                    function.LogMessage(log, "加工人工干预提前结束，按需求是否需要重新启动加工!", true);
                    startprocess.BackColor = Color.SeaGreen;
                    return;
                }
                
                startprocess.BackColor = SystemColors.MenuHighlight;
                downplate.BackColor = Color.SeaGreen;

                function.LogMessage(log, "加工完成!", false);

                //循环加工---下料
                if (check_productionloop2.Checked && startloop2.BackColor == Color.Yellow)
                {
                    //异步等待
                    function.LogMessage(log, "等待下料中!", false);
                    Task cirstartwait = new Task(() => { CirStartWait(); });
                    cirstartwait.Start();
                    await cirstartwait;

                    if (sign == 1)
                    {
                        //下料
                        function.LogMessage(log, "下料!", false);
                        Downplate_Click(sender, e);
                    }
                    else
                    {
                        function.LogMessage(log, "加工结束，手动点击下料!", true);                       
                    }
                }
            }
            catch (Exception)
            {
                function.LogMessage(log, "错误---通信错误!", true);               
                startprocess.BackColor = Color.Red;
            }
        }

        public void StartWait()
        {            
            sign2 = 0;
            rastersign = 0;
            if (Properties.Settings.Default.CNCVersion == 1)
            {
                Thread.Sleep(2000);
            }
            else
            {
                Thread.Sleep(2000);
            }

            while (sign2 == 0)
            {
                if (Properties.Settings.Default.CNCVersion == 0)
                {
                    //100%
                    if (opcUaClient.ReadNode<string>("ns=4;s=Working/StatusMessage").Contains("100%"))
                    {
                        sign2 = 1;
                        break;
                    }

                    //CCD相机识别失败
                    if (opcUaClient.ReadNode<string>("ns=4;s=Working/StatusMessage").Contains("[77,170]")
                        || opcUaClient.ReadNode<string>("ns=4;s=Working/StatusMessage").Contains("[165,170]")
                        || opcUaClient.ReadNode<string>("ns=4;s=Working/StatusMessage").Contains("[167,170]"))
                    {
                        sign2 = 4;
                        break;
                    }
                }
                else
                {
                    //[48]程序结束
                    if (opcUaClient.ReadNode<string>("ns=4;s=UI/origin/RosiInfo/BlockErrorNumber").Contains("INTE-20010079"))
                    {
                        sign2 = 1;
                        break;
                    }

                    //CCD相机识别失败
                    if (opcUaClient.ReadNode<string>("ns=4;s=UI/origin/RosiInfo/BlockErrorNumber").Contains("APPL-20000032")
                        || opcUaClient.ReadNode<string>("ns=4;s=UI/origin/RosiInfo/BlockErrorNumber").Contains("APPL-20000057"))
                    {
                        sign2 = 4;
                        break;
                    }
                }

                if (rastersign == 0)
                {
                    if (master.ReadHoldingRegisters(01, 28, 1)[0] == 1)
                    {
                        function.LogMessage(log, "光栅报警，请点击继续程序进行恢复!", true);
                        rastersign = 1;
                    }
                }
            }

        }

        //加工完成二次确认吸附关闭和P到位
        public void StartWait2()
        {
            sign2 = 0;
            rastersign = 0;
            while (sign2 == 0)
            {
                if (master.ReadHoldingRegisters(01, 29, 1)[0] == 1)
                {
                    sign2 = 1;
                    function.LogMessage(log, "已经读到p位信号!", false);
                    break;
                }

                if (Properties.Settings.Default.CNCVersion == 0)
                {
                    //CCD相机识别失败
                    if (opcUaClient.ReadNode<string>("ns=4;s=Working/StatusMessage").Contains("[77,170]")
                        || opcUaClient.ReadNode<string>("ns=4;s=Working/StatusMessage").Contains("[165,170]")
                        || opcUaClient.ReadNode<string>("ns=4;s=Working/StatusMessage").Contains("[167,170]"))
                    {
                        sign2 = 4;
                        break;
                    }
                }
                else
                {
                    //CCD相机识别失败
                    if (opcUaClient.ReadNode<string>("ns=4;s=UI/origin/RosiInfo/BlockErrorNumber").Contains("APPL-20000032")
                        || opcUaClient.ReadNode<string>("ns=4;s=UI/origin/RosiInfo/BlockErrorNumber").Contains("APPL-20000057"))
                    {
                        sign2 = 4;
                        break;
                    }
                }

                if (rastersign == 0)
                {
                    if (master.ReadHoldingRegisters(01, 28, 1)[0] == 1)
                    {
                        function.LogMessage(log, "光栅报警，请点击继续程序进行恢复!", true);
                        rastersign = 1;
                    }
                }
            }
        }

        public void CirStartWait()
        {
            sign = 0;
            while (sign == 0)
            {
                if (Properties.Settings.Default.CNCVersion == 0)
                {
                    if (opcUaClient.ReadNode<string>("ns=4;s=Working/StatusMessage").Contains("[48]"))
                    {
                        sign = 1;
                        break;
                    }
                }
                else
                {
                    if (opcUaClient.ReadNode<string>("ns=4;s=UI/origin/RosiInfo/BlockErrorNumber").Contains("INTE-20010079"))
                    {
                        sign = 1;
                        break;
                    }
                }
            }
        }

        //吸附关闭和P到位
        public void CloseAdsorptionWait()
        {
            sign = 0;
            while (sign == 0)
            {
                if (master.ReadHoldingRegisters(01, 29, 1)[0] == 1)
                {
                    sign = 1;
                    break;
                }
            }
        }

        private async void NGplate_Click(object sender, EventArgs e)
        {
            //DialogResult result = MessageBox.Show("确认是否NG下料？？？", "提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            //if (result == DialogResult.No)
            //{
            //    function.LogMessage(log, "取消NG自动下料!", false);
            //    return;
            //}

            if (NGplate.BackColor != Color.SeaGreen)
            {
                function.LogMessage(log, "请检查其他操作是否完成，完成后点击解锁按钮!", true);
                return;
            }

            if (platedistance.Text == "0")
            {
                function.LogMessage(log, "请先生成改后PIN文件，再执行!", true);
                return;
            }

            //读取相关状态是否到位
            if (!ReadState())
            {
                return;
            }

            try
            {
                if (platewidth.Text == "" || platelength.Text == "" || Convert.ToDouble(platewidth.Text) == 0 || Convert.ToDouble(platelength.Text) == 0)
                {
                    function.LogMessage(log, "请设置板材宽度和板材长度(总趟数不为0)!", true);
                    return;
                }
            }
            catch (Exception)
            {
                function.LogMessage(log, "板材宽度或板材长度输入格式错误!", true);
                return;
            }

            try
            {
                if (PCBthickness.Text == "" || Convert.ToDouble(PCBthickness.Text) == 0)
                {
                    function.LogMessage(log, "请设置PCB厚度(厚度不为0)!", true);
                    return;
                }
            }
            catch (Exception)
            {
                function.LogMessage(log, "PCB厚度输入格式错误!", true);
                return;
            }

            startprocess.BackColor = SystemColors.Control;
            upplate.BackColor = SystemColors.Control;
            downplate.BackColor = SystemColors.Control;
            NGplate.BackColor = Color.Yellow;

            try
            {
                //异步等待钻机报警解除
                function.LogMessage(log, "NG下料等待钻机响应中---检查钻机是否报警!", false);
                Task linewaitError = new Task(() => { StateWaitError1(); });
                linewaitError.Start();
                await linewaitError;

                if (sign != 1)
                {
                    function.LogMessage(log, "钻机错误未解决，请等待错误解决再点击NG下料!", true);
                    NGplate.BackColor = Color.SeaGreen;
                    return;
                }

                if (!check_productionloop2.Checked)
                {
                    if (Properties.Settings.Default.CNCVersion == 0)
                    {

                        opcUaClient.CallMethodByNodeId("ns=4;s=CncProgramControl", "ns=4;s=CncProgramControl/executeCommand", "P");

                        function.WaitFunctions_ms(300);

                        //关闭吸附
                        opcUaClient.CallMethodByNodeId("ns=4;s=CncProgramControl", "ns=4;s=CncProgramControl/executeCommand", "M54");
                    }
                    else
                    {
                        opcUaClient.CallMethodByNodeId("ns=4;s=UI/Method/RPCTable/RPCCommandTable", "ns=4;s=UI/Method/RPCTable/RPCCommandTable/RPC_CNCCOMMAND", "P");

                        Thread.Sleep(1000);

                        //关闭吸附
                        opcUaClient.CallMethodByNodeId("ns=4;s=UI/Method/RPCTable/RPCCommandTable", "ns=4;s=UI/Method/RPCTable/RPCCommandTable/RPC_CNCCOMMAND", "SCRP,SCADMOFFVACUUM");

                        //95吸附是否关闭到位
                        function.LogMessage(log, "等待吸附关闭到位信号!", false);
                        linewaitError = new Task(() => { FinshOrErrorState(20, 120); });
                        linewaitError.Start();
                        await linewaitError;

                        //吸附关闭出错
                        if (sign != 1)
                        {
                            function.LogMessage(log, "吸附关闭出错!", true);
                            NGplate.BackColor = Color.SeaGreen;
                            return;
                        }                
                    }
                    function.WaitFunctions_ms(200);
                }

                //等待吸附关闭和到达P位信号
                function.LogMessage(log, "等待吸附关闭和到达P位信号!", false);
                linewaitError = new Task(() => { CloseAdsorptionWait(); });
                linewaitError.Start();
                await linewaitError;

                if (sign != 1)
                {
                    function.LogMessage(log, "吸附关闭等待超时，检查吸附是否关闭及是否到P位!", true);
                    NGplate.BackColor = Color.SeaGreen;
                    return;
                }

                //NG下料等待机械手空闲    
                function.LogMessage(log, "NG下料等待机械手空闲!", false);
                Task savabwait = new Task(() => { NGStateWait(); });
                savabwait.Start();
                await savabwait;

                if (sign != 1)
                {
                    function.LogMessage(log, "NG下料等待超时，重新点击NG下料!", true);
                    NGplate.BackColor = Color.SeaGreen;
                    return;
                }

                ushort bux = (ushort)(Properties.Settings.Default.jiuzhengX + 5);
                ushort buy = (ushort)(Properties.Settings.Default.jiuzhengY + 5);
                ushort bur = (ushort)(Math.Floor((Properties.Settings.Default.jiuzhengR + 1) * 1000));
                //发送补偿值
                master.WriteSingleRegister(1, 135, bux);
                master.WriteSingleRegister(1, 136, buy);
                Thread.Sleep(200);
                master.WriteSingleRegister(1, 139, bur);

                //发送孔间距
                master.WriteSingleRegister(1, 134, Convert.ToUInt16(Math.Floor(Convert.ToDouble(platedistance.Text))));

                if (!Properties.Settings.Default.FirstPins)
                {
                    //发送防呆孔距离
                    master.WriteSingleRegister(1, 137, Convert.ToUInt16(Math.Floor(Properties.Settings.Default.foolholedistance)));
                    //使用第二套
                    master.WriteSingleRegister(1, 138, 2);
                }
                else
                {
                    //发送防呆孔距离
                    master.WriteSingleRegister(1, 137, Convert.ToUInt16(Math.Floor(Properties.Settings.Default.foolholedistance)));
                    //使用第一套
                    master.WriteSingleRegister(1, 138, 1);
                }

                //发送PCB厚度
                master.WriteSingleRegister(1, 109, Convert.ToUInt16(Math.Floor(Convert.ToDouble(PCBthickness.Text) * 1000)));
                //发送板材宽度
                master.WriteSingleRegister(1, 106, Convert.ToUInt16(Math.Floor(Convert.ToDouble(platewidth.Text))));
                //发送板材长度
                master.WriteSingleRegister(1, 107, Convert.ToUInt16(Math.Floor(Convert.ToDouble(platelength.Text))));

                //机械手允许抓料，开始NG下料到指定位置
                await master.WriteSingleRegisterAsync(01, 102, 1);//NG下料信号
                function.WaitFunctions_ms(400);
                await master.WriteSingleRegisterAsync(01, 102, 0);

                //95系统将清除钻带和导入钻带加到NG下料中
                if (Properties.Settings.Default.CNCVersion == 1)
                {
                    string name = Path.GetFullPath(textBox_currentdrl.Text);

                    //清除钻带和导入钻带
                    opcUaClient.CallMethodByNodeId("ns=4;s=UI/Method/RPCTable/RPCCommandTable", "ns=4;s=UI/Method/RPCTable/RPCCommandTable/RPC_CNCCOMMAND", "CM@@@FAXY");

                    Thread.Sleep(2500);

                    opcUaClient.CallMethodByNodeId("ns=4;s=UI/Method/RPCTable/RPCCommandTable", "ns=4;s=UI/Method/RPCTable/RPCCommandTable/RPC_LOAD", name, "PROGRAM");
                }

                //异步等待，是否NG下料完成  
                function.LogMessage(log, "NG下料中，等待完成!", false);
                savabwait = new Task(() => { NGStateWait1(); });
                savabwait.Start();
                await savabwait;

                //NG下料到下料位出错
                if (sign == 2)
                {
                    if (check_productionloop2.Checked && startloop2.BackColor == Color.Yellow)
                    {
                        ngnumber++;
                        textBox_NG.Text = ngnumber.ToString();

                        //判断循环加工是否结束
                        if (curproduction2 < cirproduction2)
                        {
                            curproduction2++;
                            currentnumber2.Text = curproduction2.ToString(); 

                            startloop2.BackColor = Color.Yellow;//加工中的颜色

                            totalnumber2.Enabled = false;
                        }
                        else
                        {
                            startloop2.BackColor = Color.SeaGreen;

                            check_productionloop2.Checked = false;
                            check_productionloop2.Enabled = true;
                        }
                    }

                    function.LogMessage(log, "机械手NG下料到下料位出错，手动人工NG下料!", true);
                    NGplate.BackColor = SystemColors.Control;
                    upplate.BackColor = Color.SeaGreen;
                    return;
                }

                //掉板
                if (sign == 106)
                {
                    if (check_productionloop2.Checked && startloop2.BackColor == Color.Yellow)
                    {
                        ngnumber++;
                        textBox_NG.Text = ngnumber.ToString();

                        //判断循环加工是否结束
                        if (curproduction2 < cirproduction2)
                        {
                            curproduction2++;
                            currentnumber2.Text = curproduction2.ToString();

                            startloop2.BackColor = Color.Yellow;//加工中的颜色

                            totalnumber2.Enabled = false;
                        }
                        else
                        {
                            startloop2.BackColor = Color.SeaGreen;

                            check_productionloop2.Checked = false;
                            check_productionloop2.Enabled = true;
                        }
                    }

                    function.LogMessage(log, "NG下料掉板，手动人工NG下料!", true);

                    NGplate.BackColor = SystemColors.Control;
                    upplate.BackColor = Color.SeaGreen;
                    return;
                }

                //NG下料到下料位出错
                if (sign != 1)
                {
                    if (check_productionloop2.Checked && startloop2.BackColor == Color.Yellow)
                    {
                        ngnumber++;
                        textBox_NG.Text = ngnumber.ToString();

                        //判断循环加工是否结束
                        if (curproduction2 < cirproduction2)
                        {
                            curproduction2++;
                            currentnumber2.Text = curproduction2.ToString();

                            startloop2.BackColor = Color.Yellow;//加工中的颜色

                            totalnumber2.Enabled = false;
                        }
                        else
                        {
                            startloop2.BackColor = Color.SeaGreen;

                            check_productionloop2.Checked = false;
                            check_productionloop2.Enabled = true;
                        }
                    }

                    function.LogMessage(log, "机械手NG下料到下料位出错，请手动人工NG下料!", true);
                    NGplate.BackColor = SystemColors.Control;
                    upplate.BackColor = Color.SeaGreen;
                    return;
                }


                NGplate.BackColor = SystemColors.MenuHighlight;
                upplate.BackColor = Color.SeaGreen;

                function.LogMessage(log, "NG下料完成!", false);

                //循环加工
                if (check_productionloop2.Checked && startloop2.BackColor == Color.Yellow)
                {
                    ngnumber++;
                    textBox_NG.Text = ngnumber.ToString();

                    //判断循环加工是否结束
                    if (curproduction2 < cirproduction2)
                    {
                        curproduction2++;
                        currentnumber2.Text = curproduction2.ToString();

                        startloop2.BackColor = Color.Yellow;//加工中的颜色

                        totalnumber2.Enabled = false;

                        Upplate_Click(sender, e);
                    }
                    else
                    {
                        startloop2.BackColor = Color.SeaGreen;

                        check_productionloop2.Checked = false;
                        check_productionloop2.Enabled = true;

                        function.LogMessage(log, "循环上下料加工完成!", true);
                    }
                }
            }
            catch (Exception)
            {
                function.LogMessage(log, "错误---通信错误!", true);                
                NGplate.BackColor = Color.SeaGreen;
            }

        }

        public void NGStateWait()
        {
            sign = 0;
            while (sign == 0)
            {
                ushort[] state = master.ReadHoldingRegisters(01, 1, 1);//机械手抓料许可

                if (state[0] == 0)
                {
                    //许可抓料                    
                    sign = 1;
                    break;
                }

                state = master.ReadHoldingRegisters(01, 50, 1);//告警状态
                if (state[0] == 1)
                {
                    //告警
                    sign = 2;
                    break;
                }
            }
        }

        public void NGStateWait1()
        {
            sign = 0;
            rastersign = 0;
            while (sign == 0)
            {
                ushort[] state = master.ReadHoldingRegisters(01, 6, 1);//机器手NG下料是否到指定位置上
                if (state[0] == 1)
                {
                    //NG下料完成
                    sign = 1;
                    break;
                }

                if (state[0] == 2)
                {
                    //NG下料出错
                    sign = 2;
                    break;
                }

                state = master.ReadHoldingRegisters(01, 2, 1);//掉板
                if (state[0] == 106)
                {
                    //掉板
                    sign = 106;
                    break;
                }

                state = master.ReadHoldingRegisters(01, 50, 1);//告警状态
                if (state[0] == 1)
                {
                    //告警
                    sign = 2;
                    break;
                }

                if (rastersign == 0)
                {
                    if (master.ReadHoldingRegisters(01, 28, 1)[0] == 1)
                    {
                        function.LogMessage(log, "光栅报警，请点击继续程序进行恢复!", true);
                        rastersign = 1;
                    }
                }
            }
        }

        private async void Downplate_Click(object sender, EventArgs e)
        {           
            if (downplate.BackColor != Color.SeaGreen)
            {                
                function.LogMessage(log, "请检查其他操作是否完成，完成后点击解锁按钮!", true);
                return;
            }

            if (platedistance.Text == "0")
            {
                function.LogMessage(log, "请先生成改后PIN文件，再执行!", true);
                return;
            }

            //读取相关状态是否到位
            if (!ReadState())
            {
                return;
            }

            try
            {
                if (platewidth.Text == "" || platelength.Text == "" || Convert.ToDouble(platewidth.Text) == 0 || Convert.ToDouble(platelength.Text) == 0)
                {
                    function.LogMessage(log, "请设置板材宽度和板材长度(总趟数不为0)!", true);
                    return;
                }
            }
            catch (Exception)
            {
                function.LogMessage(log, "板材宽度或板材长度输入格式错误!", true);
                return;
            }

            try
            {
                if (PCBthickness.Text == "" || Convert.ToDouble(PCBthickness.Text) == 0)
                {
                    function.LogMessage(log, "请设置PCB厚度(厚度不为0)!", true);
                    return;
                }
            }
            catch (Exception)
            {
                function.LogMessage(log, "PCB厚度输入格式错误!", true);
                return;
            }    

            startprocess.BackColor = SystemColors.Control;
            upplate.BackColor = SystemColors.Control;
            NGplate.BackColor = SystemColors.Control;
            downplate.BackColor = Color.Yellow;
            try
            {
                //异步等待钻机报警解除
                function.LogMessage(log, "下料等待钻机响应中---检查钻机是否报警!", false);
                Task linewaitError = new Task(() => { StateWaitError1(); });
                linewaitError.Start();
                await linewaitError;

                if (sign != 1)
                {
                    function.LogMessage(log, "钻机错误未解决，请等待错误解决再下料!", true);
                    downplate.BackColor = Color.SeaGreen;
                    return;
                }

                if (!check_productionloop2.Checked)
                {
                    if (Properties.Settings.Default.CNCVersion == 0)
                    {

                        opcUaClient.CallMethodByNodeId("ns=4;s=CncProgramControl", "ns=4;s=CncProgramControl/executeCommand", "P");

                        function.WaitFunctions_ms(300);

                        //关闭吸附
                        opcUaClient.CallMethodByNodeId("ns=4;s=CncProgramControl", "ns=4;s=CncProgramControl/executeCommand", "M54");
                    }
                    else
                    {

                        opcUaClient.CallMethodByNodeId("ns=4;s=UI/Method/RPCTable/RPCCommandTable", "ns=4;s=UI/Method/RPCTable/RPCCommandTable/RPC_CNCCOMMAND", "P");

                        Thread.Sleep(1000);

                        //关闭吸附
                        opcUaClient.CallMethodByNodeId("ns=4;s=UI/Method/RPCTable/RPCCommandTable", "ns=4;s=UI/Method/RPCTable/RPCCommandTable/RPC_CNCCOMMAND", "SCRP,SCADMOFFVACUUM");

                        //95吸附是否关闭到位
                        function.LogMessage(log, "等待吸附关闭到位信号!", false);
                        linewaitError = new Task(() => { FinshOrErrorState(20, 120); });
                        linewaitError.Start();
                        await linewaitError;

                        //吸附关闭出错
                        if (sign != 1)
                        {
                            function.LogMessage(log, "吸附关闭出错!", true);
                            downplate.BackColor = Color.SeaGreen;
                            return;
                        }
                    }
                    function.WaitFunctions_ms(200);  
                }

                //等待吸附关闭和到达P位信号
                function.LogMessage(log, "等待吸附关闭和到达P位信号!", false);
                linewaitError = new Task(() => { CloseAdsorptionWait(); });
                linewaitError.Start();
                await linewaitError;

                if (sign != 1)
                {
                    function.LogMessage(log, "吸附关闭等待超时，检查吸附是否关闭及是否到P位!", true);
                    downplate.BackColor = Color.SeaGreen;
                    return;
                }

                //机台下料完成，判断机械手是否许可下料 
                function.LogMessage(log, "下料等待机械手空闲!", false);
                Task savabwait = new Task(() => { StateWait3(); });
                savabwait.Start();
                await savabwait;

                if (sign != 1)
                {
                    function.LogMessage(log, "下料等待超时，重新点击下料!", true);
                    downplate.BackColor = Color.SeaGreen;
                    return;
                }

                ushort bux = (ushort)(Properties.Settings.Default.jiuzhengX + 5);
                ushort buy = (ushort)(Properties.Settings.Default.jiuzhengY + 5);
                ushort bur = (ushort)(Math.Floor((Properties.Settings.Default.jiuzhengR + 1) * 1000));
                //发送补偿值
                master.WriteSingleRegister(1, 135, bux);
                master.WriteSingleRegister(1, 136, buy);
                Thread.Sleep(200);
                master.WriteSingleRegister(1, 139, bur);

                //发送孔间距
                master.WriteSingleRegister(1, 134, Convert.ToUInt16(Math.Floor(Convert.ToDouble(platedistance.Text))));

                if (!Properties.Settings.Default.FirstPins)
                {
                    //发送防呆孔距离
                    master.WriteSingleRegister(1, 137, Convert.ToUInt16(Math.Floor(Properties.Settings.Default.foolholedistance)));
                    //使用第二套
                    master.WriteSingleRegister(1, 138, 2);
                }
                else
                {
                    //发送防呆孔距离
                    master.WriteSingleRegister(1, 137, Convert.ToUInt16(Math.Floor(Properties.Settings.Default.foolholedistance)));
                    //使用第一套
                    master.WriteSingleRegister(1, 138, 1);
                }

                //发送PCB厚度
                master.WriteSingleRegister(1, 109, Convert.ToUInt16(Math.Floor(Convert.ToDouble(PCBthickness.Text) * 1000)));  
                //发送板材宽度
                master.WriteSingleRegister(1, 106, Convert.ToUInt16(Math.Floor(Convert.ToDouble(platewidth.Text))));
                //发送板材长度
                master.WriteSingleRegister(1, 107, Convert.ToUInt16(Math.Floor(Convert.ToDouble(platelength.Text))));

                //机械手允许抓料，开始下料到指定位置
                await master.WriteSingleRegisterAsync(01, 101, 1);//下料信号
                function.WaitFunctions_ms(400);
                await master.WriteSingleRegisterAsync(01, 101, 0);

                //异步等待，是否下料完成     
                function.LogMessage(log, "下料中等待完成!", false);
                Task savabwait1 = new Task(() => { StateWait41(); });
                savabwait1.Start();
                await savabwait1;

                //下料到下料位出错
                if (sign == 2)
                {
                    if (check_productionloop2.Checked && startloop2.BackColor == Color.Yellow)
                    {
                        oknumber++;
                        textBox_OK.Text = oknumber.ToString();

                        //判断循环加工是否结束
                        if (curproduction2 < cirproduction2)
                        {
                            curproduction2++;
                            currentnumber2.Text = curproduction2.ToString();

                            startloop2.BackColor = Color.Yellow;//加工中的颜色

                            totalnumber2.Enabled = false;
                        }
                        else
                        {
                            startloop2.BackColor = Color.SeaGreen;

                            check_productionloop2.Checked = false;
                            check_productionloop2.Enabled = true;
                        }
                    }

                    function.LogMessage(log, "机械手下料到下料位出错，手动人工下料!", true);
                    downplate.BackColor = SystemColors.Control;
                    upplate.BackColor = Color.SeaGreen;
                    return;
                }

                //下料掉板
                if (sign == 106)
                {
                    if (check_productionloop2.Checked && startloop2.BackColor == Color.Yellow)
                    {
                        oknumber++;
                        textBox_OK.Text = oknumber.ToString();

                        //判断循环加工是否结束
                        if (curproduction2 < cirproduction2)
                        {
                            curproduction2++;
                            currentnumber2.Text = curproduction2.ToString();

                            startloop2.BackColor = Color.Yellow;//加工中的颜色

                            totalnumber2.Enabled = false;
                        }
                        else
                        {
                            startloop2.BackColor = Color.SeaGreen;

                            check_productionloop2.Checked = false;
                            check_productionloop2.Enabled = true;
                        }
                    }

                    function.LogMessage(log, "下料掉板，手动人工下料!", true);
                    downplate.BackColor = SystemColors.Control;
                    upplate.BackColor = Color.SeaGreen;
                    return;
                }

                //下料到下料位出错
                if (sign != 1)
                {                
                    if (check_productionloop2.Checked && startloop2.BackColor == Color.Yellow)
                    {
                        oknumber++;
                        textBox_OK.Text = oknumber.ToString();

                        //判断循环加工是否结束
                        if (curproduction2 < cirproduction2)
                        {
                            curproduction2++;
                            currentnumber2.Text = curproduction2.ToString();

                            startloop2.BackColor = Color.Yellow;//加工中的颜色

                            totalnumber2.Enabled = false;
                        }
                        else
                        {
                            startloop2.BackColor = Color.SeaGreen;

                            check_productionloop2.Checked = false;
                            check_productionloop2.Enabled = true;                            
                        }
                    }

                    function.LogMessage(log, "机械手下料到下料位出错，请手动人工下料!", true);
                    downplate.BackColor = SystemColors.Control;
                    upplate.BackColor = Color.SeaGreen;
                    return;
                }


                downplate.BackColor = SystemColors.MenuHighlight;
                upplate.BackColor = Color.SeaGreen;

                function.LogMessage(log, "下料完成!", false);

                //循环加工
                if (check_productionloop2.Checked && startloop2.BackColor == Color.Yellow)
                {
                    oknumber++;
                    textBox_OK.Text = oknumber.ToString();

                    //判断循环加工是否结束
                    if (curproduction2 < cirproduction2)
                    {
                        curproduction2++;
                        currentnumber2.Text = curproduction2.ToString();

                        startloop2.BackColor = Color.Yellow;//加工中的颜色

                        totalnumber2.Enabled = false;

                        Upplate_Click(sender, e);
                    }
                    else
                    {
                        startloop2.BackColor = Color.SeaGreen;

                        check_productionloop2.Checked = false;
                        check_productionloop2.Enabled = true;

                        function.LogMessage(log, "循环上下料加工完成!", true);
                    }
                }
            }
            catch (Exception)
            {
                function.LogMessage(log, "错误---通信错误!", true);              
                downplate.BackColor = Color.SeaGreen;
            }
        }

        public void StateWait3()
        {
            sign = 0;
            while (sign == 0)
            {
                ushort[] state = master.ReadHoldingRegisters(01, 1, 1);//机械手抓料许可

                if (state[0] == 0)
                {
                    //许可抓料                    
                    sign = 1;
                    break;
                }

                state = master.ReadHoldingRegisters(01, 50, 1);//告警状态
                if (state[0] == 1)
                {
                    //告警
                    sign = 2;
                    break;
                }
            }
        }

        //下料
        public void StateWait41()
        {
            sign = 0;
            rastersign = 0;
            while (sign == 0)
            {
                ushort[] state = master.ReadHoldingRegisters(01, 3, 1);//机器手下料是否到指定位置上
                if (state[0] == 1)
                {
                    //下料完成
                    sign = 1;
                    break;
                }

                if (state[0] == 2)
                {
                    //下料出错
                    sign = 2;
                    break;
                }

                state = master.ReadHoldingRegisters(01, 2, 1);//掉板
                if (state[0] == 106)
                {
                    //掉板
                    sign = 106;
                    break;
                }

                state = master.ReadHoldingRegisters(01, 50, 1);//告警状态
                if (state[0] == 1)
                {
                    //告警
                    sign = 2;
                    break;
                }

                if (rastersign == 0)
                {
                    if (master.ReadHoldingRegisters(01, 28, 1)[0] == 1)
                    {
                        function.LogMessage(log, "光栅报警，请点击继续程序进行恢复!", true);
                        rastersign = 1;
                    }
                }
            }
        }

        public void StateWaitError1()
        {
            sign = 0;
            DateTime nowTimer = DateTime.Now;
            while (sign == 0)
            {
                //未报警
                if (ReadNodeText())
                {
                    //延迟100ms给，防止钻机里面动作
                    function.WaitFunctions_ms(100);

                    sign = 1;
                    break;
                }

                //5秒未读到正常状态则判断为报警
                TimeSpan spand = DateTime.Now - nowTimer;
                int interval = spand.Seconds;
                if (interval > 5)
                {
                    sign = 3;
                    break;
                }
            }
        }

        public void StateWaitError2()
        {
            sign = 0;
            DateTime nowTimer = DateTime.Now;
            while (sign == 0)
            {
                if (Properties.Settings.Default.CNCVersion == 0)
                {
                    //钻带导入完成
                    if ((opcUaClient.ReadNode<string>("ns=4;s=Working/StatusMessage").Contains("[2000]") || opcUaClient.ReadNode<string>("ns=4;s=Working/StatusMessage").Contains("[316]")) && !opcUaClient.ReadNode<string>("ns=4;s=Protocol/DDE/Screensaver").Contains("电机"))
                    {
                        //延迟100ms给，防止钻机里面动作
                        function.WaitFunctions_ms(100);

                        sign = 1;
                        break;
                    }
                }
                else
                {
                    //钻带导入完成
                    if (opcUaClient.ReadNode<string>("ns=4;s=UI/origin/RosiInfo/BlockErrorNumber").Contains("INTE-20010009") 
                        || opcUaClient.ReadNode<string>("ns=4;s=UI/origin/RosiInfo/BlockErrorNumber").Contains("INTE-2001000F")
                        || opcUaClient.ReadNode<string>("ns=4;s=UI/origin/RosiInfo/BlockErrorNumber").Contains("INTE-20010086")) 
                    {
                        //延迟100ms给，防止钻机里面动作
                        function.WaitFunctions_ms(100);

                        sign = 1;
                        break;
                    }
                }

                //15秒未读到正常状态则判断为报警
                TimeSpan spand = DateTime.Now - nowTimer;
                int interval = spand.Seconds;
                if (interval > 15)
                {
                    sign = 3;
                    break;
                }
            }
        }

        public void StateWaitError3()
        {
            sign = 0;
            DateTime nowTimer = DateTime.Now;
            while (sign == 0)
            {
                //钻带导入完成
                if (Properties.Settings.Default.CNCVersion == 0)
                {
                    //等待程序
                    if ((opcUaClient.ReadNode<string>("ns=4;s=Working/StatusMessage").Contains("[2000]")) && !opcUaClient.ReadNode<string>("ns=4;s=Protocol/DDE/Screensaver").Contains("电机"))
                    {
                        sign = 1;
                        break;
                    }
                }
                else
                {
                    //等待开始
                    if (opcUaClient.ReadNode<string>("ns=4;s=UI/origin/RosiInfo/BlockErrorNumber").Contains("INTE-2001000F"))
                    {
                        sign = 1;
                        break;
                    }
                }

                //20秒未读到正常状态则判断为报警
                TimeSpan spand = DateTime.Now - nowTimer;
                int interval = spand.Seconds;
                if (interval > 20)
                {
                    sign = 3;
                    break;
                }
            }
        }

        public void StartWaitEnd()
        {
            sign = 0;
            DateTime nowTimer = DateTime.Now;
            while (sign == 0)
            {
                //完成
                if (Properties.Settings.Default.CNCVersion == 0)
                {
                    //等待程序
                    if ((opcUaClient.ReadNode<string>("ns=4;s=Working/StatusMessage").Contains("[2000]")) && !opcUaClient.ReadNode<string>("ns=4;s=Protocol/DDE/Screensaver").Contains("电机"))
                    {
                        sign = 1;
                        break;
                    }
                }
                else
                {
                    //程序中断
                    if (opcUaClient.ReadNode<string>("ns=4;s=UI/origin/RosiInfo/BlockErrorNumber").Contains("INTE-20010086"))
                    {
                        sign = 1;
                        break;
                    }
                }

                //20秒未读到正常状态则判断为报警
                TimeSpan spand = DateTime.Now - nowTimer;
                int interval = spand.Seconds;
                if (interval > 20)
                {
                    sign = 3;
                    break;
                }
            }
        }

        private void Debug_Click(object sender, EventArgs e)
        {
            //上料错误后处理
            if (upplate.BackColor == Color.Yellow)
            {
                DialogResult result = MessageBox.Show("是否确定在未完成时中断上料？", "提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (result == DialogResult.Yes)
                {
                    try
                    {
                        //暂停程序
                        master.WriteSingleRegister(1, 63, 1);

                        sign = 3;

                        function.WaitFunctions_ms(150);
                        master.WriteSingleRegister(1, 63, 0);
                    }
                    catch (Exception)
                    {
                        function.LogMessage(log, "错误---暂停上料出错!", true);                        
                    }
                }
            }
            else if (upplate.BackColor == SystemColors.MenuHighlight)
            {
                startprocess.BackColor = Color.SeaGreen;
                upplate.BackColor = Color.SeaGreen;
                downplate.BackColor = Color.SeaGreen;
                NGplate.BackColor = Color.SeaGreen;
            }

            //启动加工错误后处理
            if (startprocess.BackColor == Color.Yellow)
            {
                DialogResult result = MessageBox.Show("是否确定在未完成时中断加工？", "提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (result == DialogResult.Yes)
                {
                    try
                    {
                        //暂停程序
                        master.WriteSingleRegister(1, 63, 1);

                        sign2 = 3;
                        sign = 3;

                        function.WaitFunctions_ms(150);
                        master.WriteSingleRegister(1, 63, 0);
                    }
                    catch (Exception)
                    {
                        function.LogMessage(log, "错误---暂停加工出错!", true);                   
                    }
                }
            }
            else if (startprocess.BackColor == SystemColors.MenuHighlight)
            {
                startprocess.BackColor = Color.SeaGreen;
                upplate.BackColor = Color.SeaGreen;
                downplate.BackColor = Color.SeaGreen;
                NGplate.BackColor = Color.SeaGreen;
            }

            //下料错误后处理
            if (downplate.BackColor == Color.Yellow)
            {
                DialogResult result = MessageBox.Show("是否确定在未完成时中断下料？？？", "提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (result == DialogResult.Yes)
                {                   
                    try
                    {
                        //暂停程序
                        master.WriteSingleRegister(1, 63, 1);

                        sign = 3;

                        function.WaitFunctions_ms(150);
                        master.WriteSingleRegister(1, 63, 0);
                    }
                    catch (Exception)
                    {
                        function.LogMessage(log, "错误---暂停下料出错!", true);                     
                    }
                }
            }
            else if (downplate.BackColor == SystemColors.MenuHighlight)
            {
                startprocess.BackColor = Color.SeaGreen;
                upplate.BackColor = Color.SeaGreen;
                downplate.BackColor = Color.SeaGreen;
                NGplate.BackColor = Color.SeaGreen;
            }

            //NG下料错误后处理
            if (NGplate.BackColor == Color.Yellow)
            {
                DialogResult result = MessageBox.Show("是否确定在未完成时中断NG下料？？？", "提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (result == DialogResult.Yes)
                {                   
                    try
                    {
                        //暂停程序
                        master.WriteSingleRegister(1, 63, 1);

                        sign = 3;

                        function.WaitFunctions_ms(150);
                        master.WriteSingleRegister(1, 63, 0);
                    }
                    catch (Exception)
                    {
                        function.LogMessage(log, "错误---暂停NG下料出错!", true);
                    }
                }
            }
            else if (NGplate.BackColor == SystemColors.MenuHighlight)
            {
                startprocess.BackColor = Color.SeaGreen;
                upplate.BackColor = Color.SeaGreen;
                downplate.BackColor = Color.SeaGreen;
                NGplate.BackColor = Color.SeaGreen; 
            }

            //解锁全部
            if (check_debugall.Checked)
            {
                DialogResult result = MessageBox.Show("是否确定取消全部功能？？？", "提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (result == DialogResult.Yes)
                {
                    startprocess.BackColor = Color.SeaGreen;
                    upplate.BackColor = Color.SeaGreen;
                    downplate.BackColor = Color.SeaGreen;
                    NGplate.BackColor = Color.SeaGreen;
                    sign = 3;
                    sign2 = 3;

                    try
                    {
                        //暂停程序
                        master.WriteSingleRegister(1, 63, 1);
                        function.WaitFunctions_ms(150);
                        master.WriteSingleRegister(1, 63, 0);
                    }
                    catch (Exception)
                    {
                        function.LogMessage(log, "错误---取消全部功能出错!", true);
                    }
                }
            }
        }

        private void Startloop2_Click(object sender, EventArgs e)
        {
            if (!check_productionloop2.Checked)
            {
                function.LogMessage(log, "请勾选生产循环!", true);
                return;
            }

            if (startloop2.BackColor != Color.SeaGreen)
            {
                function.LogMessage(log, "请等待生产循环结束!", true);
                return;
            }

            if (platedistance.Text == "0")
            {
                function.LogMessage(log, "请先生成改后PIN文件，再执行!", true);
                return;
            }

            try
            {
                if (totalnumber2.Text == "" || Convert.ToInt16(totalnumber2.Text) == 0)
                {
                    function.LogMessage(log, "请设置加工总趟数(总趟数不为0)!", true);
                    return;
                }
            }
            catch (Exception)
            {
                function.LogMessage(log, "加工总趟数格式错误!", true);
                return;
            }

            //读取相关状态是否到位
            if (!ReadState())
            {
                return;
            }

            try
            {
                //未报警
                if (!ReadNodeText())
                {
                    function.LogMessage(log, "钻机错误未解决，请等待错误解决再开始!", true);
                    return;
                }
            }
            catch (Exception)
            {
                function.LogMessage(log, "请检查与钻机系统的通信连接!", true);
                return;
            }

            try
            {
                if (platewidth.Text == "" || platelength.Text == "" || Convert.ToDouble(platewidth.Text) == 0 || Convert.ToDouble(platelength.Text) == 0)
                {
                    function.LogMessage(log, "请设置板材宽度和板材长度!", true);
                    return;
                }
            }
            catch (Exception)
            {
                function.LogMessage(log, "板材宽度或板材长度输入格式错误!", true);
                return;
            }

            try
            {
                if (PCBthickness.Text == "" || Convert.ToDouble(PCBthickness.Text) == 0)
                {
                    function.LogMessage(log, "请设置PCB厚度(厚度不为0)!", true);
                    return;
                }
            }
            catch (Exception)
            {
                function.LogMessage(log, "PCB厚度输入格式错误!", true);
                return;
            }

            DialogResult result = MessageBox.Show("是否确认开始上下料加工？？？", "提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result == DialogResult.Yes)
            {
                startprocess.BackColor = SystemColors.Control;
                downplate.BackColor = SystemColors.Control;
                NGplate.BackColor = SystemColors.Control;

                //生产text文件保留钻靶数量
                // 判断文件是否存在，不存在则创建
                if (!Directory.Exists("C:\\HANS_TAOPIN_Log"))
                    Directory.CreateDirectory("C:\\HANS_TAOPIN_Log");

                if (!File.Exists("C:\\HANS_TAOPIN_Log\\钻靶数量.txt"))
                {
                    // 创建写入文件
                    FileStream fs = new FileStream("C:\\HANS_TAOPIN_Log\\钻靶数量.txt", FileMode.Create, FileAccess.Write);
                    StreamWriter sw = new StreamWriter(fs);
                    // 开始写入值
                    sw.WriteLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "   " + textBox_currentdrl.Text + "  钻靶OK数量：" + textBox_OK.Text);
                    sw.Close();
                    fs.Close();
                }
                else
                {
                    // 打开已存在的文件，并写入
                    FileStream fs = new FileStream("C:\\HANS_TAOPIN_Log\\钻靶数量.txt", FileMode.Append, FileAccess.Write);
                    StreamWriter sw = new StreamWriter(fs);
                    // 开始写入值
                    sw.WriteLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "   " + textBox_currentdrl.Text + "  钻靶OK数量：" + textBox_OK.Text);
                    sw.Close();
                    fs.Close();
                }

                //总趟数和当前趟数赋予初始值
                cirproduction2 = Convert.ToInt16(totalnumber2.Text);
                curproduction2 = 1;
                currentnumber2.Text = curproduction2.ToString();

                oknumber = 0;
                textBox_OK.Text = oknumber.ToString();
                ngnumber = 0;
                textBox_NG.Text = ngnumber.ToString();

                startloop2.BackColor = Color.Yellow;//加工中的颜色
                totalnumber2.Enabled = false;
                check_productionloop2.Enabled = false;

                Upplate_Click(sender, e);//上料
            }
        }

        private void Endloop2_Click(object sender, EventArgs e)
        {
            DialogResult result1 = MessageBox.Show("是否在当前操作结束循环加工？？？", "提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result1 == DialogResult.Yes)
            {
                try
                {
                    //暂停程序
                    function.LogMessage(log, "暂停程序!", false);
                    master.WriteSingleRegister(1, 63, 1);

                    startloop2.BackColor = Color.SeaGreen;
                    curproduction2 = cirproduction2;//结束此趟生产
                    check_productionloop2.Checked = false;
                    check_productionloop2.Enabled = true;
                    sign = 3;
                    sign2 = 3;

                    function.WaitFunctions_ms(150);
                    master.WriteSingleRegister(1, 63, 0);
                }
                catch (Exception)
                {
                    function.LogMessage(log, "错误---结束程序出错!", true);                    
                }
            }
        }

        private void Check_productionloop2_CheckedChanged(object sender, EventArgs e)
        {
            if (check_productionloop2.Checked)
            {
                totalnumber2.Enabled = true;                
            }
            else
            {                
                totalnumber2.Enabled = false;
            }
        }

        private void start_Click(object sender, EventArgs e)
        {
            if (textBox_compositemanipulator.Text != "已连接---正常")
            {
                function.LogMessage(log, "错误---机械手出现告警或未连接!", true);
                return;
            }

            //先复位到main点
            function.LogMessage(log, "复位到main点!", false);
            master.WriteSingleRegister(1, 64, 1);
            function.WaitFunctions_ms(150);
            master.WriteSingleRegister(1, 64, 0);

            DialogResult result = MessageBox.Show("确认启动程序吗？？？", "提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result == DialogResult.Yes)
            {
                try
                {
                    //是否上电
                    ushort[] registers1 = master.ReadHoldingRegisters(01, 51, 1);
                    if (registers1[0] == 1)
                    {
                        //启动程序
                        function.LogMessage(log, "启动程序!", false);
                        master.WriteSingleRegister(1, 62, 1);
                        function.WaitFunctions_ms(150);
                        master.WriteSingleRegister(1, 62, 0);

                    }
                    else
                    {
                        function.LogMessage(log, "错误---未上电，请先点击伺服上电!", true);
                    }                 
                }
                catch (Exception)
                {
                    function.LogMessage(log, "错误---启动程序出错!", true);
                }
            }
        }

        private void pause_Click(object sender, EventArgs e)
        {
            DialogResult result = MessageBox.Show("确认暂停程序吗？？？", "提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result == DialogResult.Yes)
            {
                try
                {
                    //暂停程序
                    function.LogMessage(log, "暂停程序!", false);
                    master.WriteSingleRegister(1, 63, 1);
                    function.WaitFunctions_ms(150);
                    master.WriteSingleRegister(1, 63, 0);
                }
                catch (Exception)
                {
                    function.LogMessage(log, "错误---程序暂停出错!", true);
                }
            }
        }

        private void alarmclear_Click(object sender, EventArgs e)
        {
            if (textBox_compositemanipulator.Text != "已连接---机械手告警")
            {
                function.LogMessage(log, "无告警，无需解除告警!", true);
                return;
            }

            DialogResult result = MessageBox.Show("确认解除告警吗？？？", "提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result == DialogResult.Yes)
            {
                try
                {
                    //报警解除
                    function.LogMessage(log, "解除告警!", false);
                    master.WriteSingleRegister(1, 60, 1);
                    function.WaitFunctions_ms(150);
                    master.WriteSingleRegister(1, 60, 0);

                    //复位到main点
                    function.LogMessage(log, "复位到main点!", false);
                    master.WriteSingleRegister(1, 64, 1);
                    function.WaitFunctions_ms(150);
                    master.WriteSingleRegister(1, 64, 0);
                }
                catch (Exception)
                {
                   function.LogMessage(log, "错误---报警解除出错!", true);
                }
            }                    
        }

        private void poweron_Click(object sender, EventArgs e)
        {
            if (textBox_compositemanipulator.Text != "已连接---正常")
            {
                function.LogMessage(log, "错误---机械手出现告警或未连接!", true);
                return;
            }

            DialogResult result = MessageBox.Show("确认伺服上电吗？？？", "提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result == DialogResult.Yes)
            {
                try
                {
                    function.LogMessage(log, "上电!", false);
                    //上电
                    master.WriteSingleRegister(1, 61, 1);
                    function.WaitFunctions_ms(150);
                    master.WriteSingleRegister(1, 61, 0);
                }
                catch (Exception)
                {
                    function.LogMessage(log, "错误---伺服上电出错!", true);
                }
            }
        }

        private void checkBox_CompositeManipulator_CheckedChanged(object sender, EventArgs e)
        {
            if (checkBox_CompositeManipulator.Checked)
            {
                start.Enabled = true;
                goon.Enabled = true;
                pause.Enabled = true;
                alarmclear.Enabled = true;
                poweron.Enabled = true;
                poweroff.Enabled = true;

                start.BackColor = Color.SeaGreen;
                goon.BackColor = Color.SeaGreen;
                pause.BackColor = Color.SeaGreen;
                alarmclear.BackColor = Color.SeaGreen;
                poweron.BackColor = Color.SeaGreen;
                poweroff.BackColor = Color.SeaGreen;
            }
            else
            {
                start.Enabled = false;
                goon.Enabled = false;
                pause.Enabled = false;
                alarmclear.Enabled = false;
                poweron.Enabled = false;
                poweroff.Enabled = false;

                start.BackColor = SystemColors.Control;
                goon.BackColor = SystemColors.Control;
                pause.BackColor = SystemColors.Control;
                alarmclear.BackColor = SystemColors.Control;
                poweron.BackColor = SystemColors.Control;
                poweroff.BackColor = SystemColors.Control;
            }
        }

        #region 屏蔽空格和回车键
        /// <summary>
        /// 屏蔽空格和回车键
        /// </summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            //屏蔽回车键和空格键
            if ((keyData == Keys.Enter || keyData == Keys.Space) && (startloop2.Focused || endloop2.Focused || upplate.Focused 
                || startprocess.Focused || downplate.Focused || debug.Focused || start.Focused || pause.Focused || alarmclear.Focused || NGplate.Focused
                || check_productionloop2.Focused || check_debugall.Focused || checkBox_CompositeManipulator.Focused))
            {
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        #endregion

        private void poweroff_Click(object sender, EventArgs e)
        {
            if (textBox_compositemanipulator.Text != "已连接---正常")
            {
                function.LogMessage(log, "错误---机械手出现告警或未连接!", true);
                return;
            }

            DialogResult result = MessageBox.Show("确认伺服下电吗？？？", "提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result == DialogResult.Yes)
            {
                try
                {
                    function.LogMessage(log, "下电!", false);
                    //下电
                    master.WriteSingleRegister(1, 65, 1);
                    function.WaitFunctions_ms(150);
                    master.WriteSingleRegister(1, 65, 0);
                }
                catch (Exception)
                {
                    function.LogMessage(log, "错误---伺服下电出错!", true);                    
                }
            }
        }

        private void goon_Click(object sender, EventArgs e)
        {
            if (textBox_compositemanipulator.Text != "已连接---正常")
            {
                function.LogMessage(log, "错误---机械手出现告警或未连接!", true);
                return;
            }

            DialogResult result = MessageBox.Show("确认继续程序吗？？？", "提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result == DialogResult.Yes)
            {
                try
                {
                    //是否上电
                    ushort[] registers1 = master.ReadHoldingRegisters(01, 51, 1);
                    if (registers1[0] == 1)
                    {
                        //继续程序
                        function.LogMessage(log, "继续程序!", false );
                        master.WriteSingleRegister(1, 62, 1);
                        function.WaitFunctions_ms(150);
                        master.WriteSingleRegister(1, 62, 0);

                        Thread.Sleep(500);
                        rastersign = 0;
                    }
                    else
                    {
                        function.LogMessage(log, "错误---未上电，请先点击伺服上电!", true);
                    }
                }
                catch (Exception)
                {
                    function.LogMessage(log, "错误---继续程序出错!", true);
                }
            }
        }

        private void button4_Click(object sender, EventArgs e)
        {
            if (button4.Text == "连接")
            {
                if (!serialPort.IsOpen)
                {
                    button4.Text = "关闭连接";
                    button4.BackColor = Color.SeaGreen;
                    OpenLight();
                }
            }
            else
            {
                if (serialPort.IsOpen)
                {
                    if (button1.Text == "关闭光源")
                    {
                        function.LogMessage(log, "关闭光源!", false);

                        button1.Text = "打开光源";
                        button1.BackColor = SystemColors.ControlLight;
                        //关闭光源
                        SendDataHEX(0x28, 0x00);
                    }

                    lightsatus.Text = "光源断开";
                    lightsatus.ForeColor = Color.Red;
                    button4.Text = "连接";
                    button4.BackColor = SystemColors.ControlLight;
                    serialPort.Close();
                }
                else
                {
                    button4.Text = "关闭连接";
                    button4.BackColor = Color.SeaGreen;
                    OpenLight();
                }
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            try
            {
                if (lightsatus.Text != "光源已连接")
                {
                    function.LogMessage(log, "请先连接光源!", true);
                    return;
                }

                if (button1.Text == "打开光源")
                {
                    //打开光源
                    int reslutedata = SendDataHEX(0x28, 0xFF);
                    if (reslutedata == -1)
                    {
                        function.LogMessage(log, "打开光源失败，光源断开连接!", false);
                        lightsatus.Text = "光源断开";
                        lightsatus.ForeColor = Color.Red;
                        button4.Text = "连接";
                        button4.BackColor = SystemColors.ControlLight;
                        serialPort.Close();
                    }
                    else
                    {
                        function.LogMessage(log, "打开光源成功!", false);
                        button1.Text = "关闭光源";
                        button1.BackColor = Color.SeaGreen;
                    }
                }
                else
                {
                    function.LogMessage(log, "关闭光源!", false);

                    button1.Text = "打开光源";
                    button1.BackColor = SystemColors.ControlLight;

                    //关闭光源
                    int reslutedata = SendDataHEX(0x28, 0x00);
                    if (reslutedata == -1)
                    {                       
                        lightsatus.Text = "光源断开";
                        lightsatus.ForeColor = Color.Red;
                        button4.Text = "连接";
                        button4.BackColor = SystemColors.ControlLight;
                        serialPort.Close();
                    }
                }
            }
            catch (Exception)
            {

            }
        }

        private void button2_Click(object sender, EventArgs e)
        {
            try
            {
                if (lightsatus.Text != "光源已连接")
                {
                    function.LogMessage(log, "请先连接光源!", true);
                    return;
                }

                //获取颜色
                redcolor = SendDataHEX(0x21, 0xFF);
                greencolor = SendDataHEX(0x23, 0xFF);
                bluecolor = SendDataHEX(0x25, 0xFF);

                if (redcolor != -1)
                {
                    numericUpDown1.Value = redcolor;
                    trackBar1.Value = redcolor;
                }

                if (greencolor != -1)
                {
                    numericUpDown2.Value = greencolor;
                    trackBar2.Value = greencolor;
                }

                if (bluecolor != -1)
                {
                    numericUpDown3.Value = bluecolor;
                    trackBar3.Value = bluecolor;
                }
            }
            catch (Exception)
            {

            }
        }

        private void trackBar1_Scroll(object sender, EventArgs e)
        {
            if (lightsatus.Text != "光源已连接")
            {
                function.LogMessage(log, "请先连接光源!", true);
                return;
            }

            numericUpDown1.Value = trackBar1.Value;
        }

        private void trackBar2_Scroll(object sender, EventArgs e)
        {
            if (lightsatus.Text != "光源已连接")
            {
                function.LogMessage(log, "请先连接光源!", true);
                return;
            }

            numericUpDown2.Value = trackBar2.Value;
        }

        private void trackBar3_Scroll(object sender, EventArgs e)
        {
            if (lightsatus.Text != "光源已连接")
            {
                function.LogMessage(log, "请先连接光源!", true);
                return;
            }

            numericUpDown3.Value = trackBar3.Value;
        }

        private void numericUpDown1_ValueChanged(object sender, EventArgs e)
        {
            if (lightsatus.Text != "光源已连接")
            {
                function.LogMessage(log, "请先连接光源!", true);
                return;
            }

            if (numericUpDown1.Value >= 0 && numericUpDown1.Value <= 18)
            {
                redcolor = SendDataHEX(0x22, (byte)numericUpDown1.Value);

                if (redcolor != -1)
                {
                    trackBar1.Value = redcolor;
                }
            }
        }

        private void numericUpDown2_ValueChanged(object sender, EventArgs e)
        {
            if (lightsatus.Text != "光源已连接")
            {
                function.LogMessage(log, "请先连接光源!", true);
                return;
            }

            if (numericUpDown2.Value >= 0 && numericUpDown2.Value <= 18)
            {
                greencolor = SendDataHEX(0x24, (byte)numericUpDown2.Value);

                if (greencolor != -1)
                {
                    trackBar2.Value = greencolor;
                }
            }
        }

        private void numericUpDown3_ValueChanged(object sender, EventArgs e)
        {
            if (lightsatus.Text != "光源已连接")
            {
                function.LogMessage(log, "请先连接光源!", true);
                return;
            }

            if (numericUpDown3.Value >= 0 && numericUpDown3.Value <= 18)
            {
                bluecolor = SendDataHEX(0x26, (byte)numericUpDown3.Value);

                if (bluecolor != -1)
                {
                    trackBar3.Value = bluecolor;
                }
            }
        }

        private void button3_Click(object sender, EventArgs e)
        {
            //判断是否连接
            if (opcUaClient == null || !opcUaClient.Connected)
            {
                function.LogMessage(log, "CNC未连接!", true);
                return;
            }

            if (textBox_state.Text != "已连接")
            {
                function.LogMessage(log, "CNC未连接!", true);
                return;
            }

            if (!(upplate.BackColor == Color.SeaGreen || startprocess.BackColor == Color.SeaGreen || downplate.BackColor == Color.SeaGreen
                || NGplate.BackColor == Color.SeaGreen || startloop2.BackColor == Color.SeaGreen))
            {
                function.LogMessage(log, "机台已有动作，请等待动作完成!", true);
                return;
            }

            try
            {
                function.LogMessage(log, "点击了ESC!", false);

                button3.Enabled = false;
                //解除报警ESC
                if (Properties.Settings.Default.CNCVersion == 0)
                {
                    opcUaClient.CallMethodByNodeId("ns=4;s=CncProgramControl", "ns=4;s=CncProgramControl/pressESCKey");
                }
                else
                {
                    opcUaClient.CallMethodByNodeId("ns=4;s=UI/Method/RPCTable/RPCCommandTable", "ns=4;s=UI/Method/RPCTable/RPCCommandTable/RPC_ABORT");
                }
                
                function.WaitFunctions_ms(500);
            }
            catch (Exception)
            {
                function.LogMessage(log, "错误---CNC通信错误!", true);
            }
            finally
            {
                button3.Enabled = true;
            }
        }

        /// <summary>
        /// 检测串口是否打开
        /// </summary>
        /// <returns></returns>
        public bool OpenLight()
        {
            lock (lock2)
            {
                try
                {
                    function.LogMessage(log, "光源连接中...", false);

                    // 配置串口参数
                    serialPort = new SerialPort
                    {
                        PortName = Properties.Settings.Default.COMPort,       // 串口号（根据实际情况修改）
                        BaudRate = 19200,        // 波特率
                        Parity = Parity.None,    // 校验位（偶校验）
                        DataBits = 8,            // 数据位
                        StopBits = StopBits.One, // 停止位
                    };
                    serialPort.Open();
                    serialPort.ReadTimeout = 500;
                    serialPort.WriteTimeout = 500;
                    lightsatus.Text = "光源连接中";
                    lightsatus.ForeColor = Color.Red;

                    //获取颜色
                    Thread.Sleep(100);
                    redcolor = SendDataHEX(0x21, 0xFF);

                    if (redcolor != -1)
                    {
                        function.LogMessage(log, "光源已连接", false);

                        button4.Text = "关闭连接";
                        button4.BackColor = Color.SeaGreen;
                        lightsatus.Text = "光源已连接";
                        lightsatus.ForeColor = SystemColors.WindowText;
                        numericUpDown1.Value = redcolor;
                        trackBar1.Value = redcolor;

                        Thread.Sleep(100);
                        greencolor = SendDataHEX(0x23, 0xFF);
                        numericUpDown2.Value = greencolor;
                        trackBar2.Value = greencolor;
                        Thread.Sleep(100);
                        bluecolor = SendDataHEX(0x25, 0xFF);
                        numericUpDown3.Value = bluecolor;
                        trackBar3.Value = bluecolor;

                        Thread.Sleep(100);
                        SendDataHEX(0x22, 0xFF);
                        Thread.Sleep(100);
                        redcolor = SendDataHEX(0x21, 0xFF);

                        flag = true;
                    }
                    else
                    {
                        button4.Text = "连接";
                        button4.BackColor = SystemColors.ControlLight;
                        function.LogMessage(log, "光源连接失败", false);
                        lightsatus.Text = "光源连接失败";
                        lightsatus.ForeColor = Color.Red;
                        serialPort.Close();
                        flag = false;
                    }
                }
                catch (Exception)
                {
                    flag = false;
                    lightsatus.Text = "光源连接失败";
                    function.LogMessage(log, "光源连接失败", false);
                    lightsatus.ForeColor = Color.Red;
                    button4.Text = "连接";
                    button4.BackColor = SystemColors.ControlLight;
                }
            }
            return flag;
        }

        /// <summary>
        /// 光源读写通信
        /// </summary>
        /// <param name="blopenLight"></param>
        /// <returns></returns>
        public int SendDataHEX(byte byte1, byte byte2)
        {
            lock (lock1)
            {
                try
                {
                    byte[] m_SendByte = new byte[4];
                    byte[] m_GetByte = new byte[4];
                    m_SendByte[0] = 0xFA;
                    m_SendByte[1] = byte1;
                    m_SendByte[2] = byte2;
                    m_SendByte[3] = 0xFE;
                    serialPort.Write(m_SendByte, 0, m_SendByte.Length);
                    Thread.Sleep(100);
                    serialPort.Read(m_GetByte, 0, m_GetByte.Length);

                    int color = Convert.ToInt16(m_GetByte[2]);
                    return color;
                }
                catch (Exception)
                {
                    return -1;
                }
            }            
        }


        public bool ReadNodeText()
        {
            if (Properties.Settings.Default.CNCVersion == 0)
            {                
                if ((opcUaClient.ReadNode<string>("ns=4;s=Working/StatusMessage").Contains("[2000]") 
                    || opcUaClient.ReadNode<string>("ns=4;s=Working/StatusMessage").Contains("[48]")
                    || opcUaClient.ReadNode<string>("ns=4;s=Working/StatusMessage").Contains("[316]") 
                    || opcUaClient.ReadNode<string>("ns=4;s=Working/StatusMessage").Contains("[94]")) 
                    && !opcUaClient.ReadNode<string>("ns=4;s=Protocol/DDE/Screensaver").Contains("电机"))
                {
                    return true;//未报警
                }
                else
                {
                    return false;//报警
                }
            }
            else
            {                
                if (opcUaClient.ReadNode<string>("ns=4;s=UI/origin/RosiInfo/BlockErrorNumber").Contains("INTE-20010009") 
                    || opcUaClient.ReadNode<string>("ns=4;s=UI/origin/RosiInfo/BlockErrorNumber").Contains("INTE-20010079")
                    || opcUaClient.ReadNode<string>("ns=4;s=UI/origin/RosiInfo/BlockErrorNumber").Contains("INTE-2001000F") 
                    || opcUaClient.ReadNode<string>("ns=4;s=UI/origin/RosiInfo/BlockErrorNumber").Contains("INTE-20010086"))
                {
                    return true;//未报警
                }
                else
                {
                    return false;//报警
                }
            }
        }



        public bool ReadState()
        {
            if (opcUaClient == null || !opcUaClient.Connected)
            {
                function.LogMessage(log, "CNC未连接，请连接!", true);
                return false;
            }

            if (textBox_compositemanipulator.Text != "已连接---正常")
            {
                function.LogMessage(log, "请检查机械手是否告警或未连接!", true);
                return false;
            }

            if (lightsatus.Text != "光源已连接")
            {
                function.LogMessage(log, "请先连接光源!", true);
                return false;
            }

            if (checkBox_CompositeManipulator.Checked)
            {
                function.LogMessage(log, "请将复合机械手操作权限勾选取消!", true);
                return false;
            }

            if (master.ReadHoldingRegisters(01, 51, 1)[0] == 0)
            {
                function.LogMessage(log, "请先伺服上电!", true);
                return false;
            }

            if (master.ReadHoldingRegisters(01, 28, 1)[0] == 1)
            {
                function.LogMessage(log, "光栅报警，请重新启动程序!", true);
                return false;
            }

            if (master.ReadHoldingRegisters(01, 52, 1)[0] == 0)
            {
                function.LogMessage(log, "请先启动程序!", true);
                return false;
            }

            return true;
        }

        public void FinshOrErrorState(int finshstate, int errrorstate)
        {
            sign = 0;
            while (sign == 0)
            {
                //完成
                if (opcUaClient.ReadNode<Int64>("ns=4;s=UI/normalized/custom/SF.AdmStep") == finshstate)
                {
                    sign = 1;
                    break;
                }

                //错误
                if (opcUaClient.ReadNode<Int64>("ns=4;s=UI/normalized/custom/SF.AdmStep") == errrorstate)
                {
                    sign = 2;
                    break;
                }

                //过程中报警
                if (opcUaClient.ReadNode<Int32>("ns=4;s=UI/origin/RosiInfo/BlockBackgroundColor") == 5066239)
                {
                    if (!(opcUaClient.ReadNode<string>("ns=4;s=UI/origin/RosiInfo/BlockErrorNumber").Contains("INTE-20010079")
                        || opcUaClient.ReadNode<string>("ns=4;s=UI/origin/RosiInfo/BlockErrorNumber").Contains("INTE-20010086")
                        || opcUaClient.ReadNode<string>("ns=4;s=UI/origin/RosiInfo/BlockErrorNumber").Contains("APPL-20000032")))
                    {
                        sign = 3;
                        break;
                    }
                }
            }
        }


        #region 新增扫码枪
        // 扫码核心变量
        private readonly StringBuilder _scanBuffer = new StringBuilder();
        private DateTime _lastKeyTime = DateTime.Now;
        private bool _isCapturing = false;
        private bool _allowScan = false; // 防误扫开关
        private bool _isShiftPressed = false; // 新增：记录Shift键状态

        // 全局键盘钩子（核心：无焦点捕获）
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101; // 新增：按键抬起消息
        private static LowLevelKeyboardProc _hookProc = HookCallback;
        private static IntPtr _hookId = IntPtr.Zero;

        // 扫码配置（可根据扫码枪调整）
        private readonly int _scannerInterval = 130; // 扫码枪字符间隔阈值(ms)

        // Win32 API导入
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        // 钩子回调委托
        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        #region 核心：全局钩子安装与回调
        private static IntPtr SetHook(LowLevelKeyboardProc proc)
        {
            using (var process = System.Diagnostics.Process.GetCurrentProcess())
            using (var module = process.MainModule)
            {
                if (module == null) return IntPtr.Zero;
                return SetWindowsHookEx(WH_KEYBOARD_LL, proc, GetModuleHandle(module.ModuleName), 0);
            }
        }

        // 核心修改：HookCallback会捕获所有键盘消息（按下/抬起），并传递wParam
        private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            var mainForm = Application.OpenForms.OfType<AutoUpDownPlateForm>().FirstOrDefault();
            if (mainForm != null && nCode >= 0) // 去掉wParam == WM_KEYDOWN的限制，捕获所有键盘消息
            {
                KBDLLHOOKSTRUCT kbStruct = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                // 传递3个关键参数：按键、消息类型(wParam)、原始vkCode
                mainForm.HandleScannerInput((Keys)kbStruct.vkCode, wParam, kbStruct.vkCode);
            }
            return CallNextHookEx(_hookId, nCode, wParam, lParam);
        }
        #endregion

        #region 扫码逻辑处理
        //核心修改：新增wParam和vkCode参数，用于判断Shift状态和识别#号
        //private void HandleScannerInput(Keys key, IntPtr wParam, uint vkCode)
        //{
        //    // ===== 第一步：处理Shift键的按下/抬起 =====
        //    if (key == Keys.ShiftKey || key == Keys.LShiftKey || key == Keys.RShiftKey)
        //    {
        //        // WM_KEYDOWN=按下(设为true)，WM_KEYUP=抬起(设为false)
        //        _isShiftPressed = (wParam == (IntPtr)WM_KEYDOWN);
        //        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Shift是否按下：{_isShiftPressed}");
        //        _lastKeyTime = DateTime.Now;
        //        return; // Shift键不参与扫码字符累积
        //    }
        //    if (key == Keys.CapsLock && (wParam == (IntPtr)WM_KEYDOWN))
        //    {
        //        // WM_KEYDOWN=按下(设为true)，WM_KEYUP=抬起(设为false)
        //        _isCapsLockOn = !_isCapsLockOn;
        //        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] 大写是否按下：{_isCapsLockOn}");
        //        _lastKeyTime = DateTime.Now;
        //        return; // Shift键不参与扫码字符累积
        //    }
        //    // 防误扫：未允许则直接忽略
        //    if (!_allowScan) return;

        //    // 只处理按键按下事件（扫码枪只输出按下，不输出抬起）
        //    if (wParam != (IntPtr)WM_KEYDOWN) return;

        //    DateTime now = DateTime.Now;
        //    int interval = (int)(now - _lastKeyTime).TotalMilliseconds;
        //    bool isScannerInput = interval < _scannerInterval;

        //    // 处理回车（扫码结束标志）
        //    if (key == Keys.Enter && _isCapturing)
        //    {
        //        string finalBarcode = _scanBuffer.ToString().Trim();
        //        OnScanCompleted(finalBarcode);
        //        _scanBuffer.Clear();
        //        _isCapturing = false;
        //        return;
        //    }

        //    // 处理可打印字符
        //    if (IsPrintableKey(key))
        //    {
        //        // 人工输入打断扫码（仅保留扫码枪输入）
        //        if (_isCapturing && !isScannerInput)
        //        {
        //            _scanBuffer.Clear();
        //            _isCapturing = false;
        //            return;
        //        }

        //        //// 开始新的扫码会话
        //        //if (!_isCapturing && isScannerInput)
        //        //{
        //        //    _isCapturing = true;
        //        //    _scanBuffer.Clear();
        //        //}
        //        //// 累积扫码字符（核心：正确识别#号）
        //        //if (_isCapturing)
        //        //{
        //        //    char c = GetScanChar(key, vkCode); // 替换KeyToChar为GetScanChar，适配#号
        //        //    function.LogMessage(log, $"扫码出来的每一个字符信息：{c}", false);
        //        //    if (c != '\0') _scanBuffer.Append(c);
        //        //}

        //        // 核心修改：判断是否开始新的扫码会话
        //        if (!_isCapturing && isScannerInput)
        //        {
        //            _isCapturing = true;
        //            _scanBuffer.Clear();
        //            // 立即添加第一个字符！
        //            char firstChar = GetScanChar(key, vkCode);
        //            if (firstChar != '\0')
        //            {
        //                _scanBuffer.Append(firstChar);
        //                function.LogMessage(log, $"扫码第一个字符：{firstChar}", false);
        //            }
        //        }
        //        // 累积后续扫码字符
        //        else if (_isCapturing)
        //        {
        //            char c = GetScanChar(key, vkCode);
        //            if (c != '\0')
        //            {
        //                _scanBuffer.Append(c);
        //                function.LogMessage(log, $"扫码字符：{c}", false);
        //            }
        //        }
        //    }
        //    _lastKeyTime = now;
        //}
        private void HandleScannerInput(Keys key, IntPtr wParam, uint vkCode)
        {
            // ===== 第一步：处理Shift键的按下/抬起 =====
            if (key == Keys.ShiftKey || key == Keys.LShiftKey || key == Keys.RShiftKey)
            {
                _isShiftPressed = (wParam == (IntPtr)WM_KEYDOWN);
                _lastKeyTime = DateTime.Now;  // Shift键按下时也更新时间
                return;
            }

            // 防误扫：未允许则直接忽略
            if (!_allowScan) return;

            // 只处理按键按下事件
            if (wParam != (IntPtr)WM_KEYDOWN) return;

            DateTime now = DateTime.Now;
            int interval = (int)(now - _lastKeyTime).TotalMilliseconds;

            // 关键修改：如果是扫码的开始（_isCapturing为false且当前按键是可打印字符）
            // 我们直接认为这是扫码的开始，不依赖间隔判断
            if (!_isCapturing && IsPrintableKey(key))
            {
                // 直接开始扫码会话，不依赖间隔判断
                _isCapturing = true;
                _scanBuffer.Clear();

                // 添加第一个字符
                char firstChar = GetScanChar(key, vkCode);
                if (firstChar != '\0')
                {
                    _scanBuffer.Append(firstChar);
                    function.LogMessage(log, $"扫码第一个字符：{firstChar}", false);
                }

                _lastKeyTime = now;
                return;
            }

            // 处理回车（扫码结束标志）
            if (key == Keys.Enter && _isCapturing)
            {
                string finalBarcode = _scanBuffer.ToString().Trim();
                OnScanCompleted(finalBarcode);
                _scanBuffer.Clear();
                _isCapturing = false;
                return;
            }

            // 处理后续扫码字符
            if (_isCapturing && IsPrintableKey(key))
            {
                // 如果字符间隔过大，可能是人工输入打断
                if (interval >= _scannerInterval)
                {
                    _scanBuffer.Clear();
                    _isCapturing = false;
                    return;
                }

                char c = GetScanChar(key, vkCode);
                if (c != '\0')
                {
                    _scanBuffer.Append(c);
                    //function.LogMessage(log, $"扫码字符：{c}", false);
                }
            }

            _lastKeyTime = now;
        }

        // 新增：适配#号的字符转换方法（替代原KeyToChar）
        // 新增Win32 API导入（放在类头部）
        [DllImport("user32.dll")]
        private static extern short GetKeyState(int nVirtKey);
        private const int VK_CAPITAL = 0x14; // CapsLock的虚拟键码
        private bool _isCapsLockOn = false;

        // 更新CapsLock状态的方法
        private void UpdateCapsLockState()
        {
            // GetKeyState返回值的第15位表示锁定状态（1=开启，0=关闭）
            _isCapsLockOn = (GetKeyState(VK_CAPITAL) & 0x0001) != 0;
        }



        private char GetScanChar(Keys key, uint vkCode)
        {
            //UpdateCapsLockState();
            _isCapsLockOn = (GetKeyState(VK_CAPITAL) & 0x0001) != 0;
            // 1. 处理字母（扫码枪默认大写）
            if (key >= Keys.A && key <= Keys.Z)
            {
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Shift是否按下：{_isShiftPressed}，大写是否按下" +
                    $"{_isCapsLockOn}");
                bool isupper = _isShiftPressed ^ _isCapsLockOn;

                if (isupper)
                {
                    return (char)key;
                }
                else
                {
                    return (char)(key + 32);
                }
            }
            // 2. 处理数字和#号（核心：Shift+3=#号）
            if (key >= Keys.D0 && key <= Keys.D9)
            {
                // 数字3 + Shift = #号，其他数字正常输出
                if (key == Keys.D3 && _isShiftPressed)
                {
                    return '#';
                }
                return (char)key;
            }
            // 3. 处理小键盘数字和#号（可选）
            if (key >= Keys.NumPad0 && key <= Keys.NumPad9)
            {
                if (key == Keys.NumPad3 && _isShiftPressed)
                {
                    return '#';
                }
                return (char)('0' + (key - Keys.NumPad0));
            }

            // 4. 处理常见符号
            switch (key)
            {
                case Keys.Space: return ' ';
                case Keys.OemMinus: return '-';
                case Keys.OemPeriod: return '.';
                case Keys.OemQuestion: return '/';
                case Keys.OemSemicolon: return ';';
                case Keys.OemQuotes: return '\'';
                case Keys.OemOpenBrackets: return '[';
                case Keys.OemCloseBrackets: return ']';
                case Keys.OemPipe: return '\\';
                default: return '\0';
            }
        }

        // 判断是否为可打印字符（排除功能键/修饰键）
        private bool IsPrintableKey(Keys key)
        {
            return (key >= Keys.Space && key <= Keys.OemClear) &&
                   !(key >= Keys.F1 && key <= Keys.F24) && // 排除功能键
                   !(key >= Keys.Left && key <= Keys.Down) && // 排除方向键
                   key != Keys.Enter && key != Keys.Escape &&
                   key != Keys.Back && key != Keys.Tab &&
                   key != Keys.CapsLock && key != Keys.ShiftKey && // 排除修饰键
                   key != Keys.ControlKey && key != Keys.Alt;
        }

        // 扫码完成事件（核心：在这里获取/使用扫码结果）
        private void OnScanCompleted(string barcode)
        {
            if (string.IsNullOrWhiteSpace(barcode)) return;

            try
            {
                Invoke((Action)(() =>
                {
                    textBox1.Text = $"扫码信息：{barcode}";
                }));
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] 扫码结果：{barcode}");
                function.LogMessage(log, $"扫码出来的未处理信息：{barcode}！", false);
                EventManager.DispatchEvent("DoScanComplete", null, new HansCncEventArgs("DoScanComplete", barcode));
                //ScanCompleted?.Invoke(this, new ScanEventArgs(barcode));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"扫码结果处理异常：{ex.Message}");
            }
        }
        #endregion

        #region 自定义事件（供外部调用）
        // 定义扫码完成事件
        public event EventHandler<ScanEventArgs> ScanCompleted;

        // 自定义事件参数（携带扫码结果）
        public class ScanEventArgs : EventArgs
        {
            public string Barcode { get; }
            public ScanEventArgs(string barcode) => Barcode = barcode ?? string.Empty;
        }
                #endregion

        // 扫码开关（复选框）
        private void checkBox_Scan_CheckedChanged(object sender, EventArgs e)
        {
            _allowScan = checkBox_Scan.Checked;
            string scanState = _allowScan ? "TRUE" : "FALSE";
            EventManager.DispatchEvent("DoChangeScan", null, new HansCncEventArgs("DoChangeScan", scanState));
            Console.WriteLine($"扫码功能已{(scanState == "TRUE" ? "开启" : "关闭")}");
            function.LogMessage(log, $"扫码功能已{(scanState == "TRUE" ? "开启" : "关闭")}", false);
            Properties.Settings.Default.EnableScan = _allowScan;

            Properties.Settings.Default.Save();
        }

        // 可选：窗体加载时安装钩子，关闭时卸载
        private void Form_Load(object sender, EventArgs e)
        {
            _hookId = SetHook(_hookProc);
        }

        private void Form_FormClosing(object sender, FormClosingEventArgs e)
        {
            UnhookWindowsHookEx(_hookId);
        }
        private void Reloadinfo(object sender, HansCncEventArgs args)
        {
            //platewidth.Text = Properties.Settings.Default.platewidth1.ToString();
            //platelength.Text = Properties.Settings.Default.platelength1.ToString();
            //PCBthickness.Text = Properties.Settings.Default.PCBthickness.ToString();
            platedistance.Text = "0";
            Properties.Settings.Default.distancehole = 0;
            Properties.Settings.Default.Save();
        }
#endregion
    }
}
