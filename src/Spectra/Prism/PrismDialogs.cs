using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Spectra.Prism;

public sealed class PrismNewInstanceWindow : Window
{
 public PrismNewInstanceWindow(Store store,GameService game,InstanceArchive archives)
 {
  Title="Добавить экземпляр — Spectra";
  Width=540;
  Height=470;
  WindowStartupLocation=WindowStartupLocation.CenterOwner;
  Background=PrismUi.Surface;
  Foreground=PrismUi.Text;
  FontFamily=PrismUi.UiFont;
  ResizeMode=ResizeMode.NoResize;
  PrismUi.ApplyDarkTitlebar(this);

  var sp=new StackPanel{Margin=new Thickness(18)};
  sp.Children.Add(new TextBlock{Text="Новый экземпляр",FontSize=16,FontWeight=FontWeights.Bold,Margin=new Thickness(0,0,0,12)});

  sp.Children.Add(new TextBlock{Text="Название:",Foreground=PrismUi.Muted,FontSize=12,Margin=new Thickness(0,0,0,4)});
  var nameBox=PrismUi.QtTextBox("Новая сборка");
  sp.Children.Add(nameBox);

  sp.Children.Add(new TextBlock{Text="Группа:",Foreground=PrismUi.Muted,FontSize=12,Margin=new Thickness(0,10,0,4)});
  var groupBox=PrismUi.QtTextBox("");
  sp.Children.Add(groupBox);

  sp.Children.Add(new TextBlock{Text="Версия Minecraft:",Foreground=PrismUi.Muted,FontSize=12,Margin=new Thickness(0,10,0,4)});
  var verCombo=new ComboBox{Height=28,Background=PrismUi.Bg,Foreground=PrismUi.Text};
  sp.Children.Add(verCombo);

  sp.Children.Add(new TextBlock{Text="Загрузчик:",Foreground=PrismUi.Muted,FontSize=12,Margin=new Thickness(0,10,0,4)});
  var loaderCombo=new ComboBox{Height=28,ItemsSource=new[]{"vanilla","fabric","forge","quilt","neoforge"},SelectedIndex=0};
  sp.Children.Add(loaderCombo);

  sp.Children.Add(new TextBlock{Text="Версия загрузчика:",Foreground=PrismUi.Muted,FontSize=12,Margin=new Thickness(0,10,0,4)});
  var loaderVerCombo=new ComboBox{Height=28,IsEnabled=false};
  sp.Children.Add(loaderVerCombo);

  var status=new TextBlock{Foreground=PrismUi.Muted,FontSize=11.5,Margin=new Thickness(0,10,0,0),Text="Загрузка списка версий…"};
  sp.Children.Add(status);

  var footer=new DockPanel{Margin=new Thickness(0,18,0,0),LastChildFill=false};
  var importBtn=PrismUi.QtButton("Импорт ZIP / .mrpack",false,150);
  DockPanel.SetDock(importBtn,Dock.Left);
  footer.Children.Add(importBtn);

  var right=new StackPanel{Orientation=Orientation.Horizontal};
  var okBtn=PrismUi.QtButton("ОК",true,84);
  okBtn.IsEnabled=false;
  var cancelBtn=PrismUi.QtButton("Отмена",false,84);
  cancelBtn.Margin=new Thickness(8,0,0,0);
  cancelBtn.Click+=(_,_)=>DialogResult=false;
  right.Children.Add(okBtn);
  right.Children.Add(cancelBtn);
  DockPanel.SetDock(right,Dock.Right);
  footer.Children.Add(right);
  sp.Children.Add(footer);
  Content=sp;

  async Task LoadLoaders()
  {
   var v=verCombo.SelectedItem?.ToString()??"";
   var l=loaderCombo.SelectedItem?.ToString()??"vanilla";
   loaderVerCombo.Items.Clear();
   loaderVerCombo.IsEnabled=l!="vanilla";
   if(l=="vanilla"||string.IsNullOrEmpty(v)){okBtn.IsEnabled=!string.IsNullOrEmpty(v);return;}
   okBtn.IsEnabled=false;
   status.Text="Загрузка версий загрузчика…";
   try
   {
    var list=await game.Loaders(v,l);
    foreach(var item in list)
    {
     var ver=item.GetType().GetProperty("version")?.GetValue(item)?.ToString();
     if(!string.IsNullOrEmpty(ver))loaderVerCombo.Items.Add(ver);
    }
    if(loaderVerCombo.Items.Count>0)loaderVerCombo.SelectedIndex=0;
    okBtn.IsEnabled=loaderVerCombo.Items.Count>0;
    status.Text=loaderVerCombo.Items.Count>0?"Готово к созданию":"Совместимых версий загрузчика нет";
   }
   catch(Exception ex){status.Text=ex.Message;}
  }

  Loaded+=async(_,_) =>
  {
   try
   {
    var vers=await game.Versions();
    foreach(var v in vers.AsArray())
    {
     if(v?["type"]?.ToString()=="release")verCombo.Items.Add(v["id"]!.ToString());
    }
    if(verCombo.Items.Count>0)verCombo.SelectedIndex=0;
    okBtn.IsEnabled=verCombo.Items.Count>0;
    status.Text="Выберите версию и нажмите ОК";
   }
   catch(Exception ex){status.Text=ex.Message;}
  };
  verCombo.SelectionChanged+=(_,_)=>_=LoadLoaders();
  loaderCombo.SelectionChanged+=(_,_)=>_=LoadLoaders();

  okBtn.Click+=(_,_)=>
  {
   var inst=new Instance
   {
    CreatedAt=DateTime.UtcNow,
    Name=string.IsNullOrWhiteSpace(nameBox.Text)?(verCombo.SelectedItem?.ToString()??"Сборка"):nameBox.Text.Trim(),
    Group=groupBox.Text.Trim(),
    Version=verCombo.SelectedItem?.ToString()??"1.21.4",
    Loader=loaderCombo.SelectedItem?.ToString()??"vanilla",
    LoaderVersion=loaderCombo.SelectedItem?.ToString()=="vanilla"?"":(loaderVerCombo.SelectedItem?.ToString()??""),
    Settings=store.Config.Defaults with{}
   };
   if(!string.IsNullOrEmpty(inst.Group)&&!store.Config.InstanceGroups.Contains(inst.Group,StringComparer.OrdinalIgnoreCase))
    store.Config.InstanceGroups.Add(inst.Group);
   store.Config.Instances.Add(inst);
   store.Save();
   DialogResult=true;
  };

  importBtn.Click+=async(_,_) =>
  {
   var dlg=new Microsoft.Win32.OpenFileDialog{Filter="Prism / MultiMC ZIP (*.zip)|*.zip"};
   if(dlg.ShowDialog(this)!=true)return;
   try
   {
    importBtn.IsEnabled=false;
    status.Text="Импортируем сборку…";
    await Task.Run(()=>archives.Import(dlg.FileName));
    DialogResult=true;
   }
   catch(Exception ex){MessageBox.Show(this,ex.Message,"Ошибка импорта",MessageBoxButton.OK,MessageBoxImage.Error);importBtn.IsEnabled=true;}
  };
 }
}

