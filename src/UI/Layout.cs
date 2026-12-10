using System.Windows.Forms;
using System;
using System.Drawing;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private static TableLayoutPanel Grid(int columns)
        {
            return new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=columns,Margin=Padding.Empty,Padding=Padding.Empty };
        }
        private static void Row(TableLayoutPanel t,int height) { t.RowStyles.Add(new RowStyle(SizeType.Absolute,height)); t.RowCount=t.RowStyles.Count; }
        private static void FillRow(TableLayoutPanel t) { t.RowStyles.Add(new RowStyle(SizeType.Percent,100)); t.RowCount=t.RowStyles.Count; }
        private Label LabelOf(string s,int size=10,bool bold=false)
        {
            return new Label { Text=s,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,
                Font=new Font(Font.FontFamily,size,bold ? FontStyle.Bold : FontStyle.Regular),ForeColor=ink };
        }
        private TableLayoutPanel Page(string title,int columns)
        {
            string key = title.Trim();
            var page = new TabPage(title) { Name=key, BackColor=Sage.Canvas, Padding=Padding.Empty };
            tabs.TabPages.Add(page);
            var layout=Grid(1);
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            Row(layout,72); FillRow(layout); page.Controls.Add(layout);
            var band = new Surface { Fill=Sage.Selected, Botanical=true, Margin=new Padding(0,0,0,10) };
            string heading=key=="设备/组" ? "设备与组" : key=="规则" ? "接收规则" : "定时与记录";
            var caption=LabelOf(heading,16,true);
            caption.AutoSize=true; caption.Dock=DockStyle.None; caption.Location=new Point(18,14);caption.BackColor=Sage.Selected;
            band.Controls.Add(caption);layout.Controls.Add(band,0,0);
            var grid=Grid(columns);layout.Controls.Add(grid,0,1);return grid;
        }

        private Surface Card(Control content, Padding padding, Padding margin)
        {
            var card=new Surface { Padding=padding, Margin=margin };
            content.BackColor=Color.White;
            content.Dock=DockStyle.Fill;
            card.Controls.Add(content);
            return card;
        }

        private Button ActionButton(string text,Action click,bool primary=false,Button button=null)
        {
            button=button ?? new SageButton(); button.Text=text; button.AutoSize=true; button.Height=34;
            button.Padding=new Padding(10,2,10,2); Sage.StyleButton(button,primary);
            button.Click+=delegate { click(); }; return button;
        }
        private static FlowLayoutPanel Bar(params Control[] children)
        {
            var bar=new FlowLayoutPanel { Dock=DockStyle.Fill,Margin=Padding.Empty,WrapContents=false,AutoScroll=true };
            bar.Controls.AddRange(children); return bar;
        }

        private static void InitList(ListView view,params object[] columns)
        {
            view.BackColor=Sage.White; view.ForeColor=Sage.Ink; view.BorderStyle=BorderStyle.None;
            view.Dock=DockStyle.Fill; view.View=View.Details; view.FullRowSelect=true; view.HideSelection=false; view.MultiSelect=false;
            view.OwnerDraw=true;
            view.DrawColumnHeader+=delegate(object sender,DrawListViewColumnHeaderEventArgs e){
                using(var fill=new SolidBrush(Sage.Canvas))e.Graphics.FillRectangle(fill,e.Bounds);
                var r=Rectangle.Inflate(e.Bounds,-6,0);
                TextRenderer.DrawText(e.Graphics,e.Header.Text,view.Font,r,Sage.Muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
            };
            view.DrawItem+=delegate(object sender,DrawListViewItemEventArgs e){e.DrawDefault=true;};
            view.DrawSubItem+=delegate(object sender,DrawListViewSubItemEventArgs e){e.DrawDefault=true;};
            for(int i=0;i<columns.Length;i+=2) view.Columns.Add((string)columns[i],(int)columns[i+1]);
            int naturalLast=(int)columns[columns.Length-1];
            view.Resize+=delegate {
                int last=view.Columns.Count-1, occupied=0;
                for(int i=0;i<last;i++)occupied+=view.Columns[i].Width;
                view.Columns[last].Width=Math.Max(naturalLast,view.ClientSize.Width-occupied-SystemInformation.VerticalScrollBarWidth-2);
            };
        }

    }
}
