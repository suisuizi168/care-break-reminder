using System.Drawing;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed class CloseActionDialog : Form
    {
        private readonly CheckBox remember = new CheckBox { Text="记住我的选择", AutoSize=true };
        internal bool RememberChoice { get { return remember.Checked; } }

        internal CloseActionDialog(bool hosting)
        {
            Text="关闭窗口";
            Font=new Font("Microsoft YaHei UI",9.5f);
            FormBorderStyle=FormBorderStyle.FixedDialog;
            StartPosition=FormStartPosition.CenterParent;
            MinimizeBox=MaximizeBox=ShowInTaskbar=false;
            BackColor=Color.White; ForeColor=Sage.Ink;
            AutoScaleMode=AutoScaleMode.Dpi;
            ClientSize=new Size(330,128);

            var layout=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=1, RowCount=3,
                Padding=new Padding(14,9,14,10), Margin=Padding.Empty };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var note=new Label { Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleLeft, Margin=Padding.Empty,
                Text=hosting ? "最小化后继续转发提醒。完全退出会解散当前组。" : "最小化到托盘后，小助手会继续运行。" };
            layout.Controls.Add(note,0,0);
            remember.Margin=new Padding(0,2,0,6);
            layout.Controls.Add(remember,0,1);
            var actions=new FlowLayoutPanel { Anchor=AnchorStyles.Right, AutoSize=true,
                AutoSizeMode=AutoSizeMode.GrowAndShrink, WrapContents=false, Margin=Padding.Empty };
            var hide=new SageButton { Text="最小化到托盘", AutoSize=true, Padding=new Padding(8,2,8,2),
                Margin=new Padding(0,0,8,0), DialogResult=DialogResult.Yes };
            var exit=new SageButton { Text="完全退出", AutoSize=true, Padding=new Padding(8,2,8,2),
                Margin=Padding.Empty, DialogResult=DialogResult.OK };
            Sage.StyleButton(hide,true);
            actions.Controls.AddRange(new Control[] { hide,exit });
            layout.Controls.Add(actions,0,2);
            Controls.Add(layout);
            AcceptButton=hide;
            ActiveControl=hide;
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData != Keys.Escape) return base.ProcessDialogKey(keyData);
            DialogResult=DialogResult.Cancel;
            return true;
        }
    }
}