public sealed class PrismSettingsWindow : Window
{
 public PrismSettingsWindow(Store store,Action switchToSpectra,Action openFullSettings)
 {
  Title="Параметры — Spectra";
  Width=540;
  Height=490;
  WindowStartupLocation=WindowStartupLocation.CenterOwner;
  Background=PrismUi.Surface;
  Foreground=PrismUi.Text;
  FontFamily=PrismUi.UiFont;
  ResizeMode=ResizeMode.NoResize;
  PrismUi.ApplyDarkTitlebar(this);

  var sp=new StackPanel{Margin=new Thickness(18)};
  sp.Children.Add(new TextBlock{Text="Параметры Spectra",FontSize=16,FontWeight=FontWeights.Bold,Margin=new Thickness(0,0,0,12)});

  var modeCard=new Border{Background=PrismUi.Canvas,BorderBrush=PrismUi.BorderSoft,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(3),Padding=new Thickness(12),Margin=new Thickness(0,0,0,14)};
  var modeSp=new StackPanel();
  modeSp.Children.Add(new TextBlock{Text="Режим интерфейса",FontWeight=FontWeights.SemiBold,FontSize=13,Margin=new Thickness(0,0,0,4)});
  modeSp.Children.Add(new TextBlock{Text="Сейчас активен компактный оконный режим. Вы можете открыть все настройки Spectra (оформление, уведомления, аудио, друзья) или вернуться в стандартный интерфейс.",Foreground=PrismUi.Muted,TextWrapping=TextWrapping.Wrap,FontSize=12,Margin=new Thickness(0,0,0,10)});
  var modeBtns=new StackPanel{Orientation=Orientation.Horizontal};
  var backBtn=PrismUi.QtButton("Режим Spectra",true,140);
  backBtn.Click+=(_,_)=>{Close();switchToSpectra();};
  var fullBtn=PrismUi.QtButton("Все настройки Spectra…",false,180);
  fullBtn.Margin=new Thickness(8,0,0,0);
  fullBtn.Click+=(_,_)=>{Close();openFullSettings();};
  modeBtns.Children.Add(backBtn);
  modeBtns.Children.Add(fullBtn);
  modeSp.Children.Add(modeBtns);
  modeCard.Child=modeSp;
  sp.Children.Add(modeCard);

  TextBox AddField(string label,string value)
  {
   sp.Children.Add(new TextBlock{Text=label,Foreground=PrismUi.Muted,FontSize=12,Margin=new Thickness(0,6,0,4)});
   var box=PrismUi.QtTextBox(value);
   sp.Children.Add(box);
   return box;
  }

  var minRam=AddField("Минимальная память по умолчанию (МБ)",store.Config.Defaults.MinRam.ToString());
  var maxRam=AddField("Максимальная память по умолчанию (МБ)",store.Config.Defaults.MaxRam.ToString());
  var javaBox=AddField("Путь к javaw.exe по умолчанию",store.Config.Defaults.JavaPath);

  var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,18,0,0)};
  var saveBtn=PrismUi.QtButton("Сохранить",true,96);
  var closeBtn=PrismUi.QtButton("Закрыть",false,86);
  closeBtn.Margin=new Thickness(8,0,0,0);
  saveBtn.Click+=(_,_)=>
  {
   try
   {
    var s=store.Config.Defaults with
    {
     JavaPath=javaBox.Text.Trim(),
     MinRam=int.TryParse(minRam.Text,out var mn)?mn:store.Config.Defaults.MinRam,
     MaxRam=int.TryParse(maxRam.Text,out var mx)?mx:store.Config.Defaults.MaxRam
    };
    Store.Validate(s);
    store.Config.Defaults=s;
    store.Save();
    Close();
   }
   catch(Exception ex){MessageBox.Show(this,ex.Message,"Ошибка",MessageBoxButton.OK,MessageBoxImage.Error);}
  };
  closeBtn.Click+=(_,_)=>Close();
  row.Children.Add(saveBtn);
  row.Children.Add(closeBtn);
  sp.Children.Add(row);
  Content=sp;
 }
}
