using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace HansAuto
{
    public partial class YESNOForm : Form
    {
        //一个窗体调用另一个窗体的方法和控件-----主页面Form类下定义静态变量，构造方法中引用这个主页面；次页面调用方法
        public static YESNOForm yesnoform;

        public YESNOForm()
        {
            InitializeComponent();

            yesnoform = this;
        }

        private void button1_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void YESNOForm_Load(object sender, EventArgs e)
        {
            textBox1.ForeColor = Color.Black;
        }

        #region 屏蔽空格和回车键
        /// <summary>
        /// 屏蔽空格和回车键
        /// </summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            //屏蔽回车键和空格键
            if ((keyData == Keys.Enter || keyData == Keys.Space) && (button1.Focused))
            {
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        #endregion
    }
}
