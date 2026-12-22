using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
namespace Spectra;
public sealed partial class SocialDesktop
{
 [DllImport("user32.dll",SetLastError=true)]static extern bool SetWindowPos(nint hWnd,nint hWndInsertAfter,int x,int y,int cx,int cy,uint flags);
 static readonly nint HwndTopmost=new(-1);
 const uint SwpNosize=0x0001,SwpNomove=0x0002,SwpNoactivate=0x0010,SwpShowwindow=0x0040;
 sealed record Notice(string Title,string Text,JsonNode Action);
 sealed record ToastCard(Border Root,DispatcherTimer Timer);
 readonly NotificationStack<Notice> notices=new();readonly Dictionary<Notice,ToastCard> toastCards=new();
 Window? toastHost;StackPanel? toastList;Button? dismissAll;
 public void Notify(string title,string text,JsonNode action)
 {
  if(disposed)return;
  var cloned=action.DeepClone();
  main.Dispatcher.BeginInvoke(()=>
  {
   if(disposed)return;
   var item=new Notice(title[..Math.Min(title.Length,1000)],text[..Math.Min(text.Length,8000)],cloned);
   if(notices.Push(item))PresentToast(item,true);
  });
 }
 void EnsureToastHost()
 {
  if(toastHost!=null)return;
  var root=new StackPanel();dismissAll=PixelButton(localize("Скрыть все уведомления"));dismissAll.FontFamily=MenuFont();dismissAll.FontSize=11;dismissAll.HorizontalAlignment=HorizontalAlignment.Right;dismissAll.Margin=new Thickness(0,0,0,8);dismissAll.Visibility=Visibility.Collapsed;dismissAll.Click+=(_,_)=>Clear();root.Children.Add(dismissAll);
  toastList=new StackPanel();root.Children.Add(toastList);
  var w=new Window{Width=Math.Min(340,SystemParameters.WorkArea.Width-24),SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.Manual,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,ShowActivated=false,Topmost=true,AllowsTransparency=true,Background=Brushes.Transparent,Content=root,UseLayoutRounding=true};toastHost=w;
  w.SizeChanged+=(_,_)=>PositionToasts();w.ContentRendered+=(_,_)=>{PositionToasts();PromoteToastZOrder();};w.Closed+=(_,_)=>{if(ReferenceEquals(toastHost,w)){toastHost=null;Clear();}};
 }
 void PositionToasts()
 {
  if(toastHost==null)return;
  var area=SystemParameters.WorkArea;
  double height=toastHost.ActualHeight;
  if(height<1&&toastHost.Content is UIElement content){content.Measure(new Size(toastHost.Width,double.PositiveInfinity));height=content.DesiredSize.Height;}
  if(height<1)height=96;
  toastHost.Left=Math.Max(area.Left+8,area.Right-toastHost.Width-16);
  toastHost.Top=Math.Max(area.Top+8,area.Bottom-height-16);
 }
 void PromoteToastZOrder()
 {
  if(toastHost==null)return;
  var hwnd=new WindowInteropHelper(toastHost).Handle;
  if(hwnd!=0)SetWindowPos(hwnd,HwndTopmost,0,0,0,0,SwpNomove|SwpNosize|SwpNoactivate|SwpShowwindow);
 }
 public static Func<string,string?>? CustomSoundResolver {get;set;}
 void PresentToast(Notice item,bool audible)
 {
  if(disposed||!notices.Visible.Contains(item))return;EnsureToastHost();
  var incomingCall=item.Action.Str("type")=="chat"&&item.Action["voiceCall"]?.GetValue<bool>()==true;
  var duration=TimeSpan.FromSeconds(incomingCall?15:7);
  var title=item.Action.Str("type") is "chat" or "friend"?item.Title:localize(item.Title);var body=item.Action.Str("type")=="chat"&&item.Action["systemMessage"]?.GetValue<bool>()!=true?item.Text:localize(item.Text);
  var content=NotificationContent(title[..Math.Min(title.Length,100)],body[..Math.Min(body.Length,160)],item.Action);var card=content.Root;card.Margin=new Thickness(0,0,0,8);
  var timer=new DispatcherTimer{Interval=duration};
  void Start(){timer.Start();if(SystemParameters.ClientAreaAnimation)((ScaleTransform)content.Lifetime.RenderTransform).BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(1,0,duration));}
  timer.Tick+=(_,_)=>DismissToast(item);card.MouseEnter+=(_,_)=>{timer.Stop();((ScaleTransform)content.Lifetime.RenderTransform).BeginAnimation(ScaleTransform.ScaleXProperty,null);};card.MouseLeave+=(_,_)=>{if(toastCards.ContainsKey(item))Start();};
  content.Close.Click+=(_,_)=>DismissToast(item);card.MouseLeftButtonUp+=(_,_)=>{if(content.Close.IsMouseOver)return;var action=item.Action;Clear();Show();open(action);};
  toastCards.Add(item,new(card,timer));toastList!.Children.Add(card);RefreshToastHeader();
  PositionToasts();
  if(!toastHost!.IsVisible)toastHost.Show();
  toastHost.UpdateLayout();
  PositionToasts();
  PromoteToastZOrder();
  main.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>{PositionToasts();PromoteToastZOrder();});
  if(SystemParameters.ClientAreaAnimation){card.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(180)));card.RenderTransform=new TranslateTransform();card.RenderTransform.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(12,0,TimeSpan.FromMilliseconds(180)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});}
  Start();if(audible){var customPath=CustomSoundResolver?.Invoke(incomingCall?"toast":"notification");var path=!string.IsNullOrEmpty(customPath)&&File.Exists(customPath)?customPath:(incomingCall?Path.Combine(AppContext.BaseDirectory,"Web","assets","sounds","toast.mp3"):Path.Combine(AppContext.BaseDirectory,"Web","assets","notification.mp3"));try{sound.Stop();sound.Open(new Uri(path));sound.Position=TimeSpan.Zero;sound.Volume=.75;sound.Play();}catch{}}
 }
 void DismissToast(Notice item)
 {
  if(!toastCards.Remove(item,out var card))return;card.Timer.Stop();toastList?.Children.Remove(card.Root);var next=notices.Dismiss(item);
  if(next!=null)PresentToast(next,false);else RefreshToastHeader();
  if(toastCards.Count==0){var host=toastHost;toastHost=null;toastList=null;dismissAll=null;host?.Close();}
 }
 void RefreshToastHeader(){if(dismissAll!=null)dismissAll.Visibility=toastCards.Count>=2?Visibility.Visible:Visibility.Collapsed;PositionToasts();}
 public void Clear()
 {
  notices.Clear();foreach(var card in toastCards.Values)card.Timer.Stop();toastCards.Clear();toastList?.Children.Clear();var host=toastHost;toastHost=null;toastList=null;dismissAll=null;host?.Close();sound.Stop();
 }
}
