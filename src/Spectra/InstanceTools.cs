using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
namespace Spectra;
public static class InstanceTools
{
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern bool CreateHardLinkW(string lpFileName,string lpExistingFileName,IntPtr lpSecurityAttributes);

 static void CopyTree(string srcDir,string dstDir,bool useSymlinks,bool useHardlinks,bool linkRecursive)
 {
  if(!Directory.Exists(srcDir))return;
  if(useSymlinks&&!linkRecursive)
  {
   Directory.CreateDirectory(Path.GetDirectoryName(dstDir)!);
   Directory.CreateSymbolicLink(dstDir,srcDir);
   return;
  }
  Directory.CreateDirectory(dstDir);
  var opts=new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=true};
  foreach(var file in Directory.EnumerateFiles(srcDir,"*",opts))
  {
   if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)continue;
   var target=Store.SafePath(dstDir,Path.GetRelativePath(srcDir,file));
   Directory.CreateDirectory(Path.GetDirectoryName(target)!);
   if(useSymlinks)File.CreateSymbolicLink(target,file);
   else if(useHardlinks){if(!CreateHardLinkW(target,file,IntPtr.Zero))File.Copy(file,target,true);}
   else File.Copy(file,target,true);
  }
 }

 public static Instance CopyInstance(Store store,GameService game,JsonNode d)
 {
  var sourceId=d.Str("instanceId");
  var src=store.Get(sourceId);
  var name=d.Str("name").Trim();
  if(name.Length is <1 or >80)throw new IOException("Название: от 1 до 80 символов");
  var group=d.Str("group").Trim();
  bool copySaves=d["copySaves"]?.GetValue<bool>()??true;
  bool copyOptions=d["copyOptions"]?.GetValue<bool>()??true;
  bool copyResources=d["copyResources"]?.GetValue<bool>()??true;
  bool copyScreenshots=d["copyScreenshots"]?.GetValue<bool>()??true;
  bool copyShaders=d["copyShaders"]?.GetValue<bool>()??true;
  bool copyServers=d["copyServers"]?.GetValue<bool>()??true;
  bool copyMods=d["copyMods"]?.GetValue<bool>()??true;
  bool useSymlinks=d["useSymlinks"]?.GetValue<bool>()??false;
  bool useHardlinks=d["useHardlinks"]?.GetValue<bool>()??false;
  bool linkRecursive=d["linkRecursive"]?.GetValue<bool>()??false;
  bool dontLinkSaves=d["dontLinkSaves"]?.GetValue<bool>()??false;

  var clone=src with {
   Id=Guid.NewGuid().ToString("N"),
   Name=name,
   Group=group,
   Settings=src.Settings with {},
   ModSides=new Dictionary<string,string>(src.ModSides),
   ContentSources=new Dictionary<string,ContentTrack>(src.ContentSources),
   PendingManualFiles=[..src.PendingManualFiles],
   CreatedAt=DateTime.UtcNow,
   LastPlayed=null
  };
  var srcRoot=store.Folder(src);
  var dstRoot=store.Folder(clone);
  try
  {
   if(copyMods)CopyTree(Path.Combine(srcRoot,"mods"),Path.Combine(dstRoot,"mods"),useSymlinks,useHardlinks,linkRecursive);
   if(copyResources)CopyTree(Path.Combine(srcRoot,"resourcepacks"),Path.Combine(dstRoot,"resourcepacks"),useSymlinks,useHardlinks,linkRecursive);
   if(copyShaders)CopyTree(Path.Combine(srcRoot,"shaderpacks"),Path.Combine(dstRoot,"shaderpacks"),useSymlinks,useHardlinks,linkRecursive);
   if(copyScreenshots)CopyTree(Path.Combine(srcRoot,"screenshots"),Path.Combine(dstRoot,"screenshots"),useSymlinks,useHardlinks,linkRecursive);
   if(copySaves)CopyTree(Path.Combine(srcRoot,"saves"),Path.Combine(dstRoot,"saves"),useSymlinks&&!dontLinkSaves,useHardlinks&&!dontLinkSaves,linkRecursive);
   if(copyOptions)
   {
    CopyTree(Path.Combine(srcRoot,"config"),Path.Combine(dstRoot,"config"),useSymlinks,useHardlinks,linkRecursive);
    foreach(var f in new[]{"options.txt","optionsof.txt","optionsshaders.txt"})
    {
     var s=Path.Combine(srcRoot,f);if(File.Exists(s))File.Copy(s,Path.Combine(dstRoot,f),true);
    }
   }
   if(copyServers){var s=Path.Combine(srcRoot,"servers.dat");if(File.Exists(s))File.Copy(s,Path.Combine(dstRoot,"servers.dat"),true);}
   if(!string.IsNullOrEmpty(src.CustomJar))
   {
    var srcJar=Path.Combine(Path.GetDirectoryName(srcRoot)!,src.CustomJar);
    if(File.Exists(srcJar))File.Copy(srcJar,Path.Combine(Path.GetDirectoryName(dstRoot)!,src.CustomJar),true);
   }
   if(group!=""&&!store.Config.InstanceGroups.Contains(group,StringComparer.OrdinalIgnoreCase))store.Config.InstanceGroups.Add(group);
   store.Config.Instances.Add(clone);
   store.Save();
   return clone;
  }
  catch
  {
   var cloneDir=Path.GetDirectoryName(dstRoot)!;
   if(Directory.Exists(cloneDir))try{Directory.Delete(cloneDir,true);}catch{}
   throw;
  }
 }

 public static string CreateShortcut(Store store,JsonNode d,System.Windows.Window owner)
 {
  var inst=store.Get(d.Str("instanceId"));
  var name=d.Str("name").Trim();if(string.IsNullOrEmpty(name))name=inst.Name;
  var safeName=string.Concat(name.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c)).Trim();
  if(safeName=="")safeName="Spectra";
  var location=d.Str("location");
  string folder;
  if(location=="startmenu")folder=Environment.GetFolderPath(Environment.SpecialFolder.Programs);
  else if(location=="custom")
  {
   using var dialog=new System.Windows.Forms.FolderBrowserDialog{Description="Выберите папку для сохранения ярлыка"};
   if(dialog.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return "";
   folder=dialog.SelectedPath;
  }
  else folder=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

  Directory.CreateDirectory(folder);
  var lnkPath=Path.Combine(folder,safeName+".lnk");
  var exe=Environment.ProcessPath??Path.Combine(AppContext.BaseDirectory,"Spectra.exe");
  var args=$"--launch-instance \"{inst.Id}\"";
  var accountId=d.Str("accountId").Trim();
  if(accountId!="")
  {
   if(accountId.Length>64||!accountId.All(c=>char.IsLetterOrDigit(c)||c is '-' or '_'))
    throw new IOException("Неверный идентификатор аккаунта");
   args+=$" --account \"{accountId}\"";
  }
  var server=d.Str("server").Trim();
  if(server!="")
  {
   if(server.Length>255||!System.Text.RegularExpressions.Regex.IsMatch(server,@"^[a-zA-Z0-9.\-\[\]:_]+$"))
    throw new IOException("Неверный адрес сервера");
   args+=$" --server \"{server}\"";
  }
  var shellType=Type.GetTypeFromProgID("WScript.Shell")??throw new IOException("Не удалось инициализировать WScript.Shell");
  dynamic shell=Activator.CreateInstance(shellType)??throw new IOException("Не удалось создать WScript.Shell");
  try
  {
   dynamic shortcut=shell.CreateShortcut(lnkPath);
   shortcut.TargetPath=exe;
   shortcut.Arguments=args;
   shortcut.WorkingDirectory=AppContext.BaseDirectory.TrimEnd('\\');
   shortcut.Description="Spectra — "+new string(inst.Name.Where(c=>!char.IsControl(c)).ToArray());
   shortcut.Save();
  }
  finally
  {
   try{System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);}catch{}
  }
  return lnkPath;
 }

 public static bool ReplaceMinecraftJar(Store store,GameService game,string instanceId,System.Windows.Window owner,bool reset)
 {
  var inst=store.Get(instanceId);
  if(game.Running.ContainsKey(inst.Id))throw new IOException("Закройте игру перед изменением minecraft.jar");
  var instanceDir=Path.GetDirectoryName(store.Folder(inst))!;
  var target=Path.Combine(instanceDir,"custom-minecraft.jar");
  if(reset)
  {
   if(File.Exists(target))File.Delete(target);
   inst.CustomJar="";store.Save();return true;
  }
  var picker=new Microsoft.Win32.OpenFileDialog{Filter="Minecraft JAR|*.jar",Title="Выберите кастомный minecraft.jar"};
  if(picker.ShowDialog(owner)!=true)return false;
  if(new FileInfo(picker.FileName).Length>256L*1024*1024)throw new IOException("JAR файл слишком большой");
  File.Copy(picker.FileName,target,true);
  inst.CustomJar="custom-minecraft.jar";store.Save();return true;
 }

 public static int AddContentFiles(Store store,string instanceId,string kind,System.Windows.Window owner)
 {
  if(kind is not ("mods" or "resources" or "shaders"))throw new IOException("Неизвестная категория");
  var inst=store.Get(instanceId);
  var filter=kind=="mods"?"Моды JAR|*.jar;*.zip":kind=="resources"?"Ресурс паки|*.zip":"Шейдеры|*.zip";
  var picker=new Microsoft.Win32.OpenFileDialog{Filter=filter,Multiselect=true,Title="Выберите файлы для добавления"};
  if(picker.ShowDialog(owner)!=true)return 0;
  var destDir=Path.Combine(store.Folder(inst),GameService.KindFolder(kind));
  Directory.CreateDirectory(destDir);
  int count=0;
  foreach(var file in picker.FileNames)
  {
   if(new FileInfo(file).Length>1024L*1024*1024)continue;
   var dest=Store.SafePath(destDir,Path.GetFileName(file));
   File.Copy(file,dest,true);
   count++;
  }
  return count;
 }
}
