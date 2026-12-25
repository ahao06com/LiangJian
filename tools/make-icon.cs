// 晾笺图标生成器：绘制 256 网格矢量稿 -> 多尺寸 PNG/BMP 帧 -> assets/icon.ico
// 编译：csc /nologo /target:exe /r:"%FW%\WPF\PresentationCore.dll" /r:"%FW%\WPF\PresentationFramework.dll" /r:"%FW%\WPF\WindowsBase.dll" /r:"%FW%\System.Xaml.dll" /r:"%FW%\System.dll" /r:"%FW%\System.Core.dll" /out:make-icon.exe tools\make-icon.cs
// 用法：make-icon.exe <输出.ico> [预览目录]
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

class MakeIcon {
 const double G = 256.0;

 static SolidColorBrush B(uint argb) {
  return new SolidColorBrush(Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));
 }
 static Pen P(uint argb, double width) {
  return new Pen(B(argb), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
 }
 static LinearGradientBrush LG(uint top, uint bottom, double angleTop = 0, double angleBottom = 1) {
  var g = new LinearGradientBrush(Color.FromArgb((byte)(top >> 24), (byte)(top >> 16), (byte)(top >> 8), (byte)top),
   Color.FromArgb((byte)(bottom >> 24), (byte)(bottom >> 16), (byte)(bottom >> 8), (byte)bottom),
   new Point(0, angleTop), new Point(0, angleBottom));
  return g;
 }

 // 绘制尺寸为 size 的位图（Pbgra32 预乘 alpha）
 static byte[] Render(int size) {
  double s = size / G;
  var dv = new DrawingVisual();
  using (var dc = dv.RenderOpen()) {
   dc.PushTransform(new ScaleTransform(s, s));

   // 整体投影
   dc.DrawRoundedRectangle(B(0x33000000), null, new Rect(16, 26, 224, 224), 54, 54);
   // 深青底（与顶栏 #203D40 同色系）
   dc.DrawRoundedRectangle(LG(0xFF3A686C, 0xFF183133), null, new Rect(16, 14, 224, 224), 54, 54);
   // 顶部柔光
   dc.DrawRoundedRectangle(LG(0x33FFFFFF, 0x00FFFFFF), null, new Rect(22, 18, 212, 92), 48, 48);

   // 麻绳
   var rope = new StreamGeometry();
   using (var gc = rope.Open()) {
    gc.BeginFigure(new Point(32, 70), false, false);
    gc.QuadraticBezierTo(new Point(128, 104), new Point(224, 70), true, true);
   }
   double ropeT = Math.Max(9.0, 2.2 / s);
   dc.DrawGeometry(null, P(0xFF6B4630, ropeT + Math.Max(5.0, 1.2 / s)), rope);
   dc.DrawGeometry(null, P(0xFFC89A5C, ropeT), rope);

   // 便签纸（带投影）
   dc.DrawRoundedRectangle(B(0x3D001214), null, new Rect(44, 98, 168, 142), 13, 13);
   dc.DrawRoundedRectangle(LG(0xFFFFFBE4, 0xFFFFE7A0), null, new Rect(44, 88, 168, 142), 13, 13);
   // 纸面顶边高光
   dc.DrawRoundedRectangle(B(0x33FFFFFF), null, new Rect(48, 92, 160, 11), 6, 6);

   // 手写行
   double lt = Math.Max(12.0, 2.0 / s);
   double lr = lt / 2;
   dc.DrawRoundedRectangle(B(0xE6253F40), null, new Rect(70, 144 - lt / 2, Math.Max(96, 112), lt), lr, lr);
   dc.DrawRoundedRectangle(B(0xB0253F40), null, new Rect(70, 176 - lt / 2, Math.Max(44, 74), lt), lr, lr);

   // 木夹
   var peg = LG(0xFFEEA94F, 0xFFB96F2C, 0, 1);
   dc.DrawRoundedRectangle(peg, null, new Rect(105, 34, 46, 82), 11, 11);
   // 木纹高光与暗带
   dc.DrawRoundedRectangle(B(0x4DFFFFFF), null, new Rect(112, 44, 7, 58), 3.5, 3.5);
   dc.DrawRoundedRectangle(B(0x33000000), null, new Rect(105, 78, 46, 12), 2, 2);
   // 夹口圆点
   dc.DrawEllipse(B(0xFFFCE6BD), null, new Point(128, 60), 9.5, 9.5);
   dc.DrawEllipse(B(0xFF253F40), null, new Point(128, 60), 4.5, 4.5);

   dc.Pop();
  }
  var rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
  rtb.Render(dv);
  var px = new byte[size * size * 4];
  rtb.CopyPixels(px, size * 4, 0);
  // 预乘 -> 直通 alpha
  for (int i = 0; i < px.Length; i += 4) {
   int a = px[i + 3];
   if (a == 0 || a == 255) continue;
   px[i] = (byte)Math.Min(255, px[i] * 255 / a);
   px[i + 1] = (byte)Math.Min(255, px[i + 1] * 255 / a);
   px[i + 2] = (byte)Math.Min(255, px[i + 2] * 255 / a);
  }
  return px;
 }

 static byte[] PngFrame(byte[] argb, int size) {
  // ICO 索引用 Bgra32（非预乘），这里已是直通 alpha 的 BGRA 字节序
  var src = BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, argb, size * 4);
  var enc = new PngBitmapEncoder();
  enc.Frames.Add(BitmapFrame.Create(src));
  using (var ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
 }

 static byte[] BmpFrame(byte[] bgra, int size) {
  using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms)) {
   w.Write((uint)40); w.Write(size); w.Write(size * 2); w.Write((ushort)1); w.Write((ushort)32);
   w.Write((uint)0); w.Write((uint)0); w.Write(0); w.Write(0); w.Write((uint)0); w.Write((uint)0);
   // XOR：自下而上 BGRA
   for (int y = size - 1; y >= 0; y--) w.Write(bgra, y * size * 4, size * 4);
   // AND 掩码：1bpp，行按 4 字节对齐，透明处置 1
   int stride = ((size + 31) / 32) * 4;
   var mask = new byte[stride];
   for (int y = size - 1; y >= 0; y--) {
    Array.Clear(mask, 0, stride);
    for (int x = 0; x < size; x++) if (bgra[(y * size + x) * 4 + 3] == 0) mask[x / 8] |= (byte)(0x80 >> (x % 8));
    w.Write(mask);
   }
   w.Flush();
   return ms.ToArray();
  }
 }

 [STAThread] static int Main(string[] args) {
  string ico = args.Length > 0 ? args[0] : "assets/icon.ico";
  string preview = args.Length > 1 ? args[1] : null;
  int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
  var frames = new List<byte[]>();
  foreach (int s in sizes) {
   byte[] px = Render(s);
   frames.Add(s >= 128 ? PngFrame(px, s) : BmpFrame(px, s));
   if (preview != null) {
    Directory.CreateDirectory(preview);
    File.WriteAllBytes(Path.Combine(preview, "icon-" + s + ".png"), PngFrame(px, s));
   }
  }
  using (var fs = File.Create(ico)) using (var w = new BinaryWriter(fs)) {
   w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)sizes.Length);
   int offset = 6 + 16 * sizes.Length;
   for (int i = 0; i < sizes.Length; i++) {
    int s = sizes[i];
    w.Write((byte)(s >= 256 ? 0 : s)); w.Write((byte)(s >= 256 ? 0 : s));
    w.Write((byte)0); w.Write((byte)0); w.Write((ushort)1); w.Write((ushort)32);
    w.Write((uint)frames[i].Length); w.Write((uint)offset);
    offset += frames[i].Length;
   }
   foreach (var f in frames) w.Write(f);
  }
  Console.WriteLine("icon written: " + ico + " (" + new FileInfo(ico).Length + " bytes)");
  return 0;
 }
}
