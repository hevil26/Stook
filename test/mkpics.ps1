param($o)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;using System.Drawing;using System.Drawing.Imaging;using System.Runtime.InteropServices;
public static class P{public static Bitmap Photo(int w,int h){var b=new Bitmap(w,h,PixelFormat.Format24bppRgb);var l=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,b.PixelFormat);var r=new Random(5);var a=new byte[l.Stride*h];for(int y=0;y<h;y++)for(int x=0;x<w;x++){int i=y*l.Stride+x*3,n=r.Next(26);double s=Math.Sin(x/90.0)*Math.Cos(y/70.0)*40;a[i]=(byte)(90+s+n+60.0*y/h);a[i+1]=(byte)(100+n+80.0*x/w);a[i+2]=(byte)(150-s+n);}Marshal.Copy(a,0,l.Scan0,a.Length);b.UnlockBits(l);using(var g=Graphics.FromImage(b)){g.FillRectangle(Brushes.Red,0,0,w/5,h/5);g.FillRectangle(Brushes.Blue,w-w/5,h-h/5,w/5,h/5);g.DrawString("TOP",new Font("Arial",h/8f,GraphicsUnit.Pixel),Brushes.White,w/3f,h/20f);}return b;}
public static void Jpg(Image b,string f,long q){foreach(var c in ImageCodecInfo.GetImageEncoders())if(c.MimeType=="image/jpeg"){var p=new EncoderParameters(1);p.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,q);b.Save(f,c,p);}}
public static void Tif(string f){ImageCodecInfo t=null;foreach(var c in ImageCodecInfo.GetImageEncoders())if(c.MimeType=="image/tiff")t=c;var a=Photo(400,300);var p=new EncoderParameters(1);p.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.SaveFlag,(long)EncoderValue.MultiFrame);a.Save(f,t,p);p.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.SaveFlag,(long)EncoderValue.FrameDimensionPage);a.SaveAdd(Photo(300,400),p);p.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.SaveFlag,(long)EncoderValue.Flush);a.SaveAdd(p);a.Dispose();}
public static void Alpha(string f){var b=new Bitmap(500,500,PixelFormat.Format32bppArgb);using(var g=Graphics.FromImage(b)){g.Clear(Color.Transparent);g.FillEllipse(Brushes.Green,50,50,400,400);}b.Save(f,ImageFormat.Png);}}
'@
$b=[P]::Photo(3000,2000); [P]::Jpg($b,"$o\Photo.jpg",95); $b.Dispose()
$b=[P]::Photo(900,700); $b.Save("$o\Screen.png"); $b.Dispose(); [P]::Alpha("$o\Clear.png"); [P]::Tif("$o\Two pages.tif")
