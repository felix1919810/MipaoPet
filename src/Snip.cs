using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
namespace Mipao {
internal sealed class Snip:Form {
    Bitmap screen;
    Point anchor;
    bool dragging;
    Rectangle area;
    Snip(Rectangle bounds,Bitmap image){
        screen=image;
        AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.Manual;
        FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;
        Bounds=bounds;Cursor=Cursors.Cross;
        KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Close();};
        MouseDown+=(s,e)=>{
            if(e.Button!=MouseButtons.Left){Close();return;}
            Capture=true;dragging=true;anchor=e.Location;
        };
        MouseMove+=(s,e)=>{if(dragging)SelectRect(e.Location);};
        MouseUp+=(s,e)=>{
            if(!dragging)return;
            SelectRect(e.Location);Capture=false;dragging=false;
            if(area.Width>=6&&area.Height>=6)DialogResult=DialogResult.OK;
            else Close();
        };
    }
    void SelectRect(Point p){
        area=Rectangle.Intersect(ClientRectangle,Rectangle.FromLTRB(Math.Min(anchor.X,p.X),Math.Min(anchor.Y,p.Y),Math.Max(anchor.X,p.X),Math.Max(anchor.Y,p.Y)));
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){
        Graphics g=e.Graphics;
        g.DrawImageUnscaled(screen,0,0);
        using(var shade=new SolidBrush(Color.FromArgb(110,6,18,46)))g.FillRectangle(shade,ClientRectangle);
        if(area.Width>0&&area.Height>0){
            g.DrawImage(screen,area,area,GraphicsUnit.Pixel);
            using(var border=new Pen(Color.DeepSkyBlue,2))g.DrawRectangle(border,area);
        }else{
            using(var font=new Font("Microsoft YaHei UI",13))g.DrawString("拖动选择范围   ·   Esc 或右键取消   ·   不会自动上传",font,Brushes.White,28,24);
        }
    }
    internal static Rectangle Pick(){
        var r=Screen.FromPoint(Cursor.Position).Bounds;
        using(var bmp=new Bitmap(r.Width,r.Height,PixelFormat.Format24bppRgb)){
            using(var g=Graphics.FromImage(bmp))g.CopyFromScreen(r.Location,Point.Empty,r.Size);
            using(var form=new Snip(r,bmp)){
                if(form.ShowDialog()!=DialogResult.OK)return Rectangle.Empty;
                var picked=form.area;picked.Offset(r.Location);return picked;
            }
        }
    }
    internal static byte[] Take(){
        var r=Screen.FromPoint(Cursor.Position).Bounds;
        using(var bmp=new Bitmap(r.Width,r.Height,PixelFormat.Format24bppRgb)){
            using(var g=Graphics.FromImage(bmp))g.CopyFromScreen(r.Location,Point.Empty,r.Size);
            using(var form=new Snip(r,bmp)){
                if(form.ShowDialog()!=DialogResult.OK)return null;
                using(var clip=bmp.Clone(form.area,PixelFormat.Format24bppRgb))
                using(var stream=new MemoryStream()){
                    clip.Save(stream,ImageFormat.Png);
                    if(stream.Length>9000000)throw new IOException();
                    return stream.ToArray();
                }
            }
        }
    }
}
}
