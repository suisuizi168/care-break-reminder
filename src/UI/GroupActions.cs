using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private readonly Button sendButton = new SageButton(), shortcutButton = new SageButton();

        private readonly Label memberState = new Label { AutoSize = true, Anchor = AnchorStyles.Left };
        private readonly Label shortcutState = new Label { AutoSize = true, Anchor = AnchorStyles.Left };

        private Control BuildGroupActions()
        {
            const string group = DeviceGroups.BuiltIn;
            var menu = Grid(1);
            menu.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            Row(menu,32);Row(menu,32);FillRow(menu);
            menu.Controls.Add(LabelOf("组操作",12,true),0,0);

            memberState.ForeColor = accent;
            memberState.Margin = new Padding(3, 0, 14, 0);
            shortcutState.ForeColor = Color.DimGray;
            menu.Controls.Add(Bar(memberState, shortcutState), 0, 1);

            ActionButton("发送通知", delegate { SendGroup(group); }, true, sendButton);
            ActionButton("设置快捷键", delegate { ConfigureShortcut(group); UpdateGroupActions(); }, false, shortcutButton);
            sendButton.Margin = new Padding(3, 2, 7, 0);
            shortcutButton.Margin = new Padding(0, 2, 0, 0);
            var actions = Bar(sendButton, shortcutButton);
            actions.WrapContents = true;
            menu.Controls.Add(actions,0,2);
            var card=Card(menu,new Padding(12,7,10,6),new Padding(5,0,0,0));
            card.Dock=DockStyle.Top;card.Height=144;
            return card;
        }

        private void UpdateGroupActions()
        {
            shortcutButton.Enabled = profile.Data.Joined;
            var binding = profile.Data.GroupShortcuts.FirstOrDefault(key => key.Group == DeviceGroups.BuiltIn);
            memberState.Text = profile.Data.Joined ? "本机已加入" : "未加入组 · 加入后可操作";
            memberState.ForeColor = profile.Data.Joined ? accent : Color.DimGray;
            shortcutState.Visible = profile.Data.Joined;
            shortcutState.Text = binding == null ? "未设快捷键" : binding.Keys;
            UpdateCooldownButtons();
        }

        private void UpdateCooldownButtons()
        {
            int seconds = RemainingSeconds(DeviceGroups.BuiltIn);
            sendButton.Text = seconds == 0 ? "发送通知" : "发送通知（" + seconds + " 秒）";
            sendButton.Enabled = profile.Data.Joined && seconds == 0;
        }
    }
}
