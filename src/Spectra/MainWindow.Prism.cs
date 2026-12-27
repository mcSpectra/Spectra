using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Spectra;

public partial class MainWindow
{
 CoreWebView2Environment? webEnv;
 readonly List<(Window Win,CoreWebView2 Core)> prismChildren=[];
 Spectra.Prism.PrismMainWindow? prismMain;
 bool exitingPrismToSpectra;
 readonly Dictionary<string,List<string>> nativePrismLogs=new(StringComparer.OrdinalIgnoreCase);

 bool IsPrismThemeConfigured()
 {
  try{return JsonNode.Parse(store.Config.AppearanceJson)?.Str("theme")=="prism";}
  catch{return false;}
 }

 void RecordNativePrismEvent(string? kind,object data)
 {
  if(string.IsNullOrEmpty(kind))return;
  if(kind=="log")
  {
   var id=data.GetType().GetProperty("instanceId")?.GetValue(data)?.ToString()??"";
   var line=data.GetType().GetProperty("line")?.GetValue(data)?.ToString()??"";
   if(!string.IsNullOrEmpty(id))
   {
    lock(nativePrismLogs)
    {
     if(!nativePrismLogs.TryGetValue(id,out var list))nativePrismLogs[id]=list=[];
     list.Add(line);
     if(list.Count>2000)list.RemoveRange(0,list.Count-2000);
    }
    prismMain?.OnGameEvent("log",id,line);
   }
  }
  else if(kind=="progress")
  {
   var msg=data.GetType().GetProperty("message")?.GetValue(data)?.ToString()??"";
   var pct=Convert.ToDouble(data.GetType().GetProperty("percent")?.GetValue(data)??0);
   prismMain?.OnGameEvent("progress","",msg,pct);
  }
  else if(kind is "transferComplete" or "started" or "exited")
  {
   var id=data.GetType().GetProperty("instanceId")?.GetValue(data)?.ToString()??"";
   prismMain?.OnGameEvent(kind,id);
  }
 }

 void EnterNativePrismMode()
 {
  if(prismMain!=null)
  {
   prismMain.Show();
   if(prismMain.WindowState==WindowState.Minimized)prismMain.WindowState=WindowState.Normal;
   prismMain.Activate();
   Hide();
   return;
  }
  prismMain=new Spectra.Prism.PrismMainWindow(
   store,game,auth,archives,
   id=>{lock(nativePrismLogs)return nativePrismLogs.TryGetValue(id,out var l)?[..l]:[];},
   ExitNativePrismMode,
   (m,id,t,ti)=>OpenPrismChildWindow(m,id,t,ti)
  );
  prismMain.Closed+=(_,_)=>
  {
   var back=exitingPrismToSpectra;
   prismMain=null;
   if(!back&&!IsVisible)
   {
    socialDesktop.Dispose();
    Application.Current.Shutdown();
   }
  };
  Hide();
  prismMain.Show();
  prismMain.Activate();
 }

 void ExitNativePrismMode()
 {
  try
  {
   var obj=JsonNode.Parse(store.Config.AppearanceJson)?.AsObject()??new JsonObject();
   obj["theme"]="dark";
   store.Config.AppearanceJson=obj.ToJsonString();
   store.Save();
  }
  catch{}
  exitingPrismToSpectra=true;
  try{prismMain?.Close();}finally{exitingPrismToSpectra=false;}
  Show();
  if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
  Activate();
  if(Browser.CoreWebView2!=null)
  {
   var payload=JsonSerializer.Serialize(new{type="prismSyncState",state=State()},Store.Json);
   Browser.CoreWebView2.PostWebMessageAsJson(payload);
  }
 }

 void BroadcastToChildren(string json)
 {
  foreach(var (_,core) in prismChildren.ToArray())
   try{core.PostWebMessageAsJson(json);}catch{}
 }

