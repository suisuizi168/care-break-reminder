using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LanBell
{
    internal static class Sage
    {
        internal static readonly Color Canvas = Color.FromArgb(242, 247, 239), Ink = Color.FromArgb(41, 63, 49),
            Accent = Color.FromArgb(82, 122, 88), Selected = Color.FromArgb(221, 237, 216),
            Muted = Color.FromArgb(83, 105, 88), Line = Color.FromArgb(215, 227, 212), White = Color.White;
        internal static GraphicsPath Outline(RectangleF r, float radius)
        {
            float d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            var p = new GraphicsPath();
            p.AddArc(r.Left, r.Top, d, d, 180, 90); p.AddArc(r.Right-d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right-d, r.Bottom-d, d, d, 0, 90); p.AddArc(r.Left, r.Bottom-d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }
        internal static void Leaf(Graphics g, Color color, float x, float y, float length, float width, float angle)
        {
            var state = g.Save(); g.TranslateTransform(x,y); g.RotateTransform(angle);
            using (var path = new GraphicsPath())
            using (var fill = new SolidBrush(color))
            {
                path.AddBezier(0,0, length*.2f,-width, length*.72f,-width*.70f,length,0);
                path.AddBezier(length,0,length*.65f,width*.8f,length*.25f,width*.8f,0,0);
                g.FillPath(fill,path);
            }
            g.Restore(state);
        }
        internal static void Mark(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using(var tile = Outline(new RectangleF(2,2,60,60),17))
            using(var fill = new SolidBrush(Accent)) g.FillPath(fill,tile);
            Leaf(g, Color.FromArgb(227,244,217), 30,38,29,12,-50);
            Leaf(g, Color.FromArgb(178,211,160), 32,40,23,10,-146);
            using(var pen = new Pen(White,2.8f) { StartCap=LineCap.Round, EndCap=LineCap.Round })
                g.DrawBezier(pen,26,49,28,43,32,36,39,30);
        }
        internal static Bitmap MarkBitmap(int size)
        {
            var b=new Bitmap(size,size);
            using(var g=Graphics.FromImage(b)){g.ScaleTransform(size/64f,size/64f); Mark(g);}
            return b;
        }

        internal static Image NavIcon(int index)
        {
            var b=new Bitmap(23,23);
            using(var g=Graphics.FromImage(b))
            using(var p=new Pen(Accent,1.7f) { StartCap=LineCap.Round, EndCap=LineCap.Round })
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                if(index==0){g.DrawEllipse(p,8,3,7,7);g.DrawArc(p,4,12,15,13,183,174);g.DrawArc(p,2,7,5,6,96,166);}
                else if(index==1){g.DrawLine(p,3,7,20,7); g.DrawLine(p,3,16,20,16);
                    using(var f=new SolidBrush(Canvas)){g.FillEllipse(f,7,4,6,6);g.FillEllipse(f,13,13,6,6);}
                    g.DrawEllipse(p,7,4,6,6);g.DrawEllipse(p,13,13,6,6);}
                else{g.DrawEllipse(p,3,3,16,16);g.DrawLines(p,new[]{new Point(11,6),new Point(11,11),new Point(15,13)});}
            }
            return b;
        }
        internal static void StyleButton(Button b,bool primary=false)
        {
            b.FlatStyle=FlatStyle.Flat; b.UseVisualStyleBackColor=false; b.Cursor=Cursors.Hand;
            b.BackColor=primary?Accent:White; b.ForeColor=primary?White:Ink;
            b.FlatAppearance.BorderColor=primary?Accent:Line;
            b.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(70,106,77):Canvas;
        }
    }

    internal sealed class SageButton : Button
    {
        private bool hover, down;
        internal SageButton(){ SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true); Sage.StyleButton(this); }
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=down=false;Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e); down=true;Invalidate();}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e); down=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e)
        {
            if(Width<3 || Height<3)return;
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            g.Clear(Parent==null?Sage.Canvas:Parent.BackColor);
            var fill=Enabled?(down?Sage.Selected:hover && !FlatAppearance.MouseOverBackColor.IsEmpty?FlatAppearance.MouseOverBackColor:BackColor):Color.FromArgb(232,233,232);
            using(var p=Sage.Outline(new RectangleF(.6f,.6f,Width-1.2f,Height-1.2f),7))
            using(var b=new SolidBrush(fill))
            using(var pen=new Pen(Enabled ? (FlatAppearance.BorderColor.IsEmpty?Sage.Line:FlatAppearance.BorderColor) : Color.FromArgb(186,190,186)))
            {
                if (!Enabled) pen.DashStyle = DashStyle.Dash;
                g.FillPath(b,p);if(FlatAppearance.BorderSize>0)g.DrawPath(pen,p);
            }
            var r=ClientRectangle;
            TextFormatFlags flags=TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
            if(Image!=null){g.DrawImage(Image,10,(Height-Image.Height)/2,Image.Width,Image.Height);r.X=40;r.Width-=42;flags &= ~TextFormatFlags.HorizontalCenter;}
            TextRenderer.DrawText(g,Text,Font,r,Enabled?(down?Sage.Ink:ForeColor):Color.FromArgb(102,107,103),flags);
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-5,-4));
        }
    }

    internal sealed class MethodChoice : RadioButton
    {
        internal MethodChoice()
        {
            Appearance=Appearance.Button; FlatStyle=FlatStyle.Flat; AutoSize=true;
            Padding=new Padding(9,2,9,2); FlatAppearance.BorderColor=Sage.Line;
            UseVisualStyleBackColor=false; Cursor=Cursors.Hand;
            ApplyColors();
        }
        private void ApplyColors()
        {
            BackColor=Checked?Sage.Selected:Color.White;
            ForeColor=Checked?Sage.Ink:Sage.Muted;
            FlatAppearance.CheckedBackColor=Sage.Selected;FlatAppearance.MouseOverBackColor=Checked?Sage.Selected:Sage.Canvas;
            FlatAppearance.BorderColor=Checked?Sage.Accent:Sage.Line;
        }
        protected override void OnCheckedChanged(EventArgs e){ApplyColors();base.OnCheckedChanged(e);}
    }
    internal sealed class HelpIcon : Control
    {
        internal HelpIcon(){SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            Size=new Size(23,23);Cursor=Cursors.Help;AccessibleRole=AccessibleRole.Graphic;AccessibleName="静默时长说明";}
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            float side=Math.Min(Width,Height);
            var state=g.Save();
            g.TranslateTransform((Width-side)/2,(Height-side)/2);
            g.ScaleTransform(side/24f,side/24f);
            using(var circle=new SolidBrush(Sage.Muted))
            using(var pen=new Pen(Color.White,1.65f) { StartCap=LineCap.Round, EndCap=LineCap.Round })
            using(var hook=new GraphicsPath())
            {
                g.FillEllipse(circle,3,3,18,18);
                hook.AddBezier(9.35f,9.55f,9.65f,6.8f,14.8f,6.6f,14.7f,9.55f);
                hook.AddBezier(14.7f,9.55f,14.7f,11.55f,12,11.6f,12,13.35f);
                g.DrawPath(pen,hook);
                g.FillEllipse(Brushes.White,11,15,2,2);
            }
            g.Restore(state);
        }
    }
    internal sealed class PageHost : TabControl
    {
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x1328 && !DesignMode){m.Result=IntPtr.Zero;return;}
            base.WndProc(ref m);
        }
    }

    internal sealed class Surface : Panel
    {
        internal Color Fill = Color.White;
        internal bool Botanical;
        internal Surface(){DoubleBuffered=true;ResizeRedraw=true;Dock=DockStyle.Fill;BackColor=Sage.Canvas;}
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;if(Width<4||Height<4)return;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=Sage.Outline(new RectangleF(.6f,.6f,Width-1.2f,Height-1.2f),12))
            using(var b=new SolidBrush(Fill))
            using(var pen=new Pen(Sage.Line)){
                g.FillPath(b,p);g.DrawPath(pen,p);
                if(Botanical){
                    var state=g.Save();g.SetClip(p);
                    float s=Height/75f;g.TranslateTransform(Width-170*s,0);g.ScaleTransform(s,s);
                    using(var pale=new SolidBrush(Color.FromArgb(229,236,198)))g.FillEllipse(pale,118,8,43,43);
                    using(var stem=new Pen(Color.FromArgb(154,185,142),1.8f))g.DrawBezier(stem,16,88,73,57,94,28,162,18);
                    var leaf=Color.FromArgb(171,198,156);var light=Color.FromArgb(193,213,174);
                    Sage.Leaf(g,leaf,68,56,43,10,-83); Sage.Leaf(g,light,76,51,41,11,5);
                    Sage.Leaf(g,leaf,101,36,34,9,-73);Sage.Leaf(g,light,115,30,36,8,14);
                    Sage.Leaf(g,leaf,135,23,28,7,-44);g.Restore(state);
                }
            }
            base.OnPaint(e);
        }
    }
}
