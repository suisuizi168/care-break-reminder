#if HOST
using System.Windows.Forms;
using System;
using System.Linq;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private readonly ListView history = new ListView();

        private void BuildHistory()
        {
            var page = Page("设置/记录", 1);
            Row(page,37); FillRow(page);
            page.Controls.Add(BuildBehavior(),0,0);
            InitList(history,"时间",82,"事件",90,"设备",110);
            page.Controls.Add(history,0,1);
            history.DoubleClick+=delegate { if(history.SelectedItems.Count>0) Info(string.Join(Environment.NewLine,history.SelectedItems[0].SubItems.Cast<ListViewItem.ListViewSubItem>().Select(s=>s.Text))); };
        }

        private void LogDelivery(string kind,string target)
        {
            history.Items.Insert(0,new ListViewItem(new[]{DateTime.Now.ToString("HH:mm:ss"),kind,target}));
            if(history.Items.Count>400) history.Items.RemoveAt(400);
            if (kind != "收到" || !profile.Data.DoNotDisturb) status.Text=kind+" · "+target;
        }
    }
}
#endif