 async Task OpenPrismChildWindow(string mode,string instanceId,string tab,string title,string player="")
 {
  if(webEnv==null)throw new IOException("WebView2 ещё не инициализирован");
  var win=new Window
  {
   Title=string.IsNullOrWhiteSpace(title)?"Spectra":title,
   Width=mode=="settings"?1020:980,
   Height=mode=="settings"?700:660,
   MinWidth=700,
   MinHeight=460,
   Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#232323")),
   WindowStartupLocation=WindowStartupLocation.CenterScreen,
   ShowInTaskbar=true
  };
  Spectra.Prism.PrismUi.ApplyDarkTitlebar(win);
  var view=new WebView2{DefaultBackgroundColor=System.Drawing.Color.FromArgb(255,35,35,35)};
  win.Content=view;
  win.Show();
  await view.EnsureCoreWebView2Async(webEnv);
  var core=view.CoreWebView2;
  core.Settings.AreBrowserAcceleratorKeysEnabled=false;
  core.Settings.AreDefaultContextMenusEnabled=false;
  core.Settings.AreDevToolsEnabled=false;
  core.Settings.IsStatusBarEnabled=false;
  core.Settings.IsZoomControlEnabled=false;
  view.ZoomFactor=Math.Clamp(store.Config.InterfaceScale,0.65,1.5);
  core.SetVirtualHostNameToFolderMapping("app.spectra.local",Path.Combine(AppContext.BaseDirectory,"Web"),CoreWebView2HostResourceAccessKind.DenyCors);
  core.SetVirtualHostNameToFolderMapping("data.spectra.local",store.Root,CoreWebView2HostResourceAccessKind.DenyCors);
  core.AddWebResourceRequestedFilter("https://data.spectra.local/*",CoreWebView2WebResourceContext.All);
  core.WebResourceRequested+=(_,e)=>{if(!Uri.TryCreate(e.Request.Uri,UriKind.Absolute,out var reqUri)||!SecurityGuard.IsAllowedDataAssetPath(reqUri.AbsolutePath))e.Response=core.Environment.CreateWebResourceResponse(null,403,"Forbidden","");};
  core.SetVirtualHostNameToFolderMapping("skins.spectra.local",Path.Combine(store.Root,"skins"),CoreWebView2HostResourceAccessKind.Allow);
  core.SetVirtualHostNameToFolderMapping("media.spectra.local",mediaLibrary.Root,CoreWebView2HostResourceAccessKind.Allow);
  core.SetVirtualHostNameToFolderMapping("fonts.spectra.local",Path.Combine(store.Root,"fonts"),CoreWebView2HostResourceAccessKind.Allow);
  core.NavigationStarting+=(_,e)=>{if(!e.Uri.StartsWith("https://app.spectra.local/",StringComparison.OrdinalIgnoreCase))e.Cancel=true;};
  core.NewWindowRequested+=(_,e)=>e.Handled=true;
  core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;

  var entry=(win,core);
  prismChildren.Add(entry);
  win.Closed+=(_,_)=>{prismChildren.Remove(entry);try{view.Dispose();}catch{}};

  core.WebMessageReceived+=async(_,e)=>
  {
   if(!e.Source.StartsWith("https://app.spectra.local/",StringComparison.OrdinalIgnoreCase))return;
   string reqId="";bool mutating=false;
   try
   {
    var message=JsonNode.Parse(e.WebMessageAsJson)!;
    reqId=message.Str("id");
    var action=message.Str("action");
    var d=message["data"]??new JsonObject();
    if(action=="window"&&d.Str("command")=="close"){win.Close();return;}
    if(action is "systemSound" or "appearance" or "preferences" or "settings" or "uiScale" or "friendsSettings" or "copyInstance" or "replaceMinecraftJar" or "addContentFiles" or "applyContentUpdates" or "saveInstanceGroups" or "setInstanceGroup" or "migrateInstanceContent" or "setVersionAutoVanilla" or "toggleAutoVanilla" or "contentDownload" or "contentImport" or "bedrockContentDelete" or "installVersion" or "deleteVersion" or "launchMany" or "launch" or "launchTarget" or "joinFriend" or "install" or "installManual" or "installPack" or "importPack" or "importInstance" or "exportInstance" or "saveInstance" or "deleteInstance" or "enableFiles" or "deleteFiles" or "toggle" or "serverAction" or "worldAction"){await libraryMutation.WaitAsync();mutating=true;}
    Net.ProgressSink.Value=Emit;
    var result=await Handle(action,d);
    core.PostWebMessageAsJson(JsonSerializer.Serialize(new{type="reply",id=reqId,ok=true,result},Store.Json));
    if(action=="appearance"&&d.Str("theme")!="prism")
    {
     if(prismMain!=null){exitingPrismToSpectra=true;try{prismMain.Close();}catch{}finally{exitingPrismToSpectra=false;}}
     foreach(var (childWin,_) in prismChildren.ToArray())try{childWin.Close();}catch{}
     Show();
     if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
     Activate();
     if(Browser.CoreWebView2!=null)
      Browser.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new{type="prismExitToSettings",state=State()},Store.Json));
    }
    else if(mutating&&Browser.CoreWebView2!=null)
     Browser.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new{type="prismSyncState",state=State()},Store.Json));
   }
   catch(Exception ex)
   {
    try{core.PostWebMessageAsJson(JsonSerializer.Serialize(new{type="reply",id=reqId,ok=false,error=localization.Text(ex.Message)},Store.Json));}catch{}
   }
   finally{if(mutating)libraryMutation.Release();}
  };

  var url=$"https://app.spectra.local/index.html?prismWindow={Uri.EscapeDataString(mode)}&instanceId={Uri.EscapeDataString(instanceId)}&tab={Uri.EscapeDataString(tab)}&player={Uri.EscapeDataString(player)}";
  core.Navigate(url);
 }
}
