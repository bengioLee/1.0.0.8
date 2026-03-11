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

namespace HansAuto
{
    public partial class PasswordForm : Form
    {
        public static PasswordForm passwordform;        

        public PasswordForm()
        {
            InitializeComponent();
            passwordform = this;
            this.FormClosing += PasswordForm_FormClosing;
        }

        public string ReturnValue { get; set; }

        private void gopin1_Click(object sender, EventArgs e)
        {
            if (textBox1.Text == "snah_resal" || textBox1.Text == "adminhans")
            {                
                this.ReturnValue = "1";
                this.Close();
            }
            else
            {                
                MessageBox.Show("密码错误，重新输入！");
            }
        }

        private void PasswordForm_Load(object sender, EventArgs e)
        {
            textBox1.Text = "";
        }

        private void PasswordForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (this.ReturnValue == "1")
            {

            }
            else
	        {
                this.ReturnValue = "0";
            }            
        }

        private void textBox1_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;                
                gopin1_Click(sender, e);
            }
        }
    }
}
