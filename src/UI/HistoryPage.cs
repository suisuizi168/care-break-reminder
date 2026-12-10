using System.Windows.Forms;
using System;
using System.Linq;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private readonly ListView history = new ListView();

        private void BuildHistory(TableLayoutPanel p)
        {
            var records=Grid(1);records.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            Row(records,33);FillRow(records);
            records.Controls.Add(LabelOf("收发记录",12,true),0,0);
            p.Controls.Add(Card(records,new Padding(12,5,12,9),new Padding(0,5,0,0)),0,1);
            InitList(history,"时间",88,"事件",98,"设备 / 结果",166,"内容",360); records.Controls.Add(history,0,1);
            history.DoubleClick+=delegate { if(history.SelectedItems.Count>0) Info(string.Join(Environment.NewLine,history.SelectedItems[0].SubItems.Cast<ListViewItem.ListViewSubItem>().Select(s=>s.Text))); };
        }

        private void LogDelivery(string kind,string target,string body)
        {
            history.Items.Insert(0,new ListViewItem(new[]{DateTime.Now.ToString("HH:mm:ss"),kind,target,body}));
            if(history.Items.Count>400) history.Items.RemoveAt(400);
            if (kind != "收到" || !profile.Data.DoNotDisturb) status.Text=kind+" · "+target;
        }
    }
}
