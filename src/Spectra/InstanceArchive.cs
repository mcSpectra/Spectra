using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
namespace Spectra;
public sealed class InstanceArchive(Store store,GameService game,Action<object> emit)
{
 readonly SemaphoreSlim gate=new(1);
 static readonly Dictionary<string,string> Loaders=new(){["net.fabricmc.fabric-loader"]="fabric",["org.quiltmc.quilt-loader"]="quilt",["net.minecraftforge"]="forge",["net.neoforged"]="neoforge"};
 static string Normalize(string path)
 {
  var n=path.Replace('\\','/');if(n.StartsWith('/')||n.Split('/').Any(p=>p is ".." or "."||p.Contains(':')))throw new IOException("Недопустимый путь в архиве");return n;
 }
 static Dictionary<string,string> ReadCfg(string text)
 {
  var values=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);foreach(var line in text.Split('\n')){var t=line.Trim();var eq=t.IndexOf('=');if(eq>0&&!t.StartsWith('#'))values[t[..eq]]=t[(eq+1)..].Replace("\\n"," ").Replace("\\\\","\\");}return values;
 }
 public async Task<Instance> Import(string path)
 {
  await gate.WaitAsync();Instance? instance=null;
  try
  {
   using var zip=ZipFile.OpenRead(path);if(zip.Entries.Count>50000)throw new IOException("Слишком много файлов в архиве");
   var entries=zip.Entries.Select(e=>(Entry:e,Name:Normalize(e.FullName))).ToArray();
   var packs=entries.Where(e=>e.Name=="mmc-pack.json"||e.Name.EndsWith("/mmc-pack.json")).ToArray();if(packs.Length!=1)throw new IOException("Нужен архив одной сборки Prism/MultiMC с mmc-pack.json");
   var prefix=packs[0].Name[..^"mmc-pack.json".Length];var cfgEntry=entries.SingleOrDefault(e=>e.Name==prefix+"instance.cfg").Entry??throw new IOException("Нет instance.cfg");
   if(packs[0].Entry.Length>1024*1024||cfgEntry.Length>1024*1024)throw new IOException("Слишком большие метаданные");
   using var reader=new StreamReader(packs[0].Entry.Open());var pack=JsonNode.Parse(await reader.ReadToEndAsync())??throw new IOException("Неверный mmc-pack.json");
   var components=pack["components"]?.AsArray()??throw new IOException("Нет списка компонентов");
   var mc=components.SingleOrDefault(c=>c.Str("uid")=="net.minecraft").Str("version");if(string.IsNullOrEmpty(mc))throw new IOException("Нет версии Minecraft");
   foreach(var c in components){var uid=c.Str("uid");if(!Loaders.ContainsKey(uid)&&uid is not ("net.minecraft" or "org.lwjgl" or "org.lwjgl3" or "net.fabricmc.intermediary" or "org.quiltmc.hashed" or "net.minecraft.java"))throw new IOException("Компонент пока не поддерживается Spectra: "+uid);}
   if(entries.Any(e=>e.Name.StartsWith(prefix+"patches/")&&!e.Name.EndsWith('/')))throw new IOException("Сборки с пользовательскими patches пока не поддерживаются");
   var loaders=components.Where(c=>Loaders.ContainsKey(c.Str("uid"))).ToArray();if(loaders.Length>1)throw new IOException("Несколько загрузчиков в одной сборке");
   await game.Metadata(mc);using var cfgReader=new StreamReader(cfgEntry.Open());var cfg=ReadCfg(await cfgReader.ReadToEndAsync());
   var settings=store.Config.Defaults with {};if(cfg.GetValueOrDefault("OverrideMemory")=="true"){if(int.TryParse(cfg.GetValueOrDefault("MinMemAlloc"),out var min))settings.MinRam=min;if(int.TryParse(cfg.GetValueOrDefault("MaxMemAlloc"),out var max))settings.MaxRam=max;}Store.Validate(settings);
   instance=new Instance{CreatedAt=DateTime.UtcNow,Name=cfg.GetValueOrDefault("name",Path.GetFileNameWithoutExtension(path)),Version=mc,Settings=settings};if(loaders.Length==1){instance.Loader=Loaders[loaders[0].Str("uid")];instance.LoaderVersion=loaders[0].Str("version");if(instance.Loader=="forge"&&instance.LoaderVersion.StartsWith(mc+"-"))instance.LoaderVersion=instance.LoaderVersion[(mc.Length+1)..];}
   var root=store.Folder(instance);long total=0;var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var e in entries)
   {
    if(e.Name.EndsWith('/'))continue;var relative=e.Name.StartsWith(prefix+".minecraft/")?e.Name[(prefix.Length+11)..]:e.Name.StartsWith(prefix+"minecraft/")?e.Name[(prefix.Length+10)..]:null;
    if(relative==null)continue;if(!names.Add(relative))throw new IOException("Повторяющийся путь в архиве");total+=e.Entry.Length;if(total>8L*1024*1024*1024)throw new IOException("Распакованная сборка больше 8 ГиБ");
    if(((e.Entry.ExternalAttributes>>16)&0xF000)==0xA000)throw new IOException("Ссылки в архиве не поддерживаются");
    var dest=Store.SafePath(root,relative);Directory.CreateDirectory(Path.GetDirectoryName(dest)!);await using var source=e.Entry.Open();await using var output=File.Create(dest);await source.CopyToAsync(output);
   }
   var iconKey=cfg.GetValueOrDefault("iconKey","");var icon=entries.FirstOrDefault(e=>e.Name==prefix+iconKey+".png");if(icon.Entry!=null&&icon.Entry.Length<=1024*1024&&((icon.Entry.ExternalAttributes>>16)&0xF000)!=0xA000){var dest=Path.Combine(Path.GetDirectoryName(root)!,"icon.png");icon.Entry.ExtractToFile(dest,true);instance.Icon="https://data.spectra.local/instances/"+instance.Id+"/icon.png";}
   store.Config.Instances.Add(instance);try{store.Save();}catch{store.Config.Instances.Remove(instance);throw;}if(double.TryParse(cfg.GetValueOrDefault("totalTimePlayed"),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var played)){var identity=mc+"\n"+cfg.GetValueOrDefault("name","")+"\n"+cfg.GetValueOrDefault("lastLaunchTime","")+"\n"+played.ToString(System.Globalization.CultureInfo.InvariantCulture);var fingerprint=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(identity)));game.Playtime.Import(instance.Id,instance.Name,instance.Version,played,fingerprint);}
   emit(new{type="progress",message="Сборка импортирована",percent=100});return instance;
  }
  catch{if(instance!=null){var folder=Path.Combine(store.Root,"instances",instance.Id);if(Directory.Exists(folder))Directory.Delete(folder,true);}throw;}
  finally{gate.Release();}
 }
 public async Task Export(string id,string destination,bool worlds,string target,bool allowRunning=false)
 {
  var instance=store.Get(id);if(target=="multimc"&&(instance.Loader is "quilt" or "neoforge"))throw new IOException("Для Quilt / NeoForge выберите Prism Launcher");if(!allowRunning&&game.Running.ContainsKey(id))throw new IOException("Закройте игру перед экспортом");var root=store.Folder(instance);string? iconPath=null;if(Uri.TryCreate(instance.Icon,UriKind.Absolute,out var iconUri)&&iconUri.Host=="data.spectra.local")iconPath=Store.SafePath(store.Root,Uri.UnescapeDataString(iconUri.AbsolutePath.TrimStart('/')));var temp=destination+"."+Guid.NewGuid().ToString("N")+".part";
  try
  {
   await Task.Run(()=>
   {
    using var zip=ZipFile.Open(temp,ZipArchiveMode.Create);
    void Text(string name,string content){using var writer=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false));writer.Write(content);}
    var opts=new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint};
    void CopyFiles(string entryPrefix)
    {
     int count=0;
     foreach(var file in Directory.EnumerateFiles(root,"*",opts))
     {
      var relative=Path.GetRelativePath(root,file).Replace('\\','/');var first=relative.Split('/')[0];
      if(first is "versions" or "libraries" or "assets" or "natives" or "logs" or "crash-reports"||(!worlds&&(first is "saves" or "screenshots"))||Path.GetFileName(file) is "launcher_accounts.json" or "launcher_profiles.json" or "usercache.json")continue;
      if(++count>50000)throw new IOException("Слишком много файлов для экспорта");
      try{zip.CreateEntryFromFile(file,entryPrefix+relative,CompressionLevel.Fastest);}
      catch when(allowRunning){}
     }
    }
    if(target=="modrinth")
    {
     var deps=new JsonObject{["minecraft"]=instance.Version};
     if(instance.Loader!="vanilla"&&!string.IsNullOrWhiteSpace(instance.LoaderVersion))
     {
      var key=instance.Loader switch{"fabric"=>"fabric-loader","quilt"=>"quilt-loader","neoforge"=>"neoforge",_=>"forge"};
      deps[key]=instance.LoaderVersion;
     }
     var mrIndex=new JsonObject
     {
      ["formatVersion"]=1,
      ["game"]="minecraft",
      ["versionId"]="1.0.0",
      ["name"]=instance.Name,
      ["summary"]="Exported from Spectra",
      ["files"]=new JsonArray(),
      ["dependencies"]=deps
     };
     Text("modrinth.index.json",mrIndex.ToJsonString());
     CopyFiles("overrides/");
    }
    else if(target=="curseforge")
    {
     var modLoaders=new JsonArray();
     if(instance.Loader!="vanilla"&&!string.IsNullOrWhiteSpace(instance.LoaderVersion))
      modLoaders.Add(new JsonObject{["id"]=instance.Loader+"-"+instance.LoaderVersion,["primary"]=true});
     var manifest=new JsonObject
     {
      ["minecraft"]=new JsonObject{["version"]=instance.Version,["modLoaders"]=modLoaders},
      ["manifestType"]="minecraftModpack",
      ["manifestVersion"]=1,
      ["name"]=instance.Name,
      ["version"]="1.0.0",
      ["author"]="Spectra",
      ["files"]=new JsonArray(),
      ["overrides"]="overrides"
     };
     Text("manifest.json",manifest.ToJsonString());
     CopyFiles("overrides/");
    }
    else
    {
     var components=new JsonArray(new JsonObject{["uid"]="net.minecraft",["version"]=instance.Version,["important"]=true});
     if(instance.Loader!="vanilla"){var uid=Loaders.Single(x=>x.Value==instance.Loader).Key;components.Add(new JsonObject{["uid"]=uid,["version"]=instance.LoaderVersion});if(instance.Loader=="fabric")components.Add(new JsonObject{["uid"]="net.fabricmc.intermediary",["version"]=instance.Version});}
     Text("mmc-pack.json",new JsonObject{["formatVersion"]=1,["components"]=components}.ToJsonString());
     Text("instance.cfg","[General]\nInstanceType=OneSix\nname="+instance.Name.Replace("\\","\\\\").Replace("\r"," ").Replace("\n"," ")+"\ntotalTimePlayed="+((long)(game.Playtime.Snapshot().Items.FirstOrDefault(e=>e.Key==PlaytimeService.Key(id,instance.Version))?.Seconds??0)).ToString()+"\niconKey="+(iconPath!=null&&File.Exists(iconPath)?"spectra":"default")+"\nOverrideMemory=true\nMinMemAlloc="+instance.Settings.MinRam+"\nMaxMemAlloc="+instance.Settings.MaxRam+"\n");
     if(iconPath!=null&&File.Exists(iconPath))zip.CreateEntryFromFile(iconPath,"spectra.png",CompressionLevel.Fastest);
     CopyFiles(".minecraft/");
    }
   });File.Move(temp,destination,true);
  }
  finally{if(File.Exists(temp))File.Delete(temp);}
 }
 public sealed record ExternalInstancePreview(string Folder,string Name,string Version,string Loader,string Group);
 public sealed record ExternalLauncherScan(bool Found,string Launcher,string Path,ExternalInstancePreview[] Instances);
 public sealed record ExternalMigrationResult(int Imported,int Skipped,int Total,string[] Errors);
 static string? ResolveConfiguredInstancesDir(string rootDir,string cfgFileName)
 {
  var cfgPath=Path.Combine(rootDir,cfgFileName);
  if(File.Exists(cfgPath))
  {
   try
   {
    var cfg=ReadCfg(File.ReadAllText(cfgPath));
    var dir=cfg.GetValueOrDefault("InstanceDir","").Trim();
    if(!string.IsNullOrEmpty(dir))
    {
     var resolved=Path.IsPathRooted(dir)?dir:Path.GetFullPath(Path.Combine(rootDir,dir));
     if(Directory.Exists(resolved))return resolved;
    }
   }catch{}
  }
  var direct=Path.Combine(rootDir,"instances");
  return Directory.Exists(direct)?direct:null;
 }
 static Dictionary<string,string> ReadInstGroups(string instancesDir)
 {
  var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  var file=Path.Combine(instancesDir,"instgroups.json");
  if(!File.Exists(file))return map;
  try
  {
   var root=JsonNode.Parse(File.ReadAllText(file));
   if(root?["groups"] is JsonObject groups)
   {
    foreach(var kv in groups)
    {
     if(kv.Value?["instances"] is JsonArray arr)
      foreach(var item in arr)
      {
       var folder=item?.GetValue<string>()??"";
       if(!string.IsNullOrWhiteSpace(folder))map[folder]=kv.Key;
      }
    }
   }
  }catch{}
  return map;
 }
 static string? FindInstanceIcon(string instDir,string iconsDir,string iconKey)
 {
  var exts=new[]{".png",".jpg",".jpeg",".webp"};
  var names=new List<string>();
  if(!string.IsNullOrWhiteSpace(iconKey)&&iconKey!="default")names.Add(iconKey);
  names.Add("icon");
  var roots=new List<string>{instDir};
  if(!string.IsNullOrEmpty(iconsDir)&&Directory.Exists(iconsDir))roots.Add(iconsDir);
  foreach(var root in roots)
  {
   foreach(var name in names)
   {
    foreach(var ext in exts)
    {
     var p=Path.Combine(root,name.EndsWith(ext,StringComparison.OrdinalIgnoreCase)?name:name+ext);
     if(File.Exists(p)&&new FileInfo(p).Length<=4*1024*1024)return p;
    }
   }
  }
  return null;
 }
 public ExternalLauncherScan ScanInstancesFolder(string launcher,string folder)
 {
  if(string.IsNullOrWhiteSpace(folder)||!Directory.Exists(folder))return new(false,launcher,"",[]);
  var target=folder;
  var cfgName=launcher=="multimc"?"multimc.cfg":"prismlauncher.cfg";
  if(File.Exists(Path.Combine(folder,cfgName))||Directory.Exists(Path.Combine(folder,"instances")))
   target=ResolveConfiguredInstancesDir(folder,cfgName)??Path.Combine(folder,"instances");
  if(!Directory.Exists(target))return new(false,launcher,"",[]);
  var groups=ReadInstGroups(target);
  var found=new List<ExternalInstancePreview>();
  foreach(var dir in Directory.EnumerateDirectories(target))
  {
   var packFile=Path.Combine(dir,"mmc-pack.json");
   var cfgFile=Path.Combine(dir,"instance.cfg");
   if(!File.Exists(packFile)||!File.Exists(cfgFile))continue;
   try
   {
    var pack=JsonNode.Parse(File.ReadAllText(packFile));
    var components=pack?["components"]?.AsArray();
    var mc=components?.FirstOrDefault(c=>c.Str("uid")=="net.minecraft").Str("version")??"";
    if(string.IsNullOrEmpty(mc))continue;
    var loaderComp=components?.FirstOrDefault(c=>Loaders.ContainsKey(c.Str("uid")));
    var loader=loaderComp!=null?Loaders[loaderComp.Str("uid")]:"vanilla";
    var cfg=ReadCfg(File.ReadAllText(cfgFile));
    var folderName=Path.GetFileName(dir);
    var name=cfg.GetValueOrDefault("name",folderName);
    if(string.IsNullOrWhiteSpace(name))name=folderName;
    groups.TryGetValue(folderName,out var grp);
    found.Add(new(folderName,name,mc,loader,grp??""));
   }catch{}
  }
  return new(true,launcher,target,found.ToArray());
 }
 public ExternalLauncherScan DetectLauncherInstances(string launcher)
 {
  var appData=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
  var localAppData=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  var userProfile=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
  var docs=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
  var desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
  var candidates=new List<string>();
  if(launcher=="prism")
  {
   candidates.Add(Path.Combine(appData,"PrismLauncher"));
   candidates.Add(Path.Combine(localAppData,"Programs","PrismLauncher"));
   candidates.Add(Path.Combine(localAppData,"PrismLauncher"));
   candidates.Add(Path.Combine(userProfile,"scoop","persist","prismlauncher"));
   candidates.Add(Path.Combine(userProfile,"scoop","apps","prismlauncher","current"));
   candidates.Add(@"C:\PrismLauncher");
   candidates.Add(@"D:\PrismLauncher");
  }
  else
  {
   candidates.Add(Path.Combine(appData,"MultiMC"));
   candidates.Add(Path.Combine(localAppData,"MultiMC"));
   candidates.Add(Path.Combine(localAppData,"Programs","MultiMC"));
   candidates.Add(Path.Combine(desktop,"MultiMC"));
   candidates.Add(Path.Combine(docs,"MultiMC"));
   candidates.Add(Path.Combine(userProfile,"Downloads","MultiMC"));
   candidates.Add(Path.Combine(userProfile,"scoop","persist","multimc"));
   candidates.Add(Path.Combine(userProfile,"scoop","apps","multimc","current"));
   candidates.Add(@"C:\MultiMC");
   candidates.Add(@"D:\MultiMC");
   candidates.Add(@"C:\Games\MultiMC");
   candidates.Add(@"D:\Games\MultiMC");
  }
  var cfgName=launcher=="multimc"?"multimc.cfg":"prismlauncher.cfg";
  foreach(var root in candidates)
  {
   if(!Directory.Exists(root))continue;
   var resolved=ResolveConfiguredInstancesDir(root,cfgName);
   if(resolved!=null)
   {
    var scan=ScanInstancesFolder(launcher,resolved);
    if(scan.Found)return scan;
   }
  }
  return new(false,launcher,"",[]);
 }
 public async Task<ExternalMigrationResult> ImportFromLauncherFolder(string instancesDir)
 {
  if(string.IsNullOrWhiteSpace(instancesDir)||!Directory.Exists(instancesDir))throw new IOException("Папка сборок не найдена");
  await gate.WaitAsync();
  try
  {
   var groups=ReadInstGroups(instancesDir);
   var parentDir=Path.GetDirectoryName(instancesDir.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar))??"";
   var iconsDir=string.IsNullOrEmpty(parentDir)?"":Path.Combine(parentDir,"icons");
   var dirs=Directory.EnumerateDirectories(instancesDir).Where(d=>File.Exists(Path.Combine(d,"mmc-pack.json"))&&File.Exists(Path.Combine(d,"instance.cfg"))).ToArray();
   if(dirs.Length==0)throw new IOException("В выбранной папке не найдено сборок Prism / MultiMC");
   int imported=0,skipped=0;var errors=new List<string>();
   for(int idx=0;idx<dirs.Length;idx++)
   {
    var dir=dirs[idx];var folderName=Path.GetFileName(dir);
    Instance? instance=null;
    try
    {
     var pack=JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(dir,"mmc-pack.json")))??throw new IOException("Неверный mmc-pack.json");
     var components=pack["components"]?.AsArray()??throw new IOException("Нет списка компонентов");
     var mc=components.FirstOrDefault(c=>c.Str("uid")=="net.minecraft").Str("version");
     if(string.IsNullOrEmpty(mc))throw new IOException("Нет версии Minecraft");
     var loaders=components.Where(c=>Loaders.ContainsKey(c.Str("uid"))).ToArray();
     var cfg=ReadCfg(await File.ReadAllTextAsync(Path.Combine(dir,"instance.cfg")));
     var name=cfg.GetValueOrDefault("name",folderName);if(string.IsNullOrWhiteSpace(name))name=folderName;
     emit(new{type="progress",message=$"Перенос сборки ({idx+1}/{dirs.Length}): {name}",percent=(int)Math.Round(idx*100.0/dirs.Length)});
     var settings=store.Config.Defaults with {};
     if(cfg.GetValueOrDefault("OverrideMemory")=="true")
     {
      if(int.TryParse(cfg.GetValueOrDefault("MinMemAlloc"),out var min))settings.MinRam=min;
      if(int.TryParse(cfg.GetValueOrDefault("MaxMemAlloc"),out var max))settings.MaxRam=max;
     }
     if(cfg.GetValueOrDefault("OverrideWindow")=="true")
     {
      if(int.TryParse(cfg.GetValueOrDefault("MinecraftWinWidth"),out var w)&&w>=320)settings.Width=w;
      if(int.TryParse(cfg.GetValueOrDefault("MinecraftWinHeight"),out var h)&&h>=240)settings.Height=h;
     }
     if(cfg.GetValueOrDefault("OverrideJavaLocation")=="true")
     {
      var jp=cfg.GetValueOrDefault("JavaPath","").Trim();
      if(!string.IsNullOrEmpty(jp)&&File.Exists(jp))settings.JavaPath=jp;
     }
     try{Store.Validate(settings);}catch{settings=store.Config.Defaults with {};}
     groups.TryGetValue(folderName,out var grp);
     DateTime? lastPlayed=null;
     if(long.TryParse(cfg.GetValueOrDefault("lastLaunchTime"),out var lastMs)&&lastMs>0)
     {
      try{lastPlayed=DateTimeOffset.FromUnixTimeMilliseconds(lastMs).UtcDateTime;}catch{}
     }
     instance=new Instance{CreatedAt=DateTime.UtcNow,LastPlayed=lastPlayed,Name=name,Version=mc,Group=grp??"",Settings=settings};
     if(loaders.Length>=1)
     {
      instance.Loader=Loaders[loaders[0].Str("uid")];
      instance.LoaderVersion=loaders[0].Str("version");
      if(instance.Loader=="forge"&&instance.LoaderVersion.StartsWith(mc+"-"))instance.LoaderVersion=instance.LoaderVersion[(mc.Length+1)..];
     }
     var root=store.Folder(instance);
     var srcMc=Directory.Exists(Path.Combine(dir,".minecraft"))?Path.Combine(dir,".minecraft"):Directory.Exists(Path.Combine(dir,"minecraft"))?Path.Combine(dir,"minecraft"):null;
     if(srcMc!=null)
     {
      await Task.Run(()=>
      {
       var opts=new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint};
       foreach(var file in Directory.EnumerateFiles(srcMc,"*",opts))
       {
        var rel=Path.GetRelativePath(srcMc,file).Replace('\\','/');
        var first=rel.Split('/')[0];
        if(first is "versions" or "libraries" or "assets" or "natives"||Path.GetFileName(file) is "launcher_accounts.json" or "launcher_profiles.json")continue;
        var dest=Store.SafePath(root,rel);
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        try{File.Copy(file,dest,true);}catch{}
       }
      });
     }
     var iconSrc=FindInstanceIcon(dir,iconsDir,cfg.GetValueOrDefault("iconKey",""));
     if(iconSrc!=null)
     {
      var ext=Path.GetExtension(iconSrc).ToLowerInvariant();
      var destIcon=Path.Combine(Path.GetDirectoryName(root)!,"icon"+ext);
      File.Copy(iconSrc,destIcon,true);
      instance.Icon="https://data.spectra.local/instances/"+instance.Id+"/icon"+ext;
     }
     if(!string.IsNullOrWhiteSpace(grp)&&!store.Config.InstanceGroups.Any(g=>g.Equals(grp,StringComparison.OrdinalIgnoreCase)))
      store.Config.InstanceGroups.Add(grp);
     store.Config.Instances.Add(instance);
     store.Save();
     if(double.TryParse(cfg.GetValueOrDefault("totalTimePlayed"),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var played)&&played>0)
     {
      var identity=mc+"\n"+name+"\n"+cfg.GetValueOrDefault("lastLaunchTime","")+"\n"+played.ToString(System.Globalization.CultureInfo.InvariantCulture);
      var fingerprint=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
      game.Playtime.Import(instance.Id,instance.Name,instance.Version,played,fingerprint);
     }
     imported++;
    }
    catch(Exception ex)
    {
     if(instance!=null){try{var f=Path.Combine(store.Root,"instances",instance.Id);if(Directory.Exists(f))Directory.Delete(f,true);}catch{}}
     skipped++;errors.Add(folderName+": "+ex.Message);
    }
   }
   emit(new{type="progress",message=$"Перенесено сборок: {imported} из {dirs.Length}",percent=100});
   return new(imported,skipped,dirs.Length,errors.ToArray());
  }
  finally{gate.Release();}
 }
}
