using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
class Art {
 static void Main() {
    using(var bm=new Bitmap(64,64))
    using(var g=Graphics.FromImage(bm))
    using(var stream=new MemoryStream()){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        var shape=new GraphicsPath();
        shape.AddArc(0,0,26,26,180,90);shape.AddArc(37,0,26,26,270,90);
        shape.AddArc(37,37,26,26,0,90);shape.AddArc(0,37,26,26,90,90);shape.CloseFigure();
        g.FillPath(new SolidBrush(Color.FromArgb(16,25,37)),shape);
        using(var pen=new Pen(Color.FromArgb(87,227,197),5)){
          pen.StartCap=pen.EndCap=LineCap.Round;
          int i=0;foreach(int h in new[]{5,12,20,9,4}){g.DrawLine(pen,12+i*10,32-h,12+i*10,32+h);i++;}
        }
        bm.Save(stream,System.Drawing.Imaging.ImageFormat.Png);
        using(var w=new BinaryWriter(File.Create("Ripple.ico"))){
            w.Write(new byte[]{0,0,1,0,1,0,64,64,0,0,1,0,32,0});
            w.Write((int)stream.Length);w.Write(22);w.Write(stream.ToArray());
        }
    }
 }
}
