using System.IO;
using System.Text.Json.Nodes;
namespace Spectra;
public sealed class LibraryActions(Store store,GameService game)
{
 void Writable(string id){if(game.Running.ContainsKey(id))throw new IOException("Закройте Minecraft перед изменениями");}
 public string PathFor(string id,string kind,string relative){var root=store.Folder(store.Get(id));var dir=Path.GetFullPath(Path.Combine(root,GameService.KindFolder(kind)));var path=Store.SafePath(root,relative);if(!path.StartsWith(dir+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("Файл вне выбранной категории");return path;}
 public void Delete(string id,string kind,string[] paths,int[] indices)
 {
  if(kind is not ("mods" or "shaders" or "resources" or "worlds" or "screenshots" or "servers"))throw new IOException("Неизвестная категория");
  if(kind=="servers"){foreach(var index in indices.Distinct().OrderDescending())Server(id,"delete",index,"","");return;}
  var files=paths.Distinct(StringComparer.OrdinalIgnoreCase).Select(p=>PathFor(id,kind,p)).ToArray();
  foreach(var file in files){if(!File.Exists(file)&&!Directory.Exists(file))throw new IOException("Файл уже удалён: "+Path.GetFileName(file));if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new IOException("Удаление ссылок не поддерживается");}
  // Recycle Bin allows recovery of accidental bulk deletions.
  foreach(var file in files)if(Directory.Exists(file))Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(file,Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);else Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(file,Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
 }
 public void Enable(string id,string kind,string[] paths,bool enabled){if(kind is not ("mods" or "shaders" or "resources"))throw new IOException("Неизвестная категория");var moves=paths.Distinct().Select(p=>PathFor(id,kind,p)).Where(p=>p.EndsWith(".disabled",StringComparison.OrdinalIgnoreCase)==enabled).Select(p=>(From:p,To:enabled?p[..^9]:p+".disabled")).ToArray();foreach(var move in moves){if(!File.Exists(move.From)||File.Exists(move.To))throw new IOException("Невозможно переименовать "+Path.GetFileName(move.From));}var completed=new List<(string From,string To)>();try{foreach(var move in moves){File.Move(move.From,move.To);completed.Add(move);}}catch{foreach(var move in completed.AsEnumerable().Reverse())File.Move(move.To,move.From);throw;}}
 public void Server(string id,string operation,int index,string name,string address){var file=Path.Combine(store.Folder(store.Get(id)),"servers.dat");var root=Nbt.Load(file)??new Dictionary<string,object>();var list=root.GetValueOrDefault("servers") as List<object>??new Nbt.NbtList(10);root["servers"]=list;if(operation!="add"&&(index<0||index>=list.Count))throw new IOException("Сервер не найден");if(operation=="delete"){list.RemoveAt(index);}else{if(name.Trim().Length is <1 or >100||address.Trim().Length is <1 or >255||address.Any(char.IsWhiteSpace))throw new IOException("Проверьте название и адрес сервера");var entry=operation=="add"?new Dictionary<string,object>():list[index] as Dictionary<string,object>??throw new IOException("Некорректный сервер");entry["name"]=name.Trim();entry["ip"]=address.Trim();if(operation=="add")list.Add(entry);}Nbt.Save(file,root);}
 public void RenameWorld(string id,string relative,string name){if(name.Trim().Length is <1 or >100)throw new IOException("Проверьте имя мира");var level=Path.Combine(PathFor(id,"worlds",relative),"level.dat");var root=Nbt.Load(level)??throw new IOException("Не найден level.dat");var data=root.GetValueOrDefault("Data") as Dictionary<string,object>??throw new IOException("Нет данных мира");data["LevelName"]=name.Trim();Nbt.Save(level,root,true);}
 public void DeleteWorld(string id,string relative){Writable(id);var path=PathFor(id,"worlds",relative);if(!Directory.Exists(path))throw new IOException("Мир не найден");if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Удаление ссылок не поддерживается");Directory.Delete(path,true);}
 public void CopyWorld(string id,string relative){Writable(id);var src=PathFor(id,"worlds",relative);if(!Directory.Exists(src))throw new IOException("Мир не найден");var saves=Path.GetDirectoryName(src)!;var dest=Path.Combine(saves,Path.GetFileName(src)+"-copy-"+Guid.NewGuid().ToString("N")[..6]);try{foreach(var file in Directory.EnumerateFiles(src,"*",new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint})){if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)continue;var target=Store.SafePath(dest,Path.GetRelativePath(src,file));Directory.CreateDirectory(Path.GetDirectoryName(target)!);File.Copy(file,target,true);}var level=Path.Combine(dest,"level.dat");if(File.Exists(level)){var root=Nbt.Load(level);if(root?.GetValueOrDefault("Data") is Dictionary<string,object> data){var oldName=data.GetValueOrDefault("LevelName")?.ToString()??Path.GetFileName(src);data["LevelName"]=(oldName+" (Копия)").Trim();Nbt.Save(level,root,true);}}}catch{if(Directory.Exists(dest))Directory.Delete(dest,true);throw;}}
 public void ResetWorldIcon(string id,string relative){var icon=Path.Combine(PathFor(id,"worlds",relative),"icon.png");if(File.Exists(icon))File.Delete(icon);}
 public string WorldSeed(string id,string relative)=>Nbt.WorldSeed(Path.Combine(PathFor(id,"worlds",relative),"level.dat"));
 public string WorldSubfolder(string id,string relative,string sub){var dir=PathFor(id,"worlds",relative);var target=string.IsNullOrEmpty(sub)?dir:Store.SafePath(dir,sub);Directory.CreateDirectory(target);return target;}
 public void ExportWorldZip(string id,string relative,string destZip)
 {
  var src=PathFor(id,"worlds",relative);if(!Directory.Exists(src))throw new IOException("Мир не найден");
  if((File.GetAttributes(src)&FileAttributes.ReparsePoint)!=0)throw new IOException("Экспорт папок-ссылок не поддерживается");
  if(File.Exists(destZip))File.Delete(destZip);
  var rootName=Path.GetFileName(src);
  using var zip=System.IO.Compression.ZipFile.Open(destZip,System.IO.Compression.ZipArchiveMode.Create);
  foreach(var file in Directory.EnumerateFiles(src,"*",new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint}))
  {
   if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)continue;
   var rel=Path.GetRelativePath(src,file).Replace('\\','/');
   System.IO.Compression.ZipFileExtensions.CreateEntryFromFile(zip,file,rootName+"/"+rel,System.IO.Compression.CompressionLevel.Optimal);
  }
 }
 public void ImportWorld(string id,string folder){if(!File.Exists(Path.Combine(folder,"level.dat")))throw new IOException("Выберите папку мира с level.dat");var saves=Path.Combine(store.Folder(store.Get(id)),"saves");Directory.CreateDirectory(saves);var target=Path.Combine(saves,Path.GetFileName(folder)+"-"+Guid.NewGuid().ToString("N")[..6]);try{foreach(var file in Directory.EnumerateFiles(folder,"*",new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint})){if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new IOException("Ссылки внутри мира не поддерживаются");var dest=Store.SafePath(target,Path.GetRelativePath(folder,file));Directory.CreateDirectory(Path.GetDirectoryName(dest)!);File.Copy(file,dest);}}catch{if(Directory.Exists(target))Directory.Delete(target,true);throw;}}
 public void RenameScreenshot(string id,string relative,string name){var path=PathFor(id,"screenshots",relative);if(string.IsNullOrWhiteSpace(name)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name is "." or "..")throw new IOException("Некорректное имя файла");var ext=Path.GetExtension(path);if(!name.EndsWith(ext,StringComparison.OrdinalIgnoreCase))name+=ext;File.Move(path,Path.Combine(Path.GetDirectoryName(path)!,name),false);}
 public void DeleteInstance(string id){Writable(id);if(id=="vanilla")throw new IOException("Нельзя удалить обычный Minecraft");var instance=store.Get(id);var folder=Path.GetDirectoryName(store.Folder(instance))!;Directory.Delete(folder,true);store.Config.Instances.Remove(instance);if(store.Config.SelectedInstance==id)store.Config.SelectedInstance="";store.Save();}
}
