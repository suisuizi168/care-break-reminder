using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LanBell
{
    internal static class Sage
    {
        internal static readonly Color Canvas = Color.FromArgb(242, 247, 239), Ink = Color.FromArgb(41, 63, 49),
            Accent = Color.FromArgb(50, 111, 65), Selected = Color.FromArgb(221, 237, 216),
            Muted = Color.FromArgb(83, 105, 88), Line = Color.FromArgb(215, 227, 212), White = Color.White;
        internal static GraphicsPath Outline(RectangleF r, float radius)
        {
            float d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            var p = new GraphicsPath();
            p.AddArc(r.Left, r.Top, d, d, 180, 90); p.AddArc(r.Right-d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right-d, r.Bottom-d, d, d, 0, 90); p.AddArc(r.Left, r.Bottom-d, d, d, 90, 90);
            p.CloseFigure(); return p;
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
            TextRenderer.DrawText(g,Text,Font,r,Enabled?(down?Sage.Ink:ForeColor):Color.FromArgb(102,107,103),flags);
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-5,-4));
        }
    }

    internal sealed class TextAction : Button
    {
        private bool hover;

        internal TextAction()
        {
            FlatStyle=FlatStyle.Flat;
            FlatAppearance.BorderSize=0;
            Cursor=Cursors.Hand;
            ForeColor=Sage.Accent;
            BackColor=Color.White;
            Padding=new Padding(5,2,5,2);
            UseMnemonic=false;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover=true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover=false; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent==null ? BackColor : Parent.BackColor);
            var flags=TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            var color=Enabled ? ForeColor : SystemColors.GrayText;
            if (hover && Enabled)
            {
                using (var font=new Font(Font,Font.Style | FontStyle.Underline))
                    TextRenderer.DrawText(e.Graphics,Text,font,ClientRectangle,color,flags);
            }
            else TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,color,flags);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-2,-2));
        }
    }

#if HOST
    internal sealed class PageHost : TabControl
    {
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x1328 && !DesignMode){m.Result=IntPtr.Zero;return;}
            base.WndProc(ref m);
        }
    }

#endif
}
