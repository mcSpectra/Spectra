using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Spectra.Prism;

public sealed class PrismInstanceWindow : Window
{
 readonly Store store;
 readonly GameService game;
 readonly Instance inst;
 readonly Func<string,List<string>> getLogs;
 readonly Action onChanged;
 readonly Func<string,string,string,string,Task> openFeatureWindow;

 readonly StackPanel sidebar;
 readonly ContentControl pageHost;
 readonly Button launchBtn;
 readonly Button stopBtn;
 TextBox? liveLogBox;
 bool autoScrollLog=true;
 string activeTab="logs";

 static readonly (string Id,string Label,string Glyph)[] Pages=
 [
  ("logs","Журнал Minecraft","📖"),
  ("version","Версия","🟩"),
  ("mods","Моды","★"),
  ("resources","Наборы ресурсов","💼"),
  ("shaders","Наборы шейдеров","◈"),
  ("notes","Заметки","📝"),
  ("worlds","Миры","🌐"),
  ("servers","Серверы","🖥"),
  ("screenshots","Снимки экрана","🖼"),
  ("settings","Параметры","⚙")
 ];

 public PrismInstanceWindow(Store store,GameService game,Instance inst,Func<string,List<string>> getLogs,Action onChanged,Func<string,string,string,string,Task> openFeatureWindow)
 {
  this.store=store;
  this.game=game;
  this.inst=inst;
  this.getLogs=getLogs;
  this.onChanged=onChanged;
  this.openFeatureWindow=openFeatureWindow;

  Title=$"Окно консоли для {inst.Name} - Spectra";
  Width=940;
  Height=630;
  MinWidth=680;
  MinHeight=460;
  WindowStartupLocation=WindowStartupLocation.CenterScreen;
  Background=PrismUi.Bg;
  Foreground=PrismUi.Text;
  FontFamily=PrismUi.UiFont;
  PrismUi.ApplyDarkTitlebar(this);

  var root=new DockPanel{LastChildFill=true,Background=PrismUi.Bg};

  // Bottom action bar (Screenshot 2: Справка | spacer | Запустить | Остановить | Закрыть)
  var footerBorder=new Border{Background=PrismUi.Toolbar,BorderBrush=PrismUi.Border,BorderThickness=new Thickness(0,1,0,0),Padding=new Thickness(10,8,10,8)};
  var footer=new DockPanel{LastChildFill=false};
  var helpBtn=PrismUi.QtButton("Справка",false,86);
  helpBtn.Click+=(_,_)=>MessageBox.Show(this,$"Экземпляр: {inst.Name}\nMinecraft: {inst.Version}\nЗагрузчик: {inst.Loader} {inst.LoaderVersion}\nПапка: {store.Folder(inst)}","Справка",MessageBoxButton.OK,MessageBoxImage.Information);
  DockPanel.SetDock(helpBtn,Dock.Left);
  footer.Children.Add(helpBtn);

  var rightBtns=new StackPanel{Orientation=Orientation.Horizontal};
  launchBtn=PrismUi.QtButton("Запустить",false,96);
  launchBtn.Click+=(_,_)=>_=LaunchAsync();
  stopBtn=PrismUi.QtButton("Остановить",false,100);
  stopBtn.Margin=new Thickness(8,0,0,0);
  stopBtn.Click+=(_,_)=>{game.Stop(inst.Id);SyncRunning();onChanged();};
  var closeBtn=PrismUi.QtButton("Закрыть",false,86);
  closeBtn.Margin=new Thickness(8,0,0,0);
  closeBtn.Click+=(_,_)=>Close();
  rightBtns.Children.Add(launchBtn);
  rightBtns.Children.Add(stopBtn);
  rightBtns.Children.Add(closeBtn);
  DockPanel.SetDock(rightBtns,Dock.Right);
  footer.Children.Add(rightBtns);
  footerBorder.Child=footer;
  DockPanel.SetDock(footerBorder,Dock.Bottom);
  root.Children.Add(footerBorder);

  // Main split: Left Sidebar (196px) + Right Content
  var split=new Grid();
  split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(196)});
  split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});

  sidebar=new StackPanel{Margin=new Thickness(4,6,4,6)};
  var sideBorder=new Border{Background=PrismUi.Canvas,BorderBrush=PrismUi.Border,BorderThickness=new Thickness(0,0,1,0),Child=new ScrollViewer{Content=sidebar,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
  split.Children.Add(sideBorder);

  pageHost=new ContentControl{Margin=new Thickness(14,12,14,12)};
  Grid.SetColumn(pageHost,1);
  split.Children.Add(pageHost);

  root.Children.Add(split);
  Content=root;

  SyncRunning();
  RenderSidebar();
  ShowTab("logs");
 }

 public void SyncRunning()
 {
  var running=game.Running.ContainsKey(inst.Id);
  launchBtn.IsEnabled=!running;
  stopBtn.IsEnabled=running;
 }

 public void AppendLog(string line)
 {
  if(liveLogBox==null)return;
  liveLogBox.AppendText(line+Environment.NewLine);
  if(autoScrollLog)liveLogBox.ScrollToEnd();
 }

 async Task LaunchAsync()
 {
  try
  {
   launchBtn.IsEnabled=false;
   await game.Launch(inst.Id);
   SyncRunning();
   onChanged();
  }
  catch(Exception ex){MessageBox.Show(this,ex.Message,"Ошибка запуска",MessageBoxButton.OK,MessageBoxImage.Error);SyncRunning();}
 }

 void RenderSidebar()
 {
  sidebar.Children.Clear();
  foreach(var (id,label,glyph) in Pages)
  {
   var isActive=id==activeTab;
   var sp=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
   sp.Children.Add(new TextBlock{Text=glyph,Width=22,FontSize=14,Foreground=isActive?PrismUi.GreenInk:PrismUi.Green,VerticalAlignment=VerticalAlignment.Center});
   sp.Children.Add(new TextBlock{Text=label,FontSize=13,FontWeight=isActive?FontWeights.SemiBold:FontWeights.Normal,Foreground=isActive?PrismUi.GreenInk:PrismUi.Text,VerticalAlignment=VerticalAlignment.Center});
   var b=new Button
   {
    Content=sp,
    Height=34,
    Padding=new Thickness(10,0,8,0),
    Margin=new Thickness(0,1,0,1),
    Background=isActive?PrismUi.Green:Brushes.Transparent,
    BorderThickness=new Thickness(0),
    HorizontalContentAlignment=HorizontalAlignment.Left,
    Cursor=Cursors.Hand
   };
   b.Template=PrismUi.FlatTemplate(3);
   if(!isActive)
   {
    b.MouseEnter+=(_,_)=>b.Background=PrismUi.Hover;
    b.MouseLeave+=(_,_)=>b.Background=Brushes.Transparent;
   }
   b.Click+=(_,_)=>ShowTab(id);
   sidebar.Children.Add(b);
  }
 }

 void ShowTab(string tab)
 {
  activeTab=tab;
  liveLogBox=null;
  RenderSidebar();
  pageHost.Content=tab switch
  {
   "logs"=>BuildLogsPage(),
   "version"=>BuildVersionPage(),
   "mods"=>BuildContentFolderPage("Моды","mods"),
   "resources"=>BuildContentFolderPage("Наборы ресурсов","resourcepacks"),
   "shaders"=>BuildContentFolderPage("Наборы шейдеров","shaderpacks"),
   "notes"=>BuildNotesPage(),
   "worlds"=>BuildWorldsPage(),
   "servers"=>BuildServersPage(),
   "screenshots"=>BuildScreenshotsPage(),
   "settings"=>BuildSettingsPage(),
   _=>BuildLogsPage()
  };
 }

 UIElement BuildLogsPage()
 {
  var dock=new DockPanel{LastChildFill=true};
  var top=new StackPanel{Margin=new Thickness(0,0,0,8)};
  top.Children.Add(new TextBlock{Text="Журнал Minecraft",FontSize=16,FontWeight=FontWeights.Bold,Foreground=PrismUi.Text,Margin=new Thickness(0,0,0,8)});
  var controls=new DockPanel{LastChildFill=false};
  var checks=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  var keepScroll=new CheckBox{Content="Продолжать обновление",IsChecked=autoScrollLog,Foreground=PrismUi.Text,Margin=new Thickness(0,0,14,0)};
  keepScroll.Checked+=(_,_)=>autoScrollLog=true;
  keepScroll.Unchecked+=(_,_)=>autoScrollLog=false;
  var wrap=new CheckBox{Content="Перенос строк",IsChecked=true,Foreground=PrismUi.Text};
  checks.Children.Add(keepScroll);
  checks.Children.Add(wrap);
  DockPanel.SetDock(checks,Dock.Left);
  controls.Children.Add(checks);

  var btns=new StackPanel{Orientation=Orientation.Horizontal};
  var copyBtn=PrismUi.QtButton("Копировать",false,90);
  var clearBtn=PrismUi.QtButton("Очистить",false,86);
  clearBtn.Margin=new Thickness(6,0,0,0);
  btns.Children.Add(copyBtn);
  btns.Children.Add(clearBtn);
  DockPanel.SetDock(btns,Dock.Right);
  controls.Children.Add(btns);
  top.Children.Add(controls);
  DockPanel.SetDock(top,Dock.Top);
  dock.Children.Add(top);

  // Search bar at bottom of log pane (Screenshot 2)
  var searchRow=new DockPanel{Margin=new Thickness(0,8,0,0)};
  var findBtn=PrismUi.QtButton("Найти",false,76);
  findBtn.Margin=new Thickness(6,0,0,0);
  DockPanel.SetDock(findBtn,Dock.Right);
  var searchBox=PrismUi.QtTextBox("","Поиск в журнале…");
  searchRow.Children.Add(findBtn);
  searchRow.Children.Add(searchBox);
  DockPanel.SetDock(searchRow,Dock.Bottom);
  dock.Children.Add(searchRow);

  var logBox=new TextBox
  {
   IsReadOnly=true,
   AcceptsReturn=true,
   TextWrapping=TextWrapping.Wrap,
   VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
   HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
   Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1e1e1e")),
   Foreground=PrismUi.Text,
   BorderBrush=PrismUi.BorderSoft,
   BorderThickness=new Thickness(1),
   FontFamily=PrismUi.MonoFont,
   FontSize=12,
   Padding=new Thickness(8),
   Text=string.Join(Environment.NewLine,getLogs(inst.Id))
  };
  liveLogBox=logBox;
  wrap.Checked+=(_,_)=>logBox.TextWrapping=TextWrapping.Wrap;
  wrap.Unchecked+=(_,_)=>logBox.TextWrapping=TextWrapping.NoWrap;
  copyBtn.Click+=(_,_)=>{try{Clipboard.SetText(logBox.Text);}catch{}};
  clearBtn.Click+=(_,_)=>{logBox.Clear();};
  findBtn.Click+=(_,_)=>
  {
   var q=searchBox.Text;if(string.IsNullOrEmpty(q))return;
   var idx=logBox.Text.IndexOf(q,Math.Min(logBox.Text.Length,logBox.SelectionStart+logBox.SelectionLength),StringComparison.OrdinalIgnoreCase);
   if(idx<0)idx=logBox.Text.IndexOf(q,0,StringComparison.OrdinalIgnoreCase);
   if(idx>=0){logBox.Focus();logBox.Select(idx,q.Length);}
  };
  dock.Children.Add(logBox);
  return dock;
 }

 UIElement BuildVersionPage()
 {
  var sp=new StackPanel();
  sp.Children.Add(new TextBlock{Text="Версия и компоненты",FontSize=16,FontWeight=FontWeights.Bold,Margin=new Thickness(0,0,0,12)});
  var list=new ListBox{Background=PrismUi.Canvas,Foreground=PrismUi.Text,BorderBrush=PrismUi.BorderSoft,Margin=new Thickness(0,0,0,12),MinHeight=200};
  list.Items.Add($"✓  Minecraft{(string.IsNullOrEmpty(inst.CustomJar)?"":" (Custom JAR)")} — {inst.Version}");
  if(inst.Loader!="vanilla")list.Items.Add($"✓  {inst.Loader} Loader — {inst.LoaderVersion}");
  list.Items.Add("↳  LWJGL и библиотеки — Из манифеста Mojang");
  sp.Children.Add(list);

  var row=new WrapPanel();
  var openDir=PrismUi.QtButton("Открыть .minecraft",false,140);
  openDir.Margin=new Thickness(0,0,8,8);
  openDir.Click+=(_,_)=>{var d=store.Folder(inst);Directory.CreateDirectory(d);Process.Start(new ProcessStartInfo("explorer.exe",d){UseShellExecute=true});};
  var jarBtn=PrismUi.QtButton(string.IsNullOrEmpty(inst.CustomJar)?"Заменить minecraft.jar":"Заменить minecraft.jar (активен)",false,180);
  jarBtn.Margin=new Thickness(0,0,8,8);
  jarBtn.Click+=(_,_)=>
  {
   if(InstanceTools.ReplaceMinecraftJar(store,game,inst.Id,this,false))
   {
    ShowTab("version");
    onChanged();
   }
  };
  row.Children.Add(openDir);
  row.Children.Add(jarBtn);
  if(!string.IsNullOrEmpty(inst.CustomJar))
  {
   var resetJar=PrismUi.QtButton("Сбросить JAR",false,110);
   resetJar.Margin=new Thickness(0,0,8,8);
   resetJar.Click+=(_,_)=>{if(InstanceTools.ReplaceMinecraftJar(store,game,inst.Id,this,true)){ShowTab("version");onChanged();}};
   row.Children.Add(resetJar);
  }
  sp.Children.Add(row);
  return sp;
 }

 UIElement BuildContentFolderPage(string title,string subfolder)
 {
  var folder=Path.Combine(store.Folder(inst),subfolder);
  Directory.CreateDirectory(folder);
  var dock=new DockPanel{LastChildFill=true};

  var head=new DockPanel{Margin=new Thickness(0,0,0,10),LastChildFill=false};
  var titleTb=new TextBlock{Text=title,FontSize=16,FontWeight=FontWeights.Bold,VerticalAlignment=VerticalAlignment.Center};
  DockPanel.SetDock(titleTb,Dock.Left);
  head.Children.Add(titleTb);

  var actions=new StackPanel{Orientation=Orientation.Horizontal};
  var kind=subfolder=="mods"?"mods":subfolder=="resourcepacks"?"resources":"shaders";
  var catalogBtn=PrismUi.QtButton("⬇ Каталог",true,96);
  catalogBtn.Click+=(_,_)=>_=openFeatureWindow("editor",inst.Id,kind,$"{title} ({inst.Name}) — Spectra");
  var addBtn=PrismUi.QtButton("＋ Файл",false,84);
  addBtn.Margin=new Thickness(6,0,0,0);
  var openBtn=PrismUi.QtButton("Папка",false,74);
  openBtn.Margin=new Thickness(6,0,0,0);
  var delBtn=PrismUi.QtButton("Удалить",false,78);
  delBtn.Margin=new Thickness(6,0,0,0);
  actions.Children.Add(catalogBtn);
  actions.Children.Add(addBtn);
  actions.Children.Add(openBtn);
  actions.Children.Add(delBtn);
  DockPanel.SetDock(actions,Dock.Right);
  head.Children.Add(actions);
  DockPanel.SetDock(head,Dock.Top);
  dock.Children.Add(head);

  var list=new ListBox{Background=PrismUi.Canvas,Foreground=PrismUi.Text,BorderBrush=PrismUi.BorderSoft};
  var files=new List<string>();

  void Reload()
  {
   list.Items.Clear();
   files.Clear();
   if(!Directory.Exists(folder))return;
   foreach(var f in Directory.EnumerateFiles(folder).OrderBy(x=>Path.GetFileName(x)))
   {
    var name=Path.GetFileName(f);
    var enabled=!name.EndsWith(".disabled",StringComparison.OrdinalIgnoreCase);
    files.Add(f);
    var cb=new CheckBox{IsChecked=enabled,Content=enabled?name:name[..^9]+" (отключён)",Foreground=enabled?PrismUi.Text:PrismUi.Muted,FontSize=12.5};
    var filePath=f;
    cb.Click+=(_,_)=>
    {
     try
     {
      var target=cb.IsChecked==true?(filePath.EndsWith(".disabled",StringComparison.OrdinalIgnoreCase)?filePath[..^9]:filePath):(filePath.EndsWith(".disabled",StringComparison.OrdinalIgnoreCase)?filePath:filePath+".disabled");
      if(target!=filePath)File.Move(filePath,target,true);
      Reload();
     }
     catch(Exception ex){MessageBox.Show(this,ex.Message,"Ошибка",MessageBoxButton.OK,MessageBoxImage.Error);}
    };
    list.Items.Add(cb);
   }
  }

  addBtn.Click+=(_,_)=>
  {
   var dlg=new Microsoft.Win32.OpenFileDialog{Multiselect=true,Filter=subfolder=="mods"?"Моды (*.jar;*.zip)|*.jar;*.zip|Все файлы|*.*":"Архивы (*.zip)|*.zip|Все файлы|*.*"};
   if(dlg.ShowDialog(this)!=true)return;
   foreach(var src in dlg.FileNames)File.Copy(src,Path.Combine(folder,Path.GetFileName(src)),true);
   Reload();
  };
  openBtn.Click+=(_,_)=>Process.Start(new ProcessStartInfo("explorer.exe",folder){UseShellExecute=true});
  delBtn.Click+=(_,_)=>
  {
   if(list.SelectedIndex<0||list.SelectedIndex>=files.Count)return;
   var p=files[list.SelectedIndex];
   if(MessageBox.Show(this,$"Удалить «{Path.GetFileName(p)}»?","Удалить",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
   try{File.Delete(p);Reload();}catch(Exception ex){MessageBox.Show(this,ex.Message,"Ошибка",MessageBoxButton.OK,MessageBoxImage.Error);}
  };

  Reload();
  dock.Children.Add(list);
  return dock;
 }

 UIElement BuildNotesPage()
 {
  var notesPath=Path.Combine(Path.GetDirectoryName(store.Folder(inst))!,"notes.txt");
  var dock=new DockPanel{LastChildFill=true};
  var head=new DockPanel{Margin=new Thickness(0,0,0,8),LastChildFill=false};
  var tb=new TextBlock{Text="Заметки экземпляра",FontSize=16,FontWeight=FontWeights.Bold};
  DockPanel.SetDock(tb,Dock.Left);
  var saveBtn=PrismUi.QtButton("Сохранить",true,96);
  DockPanel.SetDock(saveBtn,Dock.Right);
  head.Children.Add(tb);head.Children.Add(saveBtn);
  DockPanel.SetDock(head,Dock.Top);
  dock.Children.Add(head);

  var box=new TextBox
  {
   AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
   Background=PrismUi.Canvas,Foreground=PrismUi.Text,CaretBrush=PrismUi.Text,BorderBrush=PrismUi.BorderSoft,Padding=new Thickness(8),
   Text=File.Exists(notesPath)?File.ReadAllText(notesPath):""
  };
  saveBtn.Click+=(_,_)=>{File.WriteAllText(notesPath,box.Text);MessageBox.Show(this,"Заметки сохранены.","Заметки",MessageBoxButton.OK,MessageBoxImage.Information);};
  dock.Children.Add(box);
  return dock;
 }

 UIElement BuildWorldsPage()
 {
  var savesDir=Path.Combine(store.Folder(inst),"saves");
  Directory.CreateDirectory(savesDir);
  var dock=new DockPanel{LastChildFill=true};
  var head=new DockPanel{Margin=new Thickness(0,0,0,10),LastChildFill=false};
  var tb=new TextBlock{Text="Миры",FontSize=16,FontWeight=FontWeights.Bold};
  DockPanel.SetDock(tb,Dock.Left);
  var openBtn=PrismUi.QtButton("Открыть папку saves",false,150);
  DockPanel.SetDock(openBtn,Dock.Right);
  head.Children.Add(tb);head.Children.Add(openBtn);
  DockPanel.SetDock(head,Dock.Top);
  dock.Children.Add(head);
  openBtn.Click+=(_,_)=>Process.Start(new ProcessStartInfo("explorer.exe",savesDir){UseShellExecute=true});

  var list=new ListBox{Background=PrismUi.Canvas,Foreground=PrismUi.Text,BorderBrush=PrismUi.BorderSoft};
  foreach(var d in Directory.EnumerateDirectories(savesDir).OrderBy(Path.GetFileName))
   list.Items.Add("🌐  "+Path.GetFileName(d));
  dock.Children.Add(list);
  return dock;
 }

 UIElement BuildServersPage()
 {
  var sp=new StackPanel();
  sp.Children.Add(new TextBlock{Text="Серверы",FontSize=16,FontWeight=FontWeights.Bold,Margin=new Thickness(0,0,0,10)});
  sp.Children.Add(new TextBlock{Text="Список серверов хранится в servers.dat внутри папки экземпляра.",Foreground=PrismUi.Muted,Margin=new Thickness(0,0,0,12)});
  var openBtn=PrismUi.QtButton("Открыть .minecraft",false,150);
  openBtn.HorizontalAlignment=HorizontalAlignment.Left;
  openBtn.Click+=(_,_)=>Process.Start(new ProcessStartInfo("explorer.exe",store.Folder(inst)){UseShellExecute=true});
  sp.Children.Add(openBtn);
  return sp;
 }

 UIElement BuildScreenshotsPage()
 {
  var dir=Path.Combine(store.Folder(inst),"screenshots");
  Directory.CreateDirectory(dir);
  var dock=new DockPanel{LastChildFill=true};
  var head=new DockPanel{Margin=new Thickness(0,0,0,10),LastChildFill=false};
  var tb=new TextBlock{Text="Снимки экрана",FontSize=16,FontWeight=FontWeights.Bold};
  DockPanel.SetDock(tb,Dock.Left);
  var openBtn=PrismUi.QtButton("Открыть папку",false,120);
  DockPanel.SetDock(openBtn,Dock.Right);
  head.Children.Add(tb);head.Children.Add(openBtn);
  DockPanel.SetDock(head,Dock.Top);
  dock.Children.Add(head);
  openBtn.Click+=(_,_)=>Process.Start(new ProcessStartInfo("explorer.exe",dir){UseShellExecute=true});

  var list=new ListBox{Background=PrismUi.Canvas,Foreground=PrismUi.Text,BorderBrush=PrismUi.BorderSoft};
  foreach(var f in Directory.EnumerateFiles(dir,"*.png").OrderByDescending(File.GetLastWriteTimeUtc))
   list.Items.Add("🖼  "+Path.GetFileName(f));
  dock.Children.Add(list);
  return dock;
 }

 UIElement BuildSettingsPage()
 {
  var sp=new StackPanel{MaxWidth=520,HorizontalAlignment=HorizontalAlignment.Left};
  sp.Children.Add(new TextBlock{Text="Параметры экземпляра",FontSize=16,FontWeight=FontWeights.Bold,Margin=new Thickness(0,0,0,12)});

  TextBox AddField(string label,string value)
  {
   sp.Children.Add(new TextBlock{Text=label,Foreground=PrismUi.Muted,FontSize=12,Margin=new Thickness(0,6,0,4)});
   var box=PrismUi.QtTextBox(value);
   sp.Children.Add(box);
   return box;
  }

  var nameBox=AddField("Название экземпляра",inst.Name);
  var minRam=AddField("Минимальная память (МБ)",inst.Settings.MinRam.ToString());
  var maxRam=AddField("Максимальная память (МБ)",inst.Settings.MaxRam.ToString());
  var javaBox=AddField("Путь к javaw.exe (пусто — автоматически)",inst.Settings.JavaPath);
  var widthBox=AddField("Ширина окна",inst.Settings.Width.ToString());
  var heightBox=AddField("Высота окна",inst.Settings.Height.ToString());
  var autoVanilla=new CheckBox{Content="Использовать как автованилла сборку",IsChecked=inst.AutoVanilla,Foreground=PrismUi.Text,Margin=new Thickness(0,12,0,12)};
  sp.Children.Add(autoVanilla);

  var saveBtn=PrismUi.QtButton("Сохранить параметры",true,160);
  saveBtn.HorizontalAlignment=HorizontalAlignment.Left;
  saveBtn.Click+=(_,_)=>
  {
   try
   {
    inst.Name=string.IsNullOrWhiteSpace(nameBox.Text)?inst.Name:nameBox.Text.Trim();
    inst.AutoVanilla=autoVanilla.IsChecked==true;
    var s=inst.Settings with
    {
     JavaPath=javaBox.Text.Trim(),
     MinRam=int.TryParse(minRam.Text,out var mn)?mn:inst.Settings.MinRam,
     MaxRam=int.TryParse(maxRam.Text,out var mx)?mx:inst.Settings.MaxRam,
     Width=int.TryParse(widthBox.Text,out var w)?w:inst.Settings.Width,
     Height=int.TryParse(heightBox.Text,out var h)?h:inst.Settings.Height
    };
    Store.Validate(s);
    inst.Settings=s;
    store.Save();
    Title=$"Окно консоли для {inst.Name} - Spectra";
    onChanged();
    MessageBox.Show(this,"Параметры сохранены.","Параметры",MessageBoxButton.OK,MessageBoxImage.Information);
   }
   catch(Exception ex){MessageBox.Show(this,ex.Message,"Ошибка",MessageBoxButton.OK,MessageBoxImage.Error);}
  };
  sp.Children.Add(saveBtn);
  return new ScrollViewer{Content=sp,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
 }
}
