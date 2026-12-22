using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Spectra.Prism;

public sealed class PrismMainWindow : Window
{
 readonly Store store;
 readonly GameService game;
 readonly Authentication auth;
 readonly InstanceArchive archives;
 readonly Action switchToSpectra;
 readonly Func<string,List<string>> getLogs;
 readonly Func<string,string,string,string,Task> openFeatureWindow;

 readonly ScrollViewer instanceScroll;
 readonly StackPanel groupsHost;
 readonly StackPanel wideBarHost;
 readonly TextBlock newsText;
 readonly ProgressBar progressBar;
 readonly TextBlock leftStatus;
 readonly TextBlock rightStatus;
 readonly TextBlock accountLabel;
 readonly HashSet<string> collapsedGroups=new(StringComparer.OrdinalIgnoreCase);
 readonly Dictionary<string,PrismInstanceWindow> openEditors=new(StringComparer.OrdinalIgnoreCase);

 string selectedId="";

 public PrismMainWindow(Store store,GameService game,Authentication auth,InstanceArchive archives,Func<string,List<string>> getLogs,Action switchToSpectra,Func<string,string,string,string,Task> openFeatureWindow)
 {
  this.store=store;
  this.game=game;
  this.auth=auth;
  this.archives=archives;
  this.getLogs=getLogs;
  this.switchToSpectra=switchToSpectra;
  this.openFeatureWindow=openFeatureWindow;

  Title="Spectra";
  Width=1040;
  Height=680;
  MinWidth=760;
  MinHeight=500;
  WindowStartupLocation=WindowStartupLocation.CenterScreen;
  Background=PrismUi.Bg;
  Foreground=PrismUi.Text;
  FontFamily=PrismUi.UiFont;
  PrismUi.ApplyDarkTitlebar(this);

  var root=new DockPanel{LastChildFill=true,Background=PrismUi.Canvas};

  // Top Qt Toolbar
  var toolbarBorder=new Border{Background=PrismUi.Toolbar,BorderBrush=PrismUi.Border,BorderThickness=new Thickness(0,0,0,1),Padding=new Thickness(6,4,8,4)};
  var toolbar=new DockPanel{LastChildFill=false};
  var leftTools=new StackPanel{Orientation=Orientation.Horizontal};
  var addBtn=PrismUi.FlatToolButton("＋","Добавить экземпляр",PrismUi.Green);
  addBtn.Click+=(_,_)=>OpenNewInstance();
  var versionsBtn=PrismUi.FlatToolButton("🎮","Версии",Brushes.LightGreen);
  versionsBtn.Click+=(_,_)=>_=openFeatureWindow("versions","","","Версии — Spectra");
  var discoverBtn=PrismUi.FlatToolButton("📦","Обзор",Brushes.Plum);
  discoverBtn.Click+=(_,_)=>_=openFeatureWindow("discover","","","Обзор — Spectra");
  var friendsBtn=PrismUi.FlatToolButton("👥","Друзья",Brushes.SkyBlue);
  friendsBtn.Click+=(_,_)=>_=openFeatureWindow("friends","","","Друзья и Чат — Spectra");
  var foldersBtn=PrismUi.FlatToolButton("📁","Папки ▾",Brushes.Khaki);
  foldersBtn.Click+=(_,_)=>OpenFoldersMenu(foldersBtn);
  var settingsBtn=PrismUi.FlatToolButton("⚙","Параметры",Brushes.LightSteelBlue);
  settingsBtn.Click+=(_,_)=>OpenSettings();
  var refreshBtn=PrismUi.FlatToolButton("↻","Обновить",Brushes.MediumAquamarine);
  refreshBtn.Click+=(_,_)=>RefreshAll();

  leftTools.Children.Add(addBtn);
  leftTools.Children.Add(versionsBtn);
  leftTools.Children.Add(discoverBtn);
  leftTools.Children.Add(friendsBtn);
  leftTools.Children.Add(foldersBtn);
  leftTools.Children.Add(settingsBtn);
  leftTools.Children.Add(refreshBtn);
  DockPanel.SetDock(leftTools,Dock.Left);
  toolbar.Children.Add(leftTools);

  var rightTools=new StackPanel{Orientation=Orientation.Horizontal};
  var spectraModeBtn=PrismUi.FlatToolButton("◈","Режим Spectra",Brushes.CornflowerBlue);
  spectraModeBtn.ToolTip="Переключиться обратно в интерфейс Spectra";
  spectraModeBtn.Click+=(_,_)=>switchToSpectra();
  accountLabel=new TextBlock{Text=auth.Profile?.Str("name")??"Аккаунт",VerticalAlignment=VerticalAlignment.Center,Foreground=PrismUi.Text,FontSize=12.5};
  var accSp=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  accSp.Children.Add(new TextBlock{Text="👤 ",Foreground=PrismUi.Green,FontSize=13,VerticalAlignment=VerticalAlignment.Center});
  accSp.Children.Add(accountLabel);
  var accBtn=new Button{Content=accSp,Height=30,Padding=new Thickness(9,0,10,0),Background=Brushes.Transparent,BorderBrush=Brushes.Transparent,BorderThickness=new Thickness(1),Cursor=Cursors.Hand};
  accBtn.Template=PrismUi.FlatTemplate(3);
  accBtn.MouseEnter+=(_,_)=>{accBtn.Background=PrismUi.Hover;accBtn.BorderBrush=PrismUi.BorderSoft;};
  accBtn.MouseLeave+=(_,_)=>{accBtn.Background=Brushes.Transparent;accBtn.BorderBrush=Brushes.Transparent;};
  accBtn.Click+=(_,_)=>_=openFeatureWindow("profile","","","Профиль — Spectra");
  rightTools.Children.Add(spectraModeBtn);
  rightTools.Children.Add(accBtn);
  DockPanel.SetDock(rightTools,Dock.Right);
  toolbar.Children.Add(rightTools);

  toolbarBorder.Child=toolbar;
  DockPanel.SetDock(toolbarBorder,Dock.Top);
  root.Children.Add(toolbarBorder);

  // Bottom 2-row StatusBar
  var bottomStack=new StackPanel();
  var newsBar=new Border{Background=PrismUi.Toolbar,BorderBrush=PrismUi.Border,BorderThickness=new Thickness(0,1,0,0),Padding=new Thickness(8,4,8,4)};
  var newsGrid=new Grid();
  newsGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  newsGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  newsText=new TextBlock{Text=$"Spectra · {BuildIdentity.Version}",Foreground=PrismUi.Muted,FontSize=12,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
  var newsBox=new Border{Background=PrismUi.Bg,BorderBrush=PrismUi.BorderSoft,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(2),Padding=new Thickness(8,3,8,3),Child=newsText};
  newsGrid.Children.Add(newsBox);
  progressBar=new ProgressBar{Width=180,Height=14,Margin=new Thickness(8,0,0,0),Minimum=0,Maximum=100,Visibility=Visibility.Collapsed,Foreground=PrismUi.Green,Background=PrismUi.Bg,BorderBrush=PrismUi.BorderSoft};
  Grid.SetColumn(progressBar,1);
  newsGrid.Children.Add(progressBar);
  newsBar.Child=newsGrid;
  bottomStack.Children.Add(newsBar);

  var statusBar=new Border{Background=PrismUi.Bg,BorderBrush=PrismUi.Border,BorderThickness=new Thickness(0,1,0,0),Padding=new Thickness(10,4,10,4)};
  var statusGrid=new Grid();
  statusGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  statusGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  leftStatus=new TextBlock{Foreground=PrismUi.Muted,FontSize=11.5,VerticalAlignment=VerticalAlignment.Center};
  rightStatus=new TextBlock{Foreground=PrismUi.Muted,FontSize=11.5,VerticalAlignment=VerticalAlignment.Center};
  Grid.SetColumn(rightStatus,1);
  statusGrid.Children.Add(leftStatus);
  statusGrid.Children.Add(rightStatus);
  statusBar.Child=statusGrid;
  bottomStack.Children.Add(statusBar);

  DockPanel.SetDock(bottomStack,Dock.Bottom);
  root.Children.Add(bottomStack);

  // Center + Right WideBar
  var mainGrid=new Grid();
  mainGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  mainGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(220)});

