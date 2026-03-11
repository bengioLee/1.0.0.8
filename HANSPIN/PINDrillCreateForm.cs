using log4net;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.ServiceModel.Channels;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using static HansAuto.AutoUpDownPlateForm;
using Message = System.Windows.Forms.Message;

namespace HansAuto
{
    public partial class PINDrillCreateForm : Form
    {
        //一个窗体调用另一个窗体的方法和控件-----主页面Form类下定义静态变量，构造方法中引用这个主页面；次页面调用方法
        public static PINDrillCreateForm autoonpinform;

        private static readonly ILog log = LogManager.GetLogger(typeof(PINDrillCreateForm));

        //想要调用主页面控件的属性Modifier改为Publlic就可以在次窗体调用----意味着能够在次页面修改主页面控件属性
        //例如：button的Modifier设置为Publlic     

        //定义函数对象
        private Function function;

        private DataTable pindata;
        private DataTable copydata;
        private DataTable productiondata;
        private DataTable copyproductiondata;

        // 主窗体实例
        YESNOForm yESNO = new YESNOForm();

        public PINDrillCreateForm()
        {
            InitializeComponent();

            //一个窗体调用另一个窗体的方法和控件-----主页面Form类下定义静态变量，构造方法中引用这个主页面；次页面调用方法
            autoonpinform = this;

            // 订阅主窗体的扫码事件（核心步骤）
            //_mainForm.ScanCompleted += ScanComplete;
            EventManager.RegisterEvent("DoScanComplete", ScanComplete);
            EventManager.RegisterEvent("DoChangeScan", EnableScan);
            //创建函数对象
            function = new Function();
        }

        private void AutoOnPinForm_Load(object sender, EventArgs e)
        {
            //参数变量赋值
            textBox_platewidth.Text = Properties.Settings.Default.textBox_platewidth.ToString();
            textBox_platelength.Text = Properties.Settings.Default.textBox_platelength.ToString();
            PCBthickness.Text = Properties.Settings.Default.PCBthickness.ToString();

            platewidth1.Text = Properties.Settings.Default.platewidth1.ToString();
            platelength1.Text = Properties.Settings.Default.platelength1.ToString();
            textBox_pinfile.Text = Properties.Settings.Default.path;
        }

        private void AutoOnPinForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            //变量记忆保存
            if (textBox_platewidth.Text != "" && textBox_platelength.Text != "" && textBox_pinfile.Text != "")
            {
                Properties.Settings.Default.textBox_platewidth = Convert.ToDouble(textBox_platewidth.Text);
                Properties.Settings.Default.textBox_platelength = Convert.ToDouble(textBox_platelength.Text);
                Properties.Settings.Default.PCBthickness = Convert.ToDouble(PCBthickness.Text);

                Properties.Settings.Default.platewidth1 = Convert.ToDouble(platewidth1.Text);
                Properties.Settings.Default.platelength1 = Convert.ToDouble(platelength1.Text);
                Properties.Settings.Default.path = textBox_pinfile.Text;
                Properties.Settings.Default.Save();
            }
        }

