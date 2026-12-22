using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Spectra.Prism;

public static class PrismUi
{
 public static readonly Brush Bg=BrushOf("#232323");
 public static readonly Brush Canvas=BrushOf("#2b2b2b");
 public static readonly Brush Surface=BrushOf("#2d2d2d");
 public static readonly Brush Toolbar=BrushOf("#333333");
 public static readonly Brush Hover=BrushOf("#3d3d3d");
 public static readonly Brush Border=BrushOf("#1b1b1b");
 public static readonly Brush BorderSoft=BrushOf("#424242");
 public static readonly Brush Green=BrushOf("#82c341");
 public static readonly Brush GreenDark=BrushOf("#5f9629");
 public static readonly Brush GreenInk=BrushOf("#11160d");
 public static readonly Brush Text=BrushOf("#e6e6e6");
 public static readonly Brush Muted=BrushOf("#9c9c9c");
 public static readonly FontFamily UiFont=new("Segoe UI");
 public static readonly FontFamily MonoFont=new("Consolas");

 static SolidColorBrush BrushOf(string hex)
 {
  var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
  b.Freeze();
  return b;
 }

 [DllImport("dwmapi.dll")]
 static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);

 public static void ApplyDarkTitlebar(Window window)
 {
  window.SourceInitialized+=(_,_)=>
  {
   var hwnd=new WindowInteropHelper(window).Handle;
   int dark=1;
   try{DwmSetWindowAttribute(hwnd,20,ref dark,sizeof(int));}catch{}
   try{DwmSetWindowAttribute(hwnd,19,ref dark,sizeof(int));}catch{}
  };
 }

 public static Button QtButton(string label,bool primary=false,double minWidth=80)
 {
  var b=new Button
  {
   Content=label,
   MinWidth=minWidth,
   Height=28,
   Padding=new Thickness(12,0,12,0),
   FontFamily=UiFont,
   FontSize=12.5,
   Foreground=primary?GreenInk:Text,
   Background=primary?Green:Toolbar,
   BorderBrush=primary?GreenDark:BorderSoft,
   BorderThickness=new Thickness(1),
   Cursor=System.Windows.Input.Cursors.Hand,
   FontWeight=primary?FontWeights.SemiBold:FontWeights.Normal
  };
  b.Template=FlatTemplate(3);
  b.MouseEnter+=(_,_)=>{if(b.IsEnabled)b.Background=primary?BrushOf("#92d44e"):Hover;};
  b.MouseLeave+=(_,_)=>{b.Background=primary?Green:Toolbar;};
  return b;
 }

 public static Button FlatToolButton(string iconGlyph,string label,Brush? iconColor=null)
 {
  var sp=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  sp.Children.Add(new TextBlock{Text=iconGlyph,FontFamily=UiFont,FontSize=14,Foreground=iconColor??Green,Margin=new Thickness(0,0,7,0),VerticalAlignment=VerticalAlignment.Center});
  sp.Children.Add(new TextBlock{Text=label,FontFamily=UiFont,FontSize=12.5,Foreground=Text,VerticalAlignment=VerticalAlignment.Center});
  var b=new Button
  {
   Content=sp,
   Height=30,
   Padding=new Thickness(9,0,10,0),
   Background=Brushes.Transparent,
   BorderBrush=Brushes.Transparent,
   BorderThickness=new Thickness(1),
   Cursor=System.Windows.Input.Cursors.Hand,
   HorizontalContentAlignment=HorizontalAlignment.Left
  };
  b.Template=FlatTemplate(3);
  b.MouseEnter+=(_,_)=>{if(b.IsEnabled){b.Background=Hover;b.BorderBrush=BorderSoft;}};
  b.MouseLeave+=(_,_)=>{b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;};
  b.IsEnabledChanged+=(_,_)=>{b.Opacity=b.IsEnabled?1.0:0.42;};
  return b;
 }

 public static ControlTemplate FlatTemplate(double radius)
 {
  var border=new FrameworkElementFactory(typeof(System.Windows.Controls.Border));
  border.SetValue(System.Windows.Controls.Border.CornerRadiusProperty,new CornerRadius(radius));
  border.SetBinding(System.Windows.Controls.Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});
  border.SetBinding(System.Windows.Controls.Border.BorderBrushProperty,new System.Windows.Data.Binding("BorderBrush"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});
  border.SetBinding(System.Windows.Controls.Border.BorderThicknessProperty,new System.Windows.Data.Binding("BorderThickness"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});
  border.SetBinding(System.Windows.Controls.Border.PaddingProperty,new System.Windows.Data.Binding("Padding"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});
  var presenter=new FrameworkElementFactory(typeof(ContentPresenter));
  presenter.SetBinding(ContentPresenter.HorizontalAlignmentProperty,new System.Windows.Data.Binding("HorizontalContentAlignment"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});
  presenter.SetValue(ContentPresenter.VerticalAlignmentProperty,VerticalAlignment.Center);
  border.AppendChild(presenter);
  return new ControlTemplate(typeof(Button)){VisualTree=border};
 }

 public static TextBox QtTextBox(string text="",string placeholder="")
 {
  return new TextBox
  {
   Text=text,
   Height=28,
   Padding=new Thickness(7,4,7,4),
   FontFamily=UiFont,
   FontSize=12.5,
   Background=Bg,
   Foreground=Text,
   CaretBrush=Text,
   BorderBrush=BorderSoft,
   BorderThickness=new Thickness(1),
   VerticalContentAlignment=VerticalAlignment.Center,
   ToolTip=string.IsNullOrEmpty(placeholder)?null:placeholder
  };
 }

 public static ImageSource LoadInstanceIcon(Store store,Instance inst)
 {
  try
  {
   if(!string.IsNullOrWhiteSpace(inst.Icon)&&Uri.TryCreate(inst.Icon,UriKind.Absolute,out var uri)&&uri.Host=="data.spectra.local")
   {
    var file=Store.SafePath(store.Root,Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')));
    if(File.Exists(file))
    {
     var bmp=new BitmapImage();
     bmp.BeginInit();
     bmp.CacheOption=BitmapCacheOption.OnLoad;
     bmp.UriSource=new Uri(file);
     bmp.EndInit();
     bmp.Freeze();
     return bmp;
    }
   }
  }
  catch{}
  return DefaultGrassIcon();
 }

 static ImageSource? cachedGrass;
 public static ImageSource DefaultGrassIcon()
 {
  if(cachedGrass!=null)return cachedGrass;
  var group=new DrawingGroup();
  // Dirt base
  group.Children.Add(new GeometryDrawing(BrushOf("#7a5538"),null,new RectangleGeometry(new Rect(0,0,64,64),8,8)));
  // Darker dirt speckles
  group.Children.Add(new GeometryDrawing(BrushOf("#5e4028"),null,new RectangleGeometry(new Rect(10,36,8,8))));
  group.Children.Add(new GeometryDrawing(BrushOf("#5e4028"),null,new RectangleGeometry(new Rect(38,44,10,8))));
  group.Children.Add(new GeometryDrawing(BrushOf("#5e4028"),null,new RectangleGeometry(new Rect(22,50,8,8))));
  // Bright Prism grass top overhang
  var grassGeo=new PathGeometry();
  var fig=new PathFigure{StartPoint=new Point(0,8),IsClosed=true};
  fig.Segments.Add(new ArcSegment(new Point(8,0),new Size(8,8),0,false,SweepDirection.Clockwise,true));
  fig.Segments.Add(new LineSegment(new Point(56,0),true));
  fig.Segments.Add(new ArcSegment(new Point(64,8),new Size(8,8),0,false,SweepDirection.Clockwise,true));
  fig.Segments.Add(new LineSegment(new Point(64,24),true));
  fig.Segments.Add(new LineSegment(new Point(52,24),true));
  fig.Segments.Add(new LineSegment(new Point(52,32),true));
  fig.Segments.Add(new LineSegment(new Point(40,32),true));
  fig.Segments.Add(new LineSegment(new Point(40,22),true));
  fig.Segments.Add(new LineSegment(new Point(28,22),true));
  fig.Segments.Add(new LineSegment(new Point(28,34),true));
  fig.Segments.Add(new LineSegment(new Point(16,34),true));
  fig.Segments.Add(new LineSegment(new Point(16,24),true));
  fig.Segments.Add(new LineSegment(new Point(0,24),true));
  grassGeo.Figures.Add(fig);
  group.Children.Add(new GeometryDrawing(BrushOf("#93cf56"),null,grassGeo));
  var img=new DrawingImage(group);
  img.Freeze();
  cachedGrass=img;
  return img;
 }

 public static string FormatPlaytime(double seconds)
 {
  var ts=TimeSpan.FromSeconds(Math.Max(0,seconds));
  if(ts.TotalDays>=1)return $"{(int)ts.TotalDays}д {ts.Hours}ч {ts.Minutes}мин";
  if(ts.TotalHours>=1)return $"{(int)ts.TotalHours}ч {ts.Minutes}мин";
  return $"{ts.Minutes}мин";
 }
}
