using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace Spectra;
public sealed class ContentMigration(Store store,Action<object> emit)
{
 public sealed record MigrationResult(int Updated,int Kept,int Disabled,int Removed,int Total,string[] UpdatedNames,string[] DisabledNames);
 static readonly (string Kind,string Folder)[] Categories=[("mods","mods"),("resources","resourcepacks"),("shaders","shaderpacks")];
 static int LoaderNumber(string loader)=>loader switch{"forge"=>1,"fabric"=>4,"quilt"=>5,"neoforge"=>6,_=>0};
 static string[] ModrinthLoaders(string kind,string loader)=>kind switch{
  "mods"=>loader=="vanilla"?[]:[loader],
  "resources"=>["minecraft"],
  "shaders"=>["iris","optifine","vanilla","canvas","minecraft"],
  _=>[]
 };
 static bool IsContentFile(string path)
 {
  var name=Path.GetFileName(path);
  if(name.EndsWith(".disabled",StringComparison.OrdinalIgnoreCase))name=name[..^9];
  return name.EndsWith(".jar",StringComparison.OrdinalIgnoreCase)||name.EndsWith(".zip",StringComparison.OrdinalIgnoreCase);
 }
 static string BaseName(string fileName)=>fileName.EndsWith(".disabled",StringComparison.OrdinalIgnoreCase)?fileName[..^9]:fileName;
 async Task<JsonNode?> PostJson(string url,object payload,bool curseForge=false)
 {
  using var req=new HttpRequestMessage(HttpMethod.Post,url){Content=new StringContent(JsonSerializer.Serialize(payload),Encoding.UTF8,"application/json")};
  if(curseForge&&!string.IsNullOrWhiteSpace(store.Config.CurseForgeKey))req.Headers.Add("x-api-key",store.Config.CurseForgeKey);
  return await Net.Send(req);
 }
 async Task<JsonNode?> GetCurse(string url)
 {
  if(string.IsNullOrWhiteSpace(store.Config.CurseForgeKey))return null;
  using var req=new HttpRequestMessage(HttpMethod.Get,url);
  req.Headers.Add("x-api-key",store.Config.CurseForgeKey);
  return await Net.Send(req);
 }
 public sealed record DisabledOrigin(string Version,string Loader);
 public async Task<MigrationResult> MigrateFolder(string root,string targetVersion,string targetLoader,Dictionary<string,ContentTrack>? trackedSources,Dictionary<string,string>? modSides,string instanceId,bool keepIncompatible=true,string fromVersion="",string fromLoader="")
 {
  int updated=0,kept=0,disabled=0,removed=0,total=0;
  var updatedNames=new List<string>();
  var disabledNames=new List<string>();
  var stateFile=Path.Combine(root,".spectra-migration-state.json");
  var disabledOrigins=new Dictionary<string,DisabledOrigin>(StringComparer.OrdinalIgnoreCase);
  if(File.Exists(stateFile)){try{var loaded=JsonSerializer.Deserialize<Dictionary<string,DisabledOrigin>>(File.ReadAllText(stateFile),Store.Json);if(loaded!=null)foreach(var kv in loaded)disabledOrigins[kv.Key]=kv.Value;}catch{}}
  var allItems=new List<(string Kind,string FolderPath,string FilePath)>();
  foreach(var (kind,folderName) in Categories)
  {
   var folderPath=Path.Combine(root,folderName);
   if(!Directory.Exists(folderPath))continue;
   foreach(var file in Directory.EnumerateFiles(folderPath).Where(IsContentFile))allItems.Add((kind,folderPath,file));
  }
  total=allItems.Count;
  if(total==0)return new(0,0,0,0,0,[],[]);
  emit(new{type="progress",instanceId,message=$"Проверка контента под Minecraft {targetVersion}…",percent=5});
  int processed=0;
  foreach(var (kind,folderName) in Categories)
  {
   var folderPath=Path.Combine(root,folderName);
   var files=allItems.Where(x=>x.Kind==kind).Select(x=>x.FilePath).ToList();
   if(files.Count==0)continue;
   if(kind=="mods"&&targetLoader=="vanilla")
   {
    foreach(var file in files)
    {
     HandleIncompatible(file,keepIncompatible,disabledNames,ref disabled,ref removed);
     processed++;
    }
    continue;
   }
   var hashToFiles=new Dictionary<string,List<string>>(StringComparer.OrdinalIgnoreCase);
   var fileHashes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   foreach(var file in files)
   {
    try
    {
     var hash=await Net.Hash(file,"SHA512");
     fileHashes[file]=hash;
     if(!hashToFiles.TryGetValue(hash,out var list)){list=[];hashToFiles[hash]=list;}
     list.Add(file);
    }catch(IOException){}
   }
   JsonObject? modrinthUpdates=null;
   JsonObject? modrinthCurrent=null;
   if(hashToFiles.Count>0)
   {
    try
    {
     var loaders=ModrinthLoaders(kind,targetLoader);
     var body=new Dictionary<string,object>{
      ["hashes"]=hashToFiles.Keys.ToArray(),
      ["algorithm"]="sha512",
      ["game_versions"]=new[]{targetVersion}
     };
     if(loaders.Length>0)body["loaders"]=loaders;
     modrinthUpdates=(await PostJson("https://api.modrinth.com/v2/version_files/update",body))?.AsObject();
    }catch(Exception){/* Fall back to per-file checks / disable. */}
    try
    {
     modrinthCurrent=(await PostJson("https://api.modrinth.com/v2/version_files",new{hashes=hashToFiles.Keys.ToArray(),algorithm="sha512"}))?.AsObject();
    }catch(Exception){}
   }
   var stage=Path.Combine(store.Root,"downloads","migrate-"+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(stage);
   try
   {
    foreach(var file in files)
    {
     processed++;
     var fileName=Path.GetFileName(file);
     var baseName=BaseName(fileName);
     var wasDisabled=fileName.EndsWith(".disabled",StringComparison.OrdinalIgnoreCase);
     emit(new{type="progress",instanceId,message=$"Обновление {folderName}: {baseName} ({processed}/{total})",percent=10+processed*85d/Math.Max(1,total)});
     bool resolved=false;
     if(fileHashes.TryGetValue(file,out var hash)&&modrinthUpdates!=null&&modrinthUpdates.TryGetPropertyValue(hash,out var versionNode)&&versionNode!=null)
     {
      var primary=versionNode["files"]?.AsArray().FirstOrDefault(x=>x?["primary"]?.GetValue<bool>()==true)??versionNode["files"]?[0];
      var newUrl=primary.Str("url");
      var newName=primary.Str("filename");
      var newHash=primary?["hashes"].Str("sha512")??"";
      var projectId=versionNode.Str("project_id");
      if(!string.IsNullOrEmpty(newName)&&newName==Path.GetFileName(newName)&&newName.IndexOfAny(Path.GetInvalidFileNameChars())<0)
      {
       if(string.Equals(newHash,hash,StringComparison.OrdinalIgnoreCase))
       {
        if(wasDisabled)
        {
         var enabledPath=Store.SafePath(folderPath,baseName);
         if(!File.Exists(enabledPath))File.Move(file,enabledPath,true);
         disabledOrigins.Remove(baseName);
         updated++;updatedNames.Add(baseName);
        }
        else kept++;
        if(trackedSources!=null&&projectId!="")trackedSources[baseName]=new("modrinth",projectId,kind);
        resolved=true;
       }
       else if(Uri.TryCreate(newUrl,UriKind.Absolute,out var uri)&&uri.Scheme=="https")
       {
        try
        {
         var temp=Store.SafePath(stage,Guid.NewGuid().ToString("N")+"-"+newName);
         await Net.Download(newUrl,temp,string.IsNullOrEmpty(newHash)?null:newHash,"SHA512");
         var dest=Store.SafePath(folderPath,newName);
         if(File.Exists(file)&&!string.Equals(Path.GetFullPath(file),Path.GetFullPath(dest),StringComparison.OrdinalIgnoreCase))File.Delete(file);
         var staleDisabled=Store.SafePath(folderPath,baseName+".disabled");if(File.Exists(staleDisabled)&&!string.Equals(Path.GetFullPath(staleDisabled),Path.GetFullPath(dest),StringComparison.OrdinalIgnoreCase))File.Delete(staleDisabled);
         File.Move(temp,dest,true);
         disabledOrigins.Remove(baseName);
         if(trackedSources!=null&&projectId!=""){trackedSources.Remove(baseName);trackedSources[newName]=new("modrinth",projectId,kind);}
         if(modSides!=null&&kind=="mods"&&modSides.TryGetValue(baseName,out var side)){modSides.Remove(baseName);modSides[newName]=side;}
         updated++;updatedNames.Add(newName);
         resolved=true;
        }catch(Exception){/* Fall back to disable if download fails. */}
       }
      }
     }
     if(!resolved&&wasDisabled)
     {
      bool matchesCurrentMeta=fileHashes.TryGetValue(file,out var h2)&&modrinthCurrent!=null&&modrinthCurrent.TryGetPropertyValue(h2,out var curNode)&&curNode!=null
       &&curNode["game_versions"]?.AsArray().Any(x=>string.Equals(x?.ToString(),targetVersion,StringComparison.OrdinalIgnoreCase))==true
       &&(kind!="mods"||curNode["loaders"]?.AsArray().Any(x=>string.Equals(x?.ToString(),targetLoader,StringComparison.OrdinalIgnoreCase))==true);
      bool matchesOrigin=disabledOrigins.TryGetValue(baseName,out var origin)
       &&string.Equals(origin.Version,targetVersion,StringComparison.OrdinalIgnoreCase)
       &&(kind!="mods"||string.IsNullOrEmpty(origin.Loader)||string.Equals(origin.Loader,targetLoader,StringComparison.OrdinalIgnoreCase));
      if(matchesCurrentMeta||matchesOrigin)
      {
       var enabledPath=Store.SafePath(folderPath,baseName);
       if(!File.Exists(enabledPath))File.Move(file,enabledPath,true);
       disabledOrigins.Remove(baseName);
       updated++;updatedNames.Add(baseName);
       resolved=true;
      }
     }
     if(!resolved&&trackedSources!=null&&trackedSources.TryGetValue(baseName,out var track))
     {
      int status=0;
      if(track.Source=="modrinth")status=await TryModrinthProject(track.ProjectId,kind,targetVersion,targetLoader,file,folderPath,stage,trackedSources,modSides,updatedNames);
      else if(track.Source=="curseforge")status=await TryCurseForgeProject(track.ProjectId,kind,targetVersion,targetLoader,file,folderPath,stage,trackedSources,modSides,updatedNames);
      if(status==1){disabledOrigins.Remove(baseName);updated++;resolved=true;}
      else if(status==2){disabledOrigins.Remove(baseName);kept++;resolved=true;}
     }
     if(!resolved)
     {
      if(!wasDisabled&&keepIncompatible&&!string.IsNullOrEmpty(fromVersion))disabledOrigins[baseName]=new(fromVersion,fromLoader);
      HandleIncompatible(file,keepIncompatible,disabledNames,ref disabled,ref removed);
     }
    }
   }
   finally
   {
    if(Directory.Exists(stage))try{Directory.Delete(stage,true);}catch{}
   }
  }
  try{if(disabledOrigins.Count>0)File.WriteAllText(stateFile,JsonSerializer.Serialize(disabledOrigins,Store.Json));else if(File.Exists(stateFile))File.Delete(stateFile);}catch{}
  emit(new{type="progress",instanceId,message=$"Готово: обновлено {updated}, без изменений {kept}, отключено {disabled}, удалено {removed}",percent=100});
  return new(updated,kept,disabled,removed,total,updatedNames.ToArray(),disabledNames.ToArray());
 }
 async Task<int> TryModrinthProject(string projectId,string kind,string targetVersion,string targetLoader,string currentFile,string folderPath,string stage,Dictionary<string,ContentTrack> trackedSources,Dictionary<string,string>? modSides,List<string> updatedNames)
 {
  try
  {
   var loaders=ModrinthLoaders(kind,targetLoader);
   var url="https://api.modrinth.com/v2/project/"+Uri.EscapeDataString(projectId)+"/version?game_versions="+Uri.EscapeDataString(JsonSerializer.Serialize(new[]{targetVersion}));
   if(loaders.Length>0)url+="&loaders="+Uri.EscapeDataString(JsonSerializer.Serialize(loaders));
   var versions=(await Net.Get(url)).AsArray();
   var v=versions.FirstOrDefault();if(v==null)return 0;
   var primary=v["files"]?.AsArray().FirstOrDefault(x=>x?["primary"]?.GetValue<bool>()==true)??v["files"]?[0];
   var newUrl=primary.Str("url");var newName=primary.Str("filename");var newHash=primary?["hashes"].Str("sha512")??"";
   if(string.IsNullOrEmpty(newName)||newName!=Path.GetFileName(newName)||newName.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return 0;
   var currentHash=await Net.Hash(currentFile,"SHA512");
   var baseName=BaseName(Path.GetFileName(currentFile));
   if(string.Equals(newHash,currentHash,StringComparison.OrdinalIgnoreCase))
   {
    if(currentFile.EndsWith(".disabled",StringComparison.OrdinalIgnoreCase)){var enabledPath=Store.SafePath(folderPath,baseName);if(!File.Exists(enabledPath))File.Move(currentFile,enabledPath,true);updatedNames.Add(baseName);return 1;}
    return 2;
   }
   if(!Uri.TryCreate(newUrl,UriKind.Absolute,out var uri)||uri.Scheme!="https")return 0;
   var temp=Store.SafePath(stage,Guid.NewGuid().ToString("N")+"-"+newName);
   await Net.Download(newUrl,temp,string.IsNullOrEmpty(newHash)?null:newHash,"SHA512");
   var dest=Store.SafePath(folderPath,newName);
   if(File.Exists(currentFile)&&!string.Equals(Path.GetFullPath(currentFile),Path.GetFullPath(dest),StringComparison.OrdinalIgnoreCase))File.Delete(currentFile);
   File.Move(temp,dest,true);
   trackedSources.Remove(baseName);trackedSources[newName]=new("modrinth",projectId,kind);
   if(modSides!=null&&kind=="mods"&&modSides.TryGetValue(baseName,out var side)){modSides.Remove(baseName);modSides[newName]=side;}
   updatedNames.Add(newName);
   return 1;
  }catch{return 0;}
 }
 async Task<int> TryCurseForgeProject(string projectId,string kind,string targetVersion,string targetLoader,string currentFile,string folderPath,string stage,Dictionary<string,ContentTrack> trackedSources,Dictionary<string,string>? modSides,List<string> updatedNames)
 {
  try
  {
   var url=$"https://api.curseforge.com/v1/mods/{Uri.EscapeDataString(projectId)}/files?gameVersion={Uri.EscapeDataString(targetVersion)}";
   if(kind=="mods")url+="&modLoaderType="+LoaderNumber(targetLoader);
   var response=await GetCurse(url);
   var files=response?["data"]?.AsArray().OrderByDescending(x=>x.Str("fileDate")).ToList();
   var f=files?.FirstOrDefault();if(f==null)return 0;
   var newUrl=f.Str("downloadUrl");var newName=f.Str("fileName");
   var newHash=f["hashes"]?.AsArray().FirstOrDefault(x=>x?["algo"]?.GetValue<int>()==1).Str("value")??"";
   if(string.IsNullOrEmpty(newName)||newName!=Path.GetFileName(newName)||newName.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return 0;
   var currentHash=await Net.Hash(currentFile,"SHA1");
   var baseName=BaseName(Path.GetFileName(currentFile));
   if(!string.IsNullOrEmpty(newHash)&&string.Equals(newHash,currentHash,StringComparison.OrdinalIgnoreCase))
   {
    if(currentFile.EndsWith(".disabled",StringComparison.OrdinalIgnoreCase)){var enabledPath=Store.SafePath(folderPath,baseName);if(!File.Exists(enabledPath))File.Move(currentFile,enabledPath,true);updatedNames.Add(baseName);return 1;}
    return 2;
   }
   if(!Uri.TryCreate(newUrl,UriKind.Absolute,out var uri)||uri.Scheme!="https")return 0;
   var temp=Store.SafePath(stage,Guid.NewGuid().ToString("N")+"-"+newName);
   await Net.Download(newUrl,temp,string.IsNullOrEmpty(newHash)?null:newHash,"SHA1");
   var dest=Store.SafePath(folderPath,newName);
   if(File.Exists(currentFile)&&!string.Equals(Path.GetFullPath(currentFile),Path.GetFullPath(dest),StringComparison.OrdinalIgnoreCase))File.Delete(currentFile);
   File.Move(temp,dest,true);
   trackedSources.Remove(baseName);trackedSources[newName]=new("curseforge",projectId,kind);
   if(modSides!=null&&kind=="mods"&&modSides.TryGetValue(baseName,out var side)){modSides.Remove(baseName);modSides[newName]=side;}
   updatedNames.Add(newName);
   return 1;
  }catch{return 0;}
 }
 public sealed record UpdateCandidate(string FileName,string DisplayName,string CurrentVersion,string NewVersion,string NewFileName,string DownloadUrl,string Hash,string Algorithm,string Source,string ProjectId,string Changelog);
 public async Task<UpdateCandidate[]> CheckUpdates(string root,string targetVersion,string targetLoader,string kind,Dictionary<string,ContentTrack>? trackedSources)
 {
  var folderName=GameService.KindFolder(kind);
  var folderPath=Path.Combine(root,folderName);
  if(!Directory.Exists(folderPath))return [];
  var files=Directory.EnumerateFiles(folderPath).Where(IsContentFile).ToList();
  if(files.Count==0)return [];
  var fileHashes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  var hashToFile=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(var f in files){try{var h=await Net.Hash(f,"SHA512");fileHashes[f]=h;hashToFile[h]=f;}catch{}}
  JsonObject? currentMeta=null;JsonObject? latestMeta=null;
  if(hashToFile.Count>0)
  {
   try{currentMeta=(await PostJson("https://api.modrinth.com/v2/version_files",new{hashes=hashToFile.Keys.ToArray(),algorithm="sha512"}))?.AsObject();}catch{}
   try{
    var loaders=ModrinthLoaders(kind,targetLoader);
    var body=new Dictionary<string,object>{["hashes"]=hashToFile.Keys.ToArray(),["algorithm"]="sha512",["game_versions"]=new[]{targetVersion}};
    if(loaders.Length>0)body["loaders"]=loaders;
    latestMeta=(await PostJson("https://api.modrinth.com/v2/version_files/update",body))?.AsObject();
   }catch{}
  }
  var updates=new List<UpdateCandidate>();
  foreach(var f in files)
  {
   var fileName=Path.GetFileName(f);var baseName=BaseName(fileName);
   if(fileHashes.TryGetValue(f,out var hash)&&latestMeta!=null&&latestMeta.TryGetPropertyValue(hash,out var latest)&&latest!=null)
   {
    var primary=latest["files"]?.AsArray().FirstOrDefault(x=>x?["primary"]?.GetValue<bool>()==true)??latest["files"]?[0];
    var newHash=primary?["hashes"].Str("sha512")??"";
    var newName=primary.Str("filename");
    var newUrl=primary.Str("url");
    if(!string.IsNullOrEmpty(newHash)&&!string.Equals(newHash,hash,StringComparison.OrdinalIgnoreCase)&&!string.IsNullOrEmpty(newUrl))
    {
     string curVer="текущая";
     if(currentMeta!=null&&currentMeta.TryGetPropertyValue(hash,out var cur)&&cur!=null)curVer=cur.Str("version_number") is {Length:>0} cv?cv:cur.Str("name");
     var newVer=latest.Str("version_number") is {Length:>0} nv?nv:latest.Str("name");
     var changelog=latest.Str("changelog");if(changelog.Length>400)changelog=changelog[..400]+"…";
     updates.Add(new(fileName,baseName,curVer,newVer,newName,newUrl,newHash,"SHA512","modrinth",latest.Str("project_id"),changelog));
    }
    continue;
   }
   if(trackedSources!=null&&trackedSources.TryGetValue(baseName,out var track)&&track.Source=="curseforge")
   {
    try{
     var url=$"https://api.curseforge.com/v1/mods/{Uri.EscapeDataString(track.ProjectId)}/files?gameVersion={Uri.EscapeDataString(targetVersion)}";
     if(kind=="mods")url+="&modLoaderType="+LoaderNumber(targetLoader);
     var resp=await GetCurse(url);
     var cf=resp?["data"]?.AsArray().OrderByDescending(x=>x.Str("fileDate")).FirstOrDefault();
     if(cf!=null){
      var newHash=cf["hashes"]?.AsArray().FirstOrDefault(x=>x?["algo"]?.GetValue<int>()==1).Str("value")??"";
      var newUrl=cf.Str("downloadUrl");var newName=cf.Str("fileName");
      var curSha1=await Net.Hash(f,"SHA1");
      if(!string.IsNullOrEmpty(newHash)&&!string.Equals(newHash,curSha1,StringComparison.OrdinalIgnoreCase)&&!string.IsNullOrEmpty(newUrl))
       updates.Add(new(fileName,baseName,baseName,cf.Str("displayName"),newName,newUrl,newHash,"SHA1","curseforge",track.ProjectId,""));
     }
    }catch{}
   }
  }
  return updates.ToArray();
 }
 public async Task<int> ApplyUpdates(string root,string kind,UpdateCandidate[] items,Dictionary<string,ContentTrack>? trackedSources,Dictionary<string,string>? modSides,string instanceId)
 {
  var folderPath=Path.Combine(root,GameService.KindFolder(kind));
  Directory.CreateDirectory(folderPath);
  var stage=Path.Combine(store.Root,"downloads","update-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(stage);
  int done=0;
  try{
   for(int idx=0;idx<items.Length;idx++)
   {
    var u=items[idx];
    if(string.IsNullOrEmpty(u.NewFileName)||u.NewFileName!=Path.GetFileName(u.NewFileName)||u.NewFileName.IndexOfAny(Path.GetInvalidFileNameChars())>=0)continue;
    if(!Uri.TryCreate(u.DownloadUrl,UriKind.Absolute,out var uri)||uri.Scheme!="https")continue;
    emit(new{type="progress",instanceId,message=$"Обновление {u.NewFileName} ({idx+1}/{items.Length})",percent=(idx+1)*100d/Math.Max(1,items.Length)});
    var temp=Store.SafePath(stage,Guid.NewGuid().ToString("N")+"-"+u.NewFileName);
    await Net.Download(u.DownloadUrl,temp,string.IsNullOrEmpty(u.Hash)?null:u.Hash,u.Algorithm);
    var oldPath=Store.SafePath(folderPath,u.FileName);
    var dest=Store.SafePath(folderPath,u.NewFileName);
    var baseName=BaseName(u.FileName);
    if(File.Exists(oldPath)&&!string.Equals(Path.GetFullPath(oldPath),Path.GetFullPath(dest),StringComparison.OrdinalIgnoreCase))File.Delete(oldPath);
    var staleDis=Store.SafePath(folderPath,baseName+".disabled");if(File.Exists(staleDis)&&!string.Equals(Path.GetFullPath(staleDis),Path.GetFullPath(dest),StringComparison.OrdinalIgnoreCase))File.Delete(staleDis);
    File.Move(temp,dest,true);
    if(trackedSources!=null&&u.ProjectId!=""){trackedSources.Remove(baseName);trackedSources[u.NewFileName]=new(u.Source,u.ProjectId,kind);}
    if(modSides!=null&&kind=="mods"&&modSides.TryGetValue(baseName,out var side)){modSides.Remove(baseName);modSides[u.NewFileName]=side;}
    done++;
   }
  }finally{if(Directory.Exists(stage))try{Directory.Delete(stage,true);}catch{}}
  return done;
 }
 static void HandleIncompatible(string file,bool keepIncompatible,List<string> disabledNames,ref int disabled,ref int removed)
 {
  var name=Path.GetFileName(file);
  var baseName=BaseName(name);
  if(!keepIncompatible)
  {
   if(File.Exists(file))File.Delete(file);
   removed++;
   disabledNames.Add(baseName);
   return;
  }
  if(!name.EndsWith(".disabled",StringComparison.OrdinalIgnoreCase))
  {
   var target=file+".disabled";
   if(File.Exists(target))File.Delete(target);
   File.Move(file,target);
  }
  disabled++;
  disabledNames.Add(baseName);
 }
}