  groupsHost=new StackPanel{Margin=new Thickness(14,10,14,14)};
  instanceScroll=new ScrollViewer{Content=groupsHost,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=PrismUi.Canvas};
  mainGrid.Children.Add(instanceScroll);

  wideBarHost=new StackPanel{Margin=new Thickness(8,12,8,12)};
  var wideBarBorder=new Border{Background=PrismUi.Surface,BorderBrush=PrismUi.Border,BorderThickness=new Thickness(1,0,0,0),Child=new ScrollViewer{Content=wideBarHost,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
  Grid.SetColumn(wideBarBorder,1);
  mainGrid.Children.Add(wideBarBorder);

  root.Children.Add(mainGrid);
  Content=root;

  Closed+=(_,_)=>
  {
   foreach(var ed in openEditors.Values.ToArray())try{ed.Close();}catch{}
   openEditors.Clear();
  };

  RefreshAll();
 }

 public void OnGameEvent(string type,string instanceId,string message="",double percent=0)
 {
  Dispatcher.BeginInvoke(()=>
  {
   if(type=="progress")
   {
    newsText.Text=string.IsNullOrWhiteSpace(message)?$"Spectra · {BuildIdentity.Version}":message;
    progressBar.Visibility=percent>0&&percent<100?Visibility.Visible:Visibility.Collapsed;
    progressBar.Value=Math.Clamp(percent,0,100);
   }
   else if(type=="transferComplete")
   {
    progressBar.Visibility=Visibility.Collapsed;
    newsText.Text=$"Spectra · {BuildIdentity.Version}";
   }
   else if(type=="log"&&openEditors.TryGetValue(instanceId,out var ed))
   {
    ed.AppendLog(message);
   }
   else if(type is "started" or "exited")
   {
    RefreshAll();
    if(openEditors.TryGetValue(instanceId,out var editor))editor.SyncRunning();
   }
  });
 }

 public void RefreshAll()
 {
  accountLabel.Text=auth.Profile?.Str("name")??"Аккаунт";
  var list=store.Config.Instances;
  if(list.Count==0)selectedId="";
  else if(!list.Any(i=>i.Id==selectedId))selectedId=list[0].Id;

  groupsHost.Children.Clear();
  var allGroups=store.Config.InstanceGroups.Concat(list.Select(i=>i.Group).Where(g=>!string.IsNullOrWhiteSpace(g))).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

  void AddGroup(string label,string key,List<Instance> items)
  {
   var isCollapsed=collapsedGroups.Contains(key);
   var headerGrid=new Grid{Margin=new Thickness(0,4,0,8),Cursor=Cursors.Hand};
   headerGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
   headerGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
   var title=new TextBlock{Text=(isCollapsed?"▸ ":"⌄ ")+label,Foreground=PrismUi.Muted,FontSize=12.5,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0)};
   var line=new Border{Height=1,Background=PrismUi.BorderSoft,VerticalAlignment=VerticalAlignment.Center};
   Grid.SetColumn(line,1);
   headerGrid.Children.Add(title);
   headerGrid.Children.Add(line);
   headerGrid.MouseLeftButtonUp+=(_,_)=>{if(!collapsedGroups.Add(key))collapsedGroups.Remove(key);RefreshAll();};
   groupsHost.Children.Add(headerGrid);

   if(isCollapsed)return;
   var wrap=new WrapPanel{Margin=new Thickness(0,0,0,14)};
   foreach(var inst in items)wrap.Children.Add(CreateInstanceTile(inst));
   groupsHost.Children.Add(wrap);
  }

  foreach(var g in allGroups)
  {
   var items=list.Where(i=>string.Equals(i.Group,g,StringComparison.OrdinalIgnoreCase)).ToList();
   if(items.Count>0)AddGroup(g,g,items);
  }
  var ungrouped=list.Where(i=>string.IsNullOrWhiteSpace(i.Group)||!allGroups.Contains(i.Group,StringComparer.OrdinalIgnoreCase)).ToList();
  if(ungrouped.Count>0||groupsHost.Children.Count==0)
   AddGroup("Без группы","__ungrouped__",ungrouped);

  if(list.Count==0)
   groupsHost.Children.Add(new TextBlock{Text="Экземпляров пока нет. Нажмите «Добавить экземпляр» на верхней панели.",Foreground=PrismUi.Muted,Margin=new Thickness(6,12,6,6)});

  RenderWideBar();
  RenderStatusBar();
 }

