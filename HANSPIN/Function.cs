using log4net;
using Opc.Ua;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace HansAuto
{
    class Function
    {
        #region 延迟函数
        /// <summary>
        /// 延迟方法s
        /// </summary>
        public void WaitFunctions(int waitTime)
        {
            if (waitTime <= 0) return;
            DateTime nowTimer = DateTime.Now;
            int interval = 0;
            while (interval < waitTime)
            {
                TimeSpan spand = DateTime.Now - nowTimer;
                interval = spand.Seconds;
            }
        }

        /// <summary>
        /// 延迟方法ms
        /// </summary>
        public void WaitFunctions_ms(int waitTime)
        {
            if (waitTime <= 0) return;
            DateTime nowTimer = DateTime.Now;
            int interval = 0;
            while (interval < waitTime)
            {
                TimeSpan spand = DateTime.Now - nowTimer;
                interval = spand.Milliseconds;
            }
        }
        #endregion

        #region 类型未知节点读取
        /// <summary>
        /// 未知类型节点读取
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        public string ReadUnKnown(DataValue value)
        {
            string str = "未读取成功";
            if (value.WrappedValue.TypeInfo.BuiltInType == Opc.Ua.BuiltInType.Int32)
            {
                if (value.WrappedValue.TypeInfo.ValueRank == -1)
                {
                    int temp = (int)value.WrappedValue.Value;
                    str = Convert.ToString(temp);
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 1)
                {
                    int[] temp = (int[])value.WrappedValue.Value;
                    str = Convert.ToString(temp[0]); ;
                    for (int i = 1; i < temp.Length; i++)
                    {
                        str = str + ", " + Convert.ToString(temp[i]);
                    }
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 2)
                {
                    int[,] temp = (int[,])value.WrappedValue.Value;
                    int row = temp.GetLength(1);  //第一维的长度（即行数）
                    int col = temp.GetLength(0); //第二维的长度（即列数）
                    str = "";
                    for (int i = 0; i < row; i++)
                    {
                        for (int j = 0; j < col; j++)
                        {
                            str += Convert.ToString(temp[i, j]) + ", ";
                        }
                        str += "; ";
                    }
                }
            }
            else if (value.WrappedValue.TypeInfo.BuiltInType == Opc.Ua.BuiltInType.UInt32)
            {
                if (value.WrappedValue.TypeInfo.ValueRank == -1)
                {
                    uint temp = (uint)value.WrappedValue.Value;
                    str = Convert.ToString(temp);
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 1)
                {
                    uint[] temp = (uint[])value.WrappedValue.Value;
                    str = Convert.ToString(temp[0]);
                    for (int i = 1; i < temp.Length; i++)
                    {
                        str = str + ", " + Convert.ToString(temp[i]);
                    }
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 2)
                {
                    uint[,] temp = (uint[,])value.WrappedValue.Value;
                    int row = temp.GetLength(1);  //第一维的长度（即行数）
                    int col = temp.GetLength(0); //第二维的长度（即列数）
                    str = "";
                    for (int i = 0; i < row; i++)
                    {
                        for (int j = 0; j < col; j++)
                        {
                            str += Convert.ToString(temp[i, j]) + ", ";
                        }
                        str += "; ";
                    }
                }
            }
            else if (value.WrappedValue.TypeInfo.BuiltInType == Opc.Ua.BuiltInType.Float)
            {
                if (value.WrappedValue.TypeInfo.ValueRank == -1)
                {
                    float temp = (float)value.WrappedValue.Value;
                    str = Convert.ToString(temp);
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 1)
                {
                    float[] temp = (float[])value.WrappedValue.Value;
                    str = Convert.ToString(temp[0]);
                    for (int i = 1; i < temp.Length; i++)
                    {
                        str = str + ", " + Convert.ToString(temp[i]);
                    }
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 2)
                {
                    float[,] temp = (float[,])value.WrappedValue.Value;
                    int row = temp.GetLength(1);  //第一维的长度（即行数）
                    int col = temp.GetLength(0); //第二维的长度（即列数）
                    str = "";
                    for (int i = 0; i < row; i++)
                    {
                        for (int j = 0; j < col; j++)
                        {
                            str += Convert.ToString(temp[i, j]) + ", ";
                        }
                        str += "; ";
                    }
                }
            }
            else if (value.WrappedValue.TypeInfo.BuiltInType == Opc.Ua.BuiltInType.String)
            {
                if (value.WrappedValue.TypeInfo.ValueRank == -1)
                {
                    string temp = (string)value.WrappedValue.Value;
                    str = temp;
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 1)
                {
                    string[] temp = (string[])value.WrappedValue.Value;
                    str = temp[0];
                    for (int i = 1; i < temp.Length; i++)
                    {
                        str = str + ", " + temp[i];
                    }
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 2)
                {
                    string[,] temp = (string[,])value.WrappedValue.Value;
                    int row = temp.GetLength(1);  //第一维的长度（即行数）
                    int col = temp.GetLength(0); //第二维的长度（即列数）
                    str = "";
                    for (int i = 0; i < row; i++)
                    {
                        for (int j = 0; j < col; j++)
                        {
                            str += temp[i, j] + ", ";
                        }
                        str += "; ";
                    }
                }
            }
            else if (value.WrappedValue.TypeInfo.BuiltInType == Opc.Ua.BuiltInType.DateTime)
            {
                if (value.WrappedValue.TypeInfo.ValueRank == -1)
                {
                    DateTime temp = (DateTime)value.WrappedValue.Value;
                    str = Convert.ToString(temp);
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 1)
                {
                    DateTime[] temp = (DateTime[])value.WrappedValue.Value;
                    str = Convert.ToString(temp[0]);
                    for (int i = 1; i < temp.Length; i++)
                    {
                        str = str + ", " + Convert.ToString(temp[i]);
                    }
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 2)
                {
                    DateTime[,] temp = (DateTime[,])value.WrappedValue.Value;
                    int row = temp.GetLength(1);  //第一维的长度（即行数）
                    int col = temp.GetLength(0); //第二维的长度（即列数）
                    str = "";
                    for (int i = 0; i < row; i++)
                    {
                        for (int j = 0; j < col; j++)
                        {
                            str += Convert.ToString(temp[i, j]) + ", ";
                        }
                        str += "; ";
                    }
                }
            }
            else if (value.WrappedValue.TypeInfo.BuiltInType == Opc.Ua.BuiltInType.Double)
            {
                if (value.WrappedValue.TypeInfo.ValueRank == -1)
                {
                    double temp = (double)value.WrappedValue.Value;
                    str = Convert.ToString(temp);
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 1)
                {
                    double[] temp = (double[])value.WrappedValue.Value;
                    str = Convert.ToString(temp[0]);
                    for (int i = 1; i < temp.Length; i++)
                    {
                        str = str + ", " + Convert.ToString(temp[i]);
                    }
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 2)
                {
                    double[,] temp = (double[,])value.WrappedValue.Value;
                    int row = temp.GetLength(1);  //第一维的长度（即行数）
                    int col = temp.GetLength(0); //第二维的长度（即列数）
                    str = "";
                    for (int i = 0; i < row; i++)
                    {
                        for (int j = 0; j < col; j++)
                        {
                            str += Convert.ToString(temp[i, j]) + ", ";
                        }
                        str += "; ";
                    }
                }
            }
            else if (value.WrappedValue.TypeInfo.BuiltInType == Opc.Ua.BuiltInType.Int16)
            {
                if (value.WrappedValue.TypeInfo.ValueRank == -1)
                {
                    short temp = (short)value.WrappedValue.Value;
                    str = Convert.ToString(temp);
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 1)
                {
                    short[] temp = (short[])value.WrappedValue.Value;
                    str = Convert.ToString(temp[0]);
                    for (int i = 1; i < temp.Length; i++)
                    {
                        str = str + ", " + Convert.ToString(temp[i]);
                    }
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 2)
                {
                    short[,] temp = (short[,])value.WrappedValue.Value;
                    int row = temp.GetLength(1);  //第一维的长度（即行数）
                    int col = temp.GetLength(0); //第二维的长度（即列数）
                    str = "";
                    for (int i = 0; i < row; i++)
                    {
                        for (int j = 0; j < col; j++)
                        {
                            str += Convert.ToString(temp[i, j]) + ", ";
                        }
                        str += "; ";
                    }
                }
            }
            else if (value.WrappedValue.TypeInfo.BuiltInType == Opc.Ua.BuiltInType.UInt16)
            {
                if (value.WrappedValue.TypeInfo.ValueRank == -1)
                {
                    ushort temp = (ushort)value.WrappedValue.Value;
                    str = Convert.ToString(temp);
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 1)
                {
                    ushort[] temp = (ushort[])value.WrappedValue.Value;
                    str = Convert.ToString(temp[0]);
                    for (int i = 1; i < temp.Length; i++)
                    {
                        str = str + ", " + Convert.ToString(temp[i]);
                    }
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 2)
                {
                    ushort[,] temp = (ushort[,])value.WrappedValue.Value;
                    int row = temp.GetLength(1);  //第一维的长度（即行数）
                    int col = temp.GetLength(0); //第二维的长度（即列数）
                    str = "";
                    for (int i = 0; i < row; i++)
                    {
                        for (int j = 0; j < col; j++)
                        {
                            str += Convert.ToString(temp[i, j]) + ", ";
                        }
                        str += "; ";
                    }
                }
            }
            else if (value.WrappedValue.TypeInfo.BuiltInType == Opc.Ua.BuiltInType.Int64)
            {
                if (value.WrappedValue.TypeInfo.ValueRank == -1)
                {
                    long temp = (long)value.WrappedValue.Value;
                    str = Convert.ToString(temp);
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 1)
                {
                    long[] temp = (long[])value.WrappedValue.Value;
                    str = Convert.ToString(temp[0]);
                    for (int i = 1; i < temp.Length; i++)
                    {
                        str = str + ", " + Convert.ToString(temp[i]);
                    }
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 2)
                {
                    long[,] temp = (long[,])value.WrappedValue.Value;
                    int row = temp.GetLength(1);  //第一维的长度（即行数）
                    int col = temp.GetLength(0); //第二维的长度（即列数）
                    str = "";
                    for (int i = 0; i < row; i++)
                    {
                        for (int j = 0; j < col; j++)
                        {
                            str += Convert.ToString(temp[i, j]) + ", ";
                        }
                        str += "; ";
                    }
                }
            }
            else if (value.WrappedValue.TypeInfo.BuiltInType == Opc.Ua.BuiltInType.UInt64)
            {
                if (value.WrappedValue.TypeInfo.ValueRank == -1)
                {
                    ulong temp = (ulong)value.WrappedValue.Value;
                    str = Convert.ToString(temp);
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 1)
                {
                    ulong[] temp = (ulong[])value.WrappedValue.Value;
                    str = Convert.ToString(temp[0]);
                    for (int i = 1; i < temp.Length; i++)
                    {
                        str = str + ", " + Convert.ToString(temp[i]);
                    }
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 2)
                {
                    ulong[,] temp = (ulong[,])value.WrappedValue.Value;
                    int row = temp.GetLength(1);  //第一维的长度（即行数）
                    int col = temp.GetLength(0); //第二维的长度（即列数）
                    str = "";
                    for (int i = 0; i < row; i++)
                    {
                        for (int j = 0; j < col; j++)
                        {
                            str += Convert.ToString(temp[i, j]) + ", ";
                        }
                        str += "; ";
                    }
                }
            }
            else if (value.WrappedValue.TypeInfo.BuiltInType == Opc.Ua.BuiltInType.Boolean)
            {
                if (value.WrappedValue.TypeInfo.ValueRank == -1)
                {
                    bool temp = (bool)value.WrappedValue.Value;
                    str = Convert.ToString(temp);
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 1)
                {
                    bool[] temp = (bool[])value.WrappedValue.Value;
                    str = Convert.ToString(temp[0]);
                    for (int i = 1; i < temp.Length; i++)
                    {
                        str = str + ", " + Convert.ToString(temp[i]);
                    }
                }
                if (value.WrappedValue.TypeInfo.ValueRank == 2)
                {
                    bool[,] temp = (bool[,])value.WrappedValue.Value;
                    int row = temp.GetLength(1);  //第一维的长度（即行数）
                    int col = temp.GetLength(0); //第二维的长度（即列数）
                    str = "";
                    for (int i = 0; i < row; i++)
                    {
                        for (int j = 0; j < col; j++)
                        {
                            str += Convert.ToString(temp[i, j]) + ", ";
                        }
                        str += "; ";
                    }
                }
            }
            return str;
        }
        #endregion

        #region 文件读取函数
        /// <summary>
        /// 将文件的数据读取到DataTable中
        /// </summary>
        /// <param name="fileName">文件路径</param>
        /// <returns>返回读取数据的DataTable</returns>
        public DataTable ReadFile(string fileName)
        {
            DataTable R_Plate = new DataTable();
            System.IO.FileStream fs = new System.IO.FileStream(fileName, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite);
            System.IO.StreamReader sr = new System.IO.StreamReader(fs, Encoding.GetEncoding("gb2312"));
            string tempText = "";
            bool isFirst = true;
            while ((tempText = sr.ReadLine()) != null)
            {
                string[] arr = tempText.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);

                //表头设置
                if (isFirst)
                {
                    foreach (string str in arr)
                    {
                        R_Plate.Columns.Add("数据");
                    }

                    isFirst = false;
                }

                //从第一行开始添加到datatable数据行
                DataRow dr = R_Plate.NewRow();
                for (int i = 0; i < R_Plate.Columns.Count; i++)
                {
                    dr[i] = i < arr.Length ? arr[i] : "";
                }
                R_Plate.Rows.Add(dr);

            }
            sr.Close();
            fs.Close();
            return R_Plate;
        }
        #endregion

        /// <summary>
        /// 保存日志信息，并是否弹窗提示信息
        /// </summary>
        /// <param name="log">日志对象</param>
        /// <param name="message">日志信息</param>
        /// <param name="flage">是否弹窗提示</param>       
        public void LogMessage(ILog log, string message,bool flage)
        {
            if (flage)
            {
                log.Info(message);
                AutoUpDownPlateForm.compositeManipulatorForm.textBox1.Text = message;
                MessageBox.Show(message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else
            {
                log.Info(message);
                AutoUpDownPlateForm.compositeManipulatorForm.textBox1.Text = message;
            }
        }

        /// <summary>
        /// 补零
        /// </summary>
        /// <param name="x">x位置补零</param>
        /// <param name="y">y位置补零</param>
        /// <param name="flagenumber">补零方式：1前补零，2后补零</param>  
        public (string xposition, string yposition) ZeroFill(string x,string y, int flagenumber)
        {
            if (flagenumber == 1)//前补零
            {
                if (x.Contains("-"))
                {
                    x = x.Replace("-", "");
                    x = "-" + x.PadLeft(6, '0');
                }
                else
                {
                    x = x.PadLeft(6, '0');
                }

                if (y.Contains("-"))
                {
                    y = y.Replace("-", "");
                    y = "-" + y.PadLeft(6, '0');
                }
                else
                {
                    y = y.PadLeft(6, '0');
                }
            }
            else if (flagenumber == 2)//后补零
            {
                if (x.Contains("-"))
                {
                    x = x.Replace("-", "");
                    x = "-" + x.PadRight(6, '0');
                }
                else
                {
                    x = x.PadRight(6, '0');
                }

                if (y.Contains("-"))
                {
                    y = y.Replace("-", "");
                    y = "-" + y.PadRight(6, '0');
                }
                else
                {
                    y = y.PadRight(6, '0');
                }
            }
            return (x,y);
        }
    }
}