        #region 屏蔽空格和回车键
        /// <summary>
        /// 屏蔽空格和回车键
        /// </summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            //屏蔽回车键和空格键
            if ((keyData == Keys.Enter || keyData == Keys.Space) && (drl_delete.Focused || pin_select.Focused || pin_load.Focused))
            {
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        #endregion       

        #region 文件清除    
        /// <summary>
        /// 文件清除
        /// </summary>
        private void DRL_Delete_Click(object sender, EventArgs e)
        {
            AutoUpDownPlateForm.compositeManipulatorForm.DRL_Delete();
        }
        #endregion

        private void Pin_select_Click(object sender, EventArgs e)
        {
            pin_load.Enabled = false;
            drl_delete.Enabled = false;
            pin_select.Enabled = false;
            button1.Enabled = false;
            button2.Enabled = false;

            function.LogMessage(log, "打开选择文件对话框！", false);

            //打开选择文件对话框
            OpenFileDialog file = new OpenFileDialog();
            //筛选文件类型
            file.Filter = "钻带文件(*.drl,*.txt,*.pin,*.PIN)|*.drl;*.txt;*.pin;*.PIN";
            file.ShowDialog();
            //获得选择的文件路径
            textBox_pinfile.Text = file.FileName;

            x1.Text = "";
            x2.Text = "";
            x3.Text = "";
            x4.Text = "";

            if (!File.Exists(textBox_pinfile.Text))
            {
                function.LogMessage(log, "Pin文件不存在！", true);
                dataGridView1.DataSource = null;
                dataGridView2.DataSource = null;
                pin_load.Enabled = true;
                drl_delete.Enabled = true;
                pin_select.Enabled = true;
                button1.Enabled = true;
                button2.Enabled = true;
                return;
            }

            pindata = function.ReadFile(textBox_pinfile.Text);

            //将原数据复制一份，将缺省的XY补全
            copydata = new DataTable();
            copydata = pindata.Copy();

            dataGridView1.DataSource = pindata;

            dataGridView1.Columns[0].SortMode = DataGridViewColumnSortMode.NotSortable;

            textBox_platewidth.Enabled = true;
            textBox_platelength.Enabled = true;
            platewidth1.Enabled = true;
            platelength1.Enabled = true;
            PCBthickness.Enabled = true;

            function.LogMessage(log, "选择文件" + textBox_pinfile.Text, false);

            pin_load.Enabled = true;
            drl_delete.Enabled = true;
            pin_select.Enabled = true;
            button1.Enabled = true;
            button2.Enabled = true;
        }

        private void Pin_load_Click(object sender, EventArgs e)
        {
            if (!File.Exists(textBox_pinfile.Text))
            {
                function.LogMessage(log, "Pin文件不存在！", true);
                dataGridView1.DataSource = null;
                return;
            }

            if (pindata == null)
            {
                function.LogMessage(log, "请重新选择钻Pin文件，获取原始PIN文件数据！", true);
                return;
            }

            try
            {
                if (platewidth1.Text == "" || platelength1.Text == "" || PCBthickness.Text == ""
                    || Convert.ToDouble(platewidth1.Text) == 0 || Convert.ToDouble(platelength1.Text) == 0
                    || Convert.ToDouble(PCBthickness.Text) == 0)
                {
                    function.LogMessage(log, "请设置工单板材宽度、板材长度和PCB厚度！", true);
                    return;
                }

                if (Convert.ToDouble(platewidth1.Text) < 400)
                {
                    function.LogMessage(log, "板材宽度最小不能小于400！", true);
                    return;
                }

                if (Convert.ToDouble(platewidth1.Text) > Convert.ToDouble(platelength1.Text))
                {
                    function.LogMessage(log, "检查长宽是否写反！", true);
                    return;
                }
            }
            catch (Exception)
            {
                function.LogMessage(log, "工单板材宽度或板材长度输入格式错误！", true);
                return;
            }

            try
            {
                if (textBox_platewidth.Text == "" || textBox_platelength.Text == "" || PCBthickness.Text == ""
                    || Convert.ToDouble(textBox_platewidth.Text) == 0 || Convert.ToDouble(textBox_platelength.Text) == 0)
                {
                    function.LogMessage(log, "请设置实际板材宽度和板材长度板！", true);
                    return;
                }

                if (Convert.ToDouble(textBox_platewidth.Text) < 400)
                {
                    function.LogMessage(log, "板材宽度最小不能小于400！", true);
                    return;
                }
            }
            catch (Exception)
            {
                function.LogMessage(log, "实际板材宽度、板材长度或板厚度输入格式错误！", true);
                return;
            }

            if (Convert.ToDouble(textBox_platewidth.Text) > Convert.ToDouble(platewidth1.Text) + 6 || Convert.ToDouble(textBox_platewidth.Text) < Convert.ToDouble(platewidth1.Text) - 40)
            {
                function.LogMessage(log, "请设置正确的实际板料宽度，小于工单板料宽度 + 6！", true);
                return;
            }

            if (Convert.ToDouble(textBox_platelength.Text) > Convert.ToDouble(platelength1.Text) + 6 || Convert.ToDouble(textBox_platelength.Text) < Convert.ToDouble(platelength1.Text) - 40)
            {
                function.LogMessage(log, "请设置正确的实际板料长度，小于工单板料长度 + 6！", true);
                return;
            }

            if (true)
            {

            }






            DialogResult result = MessageBox.Show("请再次确认板材宽度和板材长度是否正确？", "提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result == DialogResult.Yes)
            {
                try
                {
                    try
                    {
                        AutoUpDownPlateForm.compositeManipulatorForm.platewidth.Text = textBox_platewidth.Text;
                        AutoUpDownPlateForm.compositeManipulatorForm.platelength.Text = textBox_platelength.Text;
                        AutoUpDownPlateForm.compositeManipulatorForm.PCBthickness.Text = PCBthickness.Text;

                        Properties.Settings.Default.textBox_platewidth = Convert.ToDouble(textBox_platewidth.Text);
                        Properties.Settings.Default.textBox_platelength = Convert.ToDouble(textBox_platelength.Text);
                        Properties.Settings.Default.PCBthickness = Convert.ToDouble(PCBthickness.Text);
                        Properties.Settings.Default.platewidth1 = Convert.ToDouble(platewidth1.Text);
                        Properties.Settings.Default.platelength1 = Convert.ToDouble(platelength1.Text);
                        Properties.Settings.Default.path = textBox_pinfile.Text;

                        Properties.Settings.Default.Save();

                        textBox_platewidth.Enabled = false;
                        textBox_platelength.Enabled = false;
                        platewidth1.Enabled = false;
                        platelength1.Enabled = false;
                        PCBthickness.Enabled = false;

                        pin_select.Enabled = false;
                        button2.Enabled = false;
                        pin_load.Enabled = false;
                        drl_delete.Enabled = false;
                        button1.Enabled = false;

                        //将原数据复制一份，将缺省的XY补全
                        copydata = new DataTable();
                        copydata = pindata.Copy();

                        //生产text文件保留实际靶孔信息
                        // 判断文件是否存在，不存在则创建
                        if (!Directory.Exists("C:\\HANS_TAOPIN_Log"))
                        {
                            Directory.CreateDirectory("C:\\HANS_TAOPIN_Log");
                        }

                        if (!File.Exists("C:\\HANS_TAOPIN_Log\\钻带实际孔位信息.txt"))
                        {
                            // 创建写入文件
                            FileStream fs = new FileStream("C:\\HANS_TAOPIN_Log\\钻带实际孔位信息.txt", FileMode.Create, FileAccess.Write);
                            StreamWriter sw = new StreamWriter(fs);
                            // 开始写入值
                            sw.WriteLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "   " + textBox_pinfile.Text + "  工单板宽：" + platewidth1.Text + "  工单板长：" + platelength1.Text + "  板材厚度：" + PCBthickness.Text + "  板材实际宽度：" + textBox_platewidth.Text + "  板材实际长度：" + textBox_platelength.Text);
                            sw.Close();
                            fs.Close();
                        }
                        else
                        {
                            // 打开已存在的文件，并写入
                            FileStream fs = new FileStream("C:\\HANS_TAOPIN_Log\\钻带实际孔位信息.txt", FileMode.Append, FileAccess.Write);
                            StreamWriter sw = new StreamWriter(fs);
                            // 开始写入值
                            sw.WriteLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "   " + textBox_pinfile.Text + "  工单板宽：" + platewidth1.Text + "  工单板长：" + platelength1.Text + "  板材厚度：" + PCBthickness.Text + "  板材实际宽度：" + textBox_platewidth.Text + "  板材实际长度：" + textBox_platelength.Text);
                            sw.Close();
                            fs.Close();
                        }

                        //前补零METRIC,TZ或者后补零METRIC,LZ
                        int flagenumber = 0;
                        if (pindata.Select("数据 = 'METRIC,TZ'").Length != 0)
                        {
                            flagenumber = 1;
                        }
                        else if (pindata.Select("数据 = 'METRIC,LZ'").Length != 0)
                        {
                            flagenumber = 2;
                        }
                        else
                        {
                            //无法判断时弹窗是否确认按默认导入
                            DialogResult zerofillway = MessageBox.Show("无法判断钻带补零方法，是否按照默认METRIC,LZ进行补零？", "提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                            if (zerofillway == DialogResult.Yes)
                            {
                                flagenumber = 2;
                                function.LogMessage(log, "按照默认METRIC,LZ进行补零！", false);
                            }
                            else
                            {
                                function.LogMessage(log, "退出生成改后PIN文件操作！", false);
                                return;
                            }
                        }

                        //查找钻带中T01---TWOPIN点信息
                        DataRow[] line = pindata.Select("数据 = 'T01' or  数据 = 'T1'");//T1
                        if (line.Length == 0)
                        {
                            function.LogMessage(log, "文件中不包含T01！", true);
                            return;
                        }
                        int start = pindata.Rows.IndexOf(line[0]);

                        //查找钻带T01C将T01C直径改为3.179
                        line = pindata.Select("数据 like 'T01C%' or  数据 like 'T1C%'");//T1
                        if (line.Length == 0)
                        {
                            function.LogMessage(log, "文件中不包含T01！", true);
                            return;
                        }
                        copydata.Rows[pindata.Rows.IndexOf(line[0])][0] = "T01C3.179";

                        //查看钻带格式
                        bool flage = true;
                        if (!pindata.Rows[start + 1][0].ToString().Contains("."))
                        {
                            flage = false;
                        }

                        //防呆孔分类
                        //查找第一套PIN孔  前定位孔(y_x,ymin);后定位孔(y_x,ymax);前侧防呆孔(x,yin);后侧防呆孔(x,ymax)
                        string ymax = "-1";
                        string ymin = "999999";
                        string y_x = "-1";
                        //补零后数据
                        string ymax1 = "-1";
                        string ymin1 = "999999";
                        string y1_x = "-1";

                        //查找第二套PIN孔  前定位孔(xmin,x_y);后定位孔(xmax,x_y);前侧防呆孔(xmin,y);后侧防呆孔(xmax,y)
                        string xmax = "-1";
                        string x_y = "-1";
                        string xmin = "999999";
                        //补零后数据
                        string xmax1 = "-1";
                        string x1_y = "-1";
                        string xmin1 = "999999";

                        for (int i = start; i < start + 6; i++)
                        {
                            //获取每一行的XY值
                            string[] xycurrent = new string[2];
                            string[] strArray_XY = pindata.Rows[i + 1][0].ToString().Split(new string[] { "X", "Y" }, StringSplitOptions.RemoveEmptyEntries);
                            if (strArray_XY.Length == 0)
                            {
                                xycurrent[0] = "0";
                                xycurrent[1] = "0";
                            }
                            else if (strArray_XY.Length == 1)
                            {
                                if (pindata.Rows[i + 1][0].ToString().Contains("X"))
                                {
                                    xycurrent[0] = strArray_XY[0];
                                    for (int j = i; j > start - 1; j--)
                                    {
                                        if (pindata.Rows[j][0].ToString().Split(new string[] { "X", "Y" }, StringSplitOptions.RemoveEmptyEntries).Length == 2)
                                        {
                                            xycurrent[1] = pindata.Rows[j][0].ToString().Split(new string[] { "X", "Y" }, StringSplitOptions.RemoveEmptyEntries)[1];
                                            break;
                                        }

                                        if (pindata.Rows[j][0].ToString().Split(new string[] { "X", "Y" }, StringSplitOptions.RemoveEmptyEntries).Length == 1
                                            && pindata.Rows[j][0].ToString().Contains("Y"))
                                        {
                                            xycurrent[1] = pindata.Rows[j][0].ToString().Split(new string[] { "X", "Y" }, StringSplitOptions.RemoveEmptyEntries)[0];
                                            break;
                                        }
                                    }

                                    copydata.Rows[i + 1][0] = pindata.Rows[i + 1][0] + "Y" + xycurrent[1];
                                }
                                else if (pindata.Rows[i + 1][0].ToString().Contains("Y"))
                                {
                                    xycurrent[1] = strArray_XY[0];
                                    for (int j = i; j > start - 1; j--)
                                    {
                                        if (pindata.Rows[j][0].ToString().Split(new string[] { "X", "Y" }, StringSplitOptions.RemoveEmptyEntries).Length == 2)
                                        {
                                            xycurrent[0] = pindata.Rows[j][0].ToString().Split(new string[] { "X", "Y" }, StringSplitOptions.RemoveEmptyEntries)[0];
                                            break;
                                        }

                                        if (pindata.Rows[j][0].ToString().Split(new string[] { "X", "Y" }, StringSplitOptions.RemoveEmptyEntries).Length == 1
                                            && pindata.Rows[j][0].ToString().Contains("X"))
                                        {
                                            xycurrent[0] = pindata.Rows[j][0].ToString().Split(new string[] { "X", "Y" }, StringSplitOptions.RemoveEmptyEntries)[0];
                                            break;
                                        }
                                    }
                                    copydata.Rows[i + 1][0] = "X" + xycurrent[0] + pindata.Rows[i + 1][0];
                                }
                            }
                            else
                            {
                                xycurrent[0] = strArray_XY[0];
                                xycurrent[1] = strArray_XY[1];
                            }

                            //获取XY最大值最小值
                            if (flage)
                            {
                                //带小数点直接计算
                                if (Convert.ToDouble(xycurrent[1]) >= Convert.ToDouble(ymax))
                                {
                                    ymax = xycurrent[1];
                                    if (Properties.Settings.Default.foolholeposition == 1 || Properties.Settings.Default.foolholeposition == 3)
                                    {
                                        y_x = xycurrent[0];
                                    }
                                }

                                if (Convert.ToDouble(xycurrent[1]) <= Convert.ToDouble(ymin))
                                {
                                    ymin = xycurrent[1];
                                    if (Properties.Settings.Default.foolholeposition == 2 || Properties.Settings.Default.foolholeposition == 4)
                                    {
                                        y_x = xycurrent[0];
                                    }
                                }

                                //带小数点直接计算
                                if (Convert.ToDouble(xycurrent[0]) >= Convert.ToDouble(xmax))
                                {
                                    xmax = xycurrent[0];
                                    if (Properties.Settings.Default.foolholeposition == 1 || Properties.Settings.Default.foolholeposition == 3)
                                    {
                                        x_y = xycurrent[1];
                                    }
                                }

                                if (Convert.ToDouble(xycurrent[0]) <= Convert.ToDouble(xmin))
                                {
                                    xmin = xycurrent[0];
                                    if (Properties.Settings.Default.foolholeposition == 2 || Properties.Settings.Default.foolholeposition == 4)
                                    {
                                        x_y = xycurrent[1];
                                    }
                                }
                            }
                            else
                            {
                                //不带小数点先补零后计算大小
                                string x = xycurrent[0];
                                string y = xycurrent[1];

                                (x, y) = function.ZeroFill(x, y, flagenumber);

                                if (Convert.ToDouble(y) >= Convert.ToDouble(ymax1))
                                {
                                    ymax1 = y;//补零了
                                    ymax = xycurrent[1];//未补零原数据

                                    if (Properties.Settings.Default.foolholeposition == 1 || Properties.Settings.Default.foolholeposition == 3)
                                    {
                                        y_x = xycurrent[0];
                                        y1_x = x;
                                    }
                                }

                                if (Convert.ToDouble(y) <= Convert.ToDouble(ymin1))
                                {
                                    ymin1 = y;
                                    ymin = xycurrent[1];

                                    if (Properties.Settings.Default.foolholeposition == 2 || Properties.Settings.Default.foolholeposition == 4)
                                    {
                                        y_x = xycurrent[0];
                                        y1_x = x;
                                    }
                                }

                                if (Convert.ToDouble(x) >= Convert.ToDouble(xmax1))
                                {
                                    xmax1 = x;
                                    xmax = xycurrent[0];

                                    if (Properties.Settings.Default.foolholeposition == 1 || Properties.Settings.Default.foolholeposition == 3)
                                    {
                                        x1_y = y;
                                        x_y = xycurrent[1];
                                    }
                                }

                                if (Convert.ToDouble(x) <= Convert.ToDouble(xmin1))
                                {
                                    xmin1 = x;
                                    xmin = xycurrent[0];

                                    if (Properties.Settings.Default.foolholeposition == 2 || Properties.Settings.Default.foolholeposition == 4)
                                    {
                                        x1_y = y;
                                        x_y = xycurrent[1];
                                    }
                                }
                            }
                        }

                        if (ymin == "999999" || ymax == "-1" || xmin == "999999" || xmax == "-1")
                        {
                            MessageBox.Show("钻带数据无法提取---未找到两个TWOPIN点信息！");
                            return;
                        }

                        try
                        {
                            //查找视觉定位孔坐标+防呆孔  
                            if (Properties.Settings.Default.FirstPins)//第一套
                            {
                                //计算定位孔孔距
                                if (!flage)
                                {
                                    double distancehole = (Convert.ToDouble(ymax1) - Convert.ToDouble(ymin1)) * 0.001;

                                    AutoUpDownPlateForm.compositeManipulatorForm.platedistance.Text = distancehole.ToString();
                                    Properties.Settings.Default.distancehole = distancehole;
                                    Properties.Settings.Default.Save();
                                }
                                else
                                {
                                    double distancehole = Convert.ToDouble(ymax) - Convert.ToDouble(ymin);

                                    AutoUpDownPlateForm.compositeManipulatorForm.platedistance.Text = distancehole.ToString();
                                    Properties.Settings.Default.distancehole = distancehole;
                                    Properties.Settings.Default.Save();
                                }

                                if (Properties.Settings.Default.foolholeposition == 1 || Properties.Settings.Default.foolholeposition == 3)
                                {
                                    //防呆孔
                                    string str = "";
                                    for (int i = start; i < start + 6; i++)
                                    {
                                        string[] strArray_XY = copydata.Rows[i + 1][0].ToString().Split(new string[] { "X", "Y" }, StringSplitOptions.RemoveEmptyEntries);
                                        if (copydata.Rows[i + 1][0].ToString().Split(new string[] { "X", "Y" }, StringSplitOptions.RemoveEmptyEntries)[1] == ymin)
                                        {
                                            str += strArray_XY[0] + ",";
                                        }
                                    }

                                    string[] strArray = str.Split(new string[] { "," }, StringSplitOptions.RemoveEmptyEntries);
                                    string strArray0 = strArray[0];
                                    string strArray1 = strArray[1];

                                    if (!flage)
                                    {
                                        (strArray[0], strArray[1]) = function.ZeroFill(strArray[0], strArray[1], flagenumber);
                                    }

                                    if (Convert.ToDouble(strArray[0]) >= Convert.ToDouble(strArray[1]))
                                    {
                                        if (Properties.Settings.Default.foolholeposition == 1)
                                        {
                                            copydata.Rows[start][0] = "G35X" + strArray0 + "Y" + ymin;
                                            x1.Text = "G35X" + strArray0 + "Y" + ymin;
                                        }

                                        if (Properties.Settings.Default.foolholeposition == 3)
                                        {
                                            copydata.Rows[start][0] = "G35X" + strArray1 + "Y" + ymin;
                                            x1.Text = "G35X" + strArray1 + "Y" + ymin;
                                        }
                                    }
                                    else
                                    {
                                        if (Properties.Settings.Default.foolholeposition == 1)
                                        {
                                            copydata.Rows[start][0] = "G35X" + strArray1 + "Y" + ymin;
                                            x1.Text = "G35X" + strArray1 + "Y" + ymin;
                                        }

                                        if (Properties.Settings.Default.foolholeposition == 3)
                                        {
                                            copydata.Rows[start][0] = "G35X" + strArray0 + "Y" + ymin;
                                            x1.Text = "G35X" + strArray0 + "Y" + ymin;
                                        }
                                    }

                                    //拍照指令
                                    copydata.Rows[start + 1][0] = "G37";

                                    //前定位孔
                                    copydata.Rows[start + 2][0] = "G35X" + y_x + "Y" + ymin;
                                    x2.Text = "G35X" + y_x + "Y" + ymin;

                                    //后定位孔
                                    copydata.Rows[start + 3][0] = "G35X" + y_x + "Y" + ymax;
                                    x3.Text = "G35X" + y_x + "Y" + ymax;

                                    //防呆孔与定位孔距离
                                    if (!flage)
                                    {
                                        double distance = Math.Abs(Convert.ToDouble(strArray[0]) - Convert.ToDouble(strArray[1])) * 0.001;
                                        Properties.Settings.Default.foolholedistance = distance;
                                        Properties.Settings.Default.Save();
                                    }
                                    else
                                    {
                                        double distance = Math.Abs(Convert.ToDouble(strArray[0]) - Convert.ToDouble(strArray[1]));
                                        Properties.Settings.Default.foolholedistance = distance;
                                        Properties.Settings.Default.Save();
                                    }
                                }
                                else
                                {
                                    //防呆孔
                                    string str = "";
                                    for (int i = start; i < start + 6; i++)
                                    {
                                        string[] strArray_XY = copydata.Rows[i + 1][0].ToString().Split(new string[] { "X", "Y" }, StringSplitOptions.RemoveEmptyEntries);
                                        if (copydata.Rows[i + 1][0].ToString().Split(new string[] { "X", "Y" }, StringSplitOptions.RemoveEmptyEntries)[1] == ymax)
                                        {
                                            str += strArray_XY[0] + ",";
                                        }
                                    }

                                    string[] strArray = str.Split(new string[] { "," }, StringSplitOptions.RemoveEmptyEntries);
                                    string strArray0 = strArray[0];
                                    string strArray1 = strArray[1];

                                    if (!flage)
                                    {
                                        (strArray[0], strArray[1]) = function.ZeroFill(strArray[0], strArray[1], flagenumber);
                                    }

                                    if (Convert.ToDouble(strArray[0]) >= Convert.ToDouble(strArray[1]))
                                    {
                                        if (Properties.Settings.Default.foolholeposition == 2)
                                        {
                                            copydata.Rows[start][0] = "G35X" + strArray0 + "Y" + ymax;
                                            x1.Text = "G35X" + strArray0 + "Y" + ymax;
                                        }

                                        if (Properties.Settings.Default.foolholeposition == 4)
                                        {
                                            copydata.Rows[start][0] = "G35X" + strArray1 + "Y" + ymax;
                                            x1.Text = "G35X" + strArray1 + "Y" + ymax;
                                        }
                                    }
                                    else
                                    {
                                        if (Properties.Settings.Default.foolholeposition == 2)
                                        {
                                            copydata.Rows[start][0] = "G35X" + strArray1 + "Y" + ymax;
                                            x1.Text = "G35X" + strArray1 + "Y" + ymax;
                                        }

                                        if (Properties.Settings.Default.foolholeposition == 4)
                                        {
                                            copydata.Rows[start][0] = "G35X" + strArray0 + "Y" + ymax;
                                            x1.Text = "G35X" + strArray0 + "Y" + ymax;
                                        }
                                    }

                                    //拍照指令
                                    copydata.Rows[start + 1][0] = "G37";

                                    //前定位孔
                                    copydata.Rows[start + 3][0] = "G35X" + y_x + "Y" + ymin;
                                    x2.Text = "G35X" + y_x + "Y" + ymin;

                                    //后定位孔
                                    copydata.Rows[start + 2][0] = "G35X" + y_x + "Y" + ymax;
                                    x3.Text = "G35X" + y_x + "Y" + ymax;

                                    //防呆孔与定位孔距离
                                    if (!flage)
                                    {
                                        double distance = Math.Abs(Convert.ToDouble(strArray[0]) - Convert.ToDouble(strArray[1])) * 0.001;
                                        Properties.Settings.Default.foolholedistance = distance;
                                        Properties.Settings.Default.Save();
                                    }
                                    else
                                    {
                                        double distance = Math.Abs(Convert.ToDouble(strArray[0]) - Convert.ToDouble(strArray[1]));
                                        Properties.Settings.Default.foolholedistance = distance;
                                        Properties.Settings.Default.Save();
                                    }
                                }
                            }
                            else//第二套
                            {
                                //计算定位孔孔距
                                if (!flage)
                                {
                                    double distancehole = (Convert.ToDouble(xmax1) - Convert.ToDouble(xmin1)) * 0.001;

                                    AutoUpDownPlateForm.compositeManipulatorForm.platedistance.Text = distancehole.ToString();
                                    Properties.Settings.Default.distancehole = distancehole;
                                    Properties.Settings.Default.Save();
                                }
                                else
                                {
                                    double distancehole = Convert.ToDouble(xmax) - Convert.ToDouble(xmin);

                                    AutoUpDownPlateForm.compositeManipulatorForm.platedistance.Text = distancehole.ToString();
                                    Properties.Settings.Default.distancehole = distancehole;
                                    Properties.Settings.Default.Save();
                                }

                                if (Properties.Settings.Default.foolholeposition == 1 || Properties.Settings.Default.foolholeposition == 3)
                                {
                                    //防呆孔
                                    string str = "";
                                    for (int i = start; i < start + 6; i++)
                                    {
                                        string[] strArray_XY = copydata.Rows[i + 1][0].ToString().Split(new string[] { "X", "Y" }, StringSplitOptions.RemoveEmptyEntries);
                                        if (copydata.Rows[i + 1][0].ToString().Split(new string[] { "X", "Y" }, StringSplitOptions.RemoveEmptyEntries)[0] == xmin)
                                        {
                                            str += strArray_XY[1] + ",";
                                        }
                                    }

                                    string[] strArray = str.Split(new string[] { "," }, StringSplitOptions.RemoveEmptyEntries);
                                    string strArray0 = strArray[0];
                                    string strArray1 = strArray[1];

                                    if (!flage)
                                    {
                                        (strArray[0], strArray[1]) = function.ZeroFill(strArray[0], strArray[1], flagenumber);
                                    }

                                    if (Convert.ToDouble(strArray[0]) >= Convert.ToDouble(strArray[1]))
                                    {
                                        if (Properties.Settings.Default.foolholeposition == 1)
                                        {
                                            copydata.Rows[start][0] = "G35X" + xmin + "Y" + strArray1;
                                            x1.Text = "G35X" + xmin + "Y" + strArray1;
                                        }

                                        if (Properties.Settings.Default.foolholeposition == 3)
                                        {
                                            copydata.Rows[start][0] = "G35X" + xmin + "Y" + strArray0;
                                            x1.Text = "G35X" + xmin + "Y" + strArray0;
                                        }
                                    }
                                    else
                                    {
                                        if (Properties.Settings.Default.foolholeposition == 1)
                                        {
                                            copydata.Rows[start][0] = "G35X" + xmin + "Y" + strArray0;
                                            x1.Text = "G35X" + xmin + "Y" + strArray0;
                                        }

                                        if (Properties.Settings.Default.foolholeposition == 3)
                                        {
                                            copydata.Rows[start][0] = "G35X" + xmin + "Y" + strArray1;
                                            x1.Text = "G35X" + xmin + "Y" + strArray1;
                                        }
                                    }

                                    //拍照指令
                                    copydata.Rows[start + 1][0] = "G37";

                                    //前定位孔
                                    copydata.Rows[start + 2][0] = "G35X" + xmin + "Y" + x_y;
                                    x2.Text = "G35X" + xmin + "Y" + x_y;

                                    //后定位孔
                                    copydata.Rows[start + 3][0] = "G35X" + xmax + "Y" + x_y;
                                    x3.Text = "G35X" + xmax + "Y" + x_y;

                                    //防呆孔与定位孔距离
                                    if (!flage)
                                    {
                                        double distance = Math.Abs(Convert.ToDouble(strArray[0]) - Convert.ToDouble(strArray[1])) * 0.001;
                                        Properties.Settings.Default.foolholedistance = distance;
                                        Properties.Settings.Default.Save();
                                    }
                                    else
                                    {
                                        double distance = Math.Abs(Convert.ToDouble(strArray[0]) - Convert.ToDouble(strArray[1]));
                                        Properties.Settings.Default.foolholedistance = distance;
                                        Properties.Settings.Default.Save();
                                    }
                                }
                                else
                                {
                                    //防呆孔
                                    string str = "";
                                    for (int i = start; i < start + 6; i++)
                                    {
                                        string[] strArray_XY = copydata.Rows[i + 1][0].ToString().Split(new string[] { "X", "Y" }, StringSplitOptions.RemoveEmptyEntries);
                                        if (copydata.Rows[i + 1][0].ToString().Split(new string[] { "X", "Y" }, StringSplitOptions.RemoveEmptyEntries)[0] == xmax)
                                        {
                                            str += strArray_XY[1] + ",";
                                        }
                                    }

                                    string[] strArray = str.Split(new string[] { "," }, StringSplitOptions.RemoveEmptyEntries);
                                    string strArray0 = strArray[0];
                                    string strArray1 = strArray[1];

                                    if (!flage)
                                    {
                                        (strArray[0], strArray[1]) = function.ZeroFill(strArray[0], strArray[1], flagenumber);
                                    }

                                    if (Convert.ToDouble(strArray[0]) >= Convert.ToDouble(strArray[1]))
                                    {
                                        if (Properties.Settings.Default.foolholeposition == 2)
                                        {
                                            copydata.Rows[start][0] = "G35X" + xmax + "Y" + strArray1;
                                            x1.Text = "G35X" + xmax + "Y" + strArray1;
                                        }

                                        if (Properties.Settings.Default.foolholeposition == 4)
                                        {
                                            copydata.Rows[start][0] = "G35X" + xmax + "Y" + strArray0;
                                            x1.Text = "G35X" + xmax + "Y" + strArray0;
                                        }
                                    }
                                    else
                                    {
                                        if (Properties.Settings.Default.foolholeposition == 2)
                                        {
                                            copydata.Rows[start][0] = "G35X" + xmax + "Y" + strArray0;
                                            x1.Text = "G35X" + xmax + "Y" + strArray0;
                                        }

                                        if (Properties.Settings.Default.foolholeposition == 4)
                                        {
                                            copydata.Rows[start][0] = "G35X" + xmax + "Y" + strArray1;
                                            x1.Text = "G35X" + xmax + "Y" + strArray1;
                                        }
                                    }

                                    //拍照指令
                                    copydata.Rows[start + 1][0] = "G37";

                                    //前定位孔
                                    copydata.Rows[start + 3][0] = "G35X" + xmin + "Y" + x_y;
                                    x2.Text = "G35X" + xmin + "Y" + x_y;

                                    //后定位孔
                                    copydata.Rows[start + 2][0] = "G35X" + xmax + "Y" + x_y;
                                    x3.Text = "G35X" + xmax + "Y" + x_y;

                                    //防呆孔与定位孔距离
                                    if (!flage)
                                    {
                                        double distance = Math.Abs(Convert.ToDouble(strArray[0]) - Convert.ToDouble(strArray[1])) * 0.001;
                                        Properties.Settings.Default.foolholedistance = distance;
                                        Properties.Settings.Default.Save();
                                    }
                                    else
                                    {
                                        double distance = Math.Abs(Convert.ToDouble(strArray[0]) - Convert.ToDouble(strArray[1]));
                                        Properties.Settings.Default.foolholedistance = distance;
                                        Properties.Settings.Default.Save();
                                    }
                                }
                            }

                            //用于判断防呆孔是否填错
                            if (x1.Text == x2.Text || x1.Text == x3.Text)
                            {
                                function.LogMessage(log, "请检查参数设置中工艺参数防呆孔位置是否设置正确？", true);
                                x1.Text = "";
                                x2.Text = "";
                                x3.Text = "";
                                x4.Text = "";
                                return;
                            }
                        }
                        catch (Exception)
                        {
                            //用于判断防呆孔是否填错
                            function.LogMessage(log, "请检查参数设置中工艺参数防呆孔位置是否设置正确？", true);
                            x1.Text = "";
                            x2.Text = "";
                            x3.Text = "";
                            x4.Text = "";
                            return;
                        }

                        if (start + 4 > copydata.Rows.Count - 1)
                        {
                            DataRow dr = copydata.NewRow();
                            copydata.Rows.Add(dr);
                        }
                        copydata.Rows[start + 4][0] = pindata.Rows[start][0];//T01的位置

                        if (Properties.Settings.Default.CentralPin)
                        {
                            //TWOPIN pin点中心对称
                            //板宽一半
                            double platewidth = Convert.ToDouble(textBox_platewidth.Text) / 2;
                            //板长度
                            double platelength = Convert.ToDouble(textBox_platelength.Text);
                            //板边距 = 标准5 - 工艺参数
                            double platedistance = 5 - Properties.Settings.Default.SpaceingPlate;

                            //套PIN前PIN孔和左PIN孔
                            double pin1x;
                            double pin1y;
                            double pin2x;
                            double pin2y;
                            if (flage)
                            {
                                pin1x = (283 - platedistance) - platewidth;
                                pin1y = (5 - platedistance) - (platelength - (Convert.ToDouble(ymax) - Convert.ToDouble(ymin))) / 2;

                                //左侧PIN孔
                                pin2x = (5 - platedistance) - platewidth;
                                pin2y = (475 - platedistance) - (platelength - (Convert.ToDouble(ymax) - Convert.ToDouble(ymin))) / 2;
                            }
                            else
                            {
                                pin1x = (283 - platedistance) - platewidth;
                                pin1y = (5 - platedistance) - (platelength - (Math.Pow(10, -3) * Convert.ToDouble(ymax1) - Math.Pow(10, -3) * Convert.ToDouble(ymin1))) / 2;

                                //左侧PIN孔
                                pin2x = (5 - platedistance) - platewidth;
                                pin2y = (475 - platedistance) - (platelength - (Math.Pow(10, -3) * Convert.ToDouble(ymax1) - Math.Pow(10, -3) * Convert.ToDouble(ymin1))) / 2;
                            }

                            if (flage)
                            {
                                if (start + 5 > copydata.Rows.Count - 1)
                                {
                                    DataRow dr = copydata.NewRow();
                                    copydata.Rows.Add(dr);
                                }
                                copydata.Rows[start + 5][0] = "X" + pin1x.ToString("0.000") + "Y" + pin1y.ToString("0.000");

                                if (start + 6 > copydata.Rows.Count - 1)
                                {
                                    DataRow dr = copydata.NewRow();
                                    copydata.Rows.Add(dr);
                                }
                                copydata.Rows[start + 6][0] = "X" + pin2x.ToString("0.000") + "Y" + pin2y.ToString("0.000");

                                if (start + 7 > copydata.Rows.Count - 1)
                                {
                                    DataRow dr = copydata.NewRow();
                                    copydata.Rows.Add(dr);
                                }
                                copydata.Rows[start + 7][0] = "M30";

                                if (start + 8 <= copydata.Rows.Count - 1)
                                {
                                    int count = copydata.Rows.Count - 1;
                                    for (int i = start + 8; i <= count; i++)
                                    {
                                        copydata.Rows.RemoveAt(start + 8);
                                    }
                                }
                            }
                            else
                            {
                                string[] temp = { (pin1x * 1000).ToString("0"), (pin1y * 1000).ToString("0"), (pin2x * 1000).ToString("0"), (pin2y * 1000).ToString("0") };

                                for (int i = 0; i < temp.Length; i++)
                                {
                                    if (temp[i].Contains("-"))
                                    {
                                        temp[i] = temp[i].Replace("-", "");
                                        temp[i] = "-" + temp[i].PadLeft(6, '0');
                                    }
                                    else
                                    {
                                        temp[i] = temp[i].PadLeft(6, '0');
                                    }
                                }

                                if (start + 5 > copydata.Rows.Count - 1)
                                {
                                    DataRow dr = copydata.NewRow();
                                    copydata.Rows.Add(dr);
                                }

                                copydata.Rows[start + 5][0] = "X" + temp[0] + "Y" + temp[1];

                                if (start + 6 > copydata.Rows.Count - 1)
                                {
                                    DataRow dr = copydata.NewRow();
                                    copydata.Rows.Add(dr);
                                }
                                copydata.Rows[start + 6][0] = "X" + temp[2] + "Y" + temp[3];

                                if (start + 7 > copydata.Rows.Count - 1)
                                {
                                    DataRow dr = copydata.NewRow();
                                    copydata.Rows.Add(dr);
                                }
                                copydata.Rows[start + 7][0] = "M30";

                                if (start + 8 <= copydata.Rows.Count - 1)
                                {
                                    int count = copydata.Rows.Count - 1;
                                    for (int i = start + 8; i <= count; i++)
                                    {
                                        copydata.Rows.RemoveAt(start + 8);
                                    }
                                }
                            }
                        }
                        else
                        {
                            //理论尺寸-实际尺寸
                            double xdistance = (Convert.ToDouble(platewidth1.Text) - Convert.ToDouble(textBox_platewidth.Text)) / 2;
                            double ydistance = (Convert.ToDouble(platelength1.Text) - Convert.ToDouble(textBox_platelength.Text)) / 2;

                            //板边距 = 标准5 - 工艺参数
                            double platedistance = 5 - Properties.Settings.Default.SpaceingPlate;

                            //前侧PIN孔
                            double pin1x = (283 - platedistance) + xdistance;
                            double pin1y = (5 - platedistance) + ydistance;
                            //左侧PIN孔
                            double pin2x = pin1x - (278 - platedistance);
                            double pin2y = pin1y + (470 - platedistance);

                            if (flage)
                            {
                                if (start + 5 > copydata.Rows.Count - 1)
                                {
                                    DataRow dr = copydata.NewRow();
                                    copydata.Rows.Add(dr);
                                }
                                copydata.Rows[start + 5][0] = "X" + pin1x.ToString("0.000") + "Y" + pin1y.ToString("0.000");

                                if (start + 6 > copydata.Rows.Count - 1)
                                {
                                    DataRow dr = copydata.NewRow();
                                    copydata.Rows.Add(dr);
                                }
                                copydata.Rows[start + 6][0] = "X" + pin2x.ToString("0.000") + "Y" + pin2y.ToString("0.000");

                                if (start + 7 > copydata.Rows.Count - 1)
                                {
                                    DataRow dr = copydata.NewRow();
                                    copydata.Rows.Add(dr);
                                }
                                copydata.Rows[start + 7][0] = "M30";

                                if (start + 8 <= copydata.Rows.Count - 1)
                                {
                                    int count = copydata.Rows.Count - 1;
                                    for (int i = start + 8; i <= count; i++)
                                    {
                                        copydata.Rows.RemoveAt(start + 8);
                                    }
                                }
                            }
                            else
                            {
                                string[] temp = { (pin1x * 1000).ToString("0"), (pin1y * 1000).ToString("0"), (pin2x * 1000).ToString("0"), (pin2y * 1000).ToString("0") };

                                for (int i = 0; i < temp.Length; i++)
                                {
                                    if (temp[i].Contains("-"))
                                    {
                                        temp[i] = temp[i].Replace("-", "");
                                        temp[i] = "-" + temp[i].PadLeft(6, '0');
                                    }
                                    else
                                    {
                                        temp[i] = temp[i].PadLeft(6, '0');
                                    }
                                }

                                if (start + 5 > copydata.Rows.Count - 1)
                                {
                                    DataRow dr = copydata.NewRow();
                                    copydata.Rows.Add(dr);
                                }

                                copydata.Rows[start + 5][0] = "X" + temp[0] + "Y" + temp[1];

                                if (start + 6 > copydata.Rows.Count - 1)
                                {
                                    DataRow dr = copydata.NewRow();
                                    copydata.Rows.Add(dr);
                                }
                                copydata.Rows[start + 6][0] = "X" + temp[2] + "Y" + temp[3];

                                if (start + 7 > copydata.Rows.Count - 1)
                                {
                                    DataRow dr = copydata.NewRow();
                                    copydata.Rows.Add(dr);
                                }
                                copydata.Rows[start + 7][0] = "M30";

                                if (start + 8 <= copydata.Rows.Count - 1)
                                {
                                    int count = copydata.Rows.Count - 1;
                                    for (int i = start + 8; i <= count; i++)
                                    {
                                        copydata.Rows.RemoveAt(start + 8);
                                    }
                                }
                            }
                        }

                        //G93位置
                        DataRow[] drlg93 = pindata.Select("数据 like 'G93%'");//G93
                        int g93 = 0;
                        if (drlg93.Length == 0)
                        {
                            g93 = start;
                            DataRow dr = copydata.NewRow();
                            copydata.Rows.InsertAt(dr, g93);
                        }
                        else
                        {
                            g93 = pindata.Rows.IndexOf(drlg93[0]);
                        }

                        //前定位孔的坐标值进行计算G93
                        string[] G93XY = new string[2];
                        if (Properties.Settings.Default.FirstPins)
                        {
                            G93XY[0] = y_x;
                            G93XY[1] = ymin;
                        }
                        else
                        {
                            G93XY[0] = xmin;
                            G93XY[1] = x_y;
                        }

                        if (!flage)
                        {
                            (G93XY[0], G93XY[1]) = function.ZeroFill(G93XY[0], G93XY[1], flagenumber);

                            if (Properties.Settings.Default.FirstPins)
                            {
                                double G93X = Properties.Settings.Default.PlatePlaceLocationX1 * 1000 - Convert.ToDouble(G93XY[0]);
                                double G93Y = Properties.Settings.Default.PlatePlaceLocationY1 * 1000 - Convert.ToDouble(G93XY[1]);
                                if (G93X > 320000 || G93X < -35000 || G93Y > 35000 || G93Y < -35000)
                                {
                                    function.LogMessage(log, "G93补偿后超限！", true);
                                    return;
                                }

                                string G93XSTR = G93X.ToString();
                                if (G93XSTR.Contains("-"))
                                {
                                    G93XSTR = G93XSTR.Replace("-", "");
                                    G93XSTR = "-" + G93XSTR.PadLeft(6, '0');
                                }
                                else
                                {
                                    G93XSTR = G93XSTR.PadLeft(6, '0');
                                }

                                string G93YSTR = G93Y.ToString();
                                if (G93YSTR.Contains("-"))
                                {
                                    G93YSTR = G93YSTR.Replace("-", "");
                                    G93YSTR = "-" + G93YSTR.PadLeft(6, '0');
                                }
                                else
                                {
                                    G93YSTR = G93YSTR.PadLeft(6, '0');
                                }

                                copydata.Rows[g93][0] = "G93X" + G93XSTR + "Y" + G93YSTR;
                                x4.Text = "G93X" + G93XSTR + "Y" + G93YSTR;
                            }
                            else
                            {
                                double G93X = Properties.Settings.Default.PlatePlaceLocationX2 * 1000 - Convert.ToDouble(G93XY[0]);
                                double G93Y = Properties.Settings.Default.PlatePlaceLocationY2 * 1000 - Convert.ToDouble(G93XY[1]);
                                if (G93X > 30000 || G93X < -30000 || G93Y > 35000 || G93Y < -35000)
                                {
                                    function.LogMessage(log, "G93补偿后超限！", true);
                                    return;
                                }

                                string G93XSTR = G93X.ToString();
                                if (G93XSTR.Contains("-"))
                                {
                                    G93XSTR = G93XSTR.Replace("-", "");
                                    G93XSTR = "-" + G93XSTR.PadLeft(6, '0');
                                }
                                else
                                {
                                    G93XSTR = G93XSTR.PadLeft(6, '0');
                                }

                                string G93YSTR = G93Y.ToString();
                                if (G93YSTR.Contains("-"))
                                {
                                    G93YSTR = G93YSTR.Replace("-", "");
                                    G93YSTR = "-" + G93YSTR.PadLeft(6, '0');
                                }
                                else
                                {
                                    G93YSTR = G93YSTR.PadLeft(6, '0');
                                }

                                copydata.Rows[g93][0] = "G93X" + G93XSTR + "Y" + G93YSTR;
                                x4.Text = "G93X" + G93XSTR + "Y" + G93YSTR;
                            }
                        }
                        else
                        {
                            if (Properties.Settings.Default.FirstPins)
                            {
                                double G93X = Properties.Settings.Default.PlatePlaceLocationX1 - Convert.ToDouble(G93XY[0]);
                                double G93Y = Properties.Settings.Default.PlatePlaceLocationY1 - Convert.ToDouble(G93XY[1]);
                                if (G93X > 320 || G93X < -35 || G93Y > 35 || G93Y < -35)
                                {
                                    function.LogMessage(log, "G93补偿后超限！", true);
                                    return;
                                }

                                copydata.Rows[g93][0] = "G93X" + G93X.ToString("0.000") + "Y" + G93Y.ToString("0.000");
                                x4.Text = "G93X" + G93X.ToString("0.000") + "Y" + G93Y.ToString("0.000");
                            }
                            else
                            {
                                double G93X = Properties.Settings.Default.PlatePlaceLocationX2 - Convert.ToDouble(G93XY[0]);
                                double G93Y = Properties.Settings.Default.PlatePlaceLocationY2 - Convert.ToDouble(G93XY[1]);
                                if (G93X > 30 || G93X < -30 || G93Y > 35 || G93Y < -35)
                                {
                                    function.LogMessage(log, "G93补偿后超限！", true);
                                    return;
                                }

                                copydata.Rows[g93][0] = "G93X" + G93X.ToString("0.000") + "Y" + G93Y.ToString("0.000");
                                x4.Text = "G93X" + G93X.ToString("0.000") + "Y" + G93Y.ToString("0.000");
                            }
                        }

                        dataGridView2.DataSource = copydata;

                        groupBox5.Text = "修改后PIN文件";

                        dataGridView2.Columns[0].SortMode = DataGridViewColumnSortMode.NotSortable;

                        try
                        {
                            string name = Path.GetDirectoryName(textBox_pinfile.Text) + "\\" + Path.GetFileNameWithoutExtension(textBox_pinfile.Text) + "_new" + Path.GetExtension(textBox_pinfile.Text);

                            if (File.Exists(name))
                            {
                                File.Delete(name);
                            }

                            StringBuilder sTxtContent = new StringBuilder();

                            //数据
                            foreach (DataRow row in copydata.Rows)
                            {
                                for (int i = 0; i < copydata.Columns.Count; i++)
                                {
                                    sTxtContent.Append(row[i].ToString().Trim());
                                    sTxtContent.Append(i == copydata.Columns.Count - 1 ? "\r\n" : "\t");
                                }
                            }

                            if (Properties.Settings.Default.CNCVersion == 0)
                            {
                                File.WriteAllText(name, sTxtContent.ToString(), Encoding.Unicode);
                            }
                            else
                            {
                                File.WriteAllText(name, sTxtContent.ToString(), Encoding.Default);
                            }

                            sTxtContent.Clear();

                            AutoUpDownPlateForm.compositeManipulatorForm.DRL_Import(name);

                            pin_select.Enabled = false;
                            button2.Enabled = false;
                            pin_load.Enabled = false;
                            drl_delete.Enabled = false;
                            button1.Enabled = false;
                        }
                        catch (Exception)
                        {
                            function.LogMessage(log, "改后PIN文件生成失败---数据异常！", true);
                        }
                    }
                    catch (Exception)
                    {
                        function.LogMessage(log, "原始钻带数据格式错误，请检查钻带！", true);
                    }
                }
                catch (Exception)
                {
                    function.LogMessage(log, "板宽度或板长度输入数据格式错误，请重新输入！", true);
                }
                finally
                {
                    if(!Properties.Settings.Default.EnableScan)
                    {
                        pin_select.Enabled = true;
                    }
                    button2.Enabled = true;
                    pin_load.Enabled = true;
                    drl_delete.Enabled = true;
                    button1.Enabled = true;
                }
            }
        }

        private void Button1_Click(object sender, EventArgs e)
        {
            if (x1.Text == "" || x1.Text == null || x2.Text == "" || x2.Text == null || x3.Text == "" || x3.Text == null
                || x4.Text == "" || x4.Text == null)
            {
                function.LogMessage(log, "请先生成改后PIN文件！", true);
                return;
            }

            if (textBox_productionfile.Text == "" || textBox_productionfile.Text == null)
            {
                function.LogMessage(log, "请导入生产文件！", true);
                return;
            }

            if (productiondata.Rows.Count < 2)
            {
                function.LogMessage(log, "未读取到数据，请重新选择生产文件！", true);
                return;
            }

            //查找T01
            DataRow[] line = productiondata.Select("数据 = 'T01' or  数据 = 'T1'");//T1
            if (line.Length == 0)
            {
                function.LogMessage(log, "文件中不包含T01！", true);
                return;
            }
            int start = productiondata.Rows.IndexOf(line[0]);

            //是否存在G93
            DataRow[] drlg93 = pindata.Select("数据 like 'G93%'");//G93
            if (drlg93.Length == 0)
            {
                DataRow inserDataRow = copyproductiondata.NewRow();
                inserDataRow[0] = x4.Text;
                copyproductiondata.Rows.InsertAt(inserDataRow, start);

                inserDataRow = copyproductiondata.NewRow();
                inserDataRow[0] = x1.Text;
                copyproductiondata.Rows.InsertAt(inserDataRow, start + 1);

                inserDataRow = copyproductiondata.NewRow();
                inserDataRow[0] = "G37";
                copyproductiondata.Rows.InsertAt(inserDataRow, start + 2);

                inserDataRow = copyproductiondata.NewRow();
                inserDataRow[0] = x2.Text;
                copyproductiondata.Rows.InsertAt(inserDataRow, start + 3);

                inserDataRow = copyproductiondata.NewRow();
                inserDataRow[0] = x3.Text;
                copyproductiondata.Rows.InsertAt(inserDataRow, start + 4);
            }
            else
            {
                copyproductiondata.Rows[start - 1][0] = x4.Text;

                DataRow inserDataRow = copyproductiondata.NewRow();
                inserDataRow[0] = x1.Text;
                copyproductiondata.Rows.InsertAt(inserDataRow, start);

                inserDataRow = copyproductiondata.NewRow();
                inserDataRow[0] = "G37";
                copyproductiondata.Rows.InsertAt(inserDataRow, start + 1);

                inserDataRow = copyproductiondata.NewRow();
                inserDataRow[0] = x2.Text;
                copyproductiondata.Rows.InsertAt(inserDataRow, start + 2);

                inserDataRow = copyproductiondata.NewRow();
                inserDataRow[0] = x3.Text;
                copyproductiondata.Rows.InsertAt(inserDataRow, start + 3);
            }

            dataGridView2.DataSource = copyproductiondata;
            groupBox5.Text = "修改后生产文件";
            dataGridView2.Columns[0].SortMode = DataGridViewColumnSortMode.NotSortable;

            try
            {
                pin_load.Enabled = false;
                drl_delete.Enabled = false;
                pin_select.Enabled = false;
                button1.Enabled = false;
                button2.Enabled = false;

                string name = Path.GetDirectoryName(textBox_productionfile.Text) + "\\" + Path.GetFileNameWithoutExtension(textBox_productionfile.Text) + "_new" + Path.GetExtension(textBox_productionfile.Text);

                if (File.Exists(name))
                {
                    File.Delete(name);
                }

                StringBuilder sTxtContent = new StringBuilder();

                //数据
                foreach (DataRow row in copyproductiondata.Rows)
                {
                    for (int i = 0; i < copyproductiondata.Columns.Count; i++)
                    {
                        sTxtContent.Append(row[i].ToString().Trim());
                        sTxtContent.Append(i == copyproductiondata.Columns.Count - 1 ? "\r\n" : "\t");
                    }
                }

                if (Properties.Settings.Default.CNCVersion == 0)
                {
                    File.WriteAllText(name, sTxtContent.ToString(), Encoding.Unicode);
                }
                else
                {
                    File.WriteAllText(name, sTxtContent.ToString(), Encoding.Default);
                }

                sTxtContent.Clear();

                productiondata.Clear();

                AutoUpDownPlateForm.compositeManipulatorForm.DRL_Import(name);
            }
            catch (Exception)
            {
                function.LogMessage(log, "改后生产文件生成失败---数据异常！", true);
            }
            finally
            {
                if (!Properties.Settings.Default.EnableScan)
                {
                    pin_select.Enabled = true;
                }
                button2.Enabled = true;
                pin_load.Enabled = true;
                drl_delete.Enabled = true;
                button1.Enabled = true;
            }
        }

        private void Button2_Click(object sender, EventArgs e)
        {
            pin_load.Enabled = false;
            drl_delete.Enabled = false;
            pin_select.Enabled = false;
            button1.Enabled = false;
            button2.Enabled = false;

            //打开选择文件对话框
            OpenFileDialog file = new OpenFileDialog();
            //筛选文件类型
            file.Filter = "钻带文件(*.drl,*.txt)|*.drl;*.txt";
            file.ShowDialog();
            //获得选择的文件路径
            textBox_productionfile.Text = file.FileName;

            if (!File.Exists(textBox_productionfile.Text))
            {
                if (!Properties.Settings.Default.EnableScan)
                {
                    pin_select.Enabled = true;
                }
                button2.Enabled = true;
                pin_load.Enabled = true;
                drl_delete.Enabled = true;
                button1.Enabled = true;
                function.LogMessage(log, "生产文件不存在！", true);
                return;
            }

            if (Path.GetFileNameWithoutExtension(textBox_productionfile.Text) != Path.GetFileNameWithoutExtension(textBox_pinfile.Text))
            {
                if (!Properties.Settings.Default.EnableScan)
                {
                    pin_select.Enabled = true;
                }
                button2.Enabled = true;
                pin_load.Enabled = true;
                drl_delete.Enabled = true;
                button1.Enabled = true;
                function.LogMessage(log, "生产文件和PIN文件不一致,重新导入生产文件！", true);
                textBox_productionfile.Text = "";
                return;
            }

            productiondata = function.ReadFile(textBox_productionfile.Text);

            copyproductiondata = new DataTable();
            copyproductiondata = productiondata.Copy();

            pin_load.Enabled = true;
            drl_delete.Enabled = true;
            pin_select.Enabled = true;
            button1.Enabled = true;
            button2.Enabled = true;
        }

        #region 扫码功能新增的 
        public void EnableScan(object sender, HansCncEventArgs args)
        {
            var isOpenstr = args.UserInfo as string;
            bool isOpen = Convert.ToBoolean(isOpenstr);
            if (isOpen)
            {
                pin_select.Enabled = false;
                platewidth1.Enabled = false;
                platelength1.Enabled = false;
                PCBthickness.Enabled = false;
            }
            else
            {
                pin_select.Enabled = true;
                //platewidth1.Enabled = true;
                //platelength1.Enabled = true;
                //PCBthickness.Enabled = true;
            }
        }

        public void ScanComplete(object sender, HansCncEventArgs args)//
        {
            try
            {
                string barcode = args.UserInfo as string;
                if (string.IsNullOrEmpty(barcode)) return;
                //var barcodestr = barcode.Split('#');
                function.LogMessage(log, $"扫码结果：{barcode}！", false);
                string[] barcodestr = barcode.Split(new string[] { "#" }, StringSplitOptions.RemoveEmptyEntries);
                if (barcodestr.Length < 4)
                {
                    Console.WriteLine($"扫码信息解析出来不对");
                    function.LogMessage(log, $"扫码信息解析出来不对！", false);
                    yESNO.textBox1.Text = $"扫码信息解析出来不对！";
                    platewidth1.Text = "0";
                    platelength1.Text = "0";
                    PCBthickness.Text = "0";
                    //textBox_platewidth.Text = "0";
                    //textBox_platelength.Text = "0";
                    textBox_pinfile.Text = "";
                    dataGridView1.DataSource = null;
                    yESNO.ShowDialog();
                    return;
                }
                var errorstr = "";
                var width = 0.0;
                var length = 0.0;
                var thickness = 0.0;

                if (!SafeParseToDouble(barcodestr[2], out width, out errorstr))
                {
                    Console.WriteLine($"宽度解析出来不对");
                    function.LogMessage(log, "宽度解析出来不对！", false);
                    yESNO.textBox1.Text = $"宽度解析出来不对";
                    platewidth1.Text = "0";
                    platelength1.Text = "0";
                    PCBthickness.Text = "0";
                    //textBox_platewidth.Text = "0";
                    //textBox_platelength.Text = "0";
                    textBox_pinfile.Text = "";
                    dataGridView1.DataSource = null;
                    yESNO.ShowDialog();
                    return;
                }
                if (!SafeParseToDouble(barcodestr[1], out length, out errorstr))
                {
                    Console.WriteLine($"长度解析出来不对");
                    function.LogMessage(log, "长度解析出来不对！", false);
                    yESNO.textBox1.Text = $"长度解析出来不对";
                    platewidth1.Text = "0";
                    platelength1.Text = "0";
                    PCBthickness.Text = "0";
                    //textBox_platewidth.Text = "0";
                    //textBox_platelength.Text = "0";
                    textBox_pinfile.Text = "";
                    dataGridView1.DataSource = null;
                    yESNO.ShowDialog();
                    return;
                }
                if (!SafeParseToDouble(barcodestr[3], out thickness, out errorstr))
                {
                    Console.WriteLine($"厚度解析出来不对");
                    function.LogMessage(log, "厚度解析出来不对！", false);
                    yESNO.textBox1.Text = $"厚度解析出来不对！";
                    platewidth1.Text = "0";
                    platelength1.Text = "0";
                    PCBthickness.Text = "0";
                    //textBox_platewidth.Text = "0";
                    //textBox_platelength.Text = "0";
                    textBox_pinfile.Text = "";
                    dataGridView1.DataSource = null;
                    yESNO.ShowDialog();
                    return;
                }

                string fullFilePath = SearchFirstFileAsync(
                      drivePath: @"E:\",
                      targetFileName: barcodestr[0],
                      targetExtensions: new[] { ".txt", ".drl" },
                      timeoutMs: 15000);


                if (string.IsNullOrEmpty(fullFilePath))
                {
                    Console.WriteLine($"文件不存在：{barcodestr[0]}");
                    function.LogMessage(log, $"料号文件：{barcodestr[0]}不存在！", false);
                    yESNO.textBox1.Text = $"料号文件：{barcodestr[0]}不存在！";
                    platewidth1.Text = "0";
                    platelength1.Text = "0";
                    PCBthickness.Text = "0";
                    //textBox_platewidth.Text = "0";
                    //textBox_platelength.Text = "0";
                    textBox_pinfile.Text = ""; 
                    dataGridView1.DataSource = null;
                    yESNO.ShowDialog();
                    return;
                }

                Console.WriteLine($"扫码成功，料号文件存在：{fullFilePath}");
                function.LogMessage(log, $"扫码成功，料号文件存在：{fullFilePath}", false);
                pindata = function.ReadFile(fullFilePath);
                copydata = new DataTable();
                copydata = pindata.Copy();
                dataGridView1.DataSource = pindata;
                dataGridView1.Columns[0].SortMode = DataGridViewColumnSortMode.NotSortable;

                textBox_pinfile.Text = fullFilePath;
                Properties.Settings.Default.path= fullFilePath;

                platewidth1.Text = barcodestr[2];
                platelength1.Text = barcodestr[1];
                PCBthickness.Text = barcodestr[3];

                textBox_platewidth.Enabled = true;
                textBox_platelength.Enabled = true;

                //textBox_platewidth.Text = "0";
                //textBox_platelength.Text = "0";

                Properties.Settings.Default.PCBthickness = thickness;
                Properties.Settings.Default.platewidth1 = width;
                Properties.Settings.Default.platelength1 = length;
                Properties.Settings.Default.textBox_platewidth = 0;
                Properties.Settings.Default.textBox_platelength = 0;
                Properties.Settings.Default.Save();
                EventManager.DispatchEvent("DoReloadInfo", null, new HansCncEventArgs("DoReloadInfo", null));
            }
            catch (Exception ex)
            {
            }
        }

        /// <summary>
        /// 将字符串 安全解析为double浮点型
        /// </summary>
        /// <param name="numStr">待解析的字符串（如barcodestr截取的"12.55"）</param>
        /// <param name="result">解析后的double值（失败时为0.0）</param>
        /// <param name="errorMsg">解析失败时的错误信息</param>
        /// <returns>解析成功返回true，失败返回false</returns>
        private bool SafeParseToDouble(string numStr, out double result, out string errorMsg)
        {
            result = 0.0;
            errorMsg = string.Empty;
            if (string.IsNullOrWhiteSpace(numStr))
            {
                errorMsg = "待解析字符串为空或仅包含空白字符";
                return false;
            }

            if (double.TryParse(numStr, out result))
            {
                if (result < 0)
                {
                    errorMsg = $"解析成功，但数值为负数：{result}（不允许负数）";
                    result = 0.0;
                    return false;
                }
                return true;
            }
            else
            {
                errorMsg = $"字符串 \"{numStr}\" 不是有效的浮点数字格式";
                return false;
            }
        }


        // 全局标志位：是否已找到第一个文件
        private static bool _foundFirstFile = false;
        /// <summary>
        /// 全盘搜索指定文件名+多种后缀，找到第一个即停止
        /// </summary>
        /// <param name="drivePath">指定盘（如 E:\）</param>
        /// <param name="targetFileName">目标文件名（不含后缀，如 fileneme）</param>
        /// <param name="targetExtensions">目标后缀列表（如 new[] { ".txt", ".log" }）</param>
        /// <param name="timeoutMs">超时时间（毫秒，默认15000）</param>
        /// <returns>找到返回完整路径，没找到返回 string.Empty</returns>
        public static  string SearchFirstFileAsync(
            string drivePath,
            string targetFileName = "fileneme",
            string[] targetExtensions = null,
            int timeoutMs = 100)

        {
            // 1. 初始化
            targetExtensions = targetExtensions ?? new[] { ".txt", ".log", ".csv", ".ini" };
            _foundFirstFile = false; // 每次调用前重置标志位
            string firstFilePath = string.Empty;

            // 2. 参数校验
            if (!Directory.Exists(drivePath) || string.IsNullOrWhiteSpace(targetFileName))
            {
                return string.Empty;
            }

            CancellationTokenSource cts = new CancellationTokenSource(timeoutMs);

            try
            {
                // 3. 异步搜索
                firstFilePath = SearchDirectoryRecursive(drivePath, targetFileName, targetExtensions, cts.Token);
            }
            catch (OperationCanceledException) { }
            catch (Exception) { }
            finally
            {
                cts.Dispose();
            }

            // 4. 返回结果
            return firstFilePath;
        }

        /// <summary>
        /// 递归搜索文件夹（找到第一个即返回完整路径）
        /// </summary>
        private static string SearchDirectoryRecursive(
            string dirPath,
            string targetFileName,
            string[] targetExtensions,
            CancellationToken token)
        {
            if (_foundFirstFile || token.IsCancellationRequested)
                return string.Empty;

            try
            {
                // 1. 在当前文件夹搜索
                foreach (var ext in targetExtensions)
                {
                    if (_foundFirstFile) break;

                    string searchPattern = $"{targetFileName}{ext}";
                    string[] files = Directory.GetFiles(dirPath, searchPattern, SearchOption.TopDirectoryOnly);

                    if (files.Length > 0)
                    {
                        _foundFirstFile = true;
                        return files[0]; // 返回第一个文件的完整路径
                    }
                }

                // 2. 递归遍历子文件夹
                if (!_foundFirstFile)
                {
                    string[] subDirs = Directory.GetDirectories(dirPath);
                    foreach (var subDir in subDirs)
                    {
                        if (_foundFirstFile || token.IsCancellationRequested)
                            break;

                        DirectoryInfo dirInfo = new DirectoryInfo(subDir);
                        if ((dirInfo.Attributes & FileAttributes.System) == FileAttributes.System ||
                            (dirInfo.Attributes & FileAttributes.Hidden) == FileAttributes.Hidden)
                        {
                            continue;
                        }

                        string foundPath = SearchDirectoryRecursive(subDir, targetFileName, targetExtensions, token);
                        if (!string.IsNullOrEmpty(foundPath))
                        {
                            return foundPath;
                        }
                    }
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (PathTooLongException) { }
            catch (DirectoryNotFoundException) { }

            return string.Empty;
        }

        #endregion
    }
}