 UIElement CreateInstanceTile(Instance inst)
 {
  var isSel=inst.Id==selectedId;
  var isRun=game.Running.ContainsKey(inst.Id);
  var tile=new Border{Width=112,Padding=new Thickness(4,6,4,6),Margin=new Thickness(0,0,10,10),Background=Brushes.Transparent,CornerRadius=new CornerRadius(3),Cursor=Cursors.Hand};
  var sp=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};

  var iconHost=new Grid{Width=64,Height=64,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,6)};
  var img=new Image{Source=PrismUi.LoadInstanceIcon(store,inst),Width=56,Height=56,Stretch=Stretch.Uniform};
  RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.NearestNeighbor);
  iconHost.Children.Add(img);
  if(isRun)
  {
   iconHost.Children.Add(new Border{Width=12,Height=12,CornerRadius=new CornerRadius(6),Background=PrismUi.Green,BorderBrush=PrismUi.Canvas,BorderThickness=new Thickness(2),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom});
  }
  sp.Children.Add(iconHost);

  var nameBorder=new Border{Background=isSel?PrismUi.Green:Brushes.Transparent,CornerRadius=new CornerRadius(2),Padding=new Thickness(6,2,6,2),HorizontalAlignment=HorizontalAlignment.Center};
  nameBorder.Child=new TextBlock{Text=inst.Name,Foreground=isSel?PrismUi.GreenInk:PrismUi.Text,FontSize=12.5,FontWeight=isSel?FontWeights.SemiBold:FontWeights.Normal,TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap,MaxWidth=104};
  sp.Children.Add(nameBorder);
  tile.Child=sp;

  tile.MouseEnter+=(_,_)=>{if(inst.Id!=selectedId)tile.Background=new SolidColorBrush(Color.FromArgb(18,255,255,255));};
  tile.MouseLeave+=(_,_)=>{tile.Background=Brushes.Transparent;};
  tile.MouseLeftButtonDown+=(_,e)=>
  {
   selectedId=inst.Id;
   RefreshAll();
   if(e.ClickCount==2)_=LaunchInstance(inst);
  };
  return tile;
 }

 void RenderWideBar()
 {
  wideBarHost.Children.Clear();
  var inst=store.Config.Instances.FirstOrDefault(i=>i.Id==selectedId);
  if(inst==null)
  {
   wideBarHost.Children.Add(new TextBlock{Text="Выберите экземпляр",Foreground=PrismUi.Muted,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,24,0,0)});
   return;
  }
  var isRunning=game.Running.ContainsKey(inst.Id);

  var icon=new Image{Source=PrismUi.LoadInstanceIcon(store,inst),Width=72,Height=72,Margin=new Thickness(0,4,0,8),HorizontalAlignment=HorizontalAlignment.Center};
  RenderOptions.SetBitmapScalingMode(icon,BitmapScalingMode.NearestNeighbor);
  wideBarHost.Children.Add(icon);
  wideBarHost.Children.Add(new TextBlock{Text=inst.Name,Foreground=PrismUi.Text,FontSize=13,FontWeight=FontWeights.SemiBold,TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4,0,4,14)});

  void AddAction(string glyph,string label,Brush color,Action onClick,bool enabled=true)
  {
   var b=PrismUi.FlatToolButton(glyph,label,color);
   b.IsEnabled=enabled;
   b.Click+=(_,_)=>onClick();
   wideBarHost.Children.Add(b);
  }
  void AddSep()=>wideBarHost.Children.Add(new Border{Height=1,Background=PrismUi.BorderSoft,Margin=new Thickness(4,5,4,5)});

  AddAction("▶","Запустить",PrismUi.Green,()=>_=LaunchInstance(inst),!isRunning);
  AddAction("✖","Остановить",Brushes.IndianRed,()=>{game.Stop(inst.Id);RefreshAll();},isRunning);
  AddAction("⚡","Мультиклиент",Brushes.Gold,()=>_=LaunchMulti(inst));
  AddSep();
  AddAction("📋","Изменить",Brushes.LightSkyBlue,()=>OpenInstanceEditor(inst));
  AddAction("✨",inst.AutoVanilla?"Автованилла (вкл)":"Сделать автованиллой",inst.AutoVanilla?PrismUi.Green:Brushes.Khaki,()=>{inst.AutoVanilla=!inst.AutoVanilla;store.Save();RefreshAll();});
  AddAction("🏷","Изменить группу",PrismUi.Green,()=>ChangeGroup(inst));
  AddAction("📁","Папка",Brushes.Khaki,()=>OpenFolder(store.Folder(inst)));
  AddAction("↗","Экспортировать",Brushes.MediumAquamarine,()=>ExportInstance(inst));
  AddAction("📑","Копировать",Brushes.LightGray,()=>CopyInstance(inst));
  AddAction("🗑","Удалить",Brushes.Salmon,()=>DeleteInstance(inst));
  AddAction("🔗","Создать ярлык",Brushes.SandyBrown,()=>CreateShortcut(inst));
 }

 void RenderStatusBar()
 {
  var snap=game.Playtime.Snapshot();
  var inst=store.Config.Instances.FirstOrDefault(i=>i.Id==selectedId);
  if(inst!=null)
  {
   var secs=snap.Items.FirstOrDefault(x=>x.Key=="instance:"+inst.Id)?.Seconds??0;
   leftStatus.Text=$"Minecraft {inst.Version} ({inst.Loader}), общее время игры: {PrismUi.FormatPlaytime(secs)}";
  }
  else leftStatus.Text="Готово";
  rightStatus.Text=$"Общее время игры: {PrismUi.FormatPlaytime(snap.TotalSeconds)}";
 }

 async Task LaunchInstance(Instance inst)
 {
  try
  {
   store.Config.SelectedInstance=inst.Id;
   store.Save();
   newsText.Text=$"Запуск {inst.Name}…";
   await game.Launch(inst.Id);
   RefreshAll();
  }
  catch(Exception ex)
  {
   MessageBox.Show(this,ex.Message,"Ошибка запуска",MessageBoxButton.OK,MessageBoxImage.Error);
   newsText.Text=$"Spectra · {BuildIdentity.Version}";
  }
 }

 async Task LaunchMulti(Instance inst)
 {
  try
  {
   newsText.Text=$"Мультизапуск {inst.Name}…";
   var profiles=store.Config.MultiClients.Count>0?store.Config.MultiClients.ToArray():Enumerable.Range(1,Math.Max(2,store.Config.MultiClientCount)).Select(n=>new MultiClientProfile{Name=(auth.Profile?.Str("name")??"Player")+"_"+n}).ToArray();
   await game.LaunchMany(inst.Id,profiles);
   RefreshAll();
  }
  catch(Exception ex){MessageBox.Show(this,ex.Message,"Ошибка мультизапуска",MessageBoxButton.OK,MessageBoxImage.Error);}
  finally{newsText.Text=$"Spectra · {BuildIdentity.Version}";}
 }

 void OpenInstanceEditor(Instance inst)
 {
  if(openEditors.TryGetValue(inst.Id,out var existing))
  {
   existing.Activate();
   return;
  }
  var win=new PrismInstanceWindow(store,game,inst,getLogs,RefreshAll,openFeatureWindow);
  openEditors[inst.Id]=win;
  win.Closed+=(_,_)=>openEditors.Remove(inst.Id);
  win.Show();
 }

 void OpenNewInstance()
 {
  var dlg=new PrismNewInstanceWindow(store,game,archives){Owner=this};
  if(dlg.ShowDialog()==true)RefreshAll();
 }

 void OpenSettings()
 {
  var dlg=new PrismSettingsWindow(store,switchToSpectra,()=>_=openFeatureWindow("settings","","","Все настройки — Spectra")){Owner=this};
  dlg.ShowDialog();
  RefreshAll();
 }

 void OpenFoldersMenu(Button anchor)
 {
  var menu=new ContextMenu{Background=PrismUi.Surface,Foreground=PrismUi.Text,BorderBrush=PrismUi.BorderSoft};
  void Add(string text,string path){var mi=new MenuItem{Header=text};mi.Click+=(_,_)=>OpenFolder(path);menu.Items.Add(mi);}
  Add("Папка экземпляров",Path.Combine(store.Root,"instances"));
  Add("Папка кэша (versions/libraries)",Path.Combine(store.Root,"cache"));
  Add("Корневая папка Spectra",store.Root);
  menu.PlacementTarget=anchor;
  menu.IsOpen=true;
 }

 static void OpenFolder(string path)
 {
  Directory.CreateDirectory(path);
  Process.Start(new ProcessStartInfo("explorer.exe",path){UseShellExecute=true});
 }

 void ChangeGroup(Instance inst)
 {
  var dlg=new Window{Title="Изменить группу",Width=360,Height=160,WindowStartupLocation=WindowStartupLocation.CenterOwner,Owner=this,Background=PrismUi.Surface,Foreground=PrismUi.Text,ResizeMode=ResizeMode.NoResize};
  PrismUi.ApplyDarkTitlebar(dlg);
  var sp=new StackPanel{Margin=new Thickness(16)};
  sp.Children.Add(new TextBlock{Text="Название группы (оставьте пустым для «Без группы»):",Margin=new Thickness(0,0,0,8),FontSize=12});
  var box=PrismUi.QtTextBox(inst.Group);
  sp.Children.Add(box);
  var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,14,0,0)};
  var ok=PrismUi.QtButton("ОК",true);
  var cancel=PrismUi.QtButton("Отмена");
  cancel.Margin=new Thickness(8,0,0,0);
  ok.Click+=(_,_)=>{var g=box.Text.Trim();inst.Group=g;if(!string.IsNullOrEmpty(g)&&!store.Config.InstanceGroups.Contains(g,StringComparer.OrdinalIgnoreCase))store.Config.InstanceGroups.Add(g);store.Save();dlg.DialogResult=true;};
  cancel.Click+=(_,_)=>dlg.DialogResult=false;
  row.Children.Add(ok);row.Children.Add(cancel);
  sp.Children.Add(row);
  dlg.Content=sp;
  if(dlg.ShowDialog()==true)RefreshAll();
 }

 async void ExportInstance(Instance inst)
 {
  var dlg=new Microsoft.Win32.SaveFileDialog{Filter="Prism Launcher (*.zip)|*.zip|Modrinth (*.mrpack)|*.mrpack|CurseForge (*.zip)|*.zip",FileName=inst.Name+".zip"};
  if(dlg.ShowDialog(this)!=true)return;
  var target=dlg.FilterIndex==2?"modrinth":dlg.FilterIndex==3?"curseforge":"prism";
  try
  {
   newsText.Text=$"Экспорт {inst.Name}…";
   await archives.Export(inst.Id,dlg.FileName,false,target,allowRunning:true);
   MessageBox.Show(this,"Сборка успешно экспортирована!","Экспорт",MessageBoxButton.OK,MessageBoxImage.Information);
  }
  catch(Exception ex){MessageBox.Show(this,ex.Message,"Ошибка экспорта",MessageBoxButton.OK,MessageBoxImage.Error);}
  finally{newsText.Text=$"Spectra Prism · {BuildIdentity.Version}";}
 }

 void CopyInstance(Instance inst)
 {
  try
  {
   var d=new System.Text.Json.Nodes.JsonObject{["sourceId"]=inst.Id,["name"]=inst.Name+" (копия)",["group"]=inst.Group,["copyPlaytime"]=true,["copySaves"]=true,["copyOptions"]=true,["copyResources"]=true,["copyScreenshots"]=true,["copyShaders"]=true,["copyServers"]=true,["copyMods"]=true};
   InstanceTools.CopyInstance(store,game,d);
   RefreshAll();
   MessageBox.Show(this,"Экземпляр скопирован.","Копировать",MessageBoxButton.OK,MessageBoxImage.Information);
  }
  catch(Exception ex){MessageBox.Show(this,ex.Message,"Ошибка",MessageBoxButton.OK,MessageBoxImage.Error);}
 }

 void DeleteInstance(Instance inst)
 {
  if(MessageBox.Show(this,$"Удалить экземпляр «{inst.Name}» и все его файлы?","Удалить",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
  try
  {
   if(game.Running.ContainsKey(inst.Id))throw new IOException("Закройте Minecraft перед удалением");
   store.Config.Instances.RemoveAll(x=>x.Id==inst.Id);
   store.Save();
   var dir=Path.Combine(store.Root,"instances",inst.Id);
   if(Directory.Exists(dir))Directory.Delete(dir,true);
   selectedId="";
   RefreshAll();
  }
  catch(Exception ex){MessageBox.Show(this,ex.Message,"Ошибка",MessageBoxButton.OK,MessageBoxImage.Error);}
 }

 void CreateShortcut(Instance inst)
 {
  try
  {
   var d=new System.Text.Json.Nodes.JsonObject{["instanceId"]=inst.Id,["location"]="desktop",["name"]=inst.Name};
   var path=InstanceTools.CreateShortcut(store,d,this);
   if(!string.IsNullOrEmpty(path))MessageBox.Show(this,"Ярлык создан:\n"+path,"Создать ярлык",MessageBoxButton.OK,MessageBoxImage.Information);
  }
  catch(Exception ex){MessageBox.Show(this,ex.Message,"Ошибка",MessageBoxButton.OK,MessageBoxImage.Error);}
 }
}
